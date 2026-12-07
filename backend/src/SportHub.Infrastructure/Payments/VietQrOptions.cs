namespace SportHub.Infrastructure.Payments;

/// <summary>Cấu hình mục "VietQR" trong appsettings (thông tin nhận tiền, không phải bí mật).</summary>
public sealed class VietQrOptions
{
    public string BankId { get; set; } = "970422";
    public string AccountNo { get; set; } = "0000000000";
    public string AccountName { get; set; } = "SPORTHUB";
    public string Template { get; set; } = "compact2";
}
