namespace SportHub.Application.Services;

/// <summary>Sinh mã đơn duy nhất (tối đa 20 ký tự theo cấu hình cột BookingCode).</summary>
public static class BookingCodes
{
    public static string NewOnlineCode() => $"BK{Guid.NewGuid():N}"[..20].ToUpperInvariant();

    public static string NewPosCode() => $"POS{Guid.NewGuid():N}"[..20].ToUpperInvariant();
}
