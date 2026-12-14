using System.Data;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class TournamentHoldService(
    IUnitOfWork uow,
    INotificationService? notificationService = null,
    ILogger<TournamentHoldService>? logger = null) : ITournamentHoldService
{
    public async Task<int> ExpireOverdueAsync(int? tournamentId = null, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var candidates = await uow.Tournaments.GetExpiringHoldTeamsAsync(
            tournamentId, now - TournamentHoldPolicy.HoldDuration);
        var expired = 0;

        foreach (var team in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (team.Status != "Registered" ||
                TournamentHoldPolicy.HoldExpiresAt(team.RegistrationDate) > now)
                continue;

            var latest = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(team.Id);
            // Đã thanh toán hoặc còn link thanh toán đang hiệu lực thì chưa hủy đội.
            if (latest?.Status == PaymentStatus.Confirmed)
                continue;
            if (latest?.Status == PaymentStatus.Pending &&
                TournamentHoldPolicy.LinkExpiresAt(latest.CreatedAt) > now)
                continue;

            await uow.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(team.TournamentId)
                    ?? throw new NotFoundException("Giải đấu", team.TournamentId);
                var reloaded = tournament.Teams.FirstOrDefault(t => t.Id == team.Id);
                if (reloaded is null || reloaded.Status != "Registered" ||
                    TournamentHoldPolicy.HoldExpiresAt(reloaded.RegistrationDate) > now)
                {
                    await uow.CommitTransactionAsync();
                    continue;
                }

                var payments = await uow.Payments.GetPaymentsForTournamentTeamAsync(reloaded.Id);
                if (payments.Any(payment => payment.Status == PaymentStatus.Confirmed))
                {
                    await uow.CommitTransactionAsync();
                    continue;
                }
                if (payments.Any(payment => payment.Status == PaymentStatus.Pending &&
                        TournamentHoldPolicy.LinkExpiresAt(payment.CreatedAt) > now))
                {
                    await uow.CommitTransactionAsync();
                    continue;
                }

                foreach (var payment in payments.Where(payment => payment.Status == PaymentStatus.Pending))
                {
                    payment.Status = PaymentStatus.Failed;
                    payment.ProcessedAt = now;
                }

                await uow.Promotions.ReleaseVoucherForTournamentTeamAsync(reloaded);
                reloaded.Status = TournamentHoldPolicy.ExpiredStatus;
                await uow.SaveChangesAsync(cancellationToken);
                await uow.CommitTransactionAsync();
                expired++;

                await NotifyExpiredAsync(tournament, reloaded);
            }
            catch
            {
                await uow.RollbackTransactionAsync();
                throw;
            }
        }

        if (expired > 0)
            logger?.LogInformation("Expired {TeamCount} unpaid tournament team holds.", expired);
        return expired;
    }

    private async Task NotifyExpiredAsync(Tournament tournament, TournamentTeam team)
    {
        if (notificationService is null) return;
        var captain = team.Athletes.FirstOrDefault(a => a.IsCaptain) ?? team.Athletes.FirstOrDefault();
        if (captain is null) return;
        try
        {
            await notificationService.SendToUserAsync(captain.UserId, "TOURNAMENT_REGISTRATION_EXPIRED",
                new Dictionary<string, string>
                {
                    ["FullName"] = captain.User?.FullName ?? "bạn",
                    ["TeamName"] = team.TeamName,
                    ["TournamentName"] = tournament.Name
                });
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Could not notify captain {UserId} about expired tournament hold for team {TeamId}.",
                captain.UserId, team.Id);
        }
    }
}
