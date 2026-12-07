namespace SportHub.Application.Interfaces.Services;

/// <summary>
/// Tạo và xác minh OTP đặt lại mật khẩu.
/// </summary>
public interface IOtpHasher
{
    string GenerateOtp();

    string Hash(string otp, int userId);

    bool Verify(string otp, int userId, string otpHash);
}