using System.Data;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Pos;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;
using BookingEntity = SportHub.Domain.Entities.Booking.Booking;

namespace SportHub.Application.Services;

public class PosService(
    IUnitOfWork uow,
    IPricingService pricing,
    ICourtStatusNotifier? courtStatusNotifier = null,
    INotificationService? notificationService = null,
    ILogger<PosService>? logger = null,
    ILoyaltyService? loyaltyService = null,
    TimeProvider? timeProvider = null) : IPosService
{
    private const int MaxSlotsPerBooking = 17;
    private const int MaxDaysAhead = 90;
    private static readonly string[] CounterPaymentMethodCodes = ["CASH", "QR_TRANSFER"];

    private readonly ILoyaltyService loyalty = loyaltyService ?? new LoyaltyService(uow);
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public async Task<List<PosCustomerDto>> SearchCustomersAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword) || keyword.Trim().Length < 2)
            return [];

        var users = await uow.Users.SearchByPhoneOrNameAsync(keyword.Trim());
        return users.Select(u => new PosCustomerDto(
            u.Id,
            u.FullName,
            u.PhoneNumber,
            u.PlayerProfile?.CurrentTier ?? "Bronze",
            u.PlayerProfile?.LoyaltyPoints ?? 0,
            u.PlayerProfile?.ReputationScore ?? 100
        )).ToList();
    }

    /// <summary>
    /// UC10: nhân viên bán sân tại quầy — đơn Confirmed ngay, thu tiền mặt/chuyển khoản.
    /// Khóa slot trong transaction Serializable để không trùng với khách đang giữ chỗ online.
    /// </summary>
    public async Task<PosBookingResponse> CreateBookingAsync(PosBookingRequest request, int staffUserId, bool isAdmin)
    {
        ValidateRequest(request);

        var court = await uow.Courts.GetByIdAsync(request.CourtId)
            ?? throw new NotFoundException("Sân", request.CourtId);
        if (!court.IsActive)
            throw new ValidationException(["Sân đang ngừng hoạt động."]);

        if (!isAdmin)
        {
            var staffFacilityId = await uow.CheckIns.GetStaffFacilityIdAsync(staffUserId);
            if (staffFacilityId != court.FacilityId)
                throw new ForbiddenException("Bạn không được phân công ở cơ sở này.");
        }

        var method = await uow.Payments.GetActiveMethodByIdAsync(request.PaymentMethodId);
        if (method is null || !CounterPaymentMethodCodes.Contains(method.MethodCode, StringComparer.OrdinalIgnoreCase))
            throw new ValidationException(["Tại quầy chỉ nhận tiền mặt hoặc chuyển khoản."]);

        // Gắn đơn với tài khoản thành viên (nếu có) để chiết khấu hạng và tích điểm.
        int? customerUserId = null;
        string? customerTier = null;
        if (request.CustomerUserId is > 0)
        {
            var customer = await uow.PlayerProfiles.GetByUserIdAsync(request.CustomerUserId.Value)
                ?? throw new NotFoundException("Khách thành viên", request.CustomerUserId.Value);
            if (customer.User is { IsActive: false })
                throw new ValidationException(["Tài khoản khách thành viên đang bị khóa."]);
            customerUserId = customer.UserId;
            customerTier = customer.CurrentTier;
        }

        var allTimeSlots = await uow.Facilities.GetTimeSlotsAsync();
        var slots = new List<Domain.Entities.Facility.TimeSlot>();
        foreach (var requestedSlotId in request.TimeSlotIds)
        {
            var slot = allTimeSlots.FirstOrDefault(s => s.Id == requestedSlotId)
                ?? allTimeSlots.FirstOrDefault(s => s.SlotIndex == requestedSlotId)
                ?? throw new NotFoundException("Khung giờ", requestedSlotId);
            if (slots.Any(existing => existing.Id == slot.Id))
                throw new ValidationException(["Khung giờ bị chọn trùng."]);
            slots.Add(slot);
        }

        // Không bán khung giờ đã bắt đầu trong ngày hôm nay (giờ Việt Nam).
        if (request.PlayDate == VietnamTime.Today)
        {
            var currentTime = TimeOnly.FromDateTime(VietnamTime.GetNow(clock));
            var startedSlots = slots.Where(slot => slot.StartTime <= currentTime).ToList();
            if (startedSlots.Count > 0)
                throw new ValidationException([
                    $"Khung giờ {string.Join(", ", startedSlots.Select(slot => $"{slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm}"))} đã qua, vui lòng chọn khung giờ sắp tới."
                ]);
        }

        var prices = await pricing.GetSlotPricesAsync(court.Id, request.PlayDate);
        if (slots.Any(slot => !prices.ContainsKey(slot.Id)))
            throw new ValidationException(["Không tìm thấy giá cho một hoặc nhiều khung giờ đã chọn."]);

        var total = slots.Sum(slot => prices[slot.Id]);
        var tierDiscount = LoyaltyPolicy.CalculateTierDiscount(customerTier, total);
        var finalAmount = total - tierDiscount;
        var booking = new BookingEntity
        {
            BookingCode = BookingCodes.NewPosCode(),
            UserId = customerUserId,
            GuestName = request.GuestName.Trim(),
            GuestPhone = request.GuestPhone.Trim(),
            TotalAmount = total,
            DiscountAmount = tierDiscount,
            TierDiscountAmount = tierDiscount,
            FinalAmount = finalAmount,
            BookingStatus = BookingStatus.Confirmed,
            CreatedByStaffId = staffUserId
        };
        foreach (var slot in slots.OrderBy(slot => slot.StartTime))
        {
            booking.Details.Add(new BookingDetail
            {
                CourtId = court.Id,
                PlayDate = request.PlayDate,
                TimeSlotId = slot.Id,
                SlotPrice = prices[slot.Id]
            });
        }

        booking.PaymentTransactions.Add(new PaymentTransaction
        {
            PaymentMethodId = method.Id,
            Amount = finalAmount,
            ReferenceCode = $"POS-PAY-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
            Status = PaymentStatus.Confirmed,
            TransactionType = PaymentTransactionType.Payment,
            ProcessedAt = DateTime.UtcNow,
            StaffVerifierId = staffUserId
        });

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            foreach (var slot in slots)
            {
                await uow.Bookings.LockSlotAsync(court.Id, request.PlayDate, slot.Id);
                var status = await uow.Bookings.GetSlotStatusAsync(court.Id, request.PlayDate, slot.Id);
                BookingService.EnsureSlotCanBeBooked(status, slot.StartTime, slot.EndTime);
            }

            await uow.Bookings.AddAsync(booking);
            await uow.SaveChangesAsync();
            if (customerUserId is int memberId)
            {
                await loyalty.AwardPointsAsync(memberId, booking.Id, finalAmount);
                await uow.SaveChangesAsync();
            }

            await uow.CommitTransactionAsync();
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        if (courtStatusNotifier is not null)
        {
            foreach (var detail in booking.Details)
            {
                await courtStatusNotifier.NotifySlotUpdatedAsync(
                    court.FacilityId,
                    court.Id,
                    request.PlayDate,
                    detail.TimeSlotId,
                    SlotStatuses.Confirmed);
            }
        }

        if (booking.UserId is int userId && notificationService is not null)
        {
            try
            {
                var user = await uow.Users.GetByIdAsync(userId);
                await notificationService.SendToUserAsync(
                    userId,
                    "BOOKING_CONFIRMED",
                    new Dictionary<string, string>
                    {
                        ["FullName"] = user?.FullName ?? "bạn",
                        ["BookingId"] = booking.BookingCode
                    });
            }
            catch (Exception exception)
            {
                logger?.LogError(exception, "Could not create POS booking notification for booking {BookingId}.", booking.Id);
            }
        }

        return new PosBookingResponse(booking.Id, booking.BookingCode, total, tierDiscount, finalAmount);
    }

    private static void ValidateRequest(PosBookingRequest request)
    {
        var errors = new List<string>();
        var today = VietnamTime.Today;
        var slotIds = request.TimeSlotIds ?? [];

        if (request.CourtId <= 0)
            errors.Add("Vui lòng chọn sân thi đấu hợp lệ.");
        if (slotIds.Count == 0)
            errors.Add("Chọn ít nhất 1 khung giờ.");
        else
        {
            if (slotIds.Count > MaxSlotsPerBooking)
                errors.Add($"Không thể đặt quá {MaxSlotsPerBooking} khung giờ trong một đơn.");
            if (slotIds.Any(id => id <= 0))
                errors.Add("Danh sách khung giờ chứa mã không hợp lệ.");
            if (slotIds.Distinct().Count() != slotIds.Count)
                errors.Add("Khung giờ bị chọn trùng.");
        }

        var guestName = request.GuestName?.Trim() ?? string.Empty;
        if (guestName.Length == 0)
            errors.Add("Nhập tên khách.");
        else if (guestName.Length is < 2 or > 100)
            errors.Add("Tên khách phải từ 2 đến 100 ký tự.");

        if (string.IsNullOrWhiteSpace(request.GuestPhone))
            errors.Add("Nhập số điện thoại khách.");
        else if (!PhoneNumberRules.IsValidContactPhone(request.GuestPhone))
            errors.Add("Số điện thoại khách không hợp lệ (số di động hoặc cố định Việt Nam).");

        if (request.PlayDate < today)
            errors.Add("Không đặt được ngày trong quá khứ.");
        else if (request.PlayDate > today.AddDays(MaxDaysAhead))
            errors.Add($"Chỉ hỗ trợ đặt sân tại quầy trước tối đa {MaxDaysAhead} ngày.");

        if (request.PaymentMethodId <= 0)
            errors.Add("Vui lòng chọn phương thức thanh toán (tiền mặt hoặc chuyển khoản).");

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
