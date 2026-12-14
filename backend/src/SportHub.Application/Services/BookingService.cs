using System.Data;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Booking;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class BookingService(
    IUnitOfWork uow,
    IPricingService pricing,
    ICourtStatusNotifier courtStatusNotifier,
    INotificationService? notificationService = null,
    ILogger<BookingService>? logger = null) : IBookingService
{
    private const int MaxSlotsPerBooking = 24;
    private const int MaxCancelReasonLength = 500;

    public async Task<BookingResponse> HoldSlotAsync(HoldSlotRequest request, int? userId = null)
    {
        ValidateHoldRequest(request);
        var requestedSlotIds = request.TimeSlotIds ?? [request.TimeSlotId];
        if (requestedSlotIds.Count is < 1 or > MaxSlotsPerBooking ||
            requestedSlotIds.Any(slotId => slotId <= 0) ||
            requestedSlotIds.Distinct().Count() != requestedSlotIds.Count)
            throw new ValidationException(["Danh sách khung giờ không hợp lệ."]);

        var slots = await uow.Bookings.GetTimeSlotsAsync(requestedSlotIds);
        if (slots.Count != requestedSlotIds.Count)
            throw new ValidationException(["Một hoặc nhiều khung giờ không tồn tại."]);
        for (var index = 1; index < slots.Count; index++)
        {
            if (slots[index - 1].EndTime != slots[index].StartTime)
                throw new ValidationException(["Các khung giờ phải liền nhau trên cùng một sân."]);
        }

        var slotStart = request.PlayDate.ToDateTime(slots[0].StartTime);
        if (slotStart <= VietnamTime.Now)
            throw new ValidationException(["Không thể giữ chỗ cho khung giờ đã bắt đầu."]);

        // Người chơi đăng nhập: kiểm tra tài khoản còn hoạt động và lấy hạng để chiết khấu.
        string? memberTier = null;
        if (userId is int memberId)
        {
            var profile = await uow.PlayerProfiles.GetByUserIdAsync(memberId);
            if (profile?.User is { IsActive: false } ||
                (profile is not null && ReputationRules.ShouldLockAccount(profile.ReputationScore)))
                throw new ForbiddenException("Tài khoản đang bị khóa, không thể đặt sân.");
            memberTier = profile?.CurrentTier;
        }

        var prices = await pricing.GetSlotPricesAsync(request.CourtId, request.PlayDate);
        if (slots.Any(slot => !prices.ContainsKey(slot.Id)))
            throw new ValidationException(["Không tìm thấy giá cho một hoặc nhiều khung giờ đã chọn."]);
        var details = slots.Select(slot => new BookingDetail
        {
            CourtId = request.CourtId,
            PlayDate = request.PlayDate,
            TimeSlotId = slot.Id,
            SlotPrice = prices[slot.Id]
        }).ToList();
        var totalPrice = details.Sum(detail => detail.SlotPrice);
        var tierDiscount = LoyaltyPolicy.CalculateTierDiscount(memberTier, totalPrice);
        var holdDurationMinutes = await GetRequiredSettingAsync("HOLD_DURATION_MINUTES");
        var booking = new Booking
        {
            BookingCode = BookingCodes.NewOnlineCode(),
            UserId = userId,
            // Đơn online gắn với tài khoản; tên/SĐT khách chỉ dùng cho đơn không có tài khoản.
            GuestName = userId is null ? request.GuestName?.Trim() : null,
            GuestPhone = userId is null ? request.GuestPhone?.Trim() : null,
            TotalAmount = totalPrice,
            DiscountAmount = tierDiscount,
            TierDiscountAmount = tierDiscount,
            FinalAmount = totalPrice - tierDiscount,
            BookingStatus = BookingStatus.Held,
            HoldExpiresAt = DateTime.UtcNow.AddMinutes(holdDurationMinutes),
            Details = details
        };

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            foreach (var slot in slots)
            {
                await uow.Bookings.LockSlotAsync(request.CourtId, request.PlayDate, slot.Id);
                var status = await uow.Bookings.GetSlotStatusAsync(request.CourtId, request.PlayDate, slot.Id);
                EnsureSlotCanBeBooked(status, slot.StartTime, slot.EndTime);
            }

            await uow.Bookings.AddAsync(booking);
            await uow.SaveChangesAsync();
            var createdBooking = await uow.Bookings.GetByIdWithDetailsAsync(booking.Id)
                ?? throw new InvalidOperationException("Booking vừa lưu nhưng không thể đọc lại.");
            await uow.CommitTransactionAsync();

            foreach (var detail in createdBooking.Details)
            {
                await courtStatusNotifier.NotifySlotUpdatedAsync(
                    detail.Court.FacilityId,
                    detail.CourtId,
                    detail.PlayDate,
                    detail.TimeSlotId,
                    SlotStatuses.Held);
            }

            return MapToResponse(createdBooking) with
            {
                MemberTier = memberTier,
                TierDiscountPercent = LoyaltyPolicy.TierDiscountPercent(memberTier),
                TierDiscountAmount = tierDiscount
            };
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<IEnumerable<BookingResponse>> GetUserBookingsAsync(int userId)
    {
        var bookings = await uow.Bookings.GetUserBookingsAsync(userId);
        return bookings.Select(MapToResponse);
    }

    public async Task<BookingDetailResponse> GetBookingDetailAsync(int bookingId, int userId)
    {
        var booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId.ToString());
        if (booking.UserId != userId)
            throw new ForbiddenException("Bạn không có quyền xem đơn đặt sân này.");

        return MapToDetailResponse(booking);
    }

    public async Task<CancelBookingPreviewResponse> GetCancelPreviewAsync(int bookingId, int userId)
    {
        var booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId.ToString());
        EnsureOwner(booking, userId);

        var freeCancellationHours = await GetRequiredSettingAsync("CANCELLATION_FREE_HOURS");
        var partialRefundHours = await GetRequiredSettingAsync("CANCELLATION_PENALTY_50PCT");
        var wasConfirmed = booking.BookingStatus == BookingStatus.Confirmed;
        var firstPlayTime = booking.Details.Count > 0
            ? booking.Details.Min(detail => detail.PlayDate.ToDateTime(detail.TimeSlot.StartTime))
            : VietnamTime.Now;
        var timeUntilPlay = firstPlayTime - VietnamTime.Now;
        var hoursUntilPlay = Math.Max(0, timeUntilPlay.TotalHours);

        var refundPercent = wasConfirmed
            ? CancellationRefundPolicy.RefundPercent(timeUntilPlay, freeCancellationHours, partialRefundHours)
            : 0m;
        var refundAmount = decimal.Round(booking.FinalAmount * refundPercent / 100m, 0, MidpointRounding.AwayFromZero);
        var penaltyAmount = wasConfirmed ? booking.FinalAmount - refundAmount : 0m;

        string? cannotCancelReason = null;
        if (booking.BookingStatus == BookingStatus.Cancelled)
            cannotCancelReason = "Đơn đặt sân này đã bị hủy trước đó.";
        else if (booking.BookingStatus is not (BookingStatus.Held or BookingStatus.Confirmed))
            cannotCancelReason = booking.BookingStatus == BookingStatus.NoShow
                ? "Đơn đã được đánh dấu vắng mặt, không thể hủy."
                : "Không thể hủy đơn đã hoàn tất sử dụng sân.";
        else if (booking.Details.Any(detail => detail.CheckInLogs.Count > 0))
            cannotCancelReason = "Không thể hủy đơn đang sử dụng (đã check-in nhận sân).";
        else if (timeUntilPlay <= TimeSpan.Zero)
            cannotCancelReason = "Không thể hủy đơn đã đến giờ chơi.";

        var canCancel = cannotCancelReason is null;
        // Đơn chưa thanh toán: voucher được trả lại ví. Đơn đã thanh toán: voucher đã tiêu thụ, không hoàn lại (ưu tiên không hoàn voucher).
        var voucherWillBeReleased = !wasConfirmed && booking.UserVoucherId is not null;

        return new CancelBookingPreviewResponse(
            booking.Id,
            booking.BookingCode,
            booking.BookingStatus.ToString(),
            canCancel,
            cannotCancelReason,
            booking.FinalAmount,
            refundPercent,
            refundAmount,
            penaltyAmount,
            hoursUntilPlay,
            freeCancellationHours,
            partialRefundHours,
            wasConfirmed,
            booking.UserVoucher?.Promotion?.PromoCode,
            booking.DiscountAmount,
            voucherWillBeReleased);
    }

    public async Task CancelBookingAsync(int bookingId, int cancelledByUserId, string reason)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length == 0)
            throw new ValidationException(["Vui lòng cung cấp lý do hủy."]);
        if (trimmedReason.Length > MaxCancelReasonLength)
            throw new ValidationException([$"Lý do hủy tối đa {MaxCancelReasonLength} ký tự."]);

        Booking booking;
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId)
                ?? throw new NotFoundException("Đơn đặt sân", bookingId.ToString());
            EnsureOwner(booking, cancelledByUserId);

            if (booking.BookingStatus == BookingStatus.Cancelled)
            {
                await uow.CommitTransactionAsync();
                return;
            }

            if (booking.BookingStatus is not (BookingStatus.Held or BookingStatus.Confirmed))
                throw new ConflictException("Không thể hủy đơn đã hoàn thành hoặc bị đánh dấu vắng mặt.");
            if (booking.Details.Any(detail => detail.CheckInLogs.Count > 0))
                throw new ConflictException("Không thể hủy đơn đang sử dụng (đã check-in nhận sân).");

            var wasConfirmed = booking.BookingStatus == BookingStatus.Confirmed;
            var firstPlayTime = booking.Details
                .Min(detail => detail.PlayDate.ToDateTime(detail.TimeSlot.StartTime));
            var timeUntilPlay = firstPlayTime - VietnamTime.Now;
            if (timeUntilPlay <= TimeSpan.Zero)
                throw new ConflictException("Không thể hủy đơn đã đến giờ chơi.");

            var freeCancellationHours = await GetRequiredSettingAsync("CANCELLATION_FREE_HOURS");
            var partialRefundHours = await GetRequiredSettingAsync("CANCELLATION_PENALTY_50PCT");
            if (partialRefundHours >= freeCancellationHours)
                throw new InvalidOperationException("Mốc hoàn 50% phải nhỏ hơn mốc hoàn 100% trong cấu hình hệ thống.");

            var refundPercent = wasConfirmed
                ? CancellationRefundPolicy.RefundPercent(timeUntilPlay, freeCancellationHours, partialRefundHours)
                : 0m;
            var refundAmount = decimal.Round(booking.FinalAmount * refundPercent / 100m, 0, MidpointRounding.AwayFromZero);

            // Đơn chưa thanh toán: trả voucher về ví để người chơi dùng lại.
            if (!wasConfirmed)
                await uow.Promotions.ReleaseVoucherForBookingAsync(booking);

            booking.BookingStatus = BookingStatus.Cancelled;
            booking.Cancellation = new BookingCancellation
            {
                CancelledByUserId = cancelledByUserId,
                CancelledAt = DateTime.UtcNow,
                CancelReason = trimmedReason,
                RefundPercent = refundPercent,
                RefundAmount = refundAmount,
                PenaltyAmount = wasConfirmed ? booking.FinalAmount - refundAmount : 0m,
                RefundStatus = refundAmount > 0m ? RefundStatus.Pending : RefundStatus.NotRequired
            };

            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        foreach (var detail in booking.Details)
        {
            var status = await uow.Bookings.GetSlotStatusAsync(detail.CourtId, detail.PlayDate, detail.TimeSlotId);
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                status);
        }

        if (booking.UserId is int userId && notificationService is not null)
        {
            try
            {
                await notificationService.SendToUserAsync(
                    userId,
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
    }

    /// <summary>Chuyển trạng thái ô sân thành lỗi nghiệp vụ tương ứng khi không đặt được.</summary>
    internal static void EnsureSlotCanBeBooked(string status, TimeOnly startTime, TimeOnly endTime)
    {
        var slotLabel = $"{startTime:HH\\:mm}–{endTime:HH\\:mm}";
        switch (status)
        {
            case SlotStatuses.Available:
                return;
            case SlotStatuses.Unavailable:
                throw new ValidationException(["Sân hoặc cơ sở đang ngừng hoạt động."]);
            case SlotStatuses.Closed:
                throw new ValidationException([$"Khung giờ {slotLabel} nằm ngoài giờ mở cửa của cơ sở."]);
            case SlotStatuses.Maintenance:
                throw new ConflictException($"Khung giờ {slotLabel} đang khóa bảo trì.");
            case SlotStatuses.Social:
            case SlotStatuses.Tournament:
                throw new ConflictException($"Khung giờ {slotLabel} đã dành cho sự kiện Social/Giải đấu.");
            default:
                throw new ConflictException($"Khung giờ {slotLabel} vừa được người khác giữ chỗ. Vui lòng chọn khung giờ khác.");
        }
    }

    private async Task<int> GetRequiredSettingAsync(string key)
    {
        var setting = await uow.SystemSettings.GetByKeyAsync(key);
        if (setting is null ||
            !int.TryParse(setting.ParamValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ||
            value <= 0)
            throw new InvalidOperationException($"System setting '{key}' is missing or invalid.");

        return value;
    }

    private static void ValidateHoldRequest(HoldSlotRequest request)
    {
        if (request.CourtId <= 0 || (request.TimeSlotId <= 0 && request.TimeSlotIds is null))
            throw new ValidationException(["Sân và khung giờ không hợp lệ."]);
        if (request.PlayDate < VietnamTime.Today)
            throw new ValidationException(["Không thể đặt sân cho ngày trong quá khứ."]);
    }

    private static void EnsureOwner(Booking booking, int userId)
    {
        if (booking.UserId != userId)
            throw new ForbiddenException("Bạn không có quyền thao tác trên đơn đặt sân này.");
    }

    private static List<BookingDetailDto> MapDetails(Booking b)
        => b.Details
            .OrderBy(d => d.PlayDate)
            .ThenBy(d => d.TimeSlot?.StartTime)
            .Select(d => new BookingDetailDto(
                d.Id,
                d.CourtId,
                d.Court?.CourtName ?? $"Sân #{d.CourtId}",
                d.Court?.Facility?.Name ?? "SportHub",
                d.PlayDate,
                d.TimeSlot?.StartTime ?? new TimeOnly(6, 0),
                d.TimeSlot?.EndTime ?? new TimeOnly(7, 0),
                d.SlotPrice,
                d.Court?.Sport?.SportName ?? string.Empty))
            .ToList();

    private static BookingResponse MapToResponse(Booking b)
    {
        var payment = b.PaymentTransactions
            .Where(transaction => transaction.TransactionType == PaymentTransactionType.Payment)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .FirstOrDefault();
        var refund = b.PaymentTransactions
            .Where(transaction => transaction.TransactionType == PaymentTransactionType.Refund)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .FirstOrDefault();
        var refundStatus = refund?.Status switch
        {
            PaymentStatus.Confirmed => RefundStatus.Processing,
            PaymentStatus.Pending => RefundStatus.Processing,
            PaymentStatus.Failed => RefundStatus.Failed,
            PaymentStatus.Refunded => RefundStatus.Completed,
            _ => b.Cancellation?.RefundStatus
        };

        return new BookingResponse(
            b.Id,
            b.BookingCode,
            b.BookingStatus.ToString(),
            b.FinalAmount,
            b.HoldExpiresAt,
            MapDetails(b),
            payment?.Status.ToString(),
            refundStatus?.ToString(),
            refund?.Amount ?? b.Cancellation?.RefundAmount,
            b.TotalAmount,
            b.DiscountAmount,
            b.UserVoucher?.Promotion?.PromoCode);
    }

    private static BookingDetailResponse MapToDetailResponse(Booking b)
    {
        var payments = b.PaymentTransactions.Select(p => new PaymentSummary(
            p.Id,
            p.TransactionType == PaymentTransactionType.Refund
                ? "Hoàn tiền"
                : p.PaymentMethod?.MethodName ?? "VNPay",
            p.Amount,
            p.Status.ToString(),
            p.ProcessedAt ?? p.CreatedAt
        )).ToList();

        return new BookingDetailResponse(
            b.Id,
            b.BookingCode,
            b.BookingStatus.ToString(),
            b.FinalAmount,
            b.User?.FullName,
            b.GuestName,
            b.GuestPhone,
            MapDetails(b),
            payments,
            b.TotalAmount,
            b.DiscountAmount,
            b.UserVoucher?.Promotion?.PromoCode,
            b.HoldExpiresAt);
    }
}
