using System.Data;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class TournamentBracketService(
    IUnitOfWork uow,
    ITournamentNotifier notifier,
    IPlayerRatingService? ratings = null,
    ILogger<TournamentBracketService>? logger = null,
    INotificationService? notifications = null) : ITournamentBracketService
{
    public const string SeedingRegistration = "Registration";
    public const string SeedingRandom = "Random";
    public const string SeedingSkillRating = "SkillRating";
    public const string ForfeitStatus = "Forfeit";
    private const string SingleElimination = "SingleElimination";
    private const string RoundRobin = "RoundRobin";
    private const int ForfeitReputationPenalty = -10;
    private const int MaxForfeitReasonLength = 200;
    private static readonly TimeSpan MatchDuration = TimeSpan.FromMinutes(60);

    public async Task<TournamentBracketDto> GetAsync(int tournamentId)
    {
        var tournament = await LoadAsync(tournamentId);
        var flagged = await uow.Tournaments.GetRatingFlaggedMatchIdsAsync(tournamentId, SkillRatingPolicy.FlaggedReasonPrefix);
        return Map(tournament, flagged);
    }

    public async Task<TournamentBracketDto> GenerateAsync(int tournamentId, int userId, bool isAdmin, string? seedingMode = null)
    {
        var mode = string.IsNullOrWhiteSpace(seedingMode) ? SeedingRegistration : seedingMode.Trim();
        if (mode is not (SeedingRegistration or SeedingRandom or SeedingSkillRating))
            throw new ValidationException(["Cách xếp hạt giống không hợp lệ (Registration, Random hoặc SkillRating)."]);
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        TournamentBracketDto result;
        try
        {
            var tournament = await LoadAsync(tournamentId);
            await EnsureStaffAsync(tournament, userId, isAdmin);
            if (tournament.TournamentType is not (SingleElimination or RoundRobin))
                throw new ValidationException(["Thể thức giải không hỗ trợ sinh lịch thi đấu."]);
            if (tournament.Matches.Count > 0 || tournament.Status != "OpenReg")
                throw new ConflictException("Chỉ sinh nhánh một lần khi giải đang mở đăng ký và chưa có trận đấu.");
            var teams = tournament.Teams.Where(t => t.Status == "Approved")
                .OrderBy(t => t.SeedNumber ?? int.MaxValue).ThenBy(t => t.RegistrationDate).ThenBy(t => t.Id).ToList();
            // Registered/unpaid teams are not entrants; late payment cannot alter a drawn bracket.
            if (tournament.EntryFee > 0)
            {
                foreach (var waiting in tournament.Teams.Where(t => t.Status == "Registered"))
                {
                    var payment = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(waiting.Id);
                    if (payment?.Status is PaymentStatus.Pending or PaymentStatus.Confirmed)
                        throw new ConflictException($"Đội '{waiting.TeamName}' có giao dịch cần xác nhận. Hãy hoàn tất đối soát trước khi sinh nhánh.");
                }
                var paidTeams = new List<TournamentTeam>();
                foreach (var team in teams)
                    if ((await uow.Payments.GetLatestPaymentForTournamentTeamAsync(team.Id))?.Status == PaymentStatus.Confirmed)
                        paidTeams.Add(team);
                teams = paidTeams;
            }
            teams = mode switch
            {
                // UC20: bốc thăm ngẫu nhiên.
                SeedingRandom => teams.OrderBy(_ => Random.Shared.Next()).ToList(),
                // UC20: xếp hạt giống theo trình độ AI (trung bình NumericSkillRating của đội, cao nhất là hạt giống 1).
                SeedingSkillRating => teams.OrderByDescending(TeamRating).ThenBy(t => t.RegistrationDate).ThenBy(t => t.Id).ToList(),
                _ => teams
            };
            var teamIds = teams.Select(t => t.Id).ToList();
            var generated = tournament.TournamentType == RoundRobin
                ? RoundRobinGenerator.Generate(tournament.Id, teamIds)
                : BinaryBracketGenerator.Generate(tournament.Id, teamIds);
            for (var i = 0; i < teams.Count; i++) teams[i].SeedNumber = i + 1;
            foreach (var match in generated) tournament.Matches.Add(match);
            await ScheduleAsync(tournament, generated);
            tournament.Status = "DrawCompleted";
            tournament.BracketVersion++;
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            result = Map(tournament);
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
        await notifier.BracketUpdatedAsync(result);
        return result;
    }

    public async Task<TournamentBracketDto> RecordSetAsync(int tournamentId, int matchId, int setNumber,
        RecordTournamentSetRequest request, int userId, bool isAdmin)
    {
        if (setNumber is < 1 or > 3 || request.Team1Points is < 0 or > 999 ||
            request.Team2Points is < 0 or > 999 || request.Team1Points == request.Team2Points)
            throw new ValidationException(["Set đấu phải từ 1 đến 3, điểm từ 0 đến 999 và không được hòa."]);
        await uow.BeginTransactionAsync();
        TournamentBracketDto result;
        int? completedMatchId;
        try
        {
            var tournament = await LoadAsync(tournamentId);
            await EnsureStaffAsync(tournament, userId, isAdmin);
            var match = tournament.Matches.SingleOrDefault(m => m.Id == matchId)
                ?? throw new NotFoundException("Trận đấu", matchId);
            var existing = match.Sets.SingleOrDefault(s => s.SetNumber == setNumber);
            // A retried identical command is safe, including after the final was settled.
            if (existing is not null && existing.Team1Points == request.Team1Points && existing.Team2Points == request.Team2Points)
            {
                await uow.CommitTransactionAsync();
                return Map(tournament);
            }
            if (tournament.BracketVersion != request.ExpectedVersion)
                throw new ConflictException("Nhánh đấu vừa thay đổi. Tải lại trước khi nhập điểm.");
            if (tournament.TournamentType is not (SingleElimination or RoundRobin) || tournament.Status is not ("DrawCompleted" or "InProgress") ||
                match.Status is "Completed" or "Walkover" or ForfeitStatus)
                throw new ConflictException("Trận đấu đã khóa kết quả hoặc giải không còn nhận điểm.");
            if (match.Team1Id is null || match.Team2Id is null)
                throw new ConflictException("Chưa xác định đủ hai đội cho trận đấu.");
            // Đội đã bị loại/rút nhưng vẫn còn trong trận chưa đấu (VD: đã vào vòng sau trước khi bị loại):
            // tự động xử thắng cho đối thủ thay vì cho nhập tỉ số.
            var disqualifiedTeam = tournament.Teams.FirstOrDefault(t =>
                (t.Id == match.Team1Id || t.Id == match.Team2Id) && t.Status is "Disqualified" or "Withdrawn");
            if (disqualifiedTeam is not null)
            {
                var opponentId = match.Team1Id == disqualifiedTeam.Id ? match.Team2Id!.Value : match.Team1Id!.Value;
                MatchAsForfeit(match, opponentId, "Thắng do đối thủ bị loại");
                tournament.Status = "InProgress";
                AdvanceOrFinish(tournament, match);
                tournament.BracketVersion++;
                await uow.SaveChangesAsync();
                await uow.CommitTransactionAsync();
                var forfeitResult = Map(tournament);
                await notifier.BracketUpdatedAsync(forfeitResult);
                return forfeitResult;
            }
            if (existing is not null || setNumber != match.Sets.Count + 1)
                throw new ConflictException("Nhập tuần tự từng set. Set đã xác nhận không được ghi đè.");
            match.Sets.Add(new TournamentMatchSet
            {
                MatchId = match.Id, SetNumber = setNumber,
                Team1Points = request.Team1Points, Team2Points = request.Team2Points,
                RecordedByUserId = userId, RecordedAt = DateTime.UtcNow
            });
            var firstWins = match.Sets.Count(s => s.Team1Points > s.Team2Points);
            var secondWins = match.Sets.Count - firstWins;
            match.ScoreSummary = $"{firstWins}-{secondWins} ({string.Join(", ", match.Sets.OrderBy(s => s.SetNumber).Select(s => $"{s.Team1Points}-{s.Team2Points}"))})";
            match.Status = "InProgress";
            tournament.Status = "InProgress";
            if (firstWins == 2 || secondWins == 2)
            {
                match.WinnerTeamId = firstWins == 2 ? match.Team1Id : match.Team2Id;
                match.Status = "Completed";
                if (tournament.TournamentType == RoundRobin)
                {
                    // Vòng tròn: không có nhánh; giải kết thúc khi mọi trận đã có kết quả.
                    if (tournament.Matches.All(m => m.Status is "Completed" or "Walkover" or ForfeitStatus))
                        tournament.Status = "Finished";
                }
                else
                {
                    BinaryBracketGenerator.Advance(tournament.Matches, match);
                    if (match.RoundNumber == tournament.Matches.Max(m => m.RoundNumber))
                        tournament.Status = "Finished";
                }
            }
            tournament.BracketVersion++;
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            result = Map(tournament);
            completedMatchId = match.Status == "Completed" ? match.Id : null;
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
        await notifier.BracketUpdatedAsync(result);
        // UC21f: kích hoạt AI Skill Rating (+2 uy tín) sau khi trận hoàn tất. Lỗi tính điểm không hoàn tác tỉ số.
        if (completedMatchId is int finishedId && ratings is not null)
        {
            try
            {
                await ratings.ApplyTournamentMatchAsync(finishedId);
            }
            catch (Exception exception)
            {
                logger?.LogError(exception, "Could not apply skill rating for tournament match {MatchId}.", finishedId);
            }
        }
        return result;
    }

    public async Task<TournamentBracketDto> ForfeitMatchAsync(int tournamentId, int matchId,
        ForfeitMatchRequest request, int userId, bool isAdmin)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        TournamentBracketDto result;
        Tournament? forfeitTournament = null;
        TournamentTeam? forfeitingTeam = null;
        TournamentTeam? opponentTeam = null;
        try
        {
            var tournament = await LoadAsync(tournamentId);
            await EnsureStaffAsync(tournament, userId, isAdmin);
            var match = tournament.Matches.SingleOrDefault(m => m.Id == matchId)
                ?? throw new NotFoundException("Trận đấu", matchId);
            if (tournament.TournamentType is not (SingleElimination or RoundRobin))
                throw new ValidationException(["Thể thức giải không hỗ trợ xử bỏ thi."]);
            if (tournament.BracketVersion != request.ExpectedVersion)
                throw new ConflictException("Nhánh đấu vừa thay đổi. Tải lại trước khi xử bỏ thi.");
            if (tournament.Status is not ("DrawCompleted" or "InProgress") || match.Status is "Completed" or "Walkover" or ForfeitStatus)
                throw new ConflictException("Trận đấu đã khóa kết quả hoặc giải không còn nhận xử bỏ thi.");
            if (match.Team1Id is null || match.Team2Id is null)
                throw new ConflictException("Chưa xác định đủ hai đội cho trận đấu.");
            if (request.ForfeitingTeamId != match.Team1Id && request.ForfeitingTeamId != match.Team2Id)
                throw new ValidationException(["Đội bỏ thi không thuộc trận đấu này."]);

            forfeitingTeam = tournament.Teams.SingleOrDefault(t => t.Id == request.ForfeitingTeamId)
                ?? throw new NotFoundException("Đội thi đấu", request.ForfeitingTeamId);
            var winnerId = request.ForfeitingTeamId == match.Team1Id ? match.Team2Id : match.Team1Id;
            opponentTeam = tournament.Teams.SingleOrDefault(t => t.Id == winnerId);

            var reason = NormalizeReason(request.Reason);
            MatchAsForfeit(match, winnerId.Value, reason is null ? "Thắng do đối thủ bỏ thi" : $"Thắng do đối thủ bỏ thi ({reason})");
            tournament.Status = "InProgress";
            AdvanceOrFinish(tournament, match);
            ApplyForfeitPenalty(tournament, forfeitingTeam,
                $"Bỏ thi trận #{match.Id} giải {tournament.Name}");
            tournament.BracketVersion++;
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            result = Map(tournament);
            forfeitTournament = tournament;
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        await notifier.BracketUpdatedAsync(result);
        if (forfeitTournament is not null && forfeitingTeam is not null)
        {
            await NotifyCaptainAsync(forfeitingTeam, "TOURNAMENT_TEAM_FORFEIT", new Dictionary<string, string>
            {
                ["TeamName"] = forfeitingTeam.TeamName,
                ["OpponentName"] = opponentTeam?.TeamName ?? "đối thủ",
                ["TournamentName"] = forfeitTournament.Name,
                ["PenaltyPoints"] = (-ForfeitReputationPenalty).ToString()
            });
        }
        return result;
    }

    public async Task<TournamentBracketDto> DisqualifyTeamAsync(int tournamentId, int teamId,
        DisqualifyTeamRequest request, int userId, bool isAdmin)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        TournamentBracketDto result;
        Tournament? disqualifiedTournament = null;
        TournamentTeam? disqualifiedTeam = null;
        string? normalizedReason;
        try
        {
            var tournament = await LoadAsync(tournamentId);
            await EnsureStaffAsync(tournament, userId, isAdmin);
            if (tournament.Status == "Finished")
                throw new ConflictException("Giải đấu đã kết thúc, không thể loại đội.");
            var team = tournament.Teams.SingleOrDefault(t => t.Id == teamId)
                ?? throw new NotFoundException("Đội thi đấu", teamId);
            if (team.Status == "Disqualified")
                throw new ConflictException("Đội này đã bị loại trước đó.");
            if (team.Status == "Withdrawn")
                throw new ConflictException("Đội đã rút khỏi giải, không thể loại.");

            normalizedReason = NormalizeReason(request.Reason);
            team.Status = "Disqualified";

            // Các trận còn lại của đội (kể cả trận vòng sau nếu đội đã đi tiếp) xử thua cho đối thủ.
            var pendingMatches = tournament.Matches
                .Where(m => m.Status is not ("Completed" or "Walkover" or ForfeitStatus))
                .Where(m => m.Team1Id == team.Id || m.Team2Id == team.Id)
                .Where(m => m.Team1Id is not null && m.Team2Id is not null)
                .OrderBy(m => m.RoundNumber).ThenBy(m => m.MatchOrder)
                .ToList();
            foreach (var match in pendingMatches)
            {
                var winnerId = match.Team1Id == team.Id ? match.Team2Id!.Value : match.Team1Id!.Value;
                MatchAsForfeit(match, winnerId,
                    "Thắng do đối thủ bị loại" + (normalizedReason is null ? string.Empty : $" ({normalizedReason})"));
                AdvanceOrFinish(tournament, match);
            }
            if (pendingMatches.Count > 0)
            {
                tournament.Status = "InProgress";
                if (tournament.Matches.All(m => m.Status is "Completed" or "Walkover" or ForfeitStatus))
                    tournament.Status = "Finished";
                tournament.BracketVersion++;
            }
            ApplyForfeitPenalty(tournament, team,
                $"Bị loại khỏi giải {tournament.Name}" + (normalizedReason is null ? string.Empty : $": {normalizedReason}"));
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            result = Map(tournament);
            disqualifiedTournament = tournament;
            disqualifiedTeam = team;
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        if (disqualifiedTournament is not null && disqualifiedTeam is not null)
        {
            await notifier.BracketUpdatedAsync(result);
            await NotifyCaptainAsync(disqualifiedTeam, "TOURNAMENT_TEAM_DISQUALIFIED", new Dictionary<string, string>
            {
                ["TeamName"] = disqualifiedTeam.TeamName,
                ["TournamentName"] = disqualifiedTournament.Name,
                ["ReasonText"] = normalizedReason is null ? string.Empty : $" (lý do: {normalizedReason})",
                ["PenaltyPoints"] = (-ForfeitReputationPenalty).ToString()
            });
        }
        return result;
    }

    private static void MatchAsForfeit(TournamentMatch match, int winnerTeamId, string summary)
    {
        match.Status = ForfeitStatus;
        match.WinnerTeamId = winnerTeamId;
        match.ScoreSummary = summary;
        match.Sets.Clear();
    }

    private void AdvanceOrFinish(Tournament tournament, TournamentMatch match)
    {
        if (tournament.TournamentType == RoundRobin)
        {
            if (tournament.Matches.All(m => m.Status is "Completed" or "Walkover" or ForfeitStatus))
                tournament.Status = "Finished";
            return;
        }
        BinaryBracketGenerator.Advance(tournament.Matches, match);
        if (match.RoundNumber == tournament.Matches.Max(m => m.RoundNumber))
            tournament.Status = "Finished";
    }

    private static void ApplyForfeitPenalty(Tournament tournament, TournamentTeam team, string reason)
    {
        foreach (var athlete in team.Athletes)
        {
            var profile = athlete.User?.PlayerProfile;
            if (profile is null) continue;
            var old = profile.ReputationScore;
            ReputationRules.Apply(profile, ForfeitReputationPenalty);
            if (profile.ReputationScore == old) continue;
            profile.ReputationHistories.Add(new ReputationHistory
            {
                UserId = athlete.UserId,
                ScoreDelta = profile.ReputationScore - old,
                Reason = $"{reason} (−{-ForfeitReputationPenalty} uy tín)".Length <= 500
                    ? $"{reason} (−{-ForfeitReputationPenalty} uy tín)"
                    : $"{reason} (−{-ForfeitReputationPenalty} uy tín)"[..500]
            });
            if (ReputationRules.ShouldLockAccount(profile.ReputationScore) && athlete.User is not null)
                athlete.User.IsActive = false;
        }
    }

    private static string? NormalizeReason(string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= MaxForfeitReasonLength ? trimmed : trimmed[..MaxForfeitReasonLength];
    }

    private async Task NotifyCaptainAsync(TournamentTeam team, string templateCode, Dictionary<string, string> placeholders)
    {
        if (notifications is null) return;
        var captain = team.Athletes.FirstOrDefault(a => a.IsCaptain) ?? team.Athletes.FirstOrDefault();
        if (captain is null) return;
        try
        {
            placeholders["FullName"] = captain.User?.FullName ?? captain.User?.PhoneNumber ?? "bạn";
            await notifications.SendToUserAsync(captain.UserId, templateCode, placeholders);
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Could not notify captain {UserId} about tournament forfeit/disqualification.", captain.UserId);
        }
    }

    private static decimal TeamRating(TournamentTeam team)
    {
        var ratings = team.Athletes.Select(a => a.User?.PlayerProfile?.NumericSkillRating ?? SkillRatingPolicy.DefaultRating).ToList();
        return ratings.Count == 0 ? SkillRatingPolicy.DefaultRating : ratings.Average();
    }

    /// <summary>
    /// UC20c: tự xếp sân con (đúng môn, đang hoạt động) và khung giờ 60 phút còn trống của cơ sở,
    /// từ ngày khai mạc (không sớm hơn hôm nay) đến ngày kết thúc, trong giờ mở cửa.
    /// Vòng sau chỉ bắt đầu khi vòng trước đã xong. Trận BYE (Walkover) không cần sân.
    /// Không đủ sân/giờ trống thì trận để trống lịch để Ban tổ chức xếp tay.
    /// </summary>
    private async Task ScheduleAsync(Tournament tournament, IReadOnlyCollection<TournamentMatch> matches)
    {
        var courts = await uow.Tournaments.GetSchedulableCourtsAsync(tournament.FacilityId, tournament.SportId);
        if (courts.Count == 0) return;

        var facility = tournament.Facility ?? await uow.Facilities.GetByIdAsync(tournament.FacilityId);
        var open = facility?.OpenTime ?? new TimeOnly(6, 0);
        var close = facility?.CloseTime ?? new TimeOnly(23, 0);
        var nowVn = DateTime.UtcNow.AddHours(7);
        var firstDay = tournament.StartDate > DateOnly.FromDateTime(nowVn) ? tournament.StartDate : DateOnly.FromDateTime(nowVn);
        var cursor = firstDay.ToDateTime(open);
        if (cursor < nowVn)
            cursor = new DateTime(nowVn.Year, nowVn.Month, nowVn.Day, nowVn.Hour, 0, 0).AddHours(1);
        var lastEnd = tournament.EndDate.ToDateTime(close);
        var used = new HashSet<(int CourtId, DateTime Start)>();

        foreach (var round in matches.Where(m => m.Status != "Walkover").GroupBy(m => m.RoundNumber).OrderBy(g => g.Key))
        {
            var roundEnd = cursor;
            foreach (var match in round.OrderBy(m => m.MatchOrder))
            {
                var slot = await FindFreeSlotAsync(tournament.Id, courts.Select(c => c.Id).ToList(), cursor, lastEnd, open, close, used);
                if (slot is null) return;
                match.CourtId = slot.Value.CourtId;
                match.ScheduledStartTime = slot.Value.Start;
                used.Add(slot.Value);
                if (slot.Value.Start + MatchDuration > roundEnd) roundEnd = slot.Value.Start + MatchDuration;
            }
            cursor = roundEnd;
        }
    }

    private async Task<(int CourtId, DateTime Start)?> FindFreeSlotAsync(int tournamentId, IReadOnlyList<int> courtIds,
        DateTime from, DateTime lastEnd, TimeOnly open, TimeOnly close, HashSet<(int CourtId, DateTime Start)> used)
    {
        for (var start = from; start + MatchDuration <= lastEnd; start = start.Add(MatchDuration))
        {
            var time = TimeOnly.FromDateTime(start);
            var end = start + MatchDuration;
            if (time < open || end.Date != start.Date || TimeOnly.FromDateTime(end) > close)
            {
                // Ngoài giờ mở cửa: nhảy sang giờ mở cửa ngày kế tiếp (hoặc cùng ngày nếu còn sớm).
                var next = time < open ? DateOnly.FromDateTime(start).ToDateTime(open) : DateOnly.FromDateTime(start).AddDays(1).ToDateTime(open);
                start = next - MatchDuration;
                continue;
            }
            var date = DateOnly.FromDateTime(start);
            foreach (var courtId in courtIds)
            {
                if (used.Contains((courtId, start))) continue;
                if (await uow.SocialSessions.HasCourtConflictAsync([courtId], date, time, TimeOnly.FromDateTime(end))) continue;
                if (await uow.Tournaments.HasOtherTournamentMatchAsync(courtId, start, end, tournamentId)) continue;
                return (courtId, start);
            }
        }
        return null;
    }

    private async Task<Tournament> LoadAsync(int id)
        => await uow.Tournaments.GetWithMatchesAsync(id) ?? throw new NotFoundException("Giải đấu", id);

    private async Task EnsureStaffAsync(Tournament tournament, int userId, bool isAdmin)
    {
        if (!isAdmin && await uow.CheckIns.GetStaffFacilityIdAsync(userId) != tournament.FacilityId)
            throw new ForbiddenException("Chỉ nhân viên/trọng tài của cơ sở tổ chức được quản lý nhánh đấu.");
    }

    private static TournamentBracketDto Map(Tournament tournament, IReadOnlySet<int>? ratingFlagged = null)
    {
        var names = tournament.Teams.ToDictionary(t => t.Id, t => t.TeamName);
        var isRoundRobin = tournament.TournamentType == RoundRobin;
        List<RoundRobinStandingDto>? standings = null;
        int? champion;
        if (isRoundRobin)
        {
            var entrants = tournament.Teams.Where(t => tournament.Matches.Any(m => m.Team1Id == t.Id || m.Team2Id == t.Id));
            standings = RoundRobinGenerator.Standings(entrants, tournament.Matches)
                .Select((s, index) => new RoundRobinStandingDto(index + 1, s.TeamId, s.TeamName, s.Played, s.Wins, s.Losses,
                    s.SetsWon, s.SetsLost, s.PointsFor, s.PointsAgainst))
                .ToList();
            champion = tournament.Status == "Finished" ? standings.FirstOrDefault()?.TeamId : null;
        }
        else
        {
            var final = tournament.Matches.OrderByDescending(m => m.RoundNumber).FirstOrDefault();
            champion = tournament.Status == "Finished" ? final?.WinnerTeamId : null;
        }
        return new(tournament.Id, tournament.Name, tournament.TournamentType, tournament.Status, tournament.BracketVersion,
            3, champion, champion.HasValue ? names.GetValueOrDefault(champion.Value) : null,
            tournament.Matches.OrderBy(m => m.RoundNumber).ThenBy(m => m.MatchOrder).Select(m =>
            {
                var next = isRoundRobin ? null
                    : tournament.Matches.SingleOrDefault(n => n.RoundNumber == m.RoundNumber + 1 && n.MatchOrder == (m.MatchOrder + 1) / 2);
                return new BracketMatchDto(m.Id, m.RoundNumber, m.MatchOrder, m.Team1Id,
                    m.Team1Id.HasValue ? names.GetValueOrDefault(m.Team1Id.Value) : null, m.Team2Id,
                    m.Team2Id.HasValue ? names.GetValueOrDefault(m.Team2Id.Value) : null, m.WinnerTeamId,
                    m.Status, m.ScoreSummary, next?.Id, next is null ? null : m.MatchOrder % 2 == 1 ? 1 : 2,
                    m.Sets.OrderBy(s => s.SetNumber).Select(s => new TournamentSetDto(s.SetNumber, s.Team1Points, s.Team2Points)).ToList(),
                    m.CourtId, m.Court?.CourtName, m.ScheduledStartTime, ratingFlagged?.Contains(m.Id) ?? false);
            }).ToList(), standings);
    }
}
