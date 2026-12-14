using System.Data;
using System.Globalization;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class TournamentPaymentService(
    IUnitOfWork uow,
    IVnPayGateway gateway,
    IPromotionService? promotions = null,
    ITournamentHoldService? holds = null) : ITournamentPaymentService
{
    /// <summary>
    /// Giao dịch chờ quá lâu (link VNPay hết hạn sau 15 phút, IPN trễ tối đa vài giờ) được coi là bỏ dở,
    /// cho phép đội trưởng tạo thanh toán mới thay vì bị kẹt vĩnh viễn.
    /// </summary>
    public static readonly TimeSpan AbandonedPendingAfter = TimeSpan.FromHours(24);

    public async Task<TournamentVnPayPaymentLinkResponse> CreateVnPayPaymentAsync(
        int tournamentId, int teamId, int userId, string clientIp,
        CancellationToken cancellationToken = default, int? userVoucherId = null)
    {
        // Đội chờ thanh toán quá 10 phút giữ chỗ sẽ bị tự động hủy trước khi tạo giao dịch mới.
        if (holds is not null)
            await holds.ExpireOverdueAsync(tournamentId, cancellationToken);

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var (tournament, team) = await GetOwnedTeamAsync(tournamentId, teamId, userId);
            var now = DateTime.UtcNow;
            if (tournament.EntryFee <= 0)
                throw new ConflictException("Giải đấu miễn lệ phí, đội không cần thanh toán.");
            if (tournament.Matches.Count > 0 && !tournament.Matches.Any(m => m.Team1Id == team.Id || m.Team2Id == team.Id))
                throw new ConflictException("Nhánh đấu đã được chốt và đội không có trong nhánh. Không thể tạo thanh toán mới.");
            if (tournament.Status is not ("OpenReg" or "DrawCompleted" or "InProgress") || team.Status is "Disqualified" or "Withdrawn" or TournamentHoldPolicy.ExpiredStatus)
                throw new ConflictException("Giải đấu hoặc đội không còn đủ điều kiện thanh toán lệ phí.");

            var latest = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(teamId);
            if (latest?.Status == PaymentStatus.Confirmed)
                throw new ConflictException("Đội đã thanh toán lệ phí giải đấu.");
            if (latest?.Status == PaymentStatus.Pending && latest.CreatedAt + AbandonedPendingAfter <= now)
            {
                // Link đã hết hạn từ lâu và không có IPN: đánh dấu thất bại để IPN muộn (nếu có) bị từ chối "02".
                latest.Status = PaymentStatus.Failed;
                latest.ProcessedAt = now;
                latest = null;
            }
            if (latest?.Status == PaymentStatus.Pending)
            {
                var expiry = GetExpiry(latest.CreatedAt, tournament.RegistrationDeadline);
                if (expiry <= now || string.IsNullOrWhiteSpace(latest.PaymentUrl) || latest.PaymentMethod.MethodCode != "VNPAY")
                    throw new ConflictException("Giao dịch trước đang chờ đối soát. Vui lòng kiểm tra trạng thái trước khi thanh toán lại.");
                await uow.CommitTransactionAsync();
                return new(team.Id, tournament.Id, team.TeamName, latest.Amount, latest.ReferenceCode!, latest.PaymentUrl, expiry);
            }
            if (team.Status == "Registered" &&
                TournamentHoldPolicy.HoldExpiresAt(team.RegistrationDate) <= now)
                throw new ConflictException("Đã hết 10 phút giữ chỗ thanh toán. Vui lòng đăng ký lại đội nếu giải còn nhận đội.");

            if (team.UserVoucherId is null || team.UserVoucherId != userVoucherId)
            {
                if (team.UserVoucherId is not null)
                    await uow.Promotions.ReleaseVoucherForTournamentTeamAsync(team);

                if (promotions is null && userVoucherId is not null)
                    throw new ConflictException("Chức năng voucher hiện không khả dụng.");
                var discount = promotions is null
                    ? null
                    : await promotions.ApplyBestVoucherToAmountAsync(
                        tournament.EntryFee, userId, userVoucherId);
                team.UserVoucherId = discount?.UserVoucherId;
                team.DiscountAmount = discount?.DiscountAmount ?? 0m;
                if (team.UserVoucherId is int selectedVoucherId)
                    team.UserVoucher = await uow.Promotions.GetUserVoucherAsync(selectedVoucherId, userId);
            }

            var payableAmount = Math.Max(0m, tournament.EntryFee - team.DiscountAmount);
            if (payableAmount == 0m)
            {
                team.Status = "Approved";
                await uow.SaveChangesAsync(cancellationToken);
                await uow.CommitTransactionAsync();
                return new(team.Id, tournament.Id, team.TeamName, 0m, string.Empty, null, now, PaidByVoucher: true);
            }

            if (team.Status == "Approved")
                team.Status = "Registered";

            var amount = ToMinorUnits(payableAmount);
            var method = await uow.Payments.GetMethodByCodeAsync("VNPAY")
                ?? throw new ValidationException(["Phương thức thanh toán VNPay chưa được kích hoạt."]);
            var reference = $"TN{Guid.NewGuid():N}"[..26];
            var expiresAt = GetExpiry(now, tournament.RegistrationDeadline);
            var url = gateway.CreatePaymentUrl(reference, amount, $"Thanh toan giai dau {tournament.Id} doi {team.Id}", clientIp, now, expiresAt);
            await uow.Payments.AddAsync(new PaymentTransaction
            {
                TournamentTeamId = team.Id, PaymentMethodId = method.Id, Amount = payableAmount,
                ReferenceCode = reference, PaymentUrl = url, CreatedAt = now,
                Status = PaymentStatus.Pending, TransactionType = PaymentTransactionType.Payment
            });
            await uow.SaveChangesAsync(cancellationToken);
            await uow.CommitTransactionAsync();
            return new(team.Id, tournament.Id, team.TeamName, payableAmount, reference, url, expiresAt);
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<TournamentFeePaymentResponse?> GetPaymentStatusAsync(
        int tournamentId, int teamId, int userId, CancellationToken cancellationToken = default)
    {
        var (tournament, team) = await GetOwnedTeamAsync(tournamentId, teamId, userId);
        var payment = await uow.Payments.GetLatestPaymentForTournamentTeamAsync(teamId);
        var coveredByVoucher = team.UserVoucherId is not null && team.DiscountAmount >= tournament.EntryFee;
        var teamStatus = team.Status == "Approved" && tournament.EntryFee > 0 &&
                         payment?.Status != PaymentStatus.Confirmed && !coveredByVoucher
            ? "Registered" : team.Status;
        if (payment is null)
            return coveredByVoucher
                ? new(0, tournament.Id, tournament.Name, team.Id, team.TeamName, teamStatus, 0m,
                    "VOUCHER", PaymentStatus.Confirmed.ToString(), null, null, DateTime.UtcNow, DateTime.UtcNow,
                    PaidByVoucher: true)
                : null;

        return new(payment.Id, tournament.Id, tournament.Name, team.Id, team.TeamName,
            teamStatus, payment.Amount, payment.PaymentMethod.MethodCode, payment.Status.ToString(),
            payment.ReferenceCode, payment.PaymentUrl, payment.CreatedAt, payment.ProcessedAt);
    }

    public async Task<VnPayIpnResponse> ProcessVnPayIpnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        if (!gateway.IsValidSignature(parameters))
            return new("97", "Invalid signature");
        if (!parameters.TryGetValue("vnp_TxnRef", out var reference) ||
            !parameters.TryGetValue("vnp_Amount", out var rawAmount) ||
            !parameters.TryGetValue("vnp_ResponseCode", out var responseCode) ||
            !parameters.TryGetValue("vnp_TransactionStatus", out var status))
            return new("99", "Missing required parameters");

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var payment = await uow.Payments.GetByReferenceCodeAsync(reference);
            if (!IsTournamentPayment(payment))
                return await CompleteAsync("01", "Order not found");
            if (!long.TryParse(rawAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount != ToMinorUnits(payment!.Amount))
                return await CompleteAsync("04", "Invalid amount");
            if (payment.Status == PaymentStatus.Confirmed)
                return await CompleteAsync("00", "Already confirmed");
            // Chuẩn VNPay: giao dịch không còn chờ (đã thất bại/hết hạn) thì không cập nhật lại → chống ghi nhận trùng.
            if (payment.Status != PaymentStatus.Pending)
                return await CompleteAsync("02", "Order already confirmed");
            if (responseCode == "00" && status == "00")
            {
                if (!parameters.TryGetValue("vnp_TransactionNo", out var transactionNo) || string.IsNullOrWhiteSpace(transactionNo) ||
                    !parameters.TryGetValue("vnp_PayDate", out var payDate) ||
                    !DateTime.TryParseExact(payDate, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var localDate))
                    return await CompleteAsync("04", "Invalid transaction data");
                payment.Status = PaymentStatus.Confirmed;
                payment.ProviderTransactionId = transactionNo;
                payment.ProviderTransactionDate = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified),
                    TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));
                // Never reinstate a disqualified team, even when a delayed payment settles.
                if (payment.TournamentTeam!.Status == "Registered")
                    payment.TournamentTeam.Status = "Approved";
            }
            else
                payment.Status = PaymentStatus.Failed;
            payment.ProcessedAt = DateTime.UtcNow;
            await uow.SaveChangesAsync(cancellationToken);
            return await CompleteAsync("00", "Acknowledged");
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        async Task<VnPayIpnResponse> CompleteAsync(string code, string message)
        {
            await uow.CommitTransactionAsync();
            return new(code, message);
        }
    }

    public async Task<TournamentVnPayReturnResult> ValidateVnPayReturnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)
    {
        if (!gateway.IsValidSignature(parameters) || !parameters.TryGetValue("vnp_TxnRef", out var reference) ||
            !parameters.TryGetValue("vnp_Amount", out var rawAmount) ||
            !long.TryParse(rawAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return new(false, false, null, null);
        var payment = await uow.Payments.GetByReferenceCodeAsync(reference);
        if (!IsTournamentPayment(payment) || amount != ToMinorUnits(payment!.Amount))
            return new(false, false, null, null);
        return new(true, parameters.GetValueOrDefault("vnp_ResponseCode") == "00" && parameters.GetValueOrDefault("vnp_TransactionStatus") == "00",
            payment.TournamentTeam!.TournamentId, payment.TournamentTeamId);
    }

    private async Task<(Tournament Tournament, TournamentTeam Team)> GetOwnedTeamAsync(int tournamentId, int teamId, int userId)
    {
        var tournament = await uow.Tournaments.GetByIdWithDetailsAsync(tournamentId)
            ?? throw new NotFoundException("Giải đấu", tournamentId);
        var team = tournament.Teams.FirstOrDefault(t => t.Id == teamId)
            ?? throw new NotFoundException("Đội thi đấu", teamId);
        if (!team.Athletes.Any(a => a.UserId == userId && a.IsCaptain))
            throw new ForbiddenException("Chỉ đội trưởng được thanh toán và xem giao dịch của đội.");
        return (tournament, team);
    }

    private static bool IsTournamentPayment(PaymentTransaction? payment) =>
        payment is { TournamentTeamId: not null, TournamentTeam: not null, BookingId: null, SocialParticipantId: null,
            TransactionType: PaymentTransactionType.Payment } && payment.PaymentMethod.MethodCode == "VNPAY";

    private static DateTime GetExpiry(DateTime createdAt, DateTime deadline) =>
        // Preserve the expiry of links issued before registration closed.
        // Registered teams can start a new 15-minute payment after that deadline.
        createdAt < deadline && deadline < createdAt.AddMinutes(15) ? deadline : createdAt.AddMinutes(15);

    private static long ToMinorUnits(decimal amount)
    {
        var units = amount * 100m;
        if (amount <= 0 || units != decimal.Truncate(units) || units > long.MaxValue)
            throw new ValidationException(["Lệ phí giải đấu không hợp lệ để thanh toán VNPay."]);
        return decimal.ToInt64(units);
    }
}
