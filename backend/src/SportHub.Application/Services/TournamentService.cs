using System.Data;
using System.Globalization;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class TournamentService(
    IUnitOfWork uow,
    IPromotionService? promotions = null,
    INotificationService? notificationService = null,
    ITournamentHoldService? holdService = null) : ITournamentService
{
    public const string WithdrawnStatus = "Withdrawn";
    private const int FullRefundDaysBeforeStart = 7;
    private const int HalfRefundDaysBeforeStart = 3;
    private static readonly HashSet<string> ValidTypes = ["SingleElimination", "RoundRobin"];
    private static readonly HashSet<string> ValidStatuses = ["Draft", "OpenReg", "DrawCompleted", "InProgress", "Finished"];
    private static readonly HashSet<string> CreatableStatuses = ["Draft", "OpenReg"];
    private const int MinReputationToRegister = 60;
    private const int MaxAthletesPerTeam = 10;

    // Chuyển trạng thái hợp lệ; "Finished" dùng để kết thúc / đóng giải ở bất kỳ bước nào trước đó.
    private static readonly Dictionary<string, string[]> AllowedTransitions = new()
    {
        ["Draft"] = ["OpenReg", "Finished"],
        ["OpenReg"] = ["Draft", "Finished"],
        ["DrawCompleted"] = ["Finished"],
        ["InProgress"] = ["Finished"],
        ["Finished"] = []
    };

    public async Task<List<TournamentDetailDto>> GetMyTournamentsAsync(int userId)
    {
        var tournaments = await uow.Tournaments.GetByParticipantAsync(userId);
        var result = new List<TournamentDetailDto>();
        foreach (var tournament in tournaments)
        {
            var detail = await ToPaymentAwareDetailDtoAsync(tournament);
            var teams = detail.Teams.Where(team => team.Athletes.Any(a => a.UserId == userId)).ToList();
            var teamIds = teams.Select(team => team.Id).ToHashSet();
            result.Add(detail with
            {
                Teams = teams,
                Matches = detail.Matches.Where(match =>
                    (match.Team1Id.HasValue && teamIds.Contains(match.Team1Id.Value)) ||
                    (match.Team2Id.HasValue && teamIds.Contains(match.Team2Id.Value))).ToList()
            });
        }
        return result;
    }

    public async Task<List<TournamentDto>> GetTournamentsAsync(int? facilityId, int? sportId, string? status)
    {
        var tournaments = await uow.Tournaments.GetFilteredAsync(facilityId, sportId, status);
        return tournaments.Select(ToDto).ToList();
    }

    public async Task<TournamentDetailDto> GetTournamentByIdAsync(int id)
    {
        if (id <= 0)
            throw new ValidationException(["Mã giải đấu không hợp lệ."]);

        var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(id, asNoTracking: true)
            ?? throw new NotFoundException("Giải đấu", id);

        return await ToPaymentAwareDetailDtoAsync(tournament);
    }

    public async Task<TournamentDto> CreateTournamentAsync(CreateTournamentRequest request, int staffUserId, bool isAdmin)
    {
        var errors = new List<string>();
        if (request.FacilityId <= 0)
            errors.Add("Vui lòng chọn cơ sở tổ chức hợp lệ.");
        if (request.SportId <= 0)
            errors.Add("Vui lòng chọn bộ môn thi đấu hợp lệ.");
        if (string.IsNullOrWhiteSpace(request.Name))
            errors.Add("Tên giải đấu không được để trống.");
        else if (request.Name.Trim().Length is < 3 or > 150)
            errors.Add("Tên giải đấu phải từ 3 đến 150 ký tự.");

        if (!ValidTypes.Contains(request.TournamentType))
            errors.Add("Thể thức giải đấu không hợp lệ (SingleElimination hoặc RoundRobin).");
        if (!CreatableStatuses.Contains(request.Status))
            errors.Add("Giải đấu mới chỉ được tạo ở trạng thái Draft hoặc OpenReg.");
        if (request.MaxTeams is < 2 or > 64)
            errors.Add("Số lượng đội tối đa phải từ 2 đến 64 đội.");
        else if (request.TournamentType == "SingleElimination" && request.MaxTeams % 2 != 0)
            errors.Add("Thể thức Loại trực tiếp (SingleElimination) yêu cầu số lượng đội tối đa là số chẵn.");

        if (request.EntryFee is < 0 or > 100_000_000m)
            errors.Add("Lệ phí tham gia phải từ 0đ đến 100.000.000đ.");
        if (!string.IsNullOrWhiteSpace(request.PrizeDescription) && request.PrizeDescription.Trim().Length > 2000)
            errors.Add("Điều lệ và cơ cấu giải thưởng không được vượt quá 2000 ký tự.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (request.StartDate < today)
            errors.Add("Ngày bắt đầu thi đấu không được ở quá khứ.");
        if (request.EndDate < request.StartDate)
            errors.Add("Ngày kết thúc không được nhỏ hơn ngày bắt đầu.");
        if (request.RegistrationDeadline <= DateTime.UtcNow)
            errors.Add("Hạn chót đăng ký phải ở tương lai.");
        // Đặc tả: hạn đăng ký < ngày bắt đầu <= ngày kết thúc.
        if (DateOnly.FromDateTime(request.RegistrationDeadline) >= request.StartDate)
            errors.Add("Hạn chót đăng ký phải trước ngày khai mạc giải đấu.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var facility = await uow.Facilities.GetByIdAsync(request.FacilityId)
            ?? throw new NotFoundException("Cơ sở", request.FacilityId);
        if (!facility.IsActive)
            throw new ValidationException(["Cơ sở đang ngừng hoạt động."]);

        if (!isAdmin)
        {
            var staffFacilityId = await uow.CheckIns.GetStaffFacilityIdAsync(staffUserId);
            if (staffFacilityId != facility.Id)
                throw new ForbiddenException("Bạn chỉ được tạo giải đấu tại cơ sở mình quản lý.");
        }

        var sport = await uow.Facilities.GetSportByIdAsync(request.SportId)
            ?? throw new NotFoundException("Môn thể thao", request.SportId);
        if (!sport.IsActive)
            throw new ValidationException(["Môn thể thao đang ngừng hoạt động."]);

        var tournament = new Tournament
        {
            FacilityId = facility.Id,
            SportId = sport.Id,
            Name = request.Name.Trim(),
            TournamentType = request.TournamentType,
            RegistrationDeadline = request.RegistrationDeadline,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            MaxTeams = request.MaxTeams,
            EntryFee = request.EntryFee,
            PrizeDescription = string.IsNullOrWhiteSpace(request.PrizeDescription) ? null : request.PrizeDescription.Trim(),
            Status = request.Status,
            CreatedByStaffId = staffUserId,
            CreatedAt = DateTime.UtcNow,
            Facility = facility,
            Sport = sport
        };

        await uow.Tournaments.AddAsync(tournament);
        await uow.SaveChangesAsync();

        return ToDto(tournament);
    }

    public async Task<TournamentDto> UpdateTournamentStatusAsync(int id, string status, int staffUserId, bool isAdmin)
    {
        if (id <= 0)
            throw new ValidationException(["Mã giải đấu không hợp lệ."]);
        if (string.IsNullOrWhiteSpace(status) || !ValidStatuses.Contains(status.Trim()))
            throw new ValidationException(["Trạng thái giải đấu không hợp lệ."]);

        var cleanStatus = status.Trim();
        var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(id)
            ?? throw new NotFoundException("Giải đấu", id);

        if (cleanStatus == tournament.Status)
            return ToDto(tournament);
        if (!AllowedTransitions.TryGetValue(tournament.Status, out var nextStatuses) || !nextStatuses.Contains(cleanStatus))
            throw new ConflictException($"Không thể chuyển giải đấu từ '{tournament.Status}' sang '{cleanStatus}'.");
        if (cleanStatus == "Draft" && tournament.Teams.Any(t => t.Status != "Disqualified" && t.Status != WithdrawnStatus && t.Status != TournamentHoldPolicy.ExpiredStatus))
            throw new ConflictException("Giải đã có đội đăng ký, không thể chuyển về Draft.");

        if (!isAdmin)
        {
            var staffFacilityId = await uow.CheckIns.GetStaffFacilityIdAsync(staffUserId);
            if (staffFacilityId != tournament.FacilityId)
                throw new ForbiddenException("Bạn không có quyền quản lý giải đấu của cơ sở khác.");
        }

        tournament.Status = cleanStatus;
        await uow.SaveChangesAsync();

        return ToDto(tournament);
    }

    public async Task<TournamentTeamDto> RegisterTeamAsync(int tournamentId, RegisterTournamentTeamRequest request, int currentUserId)
    {
        var validationErrors = new List<string>();
        if (tournamentId <= 0)
            validationErrors.Add("Mã giải đấu không hợp lệ.");
        if (string.IsNullOrWhiteSpace(request.TeamName))
            validationErrors.Add("Tên đội không được để trống.");
        else if (request.TeamName.Trim().Length is < 2 or > 80)
            validationErrors.Add("Tên đội thi đấu phải từ 2 đến 80 ký tự.");

        if (request.MemberPhones is not null)
        {
            var nonEmptyPhones = request.MemberPhones
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => new string(p.Trim().Where(char.IsDigit).ToArray()))
                .ToList();

            if (nonEmptyPhones.Count > 10)
                validationErrors.Add("Một đội không được đăng ký quá 10 vận động viên.");
            if (nonEmptyPhones.Distinct(StringComparer.Ordinal).Count() != nonEmptyPhones.Count)
                validationErrors.Add("Danh sách vận động viên trong đội có số điện thoại bị trùng lặp.");

            foreach (var rawPhone in request.MemberPhones.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                var digits = new string(rawPhone.Trim().Where(char.IsDigit).ToArray());
                if (!InputRules.IsVietnamPhone(InputRules.NormalizePhone(rawPhone)))
                    validationErrors.Add($"Số điện thoại vận động viên '{rawPhone.Trim()}' không hợp lệ.");
            }
        }

        if (request.MemberNames is not null)
        {
            foreach (var rawName in request.MemberNames.Where(n => !string.IsNullOrWhiteSpace(n)))
            {
                var trimmedName = rawName.Trim();
                if (trimmedName.Length is < 2 or > 80)
                    validationErrors.Add($"Họ tên vận động viên '{trimmedName}' phải từ 2 đến 80 ký tự.");
            }
        }

        if (validationErrors.Count > 0)
            throw new ValidationException(validationErrors);

        // Nhả các suất giữ chỗ đã quá hạn thanh toán trước khi kiểm tra số đội tối đa.
        if (holdService is not null)
            await holdService.ExpireOverdueAsync(tournamentId);

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(tournamentId)
                ?? throw new NotFoundException("Giải đấu", tournamentId);

            if (tournament.Status != "OpenReg")
                throw new ValidationException(["Giải đấu hiện không mở cổng đăng ký."]);

            if (DateTime.UtcNow > tournament.RegistrationDeadline)
                throw new ValidationException(["Đã quá hạn đăng ký tham gia giải đấu."]);

            var activeTeams = tournament.Teams
                .Where(t => t.Status != "Disqualified" && t.Status != WithdrawnStatus && t.Status != TournamentHoldPolicy.ExpiredStatus)
                .ToList();
            if (activeTeams.Count >= tournament.MaxTeams)
                throw new ConflictException("Giải đấu đã đủ số lượng đội tối đa.");

            var trimmedTeamName = request.TeamName.Trim();
            if (activeTeams.Any(t => string.Equals(t.TeamName, trimmedTeamName, StringComparison.OrdinalIgnoreCase)))
                throw new ConflictException($"Tên đội '{trimmedTeamName}' đã tồn tại trong giải đấu này.");

            var captain = await uow.Users.GetWithProfileAsync(currentUserId)
                ?? throw new NotFoundException("Người dùng", currentUserId);

            if (!captain.IsActive || captain.PlayerProfile is null)
                throw new ForbiddenException("Chỉ tài khoản người chơi đang hoạt động được làm đội trưởng đăng ký giải.");
            if (captain.PlayerProfile.ReputationScore < MinReputationToRegister)
                throw new ValidationException([$"Điểm uy tín của đội trưởng phải từ {MinReputationToRegister} trở lên để đăng ký giải đấu."]);

            var existingAthleteUserIds = activeTeams
                .SelectMany(t => t.Athletes)
                .Select(a => a.UserId)
                .ToHashSet();

            // Danh sách vận động viên trong đội (Đội trưởng + các thành viên đi kèm)
            var athleteUsers = new List<(User User, bool IsCaptain)>();
            var addedUserIds = new HashSet<int>();

            if (existingAthleteUserIds.Contains(captain.Id))
                throw new ConflictException("Bạn đã tham gia một đội trong giải đấu này.");
            athleteUsers.Add((captain, true));
            addedUserIds.Add(captain.Id);

            if (request.MemberPhones is not null)
            {
                foreach (var rawPhone in request.MemberPhones.Where(p => !string.IsNullOrWhiteSpace(p)))
                {
                    var phone = InputRules.NormalizePhone(rawPhone);
                    // Không tự tạo tài khoản hộ: VĐV phải tự đăng ký tài khoản người chơi trước.
                    var member = await uow.Users.GetForLoginAsync(phone)
                        ?? throw new NotFoundException($"Không tìm thấy người chơi có số điện thoại {phone}. Vận động viên cần đăng ký tài khoản trước.");
                    EnsureEligibleAthlete(member);

                    if (existingAthleteUserIds.Contains(member.Id))
                        throw new ConflictException($"Vận động viên '{member.FullName}' ({member.PhoneNumber}) đã đăng ký trong một đội khác của giải đấu này.");

                    if (addedUserIds.Add(member.Id))
                        athleteUsers.Add((member, false));
                }
            }

            if (request.MemberUserIds is not null)
            {
                foreach (var memberId in request.MemberUserIds.Distinct())
                {
                    if (!addedUserIds.Add(memberId)) continue;
                    var member = await uow.Users.GetWithProfileAsync(memberId)
                        ?? throw new NotFoundException("Vận động viên", memberId);
                    EnsureEligibleAthlete(member);

                    if (existingAthleteUserIds.Contains(member.Id))
                        throw new ConflictException($"Vận động viên '{member.FullName}' ({member.PhoneNumber}) đã đăng ký trong một đội khác của giải đấu này.");

                    athleteUsers.Add((member, false));
                }
            }

            if (athleteUsers.Count > MaxAthletesPerTeam)
                throw new ValidationException([$"Một đội không được đăng ký quá {MaxAthletesPerTeam} vận động viên."]);

            // Áp dụng voucher ngay khi đăng ký đội (voucher chỉ định hoặc tự chọn mức giảm tốt nhất),
            // để số tiền phải thanh toán được chốt từ bước đăng ký thay vì đợi tới lúc thanh toán.
            decimal discountAmount = 0m;
            int? appliedVoucherId = null;
            if (tournament.EntryFee > 0 && promotions is not null)
            {
                var discount = await promotions.ApplyBestVoucherToAmountAsync(
                    tournament.EntryFee,
                    currentUserId,
                    request.UserVoucherId);
                if (discount is not null)
                {
                    discountAmount = Math.Min(discount.DiscountAmount, tournament.EntryFee);
                    appliedVoucherId = discount.UserVoucherId;
                }
            }

            var team = new TournamentTeam
            {
                TournamentId = tournament.Id,
                TeamName = trimmedTeamName,
                Status = tournament.EntryFee <= 0 || discountAmount >= tournament.EntryFee ? "Approved" : "Registered",
                DiscountAmount = discountAmount,
                UserVoucherId = appliedVoucherId,
                RegistrationDate = DateTime.UtcNow
            };

            if (appliedVoucherId is int voucherId)
            {
                var voucher = await uow.Promotions.GetUserVoucherAsync(voucherId, currentUserId);
                if (voucher is not null) team.UserVoucher = voucher;
            }

            foreach (var (athleteUser, isCaptain) in athleteUsers)
            {
                team.Athletes.Add(new TournamentAthlete
                {
                    UserId = athleteUser.Id,
                    IsCaptain = isCaptain,
                    User = athleteUser
                });
            }

            await uow.Tournaments.AddTeamAsync(team);
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();

            return ToTeamDto(team);
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<TournamentTeamCancelQuoteDto> GetTeamCancelQuoteAsync(
        int tournamentId, int teamId, int currentUserId)
    {
        var (tournament, team) = await LoadTeamForCaptainAsync(tournamentId, teamId, currentUserId);
        return await BuildCancelQuoteAsync(tournament, team);
    }

    public async Task<TournamentTeamCancelQuoteDto> CancelTeamAsync(
        int tournamentId, int teamId, int currentUserId)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var (tournament, team) = await LoadTeamForCaptainAsync(tournamentId, teamId, currentUserId);
            var quote = await BuildCancelQuoteAsync(tournament, team);
            if (!quote.CanCancel)
                throw new ConflictException(quote.CannotCancelReason ?? "Không thể rút đội khỏi giải đấu.");

            var payment = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(team.Id);
            team.Status = WithdrawnStatus;
            team.SeedNumber = null;

            if (quote.RefundAmount > 0 && payment is not null && payment.Status == PaymentStatus.Confirmed)
            {
                var existingRefund = await uow.Payments.GetRefundForPaymentAsync(payment.Id);
                if (existingRefund is null)
                {
                    // [SANDBOX] Hoàn lệ phí giải đấu được giả lập thanh toán thành công ngay (chưa gọi VNPay refund thật).
                    var refund = new PaymentTransaction
                    {
                        TournamentTeamId = team.Id,
                        PaymentMethodId = payment.PaymentMethodId,
                        Amount = quote.RefundAmount,
                        ReferenceCode = $"RFT{Guid.NewGuid():N}"[..26],
                        Status = PaymentStatus.Refunded,
                        TransactionType = PaymentTransactionType.Refund,
                        RelatedTransactionId = payment.Id,
                        ProviderTransactionId = "SIMULATED-TOURNAMENT-REFUND",
                        ProviderTransactionDate = payment.ProviderTransactionDate ?? DateTime.UtcNow,
                        ProcessedAt = DateTime.UtcNow
                    };
                    await uow.Payments.AddAsync(refund);
                }
                else if (existingRefund.Status != PaymentStatus.Refunded)
                {
                    existingRefund.Status = PaymentStatus.Refunded;
                    existingRefund.ProcessedAt = DateTime.UtcNow;
                    existingRefund.Amount = quote.RefundAmount;
                }
            }

            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
            await NotifyTournamentTeamCancelledAsync(tournament, team, quote);
            return quote with { TeamStatus = WithdrawnStatus };
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    private async Task<(Tournament Tournament, TournamentTeam Team)> LoadTeamForCaptainAsync(
        int tournamentId, int teamId, int currentUserId)
    {
        var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(tournamentId)
            ?? throw new NotFoundException("Giải đấu", tournamentId);
        var team = tournament.Teams.FirstOrDefault(t => t.Id == teamId)
            ?? throw new NotFoundException("Đội thi đấu", teamId);
        if (!team.Athletes.Any(a => a.UserId == currentUserId && a.IsCaptain))
            throw new ForbiddenException("Chỉ đội trưởng mới có quyền rút đội khỏi giải đấu.");
        return (tournament, team);
    }

    private async Task<TournamentTeamCancelQuoteDto> BuildCancelQuoteAsync(Tournament tournament, TournamentTeam team)
    {
        var payment = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(team.Id);
        var paidAmount = payment is { Status: PaymentStatus.Confirmed } ? payment.Amount : 0m;
        var daysUntilStart = tournament.StartDate.DayNumber - VietnamTime.Today.DayNumber;

        string? reason = null;
        if (team.Status == TournamentHoldPolicy.ExpiredStatus)
            reason = "Đăng ký đã hết hạn thanh toán (10 phút giữ chỗ) và tự động hủy.";
        else if (team.Status == WithdrawnStatus)
            reason = "Đội đã rút khỏi giải đấu trước đó.";
        else if (team.Status == "Disqualified")
            reason = "Đội đã bị loại khỏi giải đấu.";
        else if (tournament.Status is "InProgress" or "Finished" || daysUntilStart <= 0)
            reason = "Giải đấu đã bắt đầu hoặc đã kết thúc, không thể rút đội.";

        var refundPercent = reason is not null
            ? 0m
            : daysUntilStart >= FullRefundDaysBeforeStart
                ? 100m
                : daysUntilStart >= HalfRefundDaysBeforeStart ? 50m : 0m;
        var refundAmount = Math.Round(paidAmount * refundPercent / 100m, 0, MidpointRounding.AwayFromZero);
        var voucherNotRefunded = team.UserVoucherId is not null && paidAmount == 0m && team.DiscountAmount > 0m;

        return new TournamentTeamCancelQuoteDto(
            tournament.Id,
            team.Id,
            team.TeamName,
            team.Status,
            reason is null,
            reason,
            tournament.EntryFee,
            paidAmount,
            team.DiscountAmount,
            team.UserVoucher?.Promotion?.PromoCode,
            refundPercent,
            refundAmount,
            paidAmount - refundAmount,
            daysUntilStart,
            FullRefundDaysBeforeStart,
            HalfRefundDaysBeforeStart,
            voucherNotRefunded);
    }

    private async Task NotifyTournamentTeamCancelledAsync(
        Tournament tournament, TournamentTeam team, TournamentTeamCancelQuoteDto quote)
    {
        if (notificationService is null) return;
        var captainId = team.Athletes.FirstOrDefault(a => a.IsCaptain)?.UserId;
        if (captainId is null) return;

        var vn = CultureInfo.GetCultureInfo("vi-VN");
        try
        {
            if (quote.RefundAmount > 0)
            {
                await notificationService.SendToUserAsync(
                    captainId.Value,
                    "TOURNAMENT_REFUND_COMPLETED",
                    new Dictionary<string, string>
                    {
                        ["TeamName"] = team.TeamName,
                        ["TournamentName"] = tournament.Name,
                        ["RefundAmount"] = quote.RefundAmount.ToString("N0", vn),
                        ["PenaltyAmount"] = quote.PenaltyAmount.ToString("N0", vn)
                    });
            }
            else
            {
                await notificationService.SendToUserAsync(
                    captainId.Value,
                    "TOURNAMENT_TEAM_CANCELLED",
                    new Dictionary<string, string>
                    {
                        ["TeamName"] = team.TeamName,
                        ["TournamentName"] = tournament.Name,
                        ["PaidAmount"] = quote.PaidAmount.ToString("N0", vn)
                    });
            }
        }
        catch
        {
            // Thông báo lỗi không được làm hỏng việc rút đội đã commit.
        }
    }

    // Mục 3.4: uy tín < 60 bị khóa quyền đăng ký giải (áp dụng cho mọi vận động viên trong đội).
    private static void EnsureEligibleAthlete(User member)
    {
        if (!member.IsActive || member.PlayerProfile is null)
            throw new ValidationException([$"'{member.FullName}' ({member.PhoneNumber}) không phải tài khoản người chơi đang hoạt động."]);
        if (member.PlayerProfile.ReputationScore < MinReputationToRegister)
            throw new ValidationException([$"Vận động viên '{member.FullName}' có điểm uy tín dưới {MinReputationToRegister}, không thể đăng ký giải đấu."]);
    }

    private async Task<TournamentDetailDto> ToPaymentAwareDetailDtoAsync(Tournament tournament)
    {
        var detail = ToDetailDto(tournament);
        if (tournament.EntryFee <= 0) return detail;
        var teams = new List<TournamentTeamDto>();
        foreach (var team in detail.Teams)
        {
            // Legacy registrations were approved before payment. Present approval
            // from the recorded payment without modifying historical rows on a GET.
            var paidByVoucher = team.UserVoucherId is not null && team.DiscountAmount >= tournament.EntryFee;
            var needsPaymentLookup = (team.Status == "Approved" && !paidByVoucher) || team.Status == "Registered";
            var payment = needsPaymentLookup
                ? await uow.Payments.GetLatestPaymentForTournamentTeamAsync(team.Id)
                : null;
            DateTime? holdExpiresAt = team.Status == TournamentHoldPolicy.ExpiredStatus
                ? null
                : payment?.Status == Domain.Enums.PaymentStatus.Pending
                    ? TournamentHoldPolicy.LinkExpiresAt(payment.CreatedAt)
                    : TournamentHoldPolicy.HoldExpiresAt(team.RegistrationDate);
            var withHold = team with { HoldExpiresAt = holdExpiresAt };
            teams.Add(team.Status == "Approved" && !paidByVoucher && payment?.Status != Domain.Enums.PaymentStatus.Confirmed
                ? withHold with { Status = "Registered", SeedNumber = null }
                : withHold);
        }
        return detail with { Teams = teams };
    }

    private static TournamentDto ToDto(Tournament t) => new(
        t.Id,
        t.FacilityId,
        t.Facility?.Name ?? string.Empty,
        t.SportId,
        t.Sport?.SportName ?? string.Empty,
        t.Name,
        t.TournamentType,
        t.RegistrationDeadline,
        t.StartDate,
        t.EndDate,
        t.MaxTeams,
        t.Teams.Count(team => team.Status != "Disqualified" && team.Status != WithdrawnStatus && team.Status != TournamentHoldPolicy.ExpiredStatus),
        t.EntryFee,
        t.PrizeDescription,
        t.Status,
        t.CreatedAt
    );

    private static TournamentDetailDto ToDetailDto(Tournament t) => new(
        t.Id,
        t.FacilityId,
        t.Facility?.Name ?? string.Empty,
        t.Facility?.Address ?? string.Empty,
        t.SportId,
        t.Sport?.SportName ?? string.Empty,
        t.Name,
        t.TournamentType,
        t.RegistrationDeadline,
        t.StartDate,
        t.EndDate,
        t.MaxTeams,
        t.Teams.Count(team => team.Status != "Disqualified" && team.Status != WithdrawnStatus && team.Status != TournamentHoldPolicy.ExpiredStatus),
        t.EntryFee,
        t.PrizeDescription,
        t.Status,
        t.CreatedAt,
        t.Teams
            .OrderBy(team => team.SeedNumber ?? int.MaxValue)
            .ThenBy(team => team.RegistrationDate)
            .Select(ToTeamDto)
            .ToList(),
        t.Matches
            .OrderBy(m => m.RoundNumber)
            .ThenBy(m => m.MatchOrder)
            .Select(m => new TournamentMatchDto(
                m.Id,
                m.RoundNumber,
                m.MatchOrder,
                m.CourtId,
                m.Court?.CourtName,
                m.ScheduledStartTime,
                m.Team1Id,
                m.Team1?.TeamName,
                m.Team2Id,
                m.Team2?.TeamName,
                m.WinnerTeamId,
                m.ScoreSummary,
                m.Status))
            .ToList()
    );

    private static TournamentTeamDto ToTeamDto(TournamentTeam team) => new(
        team.Id,
        team.TournamentId,
        team.TeamName,
        team.SeedNumber,
        team.Status,
        team.RegistrationDate,
        team.Athletes
            .OrderByDescending(a => a.IsCaptain)
            .ThenBy(a => a.Id)
            .Select(a => new TournamentAthleteDto(
                a.Id,
                a.UserId,
                a.User?.FullName ?? string.Empty,
                a.User?.PhoneNumber ?? string.Empty,
                a.IsCaptain,
                a.User?.PlayerProfile?.NumericSkillRating,
                a.User?.PlayerProfile?.SkillLevel))
            .ToList(),
        team.DiscountAmount,
        team.UserVoucherId
    );
}
