using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.BackgroundJobs;

/// <summary>
/// Chạy mỗi phút: hủy các đội đăng ký giải có lệ phí nhưng không thanh toán trong 10 phút giữ chỗ.
/// </summary>
public class TournamentTeamHoldExpiryJob(IServiceProvider services, ILogger<TournamentTeamHoldExpiryJob> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("TournamentTeamHoldExpiryJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = services.CreateScope())
                {
                    var holds = scope.ServiceProvider.GetRequiredService<ITournamentHoldService>();
                    var expired = await holds.ExpireOverdueAsync(cancellationToken: stoppingToken);
                    if (expired > 0)
                        logger.LogInformation("Tournament holds expired: {Count} teams", expired);
                }

                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in TournamentTeamHoldExpiryJob");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}
