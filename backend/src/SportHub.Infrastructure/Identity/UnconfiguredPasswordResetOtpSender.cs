using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.Identity;

public class UnconfiguredPasswordResetOtpSender
    : IPasswordResetOtpSender
{
    public Task SendAsync(
        string phoneNumber,
        string otp,
        CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException(
            "Password reset SMS provider has not been configured."
        );
    }
}