using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// Chạy mỗi phút: đánh vắng vé Social và đơn đặt sân Confirmed quá giờ bắt đầu 30 phút chưa check-in
/// (UC12: NoShow, −20 uy tín, uy tín &lt; 40 thì khóa tài khoản).
/// </summary>
public class NoShowScannerJob(IServiceProvider services, ILogger<NoShowScannerJob> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("NoShowScannerJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = services.CreateScope())
                {
                    var attendance = scope.ServiceProvider.GetRequiredService<ISocialAttendanceService>();
                    var socialCount = await attendance.ScanNoShowsAsync(stoppingToken);
                    if (socialCount > 0)
                        logger.LogInformation("Social NoShow: {Count} tickets processed", socialCount);
                }

                // Scope riêng để lỗi ở phần Social không chặn phần đặt sân và ngược lại.
                using (var scope = services.CreateScope())
                {
                    var bookingNoShows = scope.ServiceProvider.GetRequiredService<IBookingNoShowService>();
                    var bookingCount = await bookingNoShows.ScanAsync(stoppingToken);
                    if (bookingCount > 0)
                        logger.LogInformation("Booking NoShow: {Count} bookings processed", bookingCount);
                }

                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in NoShowScannerJob");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}
