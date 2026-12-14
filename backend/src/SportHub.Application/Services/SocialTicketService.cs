using System.Data;
using Microsoft.Extensions.Logging;
using SportHub.Application.DTOs.Promotion;
using SportHub.Application.DTOs.Social;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class SocialTicketService(
    IUnitOfWork uow,
    ISocialTicketRepository tickets,
    INotificationService? notificationService = null,
    ILogger<SocialTicketService>? logger = null,
    IReputationService? reputation = null,
    IPromotionService? promotions = null) : ISocialTicketService
{
    private const int MinReputationToBuy = 60;
    private const int RefundVoucherValidDays = 90;
    private const string RefundVoucherReason = "SocialRefund";

    public async Task<IReadOnlyList<SocialPaymentMethodDto>> PaymentMethodsAsync() =>
        (await tickets.ListOnlineMethodsAsync()).Select(x => new SocialPaymentMethodDto(x.Id, x.MethodCode, x.MethodName)).ToList();

    public async Task<SocialTicketDto> ReserveAsync(int sessionId, int userId, ReserveSocialTicketDto input)
    {
        if (sessionId <= 0) throw new ValidationException(["Mã buổi Social không hợp lệ."]);
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var user = await uow.Users.GetWithProfileAsync(userId);
            if (user is null || !user.IsActive || user.UserRole?.Role.RoleCode != "PLAYER" || user.PlayerProfile is null)
                throw new ForbiddenException("Chỉ người chơi có hồ sơ hoạt động được mua vé.");
            if (user.PlayerProfile.ReputationScore < MinReputationToBuy)
                throw new ForbiddenException($"Điểm uy tín phải từ {MinReputationToBuy} trở lên để mua vé Social (hiện tại: {user.PlayerProfile.ReputationScore}).");
            var s = await uow.SocialSessions.GetDetailAsync(sessionId) ?? throw new NotFoundException("Buổi Social", sessionId);
            var now = DateTime.UtcNow;
            if (s.Status != "Published" || SocialTicketPolicy.StartsUtc(s) <= now)
                throw new ConflictException("Buổi Social không còn mở đăng ký.");
            // Clean up expired unpaid holds before reserving. Never discard a confirmed payment.
            foreach (var expired in s.Participants.Where(p => p.Status == "PendingPayment" && !SocialTicketPolicy.IsLiveHold(p, now)))
            {
                var pmt = await tickets.GetPaymentAsync(expired.Id);
                if (pmt?.Status == PaymentStatus.Confirmed)
                    throw new ConflictException("Có giao dịch cần đối soát với hệ thống thanh toán.");
                if (pmt?.Status == PaymentStatus.Pending) pmt.Status = PaymentStatus.Failed;
                expired.Status = "Cancelled";
                await uow.Promotions.ReleaseVoucherForSocialParticipantAsync(expired);
            }
            if (s.Participants.Any(p => p.UserId == userId && SocialTicketPolicy.OccupiesSlot(p, now)))
                throw new ConflictException("Bạn đã có vé hoặc đang giữ slot cho buổi này.");
            if (s.Participants.Count(p => SocialTicketPolicy.OccupiesSlot(p, now)) >= s.MaxParticipants)
                throw new ConflictException("Buổi Social đã hết slot.");
            if (await tickets.HasScheduleConflictAsync(userId, s.PlayDate, s.StartTime, s.EndTime, s.Id, now))
                throw new ConflictException("Bạn đã có lịch đặt sân hoặc vé Social khác trùng khung giờ này.");
            if (s.FeePerSlot < 0) throw new ConflictException("Giá vé không hợp lệ.");
            PaymentMethod? selectedMethod = null;
            if (input.PaymentMethodId is int paymentMethodId)
            {
                selectedMethod = await tickets.GetPaymentMethodAsync(paymentMethodId);
                if (selectedMethod?.MethodCode != "VNPAY")
                    throw new ValidationException(["Chỉ hỗ trợ thanh toán qua VNPay sandbox."]);
            }

            PromotionDiscountResponse? discount = null;
            if (s.FeePerSlot > 0)
            {
                if (promotions is null && input.UserVoucherId is not null)
                    throw new ConflictException("Chức năng voucher hiện không khả dụng.");
                if (promotions is not null)
                    discount = await promotions.ApplyBestVoucherToAmountAsync(
                        s.FeePerSlot, userId, input.UserVoucherId);
            }

            var payableAmount = discount?.FinalAmount ?? s.FeePerSlot;
            PaymentMethod? method = null;
            if (payableAmount > 0)
            {
                if (SocialTicketPolicy.StartsUtc(s) - now < SocialTicketPolicy.HoldDuration)
                    throw new ConflictException("Không đủ thời gian giữ slot trước giờ chơi.");
                if (selectedMethod is null)
                    throw new ValidationException(["Vui lòng chọn phương thức thanh toán."]);
                method = selectedMethod;
            }
            var ticket = new SocialParticipant { SessionId = sessionId, UserId = userId,
                RegisteredAt = now,
                PaidAmount = 0,
                DiscountAmount = discount?.DiscountAmount ?? 0,
                UserVoucherId = discount?.UserVoucherId,
                Status = method is null ? "Confirmed" : "PendingPayment" };
            if (ticket.UserVoucherId is int voucherId)
                ticket.UserVoucher = await uow.Promotions.GetUserVoucherAsync(voucherId, userId);
            await tickets.AddTicketAsync(ticket);
            await uow.SaveChangesAsync();
            PaymentTransaction? payment = null;
            if (method is not null)
            {
                payment = new PaymentTransaction { SocialParticipantId = ticket.Id, PaymentMethodId = method.Id,
                    PaymentMethod = method, Amount = payableAmount, Status = PaymentStatus.Pending,
                    ReferenceCode = $"SOC{ticket.Id:D6}" };
                await tickets.AddPaymentAsync(payment);
                await uow.SaveChangesAsync();
            }
            await uow.CommitTransactionAsync();
            if (ticket.Status == "Confirmed")
                await TryNotifyAsync(userId, "SOCIAL_TICKET_CONFIRMED", s.Title);
            return Map(ticket, s, payment, now);
        }
        catch { await uow.RollbackTransactionAsync(); throw; }
    }

    public async Task<IReadOnlyList<SocialTicketDto>> MyTicketsAsync(int userId)
    {
        var result = new List<SocialTicketDto>();
        var now = DateTime.UtcNow;
        foreach (var t in await tickets.ListByUserAsync(userId))
            result.Add(Map(t, t.Session, await tickets.GetPaymentAsync(t.Id), now));
        return result;
    }

    public async Task<SocialCancellationQuoteDto> QuoteAsync(int ticketId, int userId)
    {
        var t = await OwnAsync(ticketId, userId);
        return Quote(t, await tickets.GetPaymentAsync(t.Id), DateTime.UtcNow);
    }

    public async Task<SocialTicketDto> CancelAsync(int ticketId, int userId)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var t = await OwnAsync(ticketId, userId);
            var p = await tickets.GetPaymentAsync(t.Id);
            var now = DateTime.UtcNow;
            var quote = Quote(t, p, now);
            if (!quote.CanCancel) throw new ConflictException(quote.Message);
            string? voucherCode = null;

            if (t.Status == "PendingPayment")
            {
                if (p?.Status == PaymentStatus.Pending) p.Status = PaymentStatus.Failed;
                t.Status = "Cancelled";
                await uow.Promotions.ReleaseVoucherForSocialParticipantAsync(t);
            }
            else if (quote.IsLateCancellation)
            {
                // UC17: hủy sát giờ (< 6 tiếng) mất 100% tiền vé (giao dịch giữ Confirmed) và trừ 10 điểm uy tín.
                t.Status = SocialTicketPolicy.CancelledLateStatus;
                if (reputation is not null)
                    await reputation.AddDeltaAsync(userId, SocialTicketPolicy.LateCancellationPenalty,
                        $"Hủy vé Social sát giờ (< 6 tiếng): buổi #{t.SessionId}, vé {SocialTicketPolicy.TicketCode(t.Id)}");
            }
            else
            {
                // UC17: hủy trước >= 6 tiếng hoàn 100% tiền vé dưới dạng voucher vào ví.
                if (p?.Status == PaymentStatus.Confirmed && t.PaidAmount > 0)
                {
                    p.Status = PaymentStatus.Refunded;
                    p.ProcessedAt = now;
                    voucherCode = await IssueRefundVoucherAsync(t, now);
                }
                t.Status = "Cancelled";
            }

            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            await TryNotifyAsync(userId, "SOCIAL_TICKET_CANCELLED", t.Session.Title);
            if (voucherCode is not null)
            {
                await TryNotifyAsync(userId, "SOCIAL_REFUND_COMPLETED", t.Session.Title, new Dictionary<string, string>
                {
                    ["RefundAmount"] = t.PaidAmount.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")),
                    ["VoucherCode"] = voucherCode,
                    ["TicketCode"] = SocialTicketPolicy.TicketCode(t.Id)
                });
            }
            else if (quote.IsLateCancellation)
            {
                await TryNotifyAsync(userId, "SOCIAL_CANCEL_LATE", t.Session.Title, new Dictionary<string, string>
                {
                    ["PenaltyPoints"] = (-SocialTicketPolicy.LateCancellationPenalty).ToString()
                });
            }
            return Map(t, t.Session, p, now) with { RefundVoucherCode = voucherCode };
        }
        catch { await uow.RollbackTransactionAsync(); throw; }
    }

    // Integration entry point after trusted payment verification.
    public async Task ConfirmPaidAsync(int transactionId, decimal verifiedAmount, string referenceCode)
    {
        if (string.IsNullOrWhiteSpace(referenceCode)) throw new ValidationException(["Thiếu mã xác nhận thanh toán."]);
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var p = await tickets.GetPaymentByIdAsync(transactionId) ?? throw new NotFoundException("Giao dịch Social", transactionId);
            var t = await tickets.GetAsync(p.SocialParticipantId!.Value) ?? throw new NotFoundException("Vé Social", p.SocialParticipantId.Value);
            if (verifiedAmount != p.Amount) throw new ConflictException("Số tiền xác nhận không khớp.");
            if (p.Status == PaymentStatus.Confirmed && t.Status == "Confirmed" && p.ReferenceCode == referenceCode)
            { await uow.CommitTransactionAsync(); return; }
            var now = DateTime.UtcNow;
            if (p.Status != PaymentStatus.Pending || !SocialTicketPolicy.IsLiveHold(t, now) ||
                t.Session.Status != "Published" || SocialTicketPolicy.StartsUtc(t.Session) <= now)
                throw new ConflictException("Slot đã hết hạn hoặc giao dịch không còn chờ thanh toán; cần đối soát.");
            p.Status = PaymentStatus.Confirmed; p.ReferenceCode = referenceCode; p.ProcessedAt = now;
            t.Status = "Confirmed"; t.PaidAmount = p.Amount;
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            await TryNotifyAsync(t.UserId, "SOCIAL_TICKET_CONFIRMED", t.Session.Title);
        }
        catch { await uow.RollbackTransactionAsync(); throw; }
    }

    private async Task<string> IssueRefundVoucherAsync(SocialParticipant ticket, DateTime now)
    {
        // Mã khó đoán: mã khuyến mãi có thể nhập tay ở bước thanh toán nên không dùng số vé tuần tự.
        var code = $"HOANVE{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        var promotion = new Promotion
        {
            PromoCode = code,
            Title = $"Hoàn tiền vé Social {SocialTicketPolicy.TicketCode(ticket.Id)}",
            DiscountType = "FixedAmount",
            DiscountValue = ticket.PaidAmount,
            MinOrderAmount = 0,
            UsageLimitTotal = 1,
            UsageLimitPerUser = 1,
            StartDate = now,
            EndDate = now.AddDays(RefundVoucherValidDays),
            IsActive = true
        };
        await uow.Promotions.AddAsync(promotion);
        await uow.Promotions.AddVoucherAsync(new UserVoucher
        {
            UserId = ticket.UserId,
            Promotion = promotion,
            AssignedReason = RefundVoucherReason,
            CreatedAt = now
        });
        return code;
    }

    private async Task<SocialParticipant> OwnAsync(int ticketId, int userId)
    {
        if (ticketId <= 0) throw new ValidationException(["Mã vé không hợp lệ."]);
        var t = await tickets.GetAsync(ticketId) ?? throw new NotFoundException("Vé Social", ticketId);
        // Không tiết lộ vé của người khác (chống IDOR): trả 404 như vé không tồn tại.
        if (t.UserId != userId) throw new NotFoundException("Vé Social", ticketId);
        return t;
    }

    private async Task TryNotifyAsync(
        int userId,
        string templateCode,
        string sessionTitle,
        Dictionary<string, string>? extraPlaceholders = null)
    {
        if (notificationService is null)
            return;

        try
        {
            var placeholders = new Dictionary<string, string> { ["SessionTitle"] = sessionTitle };
            if (extraPlaceholders is not null)
            {
                foreach (var pair in extraPlaceholders)
                    placeholders[pair.Key] = pair.Value;
            }
            await notificationService.SendToUserAsync(userId, templateCode, placeholders);
        }
        catch (Exception exception)
        {
            logger?.LogError(
                exception,
                "Could not create {TemplateCode} notification for user {UserId}.",
                templateCode,
                userId);
        }
    }

    public static SocialCancellationQuoteDto Quote(SocialParticipant t, PaymentTransaction? p, DateTime now)
    {
        if (t.Status == "PendingPayment" && t.PaidAmount == 0 && p?.Status != PaymentStatus.Confirmed)
            return new(true, 0, "Hủy giữ slot chưa thanh toán.");
        if (t.Status != "Confirmed" || t.Session.Status != "Published" || SocialTicketPolicy.StartsUtc(t.Session) <= now)
            return new(false, null, "Vé không còn đủ điều kiện hủy.");
        if (!SocialTicketPolicy.EarlyCancellation(t.Session, now))
            return new(true, 0,
                $"Hủy sát giờ (dưới 6 tiếng): không hoàn tiền vé và bị trừ {-SocialTicketPolicy.LateCancellationPenalty} điểm uy tín.",
                -SocialTicketPolicy.LateCancellationPenalty, true);
        if (t.PaidAmount == 0 && p is null) return new(true, 0, "Hủy vé miễn phí.");
        if (p?.Status != PaymentStatus.Confirmed || p.Amount != t.PaidAmount)
            return new(false, null, "Giao dịch cần đối soát.");
        return new(true, t.PaidAmount, "Hoàn 100% tiền vé dưới dạng voucher vào ví của bạn.");
    }

    private static SocialTicketDto Map(SocialParticipant t, SocialSession s, PaymentTransaction? p, DateTime now) => new(
        t.Id, t.SessionId, s.Title,
        t.Status == "PendingPayment" && !SocialTicketPolicy.IsLiveHold(t, now) ? "Expired" : t.Status,
        t.PaidAmount, s.FeePerSlot, t.RegisteredAt,
        t.Status == "PendingPayment" ? SocialTicketPolicy.ExpiresUtc(t) : null,
        p?.Id, p?.Status.ToString(), SocialTicketPolicy.TicketCode(t.Id),
        PaymentMethodCode: p?.PaymentMethod.MethodCode, PaymentUrl: p?.PaymentUrl,
        DiscountAmount: t.DiscountAmount, PromoCode: t.UserVoucher?.Promotion.PromoCode,
        AmountDue: p?.Amount ?? 0m);
}
