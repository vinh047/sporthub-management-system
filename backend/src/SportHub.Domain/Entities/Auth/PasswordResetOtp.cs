
using SportHub.Domain.Common;

namespace SportHub.Domain.Entities.Auth;

public class PasswordResetOtp : BaseEntity
{
    public int UserId { get; set; }

    // Chỉ lưu hash OTP, không lưu mã OTP gốc.
    public string OtpHash { get; set; } = string.Empty;

    // Thời điểm OTP hết hạn (UTC).
    public DateTime ExpiresAt { get; set; }

    // Số lần nhập OTP sai.
    public int FailedAttempts { get; set; }

    // Thời điểm OTP được sử dụng thành công.
    public DateTime? UsedAt { get; set; }

    public User User { get; set; } = null!;

    public DateTime? RevokedAt { get; set; }
}
