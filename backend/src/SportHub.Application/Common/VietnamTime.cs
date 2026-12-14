namespace SportHub.Application.Common;

/// <summary>Giờ nghiệp vụ của chuỗi sân (UTC+7), dùng thống nhất cho đặt sân, check-in và No-Show.</summary>
public static class VietnamTime
{
    public static TimeZoneInfo TimeZone { get; } = ResolveTimeZone();

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone);

    public static DateTime GetNow(TimeProvider timeProvider)
        => TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, TimeZone);

    public static DateOnly Today => DateOnly.FromDateTime(Now);

    private static TimeZoneInfo ResolveTimeZone()
    {
        foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "ICT", "ICT");
    }
}
