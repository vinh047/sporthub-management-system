using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SportHub.Domain.Enums;
using SportHub.Application.Services;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Infrastructure.BackgroundJobs;

public class SocialTicketHoldExpiryJob(
    IServiceProvider services,
    ILogger<SocialTicketHoldExpiryJob> logger)
    : BackgroundService
{
    private static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("SocialTicketHoldExpiryJob started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessExpiredHoldsAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error in SocialTicketHoldExpiryJob");
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }

    public async Task ProcessExpiredHoldsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var promotions = new PromotionRepository(db);
        var expiredAt = DateTime.UtcNow - GracePeriod - SocialTicketPolicy.HoldDuration;
        var expiredIds = await db.SocialParticipants
            .AsNoTracking()
            .Where(participant =>
                participant.Status == "PendingPayment" &&
                participant.RegisteredAt <= expiredAt)
            .Select(participant => participant.Id)
            .ToListAsync(cancellationToken);

        if (expiredIds.Count == 0) return;

        var released = 0;
        foreach (var participantId in expiredIds)
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                : null;

            var participant = await db.SocialParticipants
                .FirstOrDefaultAsync(item => item.Id == participantId, cancellationToken);
            if (participant is null ||
                participant.Status != "PendingPayment" ||
                participant.RegisteredAt > expiredAt)
                continue;

            var payments = await db.PaymentTransactions
                .Where(payment => payment.SocialParticipantId == participantId)
                .ToListAsync(cancellationToken);
            if (payments.Any(payment => payment.Status == PaymentStatus.Confirmed))
            {
                logger.LogWarning(
                    "Expired social hold {ParticipantId} has a confirmed payment; leaving it for reconciliation.",
                    participantId);
                continue;
            }

            foreach (var payment in payments.Where(payment => payment.Status == PaymentStatus.Pending))
            {
                payment.Status = PaymentStatus.Failed;
                payment.ProcessedAt = DateTime.UtcNow;
            }

            participant.Status = "Cancelled";
            await promotions.ReleaseVoucherForSocialParticipantAsync(participant);
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
            released++;
        }

        if (released > 0)
            logger.LogInformation("Expired {ParticipantCount} unpaid Social ticket holds.", released);
    }
}
