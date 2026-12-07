namespace SportHub.Application.Services;

/// <summary>Quy tắc hạng thành viên (mục 3.6): ngưỡng điểm và mức chiết khấu theo hạng.</summary>
public static class LoyaltyPolicy
{
    public const int SilverPoints = 500;
    public const int GoldPoints = 1_500;
    public const int PlatinumPoints = 3_000;

    public static string ResolveTier(int points) => points switch
    {
        >= PlatinumPoints => "Platinum",
        >= GoldPoints => "Gold",
        >= SilverPoints => "Silver",
        _ => "Bronze"
    };

    /// <summary>Bạc 3%, Vàng 5%, Kim Cương 10% (dữ liệu cũ có thể ghi "Diamond").</summary>
    public static decimal TierDiscountPercent(string? tier) => tier?.Trim().ToUpperInvariant() switch
    {
        "SILVER" => 3m,
        "GOLD" => 5m,
        "PLATINUM" or "DIAMOND" => 10m,
        _ => 0m
    };

    /// <summary>Chiết khấu hạng làm tròn tới đồng (VNĐ không có phần lẻ).</summary>
    public static decimal CalculateTierDiscount(string? tier, decimal amount)
        => amount <= 0m
            ? 0m
            : decimal.Round(amount * TierDiscountPercent(tier) / 100m, 0, MidpointRounding.AwayFromZero);
}
