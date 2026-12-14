namespace SportHub.Application.Services;

/// <summary>
/// Giữ chỗ đội đăng ký giải đấu có lệ phí: đội phải hoàn tất thanh toán trong 10 phút,
/// quá hạn sẽ bị tự động hủy (Expired) để nhả suất cho đội khác.
/// </summary>
public static class TournamentHoldPolicy
{
    public const string ExpiredStatus = "Expired";
    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan PaymentLinkDuration = TimeSpan.FromMinutes(15);

    public static DateTime HoldExpiresAt(DateTime registrationDate) => registrationDate + HoldDuration;
    public static DateTime LinkExpiresAt(DateTime createdAt) => createdAt + PaymentLinkDuration;
}
