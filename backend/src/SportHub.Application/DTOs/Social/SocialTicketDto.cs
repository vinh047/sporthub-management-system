namespace SportHub.Application.DTOs.Social;

public record SocialPaymentMethodDto(int Id, string MethodCode, string MethodName);
public record ReserveSocialTicketDto(int? PaymentMethodId, int? UserVoucherId = null);
/// <summary>TicketCode: mã vé điện tử (SOC-000123) dùng để check-in tại quầy.</summary>
public record SocialTicketDto(int Id, int SessionId, string SessionTitle, string Status,
    decimal PaidAmount, decimal Fee, DateTime RegisteredAt, DateTime? HoldExpiresAtUtc,
    int? PaymentTransactionId, string? PaymentStatus, string TicketCode,
    string? RefundVoucherCode = null, string? PaymentMethodCode = null, string? PaymentUrl = null,
    decimal DiscountAmount = 0, string? PromoCode = null, decimal AmountDue = 0);
/// <summary>ReputationPenalty: số điểm uy tín bị trừ nếu hủy lúc này (hủy sát giờ &lt; 6 tiếng).</summary>
public record SocialCancellationQuoteDto(bool CanCancel, decimal? RefundAmount, string Message,
    int ReputationPenalty = 0, bool IsLateCancellation = false);
/// <summary>Staff check-in bằng mã vé điện tử hoặc số điện thoại người chơi.</summary>
public record SocialCheckInLookupDto(string Keyword);
