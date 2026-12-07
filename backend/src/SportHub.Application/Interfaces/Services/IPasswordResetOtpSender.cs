namespace SportHub.Application.Interfaces.Services;

/// <summary>
/// Gửi OTP đặt lại mật khẩu qua SMS.
/// Implementation nằm ở Infrastructure.
/// </summary>
public interface IPasswordResetOtpSender
{
    Task SendAsync(
        string phoneNumber,
        string otp,
        CancellationToken cancellationToken = default
    );
}