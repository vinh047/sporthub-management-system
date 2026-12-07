using SportHub.Domain.Entities.Social;

namespace SportHub.Application.Services;

public static class SocialTicketPolicy
{
    // Proposed local hold duration; confirm with TV5 before integration.
    public static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(10);
    public static DateTime StartsUtc(SocialSession s) => DateTime.SpecifyKind(
        s.PlayDate.ToDateTime(s.StartTime).AddHours(-7), DateTimeKind.Utc);
    public static DateTime ExpiresUtc(SocialParticipant p) => p.RegisteredAt.Add(HoldDuration);
    public static bool IsLiveHold(SocialParticipant p, DateTime now) =>
        p.Status == "PendingPayment" && ExpiresUtc(p) > now;
    public static bool OccupiesSlot(SocialParticipant p, DateTime now) =>
        p.Status is "Confirmed" or "CheckedIn" || IsLiveHold(p, now);
    public static bool EarlyCancellation(SocialSession s, DateTime now) => StartsUtc(s) - now >= TimeSpan.FromHours(6);

    public const string TicketCodePrefix = "SOC-";
    public const int LateCancellationPenalty = -10;
    /// <summary>Vé hủy sát giờ (&lt; 6 tiếng): mất tiền vé, slot được nhả.</summary>
    public const string CancelledLateStatus = "CancelledLate";

    public static string TicketCode(int ticketId) => $"{TicketCodePrefix}{ticketId:D6}";

    /// <summary>Đọc mã vé dạng SOC-000123 (không phân biệt hoa thường) hoặc số vé thuần.</summary>
    public static int? ParseTicketCode(string? code)
    {
        var value = code?.Trim() ?? string.Empty;
        if (value.StartsWith(TicketCodePrefix, StringComparison.OrdinalIgnoreCase))
            value = value[TicketCodePrefix.Length..];
        return int.TryParse(value, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;
    }
}
