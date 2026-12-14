using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.DTOs.CheckIn;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class CheckInService(
    IUnitOfWork uow,
    ICourtStatusNotifier? courtStatusNotifier = null,
    INotificationService? notificationService = null,
    ILogger<CheckInService>? logger = null,
    ILoyaltyService? loyaltyService = null,
    TimeProvider? timeProvider = null) : ICheckInService
{
    private readonly ILoyaltyService loyalty = loyaltyService ?? new LoyaltyService(uow);
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    private static DateOnly Today => VietnamTime.Today;

    /// <summary>Chỉ cho phép Check-in sớm tối đa 30 phút so với giờ bắt đầu khung giờ.</summary>
    private const int EarlyCheckInMinutes = 30;

    private static DateTime CheckInOpensAt(DateOnly playDate, TimeOnly startTime)
        => playDate.ToDateTime(startTime).AddMinutes(-EarlyCheckInMinutes);

    public async Task<List<CheckInItem>> LookupAsync(string keyword, int staffUserId, bool isAdmin)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            throw new ValidationException(["Nhập mã đơn, tên hoặc số điện thoại khách."]);

        var cleanKeyword = keyword.Trim();
        if (cleanKeyword.Length is < 2 or > 50)
            throw new ValidationException(["Từ khóa tra cứu phải từ 2 đến 50 ký tự."]);

        var details = await uow.CheckIns.SearchDetailsAsync(cleanKeyword, Today);

        // Staff chỉ thấy đơn thuộc cơ sở mình; tra đúng mã đơn của cơ sở khác thì báo rõ (UC11).
        if (!isAdmin)
        {
            var facilityId = await uow.CheckIns.GetStaffFacilityIdAsync(staffUserId);
            var ownFacilityDetails = details.Where(d => d.Court.FacilityId == facilityId).ToList();
            if (ownFacilityDetails.Count == 0 && details.Any(d =>
                    string.Equals(d.Booking.BookingCode, cleanKeyword, StringComparison.OrdinalIgnoreCase)))
                throw new ForbiddenException("Đơn này không thuộc cơ sở bạn đang làm việc.");
            details = ownFacilityDetails;
        }

        return details.Select(ToItem).ToList();
    }

    public async Task<List<CheckInItem>> GetTodayAsync(int facilityId, int staffUserId, bool isAdmin)
    {
        if (facilityId <= 0)
            throw new ValidationException(["Mã cơ sở không hợp lệ."]);

        await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);
        var details = await uow.CheckIns.GetDetailsByFacilityAsync(facilityId, Today);
        return details.Select(ToItem).ToList();
    }

    public async Task<List<CheckInHistoryItemDto>> GetHistoryAsync(int facilityId, DateOnly? playDate, int staffUserId, bool isAdmin)
    {
        if (facilityId <= 0)
            throw new ValidationException(["Mã cơ sở không hợp lệ."]);

        await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);
        var logs = await uow.CheckIns.GetCheckInHistoryAsync(facilityId, playDate);
        return logs.Select(l => new CheckInHistoryItemDto(
            l.Id,
            l.BookingDetailId,
            l.BookingDetail.BookingId,
            l.BookingDetail.Booking.BookingCode,
            l.ParticipantUser?.FullName ?? l.BookingDetail.Booking.User?.FullName ?? l.BookingDetail.Booking.GuestName ?? "Khách vãng lai",
            l.ParticipantUser?.PhoneNumber ?? l.BookingDetail.Booking.User?.PhoneNumber ?? l.BookingDetail.Booking.GuestPhone,
            l.BookingDetail.Court.CourtName,
            l.BookingDetail.PlayDate,
            l.BookingDetail.TimeSlot.StartTime,
            l.BookingDetail.TimeSlot.EndTime,
            l.CheckInChannel.ToString(),
            l.CheckInAt,
            l.StaffUser.FullName,
            l.BookingDetail.Booking.BookingStatus.ToString()
        )).ToList();
    }

    public async Task CheckInAsync(CheckInRequest request, int staffUserId, bool isAdmin)
    {
        if (request.BookingDetailId <= 0)
            throw new ValidationException(["Mã chi tiết ca đặt sân không hợp lệ."]);
        if (string.IsNullOrWhiteSpace(request.Channel) || !Enum.TryParse<CheckInChannel>(request.Channel.Trim(), true, out var channel))
            throw new ValidationException(["Kênh check-in không hợp lệ (Phone, BookingCode, QRCode, Manual)."]);

        var detail = await uow.CheckIns.GetDetailForCheckInAsync(request.BookingDetailId)
            ?? throw new NotFoundException("Chi tiết đơn", request.BookingDetailId);

        await EnsureSameFacilityAsync(detail.Court.FacilityId, staffUserId, isAdmin);

        if (detail.Booking.BookingStatus == BookingStatus.Cancelled)
            throw new ValidationException(["Đơn đã bị hủy, không thể check-in."]);
        if (detail.Booking.BookingStatus == BookingStatus.NoShow)
            throw new ValidationException(["Đơn đã bị đánh dấu vắng mặt (No-Show), không thể check-in."]);
        if (detail.Booking.BookingStatus is not (BookingStatus.Confirmed or BookingStatus.Completed))
            throw new ValidationException(["Đơn chưa được xác nhận thanh toán. Vui lòng thu tiền tại quầy trước khi Check-in."]);
        if (detail.PlayDate != Today)
            throw new ValidationException(["Chỉ check-in được đơn của ngày hôm nay."]);
        var opensAt = CheckInOpensAt(detail.PlayDate, detail.TimeSlot.StartTime);
        if (VietnamTime.GetNow(clock) < opensAt)
            throw new ValidationException([
                $"Chưa đến giờ Check-in. Khung giờ {detail.TimeSlot.StartTime:HH\\:mm} chỉ mở Check-in từ {opensAt:HH\\:mm} (trước giờ chơi {EarlyCheckInMinutes} phút)."
            ]);
        if (detail.CheckInLogs.Count > 0)
            throw new ConflictException("Khung giờ này đã được check-in.");

        await uow.CheckIns.AddAsync(new CheckInLog
        {
            BookingDetailId = detail.Id,
            ParticipantUserId = detail.Booking.UserId,
            StaffUserId = staffUserId,
            CheckInChannel = channel,
            CheckInAt = DateTime.UtcNow
        });

        await ApplyCheckInReputationIfNeededAsync(detail.Booking);
        await uow.SaveChangesAsync();
    }

    public async Task<ReceptionBookingDetailDto> GetBookingOrderAsync(int bookingId, int staffUserId, bool isAdmin)
    {
        if (bookingId <= 0)
            throw new ValidationException(["Mã đơn đặt sân không hợp lệ."]);

        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        return await MapToReceptionDetailAsync(booking);
    }

    public async Task<ReceptionBookingDetailDto> CheckInAllSlotsAsync(
        int bookingId,
        CheckInAllSlotsRequest request,
        int staffUserId,
        bool isAdmin)
    {
        var channelStr = string.IsNullOrWhiteSpace(request.Channel) ? "Manual" : request.Channel.Trim();
        if (!Enum.TryParse<CheckInChannel>(channelStr, true, out var channel))
            throw new ValidationException(["Kênh check-in không hợp lệ (Phone, BookingCode, QRCode, Manual)."]);

        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        if (booking.BookingStatus == BookingStatus.Cancelled)
            throw new ValidationException(["Đơn đã bị hủy, không thể check-in."]);
        if (booking.BookingStatus == BookingStatus.NoShow)
            throw new ValidationException(["Đơn đã bị đánh dấu vắng mặt, không thể check-in."]);
        if (booking.BookingStatus is not (BookingStatus.Confirmed or BookingStatus.Completed))
            throw new ValidationException(["Đơn chưa được xác nhận thanh toán. Vui lòng thu tiền tại quầy trước."]);

        var pendingDetails = booking.Details.Where(d => d.CheckInLogs.Count == 0).ToList();
        if (pendingDetails.Count == 0)
            throw new ConflictException("Tất cả các khung giờ của đơn này đều đã được Check-in.");
        if (pendingDetails.Any(d => d.PlayDate != Today))
            throw new ValidationException(["Chỉ check-in được đơn của ngày hôm nay."]);

        var earliestStart = pendingDetails.Min(d => d.TimeSlot.StartTime);
        var opensAt = CheckInOpensAt(Today, earliestStart);
        if (VietnamTime.GetNow(clock) < opensAt)
            throw new ValidationException([
                $"Chưa đến giờ Check-in. Khung giờ {earliestStart:HH\\:mm} chỉ mở Check-in từ {opensAt:HH\\:mm} (trước giờ chơi {EarlyCheckInMinutes} phút)."
            ]);

        var now = DateTime.UtcNow;
        foreach (var detail in pendingDetails)
        {
            await uow.CheckIns.AddAsync(new CheckInLog
            {
                BookingDetailId = detail.Id,
                ParticipantUserId = booking.UserId,
                StaffUserId = staffUserId,
                CheckInChannel = channel,
                CheckInAt = now
            });
        }

        await ApplyCheckInReputationIfNeededAsync(booking);
        await uow.SaveChangesAsync();

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(bookingId) ?? booking;
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> UndoSlotCheckInAsync(int bookingDetailId, int staffUserId, bool isAdmin)
    {
        if (bookingDetailId <= 0)
            throw new ValidationException(["Mã chi tiết ca đặt sân không hợp lệ."]);

        var detail = await uow.CheckIns.GetDetailForCheckInAsync(bookingDetailId)
            ?? throw new NotFoundException("Chi tiết ca đặt sân", bookingDetailId);

        await EnsureSameFacilityAsync(detail.Court.FacilityId, staffUserId, isAdmin);

        if (detail.Booking.BookingStatus == BookingStatus.Completed)
            throw new ConflictException("Không thể hoàn tác Check-in khi đơn đã hoàn tất Check-out.");

        var log = detail.CheckInLogs.OrderByDescending(l => l.CheckInAt).FirstOrDefault()
            ?? throw new NotFoundException("Lịch sử Check-in", bookingDetailId);

        uow.CheckIns.RemoveCheckInLog(log);
        await uow.SaveChangesAsync();

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(detail.BookingId)
            ?? throw new NotFoundException("Đơn đặt sân", detail.BookingId);
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> CollectPaymentAtCounterAsync(
        int bookingId,
        CollectBookingPaymentRequest request,
        int staffUserId,
        bool isAdmin)
    {
        if (request.PaymentMethodId <= 0)
            throw new ValidationException(["Phương thức thanh toán không hợp lệ."]);
        if (request.Amount is <= 0m)
            throw new ValidationException(["Số tiền thu phải lớn hơn 0."]);
        if (request.ReferenceCode?.Trim().Length > 100)
            throw new ValidationException(["Mã tham chiếu tối đa 100 ký tự."]);

        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        if (booking.BookingStatus is BookingStatus.Cancelled or BookingStatus.NoShow)
            throw new ConflictException("Không thể thu tiền cho đơn đã hủy hoặc đã báo vắng mặt.");

        var method = await uow.Payments.GetActiveMethodByIdAsync(request.PaymentMethodId)
            ?? throw new ValidationException(["Phương thức thanh toán không tồn tại hoặc đã ngừng sử dụng."]);

        var paidAmount = CalculateNetPaidAmount(booking);
        var remaining = Math.Max(0m, booking.FinalAmount - paidAmount);
        if (remaining <= 0m)
            throw new ConflictException("Đơn đặt sân này đã được thanh toán đủ.");
        var collectAmount = request.Amount ?? remaining;
        if (collectAmount > remaining)
            throw new ValidationException([$"Số tiền thu vượt quá số còn phải trả ({remaining:N0}đ)."]);

        // Đơn giữ chỗ đã quá hạn: chỉ xác nhận khi các ô sân vẫn còn trống.
        var bookingWasHeld = booking.BookingStatus == BookingStatus.Held;
        if (bookingWasHeld && (booking.HoldExpiresAt is null || booking.HoldExpiresAt <= DateTime.UtcNow))
        {
            foreach (var detail in booking.Details)
            {
                var status = await uow.Bookings.GetSlotStatusAsync(detail.CourtId, detail.PlayDate, detail.TimeSlotId);
                if (status != SlotStatuses.Available)
                    throw new ConflictException("Đơn đã hết hạn giữ chỗ và khung giờ đã có người khác đặt.");
            }
        }

        booking.PaymentTransactions.Add(new PaymentTransaction
        {
            BookingId = booking.Id,
            PaymentMethodId = method.Id,
            Amount = collectAmount,
            ReferenceCode = string.IsNullOrWhiteSpace(request.ReferenceCode)
                ? $"POS-PAY-{Guid.NewGuid():N}"[..24].ToUpperInvariant()
                : request.ReferenceCode.Trim(),
            Status = PaymentStatus.Confirmed,
            TransactionType = PaymentTransactionType.Payment,
            ProcessedAt = DateTime.UtcNow,
            StaffVerifierId = staffUserId
        });

        if (bookingWasHeld)
        {
            booking.BookingStatus = BookingStatus.Confirmed;
            booking.HoldExpiresAt = null;
        }

        // Thu đủ tiền thì tích điểm (mỗi đơn chỉ một lần).
        if (booking.UserId is int memberId && collectAmount >= remaining)
            await loyalty.AwardPointsAsync(memberId, booking.Id, booking.FinalAmount);

        await uow.SaveChangesAsync();
        await NotifyBookingSlotsAsync(booking, SlotStatuses.Confirmed);
        if (bookingWasHeld && booking.UserId is int confirmedUserId && notificationService is not null)
        {
            try
            {
                await notificationService.SendToUserAsync(
                    confirmedUserId,
                    "BOOKING_CONFIRMED",
                    new Dictionary<string, string>
                    {
                        ["FullName"] = booking.User?.FullName ?? "bạn",
                        ["BookingId"] = booking.BookingCode
                    });
            }
            catch (Exception exception)
            {
                logger?.LogError(exception, "Could not create confirmation notification for booking {BookingId}.", booking.Id);
            }
        }

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(bookingId) ?? booking;
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> CheckoutBookingAsync(
        int bookingId,
        CheckoutBookingRequest request,
        int staffUserId,
        bool isAdmin)
    {
        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        if (booking.BookingStatus == BookingStatus.Cancelled)
            throw new ConflictException("Đơn đã bị hủy, không thể Check-out.");
        if (booking.BookingStatus == BookingStatus.NoShow)
            throw new ConflictException("Đơn đã đánh dấu vắng mặt, không thể Check-out.");
        if (booking.BookingStatus == BookingStatus.Completed)
            throw new ConflictException("Đơn đặt sân này đã hoàn tất Check-out trước đó.");

        // Nếu đơn còn số tiền chưa thanh toán và lễ tân chọn phương thức thu tiền khi Check-out
        var paidAmount = CalculateNetPaidAmount(booking);
        var remaining = Math.Max(0m, booking.FinalAmount - paidAmount);
        if (remaining > 0m)
        {
            // Mặc định tiền mặt tại quầy.
            var method = request.PaymentMethodId is int methodId
                ? await uow.Payments.GetActiveMethodByIdAsync(methodId)
                : await uow.Payments.GetMethodByCodeAsync("CASH");
            if (method is null)
                throw new ValidationException(["Phương thức thanh toán không tồn tại hoặc đã ngừng sử dụng."]);
            booking.PaymentTransactions.Add(new PaymentTransaction
            {
                BookingId = booking.Id,
                PaymentMethodId = method.Id,
                Amount = remaining,
                ReferenceCode = $"POS-CHK-{Guid.NewGuid():N}"[..24].ToUpperInvariant(),
                Status = PaymentStatus.Confirmed,
                TransactionType = PaymentTransactionType.Payment,
                ProcessedAt = DateTime.UtcNow,
                StaffVerifierId = staffUserId
            });
        }

        // Nếu còn ca nào chưa được bấm Check-in thì tự động ghi nhận CheckInLog khi Check-out
        var now = DateTime.UtcNow;
        foreach (var detail in booking.Details.Where(d => d.CheckInLogs.Count == 0))
        {
            await uow.CheckIns.AddAsync(new CheckInLog
            {
                BookingDetailId = detail.Id,
                ParticipantUserId = booking.UserId,
                StaffUserId = staffUserId,
                CheckInChannel = CheckInChannel.Manual,
                CheckInAt = now
            });
        }

        booking.BookingStatus = BookingStatus.Completed;
        booking.HoldExpiresAt = null;

        // Tích điểm Loyalty + Điểm Uy tín + Số trận đã chơi cho khách Thành viên
        if (booking.UserId.HasValue)
        {
            var profile = await uow.CheckIns.GetOrCreatePlayerProfileAsync(booking.UserId.Value);
            if (profile is not null)
            {
                profile.TotalMatchesPlayed += 1;

                // Đơn chưa tích điểm lúc thanh toán (VD: thu tiền khi check-out) thì tích tại đây.
                await uow.SaveChangesAsync();
                await loyalty.AwardPointsAsync(booking.UserId.Value, booking.Id, booking.FinalAmount);

                await ApplyCheckInReputationIfNeededAsync(booking, profile);
            }
        }

        await uow.SaveChangesAsync();

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(bookingId) ?? booking;
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> MarkNoShowAsync(
        int bookingId,
        MarkNoShowRequest request,
        int staffUserId,
        bool isAdmin)
    {
        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        if (booking.BookingStatus == BookingStatus.Completed)
            throw new ConflictException("Đơn đã Check-out hoàn tất, không thể đánh dấu vắng mặt.");
        if (booking.BookingStatus == BookingStatus.Cancelled)
            throw new ConflictException("Đơn đã bị hủy trước đó.");
        if (booking.BookingStatus == BookingStatus.NoShow)
            throw new ConflictException("Đơn này đã được đánh dấu vắng mặt (No-Show).");
        if (booking.Details.Any(d => d.CheckInLogs.Count > 0))
            throw new ConflictException("Khách đã Check-in nhận sân, không thể đánh dấu vắng mặt.");
        if (booking.BookingStatus != BookingStatus.Confirmed)
            throw new ConflictException("Chỉ đánh dấu vắng mặt cho đơn đã xác nhận.");
        var finalEnd = booking.Details.Max(d => d.PlayDate.ToDateTime(d.TimeSlot.EndTime));
        if (VietnamTime.GetNow(clock) < finalEnd)
            throw new ConflictException("Chỉ đánh dấu vắng mặt sau khi khung giờ cuối cùng của đơn kết thúc.");

        var note = request.Note?.Trim();
        var noteText = string.IsNullOrEmpty(note) ? "" : $" ({(note.Length <= 200 ? note : note[..200])})";
        await BookingNoShowPenalty.ApplyAsync(
            uow,
            booking,
            $"Vắng mặt không nhận sân (No-Show) đơn {booking.BookingCode}{noteText}");

        await uow.SaveChangesAsync();
        await RefreshAndNotifySlotsAsync(booking);
        if (booking.UserId is int cancelledUserId && notificationService is not null)
        {
            try
            {
                await notificationService.SendToUserAsync(
                    cancelledUserId,
                    "BOOKING_CANCELLED",
                    new Dictionary<string, string>
                    {
                        ["FullName"] = booking.User?.FullName ?? "bạn",
                        ["BookingId"] = booking.BookingCode
                    });
            }
            catch (Exception exception)
            {
                logger?.LogError(exception, "Could not create cancellation notification for booking {BookingId}.", booking.Id);
            }
        }

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(bookingId) ?? booking;
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> CancelBookingAtCounterAsync(
        int bookingId,
        ReceptionCancelBookingRequest request,
        int staffUserId,
        bool isAdmin)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3)
            throw new ValidationException(["Vui lòng nhập lý do hủy đơn tại quầy (tối thiểu 3 ký tự)."]);

        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        if (booking.BookingStatus == BookingStatus.Completed)
            throw new ConflictException("Không thể hủy đơn đã hoàn tất Check-out.");
        if (booking.BookingStatus == BookingStatus.Cancelled)
            throw new ConflictException("Đơn đặt sân này đã bị hủy trước đó.");
        if (booking.BookingStatus == BookingStatus.NoShow)
            throw new ConflictException("Đơn đã đánh dấu vắng mặt, không thể hủy.");

        var refundPercent = request.RefundPercent ?? 0m;
        if (refundPercent is not (0m or 50m or 100m))
            throw new ValidationException(["Tỷ lệ hoàn tiền chỉ được là 0, 50 hoặc 100%."]);

        // Hoàn trên số tiền khách đã thực trả; nhân viên xử lý hoàn thủ công (VD: dời/khóa sân bảo trì).
        var paidAmount = CalculateNetPaidAmount(booking);
        var refundAmount = decimal.Round(paidAmount * refundPercent / 100m, 0, MidpointRounding.AwayFromZero);
        if (booking.BookingStatus == BookingStatus.Held)
            await uow.Promotions.ReleaseVoucherForBookingAsync(booking);

        booking.BookingStatus = BookingStatus.Cancelled;
        booking.HoldExpiresAt = null;
        booking.Cancellation ??= new BookingCancellation
        {
            BookingId = booking.Id,
            CancelledByUserId = staffUserId,
            CancelledAt = DateTime.UtcNow,
            CancelReason = request.Reason.Trim().Length <= 500 ? request.Reason.Trim() : request.Reason.Trim()[..500],
            RefundPercent = refundPercent,
            RefundAmount = refundAmount,
            PenaltyAmount = paidAmount - refundAmount,
            RefundStatus = refundAmount > 0m ? RefundStatus.ManualRequired : RefundStatus.NotRequired
        };

        await uow.SaveChangesAsync();
        await RefreshAndNotifySlotsAsync(booking);

        var updated = await uow.CheckIns.GetBookingForReceptionAsync(bookingId) ?? booking;
        return await MapToReceptionDetailAsync(updated);
    }

    public async Task<ReceptionBookingDetailDto> UpdateGuestInfoAsync(
        int bookingId,
        UpdateGuestInfoRequest request,
        int staffUserId,
        bool isAdmin)
    {
        var name = (request.GuestName ?? string.Empty).Trim();
        var phone = (request.GuestPhone ?? string.Empty).Trim();

        if (name.Length is < 2 or > 100)
            throw new ValidationException(["Tên người nhận sân phải từ 2 đến 100 ký tự."]);
        if (!PhoneNumberRules.IsValidContactPhone(phone))
            throw new ValidationException(["Số điện thoại người nhận sân không hợp lệ (số di động hoặc cố định Việt Nam)."]);

        var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);

        var facilityId = booking.Details.FirstOrDefault()?.Court.FacilityId ?? 0;
        if (facilityId > 0)
            await EnsureSameFacilityAsync(facilityId, staffUserId, isAdmin);

        booking.GuestName = name;
        booking.GuestPhone = phone;

        await uow.SaveChangesAsync();
        return await MapToReceptionDetailAsync(booking);
    }

    private async Task ApplyCheckInReputationIfNeededAsync(Booking booking, PlayerProfile? existingProfile = null)
    {
        if (!booking.UserId.HasValue) return;

        var existingDelta = await uow.CheckIns.GetBookingReputationDeltaAsync(booking.Id);
        if (existingDelta != 0) return;

        var profile = existingProfile ?? await uow.CheckIns.GetOrCreatePlayerProfileAsync(booking.UserId.Value);
        if (profile is null) return;

        ReputationRules.Apply(profile, ReputationRules.CompletedMatchBonus);
        await uow.CheckIns.AddReputationHistoryAsync(new ReputationHistory
        {
            UserId = booking.UserId.Value,
            ScoreDelta = ReputationRules.CompletedMatchBonus,
            Reason = $"Check-in nhận sân đúng giờ đơn {booking.BookingCode}",
            RelatedBookingId = booking.Id
        });
    }

    private static decimal CalculateNetPaidAmount(Booking booking)
    {
        var paid = booking.PaymentTransactions
            .Where(t => t.TransactionType == PaymentTransactionType.Payment && t.Status == PaymentStatus.Confirmed)
            .Sum(t => t.Amount);
        var refunded = booking.PaymentTransactions
            .Where(t => t.TransactionType == PaymentTransactionType.Refund &&
                        (t.Status == PaymentStatus.Confirmed || t.Status == PaymentStatus.Refunded))
            .Sum(t => t.Amount);
        return Math.Max(0m, paid - refunded);
    }

    private async Task NotifyBookingSlotsAsync(Booking booking, string status)
    {
        if (courtStatusNotifier is null) return;
        foreach (var detail in booking.Details)
        {
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                status);
        }
    }

    private async Task RefreshAndNotifySlotsAsync(Booking booking)
    {
        if (courtStatusNotifier is null) return;
        foreach (var detail in booking.Details)
        {
            var currentStatus = await uow.Bookings.GetSlotStatusAsync(detail.CourtId, detail.PlayDate, detail.TimeSlotId);
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                currentStatus);
        }
    }

    private async Task<ReceptionBookingDetailDto> MapToReceptionDetailAsync(Booking b)
    {
        var firstDetail = b.Details.FirstOrDefault();
        var facilityId = firstDetail?.Court?.FacilityId ?? 0;
        var facilityName = firstDetail?.Court?.Facility?.Name ?? "SportHub";

        var customerType = b.UserId.HasValue ? "Member" : "Guest";
        var customerName = !string.IsNullOrWhiteSpace(b.GuestName)
            ? b.GuestName
            : b.User?.FullName ?? "Khách vãng lai";
        var customerPhone = !string.IsNullOrWhiteSpace(b.GuestPhone)
            ? b.GuestPhone
            : b.User?.PhoneNumber;

        var paidAmount = CalculateNetPaidAmount(b);
        var remainingAmount = b.BookingStatus is BookingStatus.Cancelled or BookingStatus.NoShow
            ? 0m
            : Math.Max(0m, b.FinalAmount - paidAmount);

        var slots = b.Details
            .OrderBy(d => d.PlayDate)
            .ThenBy(d => d.TimeSlot.StartTime)
            .ThenBy(d => d.Court.CourtName)
            .Select(d =>
            {
                var log = d.CheckInLogs.OrderByDescending(l => l.CheckInAt).FirstOrDefault();
                return new ReceptionBookingSlotDto(
                    BookingDetailId: d.Id,
                    CourtId: d.CourtId,
                    CourtName: d.Court?.CourtName ?? $"Sân #{d.CourtId}",
                    SportName: d.Court?.Sport?.SportName ?? "Thể thao",
                    PlayDate: d.PlayDate,
                    StartTime: d.TimeSlot.StartTime,
                    EndTime: d.TimeSlot.EndTime,
                    SlotPrice: d.SlotPrice,
                    CheckedIn: log is not null,
                    CheckInLogId: log?.Id,
                    CheckInAt: log?.CheckInAt,
                    CheckInChannel: log?.CheckInChannel.ToString(),
                    CheckedInByStaffName: log?.StaffUser?.FullName);
            })
            .ToList();

        var payments = b.PaymentTransactions
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new ReceptionPaymentDto(
                TransactionId: p.Id,
                MethodName: p.PaymentMethod?.MethodName ?? (p.PaymentMethodId == 1 ? "Tiền mặt tại quầy" : "Chuyển khoản / VNPay"),
                TransactionType: p.TransactionType.ToString(),
                Amount: p.Amount,
                Status: p.Status.ToString(),
                ReferenceCode: p.ReferenceCode ?? p.ProviderTransactionId,
                CreatedAt: p.CreatedAt,
                ProcessedAt: p.ProcessedAt,
                VerifiedByStaffName: p.StaffVerifier?.FullName))
            .ToList();

        ReceptionPlayerProfileDto? playerDto = null;
        if (b.User is not null)
        {
            var p = b.User.PlayerProfile ?? await uow.CheckIns.GetOrCreatePlayerProfileAsync(b.User.Id);
            if (p is not null)
            {
                playerDto = new ReceptionPlayerProfileDto(
                    UserId: b.User.Id,
                    FullName: b.User.FullName,
                    Email: null,
                    PhoneNumber: b.User.PhoneNumber,
                    ReputationScore: p.ReputationScore,
                    SkillLevel: p.SkillLevel,
                    NumericSkillRating: p.NumericSkillRating,
                    TotalMatchesPlayed: p.TotalMatchesPlayed,
                    TotalNoShows: p.TotalNoShows,
                    LoyaltyPoints: p.LoyaltyPoints,
                    CurrentTier: p.CurrentTier);
            }
        }

        var loyaltyEarned = await uow.CheckIns.GetBookingLoyaltyPointsAsync(b.Id);
        var reputationDelta = await uow.CheckIns.GetBookingReputationDeltaAsync(b.Id);

        return new ReceptionBookingDetailDto(
            BookingId: b.Id,
            BookingCode: b.BookingCode,
            BookingStatus: b.BookingStatus.ToString(),
            CreatedAt: b.CreatedAt,
            UpdatedAt: b.UpdatedAt,
            HoldExpiresAt: b.HoldExpiresAt,
            FacilityId: facilityId,
            FacilityName: facilityName,
            CustomerType: customerType,
            CustomerName: customerName,
            CustomerPhone: customerPhone,
            CustomerEmail: null,
            CreatedByStaffName: b.CreatedByStaff?.FullName,
            TotalAmount: b.TotalAmount,
            DiscountAmount: b.DiscountAmount,
            FinalAmount: b.FinalAmount,
            PaidAmount: paidAmount,
            RemainingAmount: remainingAmount,
            TotalSlots: slots.Count,
            CheckedInSlots: slots.Count(s => s.CheckedIn),
            PlayerProfile: playerDto,
            Slots: slots,
            Payments: payments,
            CancelReason: b.Cancellation?.CancelReason,
            CancelledAt: b.Cancellation?.CancelledAt,
            RefundAmount: b.Cancellation?.RefundAmount,
            LoyaltyPointsEarned: loyaltyEarned,
            ReputationDeltaApplied: reputationDelta);
    }

    private async Task EnsureSameFacilityAsync(int facilityId, int staffUserId, bool isAdmin)
    {
        if (isAdmin) return;
        var staffFacilityId = await uow.CheckIns.GetStaffFacilityIdAsync(staffUserId);
        if (staffFacilityId != facilityId)
            throw new ForbiddenException("Bạn không được phân công ở cơ sở này.");
    }

    private static CheckInItem ToItem(BookingDetail d) => new(
        d.Id,
        d.BookingId,
        d.Booking.BookingCode,
        d.Booking.User?.FullName ?? d.Booking.GuestName ?? "Khách vãng lai",
        d.Booking.User?.PhoneNumber ?? d.Booking.GuestPhone,
        d.Court.CourtName,
        d.PlayDate,
        d.TimeSlot.StartTime,
        d.TimeSlot.EndTime,
        d.Booking.BookingStatus.ToString(),
        d.CheckInLogs.Count > 0,
        d.CheckInLogs.FirstOrDefault()?.CheckInAt);
}
