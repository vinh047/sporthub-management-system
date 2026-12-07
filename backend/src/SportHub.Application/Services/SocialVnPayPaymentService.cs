using System.Data;
using System.Globalization;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class SocialVnPayPaymentService(
    IUnitOfWork uow,
    ISocialTicketRepository tickets,
    IVnPayGateway gateway) : ISocialVnPayPaymentService
{
    public const string ReferencePrefix = "SC";

    private static TimeZoneInfo VietnamTimeZone =>
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public async Task<SocialVnPayPaymentLinkResponse> CreatePaymentAsync(
        int ticketId, int userId, string clientIp, CancellationToken cancellationToken = default)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var ticket = await tickets.GetAsync(ticketId)
                ?? throw new NotFoundException("Vé Social", ticketId);
            if (ticket.UserId != userId)
                throw new NotFoundException("Vé Social", ticketId);

            var payment = await tickets.GetPaymentAsync(ticketId)
                ?? throw new ConflictException("Vé này không có giao dịch cần thanh toán.");
            var now = DateTime.UtcNow;
            if (payment.PaymentMethod.MethodCode != "VNPAY")
                throw new ConflictException("Vé này không được đăng ký bằng phương thức VNPay.");
            if (ticket.Status != "PendingPayment" || !SocialTicketPolicy.IsLiveHold(ticket, now) ||
                ticket.Session.Status != "Published" || SocialTicketPolicy.StartsUtc(ticket.Session) <= now)
                throw new ConflictException("Thời gian giữ slot đã hết hoặc vé không còn chờ thanh toán.");
            if (payment.Status == PaymentStatus.Confirmed)
                throw new ConflictException("Vé này đã được thanh toán.");
            if (payment.Status != PaymentStatus.Pending)
                throw new ConflictException("Giao dịch trước không còn chờ thanh toán.");
            var expiresAt = SocialTicketPolicy.ExpiresUtc(ticket);
            if (!string.IsNullOrWhiteSpace(payment.PaymentUrl))
            {
                await uow.CommitTransactionAsync();
                return new(ticket.Id, payment.PaymentUrl, expiresAt);
            }

            var method = await uow.Payments.GetMethodByCodeAsync("VNPAY")
                ?? throw new ValidationException(["Phương thức thanh toán VNPay chưa được kích hoạt."]);
            if (method.Id != payment.PaymentMethodId)
                throw new ConflictException("Phương thức thanh toán của giao dịch không còn hợp lệ.");

            var reference = $"{ReferencePrefix}{Guid.NewGuid():N}"[..26];
            var amount = ToMinorUnits(payment.Amount);
            var paymentUrl = gateway.CreatePaymentUrl(
                reference, amount, $"Thanh toan ve Social {SocialTicketPolicy.TicketCode(ticket.Id)}",
                clientIp, now, expiresAt);
            payment.ReferenceCode = reference;
            payment.PaymentUrl = paymentUrl;
            await uow.SaveChangesAsync(cancellationToken);
            await uow.CommitTransactionAsync();
            return new(ticket.Id, paymentUrl, expiresAt);
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        if (!gateway.IsValidSignature(parameters))
            return new("97", "Invalid signature");
        if (!parameters.TryGetValue("vnp_TxnRef", out var reference) ||
            !parameters.TryGetValue("vnp_Amount", out var rawAmount) ||
            !parameters.TryGetValue("vnp_ResponseCode", out var responseCode) ||
            !parameters.TryGetValue("vnp_TransactionStatus", out var transactionStatus))
            return new("99", "Missing required parameters");

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var payment = await tickets.GetPaymentByReferenceAsync(reference);
            if (payment is null || payment.TransactionType != PaymentTransactionType.Payment ||
                payment.PaymentMethod.MethodCode != "VNPAY" ||
                payment.SocialParticipant is null || !reference.StartsWith(ReferencePrefix, StringComparison.Ordinal))
                return await CompleteAsync("01", "Order not found");
            if (!long.TryParse(rawAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
                amount != ToMinorUnits(payment.Amount))
                return await CompleteAsync("04", "Invalid amount");
            if (payment.Status == PaymentStatus.Confirmed)
                return await CompleteAsync("00", "Already confirmed");
            if (payment.Status != PaymentStatus.Pending)
                return await CompleteAsync("02", "Order already confirmed");

            var isSuccessful = responseCode == "00" && transactionStatus == "00";
            if (!isSuccessful)
            {
                payment.Status = PaymentStatus.Failed;
                payment.ProcessedAt = DateTime.UtcNow;
                payment.SocialParticipant.Status = "Cancelled";
                await uow.Promotions.ReleaseVoucherForSocialParticipantAsync(payment.SocialParticipant);
                await uow.SaveChangesAsync(cancellationToken);
                return await CompleteAsync("00", "Acknowledged");
            }

            if (!parameters.TryGetValue("vnp_TransactionNo", out var transactionNo) ||
                string.IsNullOrWhiteSpace(transactionNo) ||
                !parameters.TryGetValue("vnp_PayDate", out var payDate) ||
                !DateTime.TryParseExact(payDate, "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var localDate))
                return await CompleteAsync("04", "Invalid transaction data");

            var ticket = payment.SocialParticipant;
            var now = DateTime.UtcNow;
            if (!SocialTicketPolicy.IsLiveHold(ticket, now) || ticket.Status != "PendingPayment" ||
                ticket.Session.Status != "Published" || SocialTicketPolicy.StartsUtc(ticket.Session) <= now)
                return await CompleteAsync("02", "Social ticket hold expired");

            payment.Status = PaymentStatus.Confirmed;
            payment.ProviderTransactionId = transactionNo;
            payment.ProviderTransactionDate = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified), VietnamTimeZone);
            payment.ProcessedAt = now;
            ticket.Status = "Confirmed";
            ticket.PaidAmount = payment.Amount;
            await uow.SaveChangesAsync(cancellationToken);
            return await CompleteAsync("00", "Acknowledged");
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        async Task<VnPayIpnResponse> CompleteAsync(string code, string message)
        {
            await uow.CommitTransactionAsync();
            return new(code, message);
        }
    }

    public async Task<SocialVnPayReturnResult> ValidateReturnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        if (!gateway.IsValidSignature(parameters) ||
            !parameters.TryGetValue("vnp_TxnRef", out var reference) ||
            !parameters.TryGetValue("vnp_Amount", out var rawAmount) ||
            !long.TryParse(rawAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return new(false, false, null);

        var payment = await tickets.GetPaymentByReferenceAsync(reference);
        if (payment is null || payment.TransactionType != PaymentTransactionType.Payment ||
            payment.PaymentMethod.MethodCode != "VNPAY" || payment.SocialParticipant is null ||
            !reference.StartsWith(ReferencePrefix, StringComparison.Ordinal) ||
            amount != ToMinorUnits(payment.Amount))
            return new(false, false, null);

        return new(true,
            parameters.GetValueOrDefault("vnp_ResponseCode") == "00" &&
            parameters.GetValueOrDefault("vnp_TransactionStatus") == "00",
            payment.SocialParticipantId);
    }

    private static long ToMinorUnits(decimal amount)
    {
        var minorUnits = amount * 100m;
        if (amount <= 0m || minorUnits != decimal.Truncate(minorUnits) || minorUnits > long.MaxValue)
            throw new ValidationException(["Số tiền thanh toán VNPay của vé Social không hợp lệ."]);
        return decimal.ToInt64(minorUnits);
    }
}
