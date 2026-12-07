namespace SportHub.Application.DTOs.Payment;

/// <summary>Thông tin chuyển khoản và ảnh mã VietQR động.</summary>
public record VietQrCode(
    string BankId,
    string AccountNo,
    string AccountName,
    string QrImageUrl);
