namespace SportHub.Application.Services;

/// <summary>Chính sách hoàn tiền khi hủy sân (mục 3.3): ≥24h hoàn 100%, 6–24h hoàn 50%, &lt;6h không hoàn.</summary>
public static class CancellationRefundPolicy
{
    public static decimal RefundPercent(TimeSpan timeUntilPlay, int fullRefundHours, int halfRefundHours)
        => timeUntilPlay.TotalHours switch
        {
            var hours when hours >= fullRefundHours => 100m,
            var hours when hours >= halfRefundHours => 50m,
            _ => 0m
        };
}
