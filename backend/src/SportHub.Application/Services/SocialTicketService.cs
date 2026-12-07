using System.Data;
using Microsoft.Extensions.Logging;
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
    IReputationService? reputation = null) : ISocialTicketService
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
            var profile = user.PlayerProfile;
            var s = await uow.SocialSessions.GetDetailAsync(sessionId) ?? throw new NotFoundException("Buổi Social", sessionId);
            var now = DateTime.UtcNow;
            if (s.Status != "Published" || SocialTicketPolicy.StartsUtc(s) <= now)
                throw new ConflictException("Buổi Social không còn mở đăng ký.");
            if (profile.ReputationScore < MinReputationToBuy)
                throw new ForbiddenException($"Điểm uy tín phải từ {MinReputationToBuy} trở lên để mua vé Social (hiện tại: {profile.ReputationScore}).");
            if (profile.NumericSkillRating < s.MinSkill || profile.NumericSkillRating > s.MaxSkill)
                throw new ValidationException([$"Trình độ {profile.NumericSkillRating:0.00} không tương thích với dải {s.MinSkill:0.00} - {s.MaxSkill:0.00} của buổi Social."]);
            // Clean up expired unpaid holds before reserving. Never discard a confirmed payment.
            foreach (var expired in s.Participants.Where(p => p.Status == "PendingPayment" && !SocialTicketPolicy.IsLiveHold(p, now)))
            {
                var pmt = await tickets.GetPaymentAsync(expired.Id);
                if (pmt?.Status == PaymentStatus.Confirmed)
                    throw new ConflictException("Có giao dịch cần đối soát với hệ thống thanh toán.");
                if (pmt?.Status == PaymentStatus.Pending) pmt.Status = PaymentStatus.Failed;
                expired.Status = "Cancelled";
            }
            if (s.Participants.Any(p => p.UserId == userId && SocialTicketPolicy.OccupiesSlot(p, now)))
                throw new ConflictException("Bạn đã có vé hoặc đang giữ slot cho buổi này.");
            if (s.Participants.Count(p => SocialTicketPolicy.OccupiesSlot(p, now)) >= s.MaxParticipants)
                throw new ConflictException("Buổi Social đã hết slot.");
            if (await tickets.HasScheduleConflictAsync(userId, s.PlayDate, s.StartTime, s.EndTime, s.Id, now))
                throw new ConflictException("Bạn đã có lịch đặt sân hoặc vé Social khác trùng khung giờ này.");
            if (s.FeePerSlot < 0) throw new ConflictException("Giá vé không hợp lệ.");
            PaymentMethod? method = null;
            if (s.FeePerSlot > 0)
            {
                if (SocialTicketPolicy.StartsUtc(s) - now < SocialTicketPolicy.HoldDuration)
                    throw new ConflictException("Không đủ thời gian giữ slot trước giờ chơi.");
                if (input.PaymentMethodId is not int methodId || methodId <= 0)
                    throw new ValidationException(["Vui lòng chọn phương thức thanh toán."]);
                method = await tickets.GetPaymentMethodAsync(methodId);
                if (method is null || method.MethodCode is not ("MOCK_ONLINE" or "QR_TRANSFER"))
                    throw new ValidationException(["Phương thức thanh toán online chưa khả dụng."]);
            }
            var ticket = new SocialParticipant { SessionId = sessionId, UserId = userId,
                RegisteredAt = now, PaidAmount = 0, Status = method is null ? "Confirmed" : "PendingPayment" };
            await tickets.AddTicketAsync(ticket);
            await uow.SaveChangesAsync();
            PaymentTransaction? payment = null;
            if (method is not null)
            {
                payment = new PaymentTransaction { SocialParticipantId = ticket.Id, PaymentMethodId = method.Id,
                    PaymentMethod = method, Amount = s.FeePerSlot, Status = PaymentStatus.Pending,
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
            return Map(t, t.Session, p, now) with { RefundVoucherCode = voucherCode };
        }
        catch { await uow.RollbackTransactionAsync(); throw; }
    }

    /// <summary>
    /// UC28 (giả lập VietQR): người chơi bấm "Xác nhận đã chuyển khoản" cho vé của chính mình.
    /// Chỉ áp dụng cho phương thức giả lập MOCK_ONLINE / QR_TRANSFER, kiểm tra hạn giữ slot 10 phút.
    /// </summary>
    public async Task<SocialTicketDto> SimulatePaymentAsync(int ticketId, int userId)
    {
        var t = await OwnAsync(ticketId, userId);
        var p = await tickets.GetPaymentAsync(t.Id)
            ?? throw new ConflictException("Vé này không có giao dịch cần thanh toán.");
        if (p.PaymentMethod.MethodCode is not ("MOCK_ONLINE" or "QR_TRANSFER"))
            throw new ConflictException("Phương thức thanh toán của vé không hỗ trợ xác nhận giả lập.");
        if (p.Status == PaymentStatus.Pending && !SocialTicketPolicy.IsLiveHold(t, DateTime.UtcNow))
            throw new DomainException("Khung giờ giữ chỗ đã hết hạn.");
        await ConfirmPaidAsync(p.Id, p.Amount, p.ReferenceCode ?? $"SOC{t.Id:D6}");
        var refreshed = await OwnAsync(ticketId, userId);
        return Map(refreshed, refreshed.Session, await tickets.GetPaymentAsync(t.Id), DateTime.UtcNow);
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

    private async Task TryNotifyAsync(int userId, string templateCode, string sessionTitle)
    {
        if (notificationService is null)
            return;

        try
        {
            await notificationService.SendToUserAsync(
                userId,
                templateCode,
                new Dictionary<string, string> { ["SessionTitle"] = sessionTitle });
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
        t.PaidAmount, p?.Amount ?? t.PaidAmount, t.RegisteredAt,
        t.Status == "PendingPayment" ? SocialTicketPolicy.ExpiresUtc(t) : null,
        p?.Id, p?.Status.ToString(), SocialTicketPolicy.TicketCode(t.Id));
}
