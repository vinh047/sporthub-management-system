namespace SportHub.Infrastructure.Identity;

public class PasswordResetOptions
{
    public string OtpSecret { get; set; } = string.Empty;

    public int OtpExpiryMinutes { get; set; } = 5;

    public int ResendCooldownSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 5;

    public int MaxRequestsPerHour { get; set; } = 3;
}