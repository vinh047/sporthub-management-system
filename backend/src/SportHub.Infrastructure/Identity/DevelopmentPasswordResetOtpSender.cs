using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.Identity;

public class DevelopmentPasswordResetOtpSender(
    ILogger<DevelopmentPasswordResetOtpSender> logger
) : IPasswordResetOtpSender
{
    public Task SendAsync(
        string phoneNumber,
        string otp,
        CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "[DEVELOPMENT ONLY] Password reset OTP for {PhoneNumber}: {Otp}",
            phoneNumber,
            otp
        );

        return Task.CompletedTask;
    }
}