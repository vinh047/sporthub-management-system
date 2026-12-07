namespace SportHub.Application.DTOs.Payment;

/// <param name="Amount">Số tiền cần chuyển = TotalAmount − DiscountAmount (tính ở server).</param>
/// <param name="TransferContent">Nội dung chuyển khoản để đối soát (mã đơn).</param>
public record VietQrPaymentResponse(
    int BookingId,
    string BookingCode,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal Amount,
    string BankId,
    string AccountNo,
    string AccountName,
    string TransferContent,
    string QrImageUrl,
    DateTime HoldExpiresAt);
