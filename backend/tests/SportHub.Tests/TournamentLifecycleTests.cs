using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

public sealed class TournamentLifecycleTests
{
    [Theory]
    [InlineData("DrawCompleted")]
    [InlineData("InProgress")]
    public async Task Round_robin_status_cannot_skip_schedule_generation_or_match_results(string status)
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var tournaments = new TournamentService(uow);
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var created = await tournaments.CreateTournamentAsync(
            new CreateTournamentRequest(
                FacilityId: 1,
                SportId: 1,
                Name: "Round Robin Cup",
                TournamentType: "RoundRobin",
                RegistrationDeadline: DateTime.UtcNow.AddDays(1),
                StartDate: startDate,
                EndDate: startDate.AddDays(1),
                MaxTeams: 4,
                EntryFee: 0,
                PrizeDescription: null),
            staffUserId: 1,
            isAdmin: true);

        await Assert.ThrowsAsync<ConflictException>(() => tournaments.UpdateTournamentStatusAsync(
            created.Id, status, 1, true));

        Assert.Equal("OpenReg", (await db.Tournaments.SingleAsync()).Status);
        Assert.Empty(db.TournamentMatches);
    }

    [Fact]
    public async Task Paid_single_elimination_tournament_runs_from_creation_to_champion()
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var tournaments = new TournamentService(uow);
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

        var created = await tournaments.CreateTournamentAsync(
            new CreateTournamentRequest(
                FacilityId: 1,
                SportId: 1,
                Name: "Integration Cup",
                TournamentType: "SingleElimination",
                RegistrationDeadline: DateTime.UtcNow.AddDays(1),
                StartDate: startDate,
                EndDate: startDate.AddDays(1),
                MaxTeams: 2,
                EntryFee: 200_000m,
                PrizeDescription: "Trophy"),
            staffUserId: 1,
            isAdmin: true);

        Assert.Equal("OpenReg", created.Status);
        var firstTeam = await tournaments.RegisterTeamAsync(
            created.Id, new RegisterTournamentTeamRequest("Team Alpha"), currentUserId: 10);
        var secondTeam = await tournaments.RegisterTeamAsync(
            created.Id, new RegisterTournamentTeamRequest("Team Beta"), currentUserId: 11);
        await Assert.ThrowsAsync<ConflictException>(() => tournaments.RegisterTeamAsync(
            created.Id, new RegisterTournamentTeamRequest("Team Gamma"), currentUserId: 12));
        Assert.Equal(2, (await tournaments.GetTournamentByIdAsync(created.Id)).RegisteredTeamsCount);

        var notifier = new Recorder();
        var bracketService = new TournamentBracketService(uow, notifier);
        await Assert.ThrowsAnyAsync<DomainException>(() => bracketService.GenerateAsync(created.Id, 1, true));
        Assert.Empty(db.TournamentMatches);

        var payments = new TournamentPaymentService(uow, new Gateway());
        var firstPayment = await payments.CreateVnPayPaymentAsync(created.Id, firstTeam.Id, 10, "127.0.0.1");
        Assert.Equal(200_000m, firstPayment.Amount);
        Assert.Equal("00", (await payments.ProcessVnPayIpnAsync(SuccessfulIpn(firstPayment.ReferenceCode))).RspCode);
        Assert.Equal("Approved", (await db.TournamentTeams.SingleAsync(t => t.Id == firstTeam.Id)).Status);

        var secondPayment = await payments.CreateVnPayPaymentAsync(created.Id, secondTeam.Id, 11, "127.0.0.1");
        Assert.Equal("00", (await payments.ProcessVnPayIpnAsync(SuccessfulIpn(secondPayment.ReferenceCode))).RspCode);
        Assert.Equal(2, await db.PaymentTransactions.CountAsync(p => p.Status == Domain.Enums.PaymentStatus.Confirmed));

        var bracket = await bracketService.GenerateAsync(created.Id, 1, true, "Registration");
        Assert.Equal("DrawCompleted", bracket.Status);
        var final = Assert.Single(bracket.Matches);
        Assert.Equal(firstTeam.Id, final.Team1Id);
        Assert.Equal(secondTeam.Id, final.Team2Id);

        bracket = await bracketService.RecordSetAsync(
            created.Id, final.Id, 1, new RecordTournamentSetRequest(21, 12, bracket.Version), 1, true);
        bracket = await bracketService.RecordSetAsync(
            created.Id, final.Id, 2, new RecordTournamentSetRequest(21, 18, bracket.Version), 1, true);

        Assert.Equal("Finished", bracket.Status);
        Assert.Equal(final.Team1Id, bracket.ChampionTeamId);
        Assert.Equal(3, notifier.Updates.Count);
    }

    private static async Task<SportHubDbContext> CreateDatabaseAsync()
    {
        var db = new SportHubDbContext(new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        var facility = new Facility { Id = 1, Name = "Test facility", IsActive = true };
        var sport = new Sport { Id = 1, SportCode = "TEST", SportName = "Test sport", IsActive = true };
        db.AddRange(
            facility,
            sport,
            new PaymentMethod { Id = 1, MethodCode = "VNPAY", MethodName = "VNPay", IsActive = true });
        db.Users.AddRange(
            new User
            {
                Id = 10, FullName = "Captain Alpha", PhoneNumber = "0900000010", IsActive = true,
                PlayerProfile = new PlayerProfile { UserId = 10, ReputationScore = 100 }
            },
            new User
            {
                Id = 11, FullName = "Captain Beta", PhoneNumber = "0900000011", IsActive = true,
                PlayerProfile = new PlayerProfile { UserId = 11, ReputationScore = 100 }
            },
            new User
            {
                Id = 12, FullName = "Captain Gamma", PhoneNumber = "0900000012", IsActive = true,
                PlayerProfile = new PlayerProfile { UserId = 12, ReputationScore = 100 }
            });
        await db.SaveChangesAsync();
        return db;
    }

    private static Dictionary<string, string> SuccessfulIpn(string reference) => new()
    {
        ["vnp_TxnRef"] = reference,
        ["vnp_Amount"] = "20000000",
        ["vnp_ResponseCode"] = "00",
        ["vnp_TransactionStatus"] = "00",
        ["vnp_TransactionNo"] = "test-transaction",
        ["vnp_PayDate"] = DateTime.UtcNow.AddHours(7).ToString("yyyyMMddHHmmss")
    };

    private sealed class Gateway : IVnPayGateway
    {
        public string CreatePaymentUrl(string transactionReference, long amount, string orderInfo, string clientIp, DateTime createdAt, DateTime expiresAt)
            => "https://example.com/" + transactionReference;

        public bool IsValidSignature(IReadOnlyDictionary<string, string> parameters) => true;

        public Task<VnPayRefundResult> RefundAsync(VnPayRefundRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class Recorder : ITournamentNotifier
    {
        public List<TournamentBracketDto> Updates { get; } = [];

        public Task BracketUpdatedAsync(TournamentBracketDto bracket)
        {
            Updates.Add(bracket);
            return Task.CompletedTask;
        }
    }
}
