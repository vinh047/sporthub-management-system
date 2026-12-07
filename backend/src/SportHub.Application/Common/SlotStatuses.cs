namespace SportHub.Application.Common;

/// <summary>
/// Trạng thái một ô (sân, ngày, khung giờ) trên sơ đồ lịch sân và trong sự kiện SignalR CourtSlotUpdated.
/// Màu gợi ý: Available xanh/trắng, Held vàng, Confirmed/InUse đỏ, Social/Tournament tím, Maintenance/Closed/Unavailable xám.
/// </summary>
public static class SlotStatuses
{
    public const string Available = "Available";
    public const string Held = "Held";
    public const string Confirmed = "Confirmed";
    public const string InUse = "InUse";
    public const string Maintenance = "Maintenance";
    public const string Social = "Social";
    public const string Tournament = "Tournament";
    public const string Closed = "Closed";
    public const string Unavailable = "Unavailable";
}
