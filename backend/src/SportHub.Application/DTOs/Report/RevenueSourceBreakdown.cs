namespace SportHub.Application.DTOs.Report;

/// <summary>Doanh thu theo nguồn: Online (đặt sân trực tuyến), POS (đặt tại quầy), Social (vé), Tournament (lệ phí giải).</summary>
public record RevenueSourceBreakdown(
    string Source,
    string Label,
    decimal Revenue,
    int Count
);
