using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Auth;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.DTOs.Social;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.BackgroundJobs;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

/// <summary>Quy tắc nghiệp vụ phân hệ Tài khoản, Social, Giải đấu, AI Rating, CRM theo đặc tả.</summary>
public sealed class AccountSocialTournamentRulesTests
{
    // ── Đầu vào chung ──────────────────────────────────────────────
    [Theory]
    [InlineData("0912345678", true)]
    [InlineData("+84912345678", true)]
    [InlineData("091 234 5678", true)]
    [InlineData("0212345678", false)]
    [InlineData("091234567", false)]
    [InlineData("abc", false)]
    public void Vietnam_phone_rule(string raw, bool valid)
        => Assert.Equal(valid, InputRules.IsVietnamPhone(InputRules.NormalizePhone(raw)));

    [Theory]
    [InlineData("Test@1234", true)]
    [InlineData("abcdefgh", false)]
    [InlineData("Ab1", false)]
    [InlineData("ABCDEFG1", false)]
    public void Password_strength_rule(string password, bool valid)
    {
        var errors = new List<string>();
        InputRules.ValidateNewPassword(password, errors);
        Assert.Equal(valid, errors.Count == 0);
    }

    // ── AI Skill Rating ────────────────────────────────────────────
    [Fact]
    public void Large_margin_changes_rating_more_than_close_win()
    {
        var blowout = SkillRatingPolicy.MarginMultiplier([(11, 1), (11, 2)], team1Won: true);
        var close = SkillRatingPolicy.MarginMultiplier([(11, 9), (12, 10)], team1Won: true);
        Assert.True(blowout > close);
        Assert.True(SkillRatingPolicy.Calculate(3m, 3m, true, blowout) > SkillRatingPolicy.Calculate(3m, 3m, true, close));
        Assert.True(SkillRatingPolicy.Calculate(3m, 3m, false, blowout) < SkillRatingPolicy.Calculate(3m, 3m, false, close));
    }

    [Fact]
    public void Abnormal_scores_are_flagged_and_normal_scores_are_not()
    {
        Assert.Null(SkillRatingPolicy.DetectAnomaly([(21, 15), (18, 21), (21, 19)], team1Won: true));
        Assert.NotNull(SkillRatingPolicy.DetectAnomaly([(21, 15)], team1Won: true));
        Assert.NotNull(SkillRatingPolicy.DetectAnomaly([(21, 15), (3, 0)], team1Won: true));
        Assert.NotNull(SkillRatingPolicy.DetectAnomaly([(21, 15), (21, 10)], team1Won: false));
    }

    // ── CRM sinh nhật ──────────────────────────────────────────────
    [Fact]
    public void Birthday_in_current_week_including_year_boundary_and_leap_day()
    {
        var wednesday = new DateOnly(2026, 12, 9);
        Assert.True(BirthdayVoucherJob.IsBirthdayInWeek(new DateOnly(1990, 12, 7), wednesday));
        Assert.True(BirthdayVoucherJob.IsBirthdayInWeek(new DateOnly(1990, 12, 13), wednesday));
        Assert.False(BirthdayVoucherJob.IsBirthdayInWeek(new DateOnly(1990, 12, 14), wednesday));
        // Tuần 29/12/2025 – 04/01/2026 vắt qua năm mới.
        Assert.True(BirthdayVoucherJob.IsBirthdayInWeek(new DateOnly(2000, 1, 2), new DateOnly(2025, 12, 30)));
        Assert.Equal(new DateOnly(2027, 2, 28), BirthdayVoucherJob.BirthdayInYear(new DateOnly(2000, 2, 29), 2027));
    }

    // ── Social ─────────────────────────────────────────────────────
    [Fact]
    public void Ticket_code_round_trips()
    {
        Assert.Equal("SOC-000123", SocialTicketPolicy.TicketCode(123));
        Assert.Equal(123, SocialTicketPolicy.ParseTicketCode("soc-000123"));
        Assert.Null(SocialTicketPolicy.ParseTicketCode("SOC-abc"));
    }

    [Fact]
    public async Task Social_vnpay_hold_automatically_applies_best_eligible_voucher()
    {
        using var db = CreateDb();
        var role = new Role { Id = 1, RoleCode = "PLAYER", RoleName = "Người chơi" };
        var player = new User
        {
            Id = 5,
            FullName = "Player",
            PhoneNumber = "0912345678",
            PasswordHash = "x",
            IsActive = true,
            PlayerProfile = new PlayerProfile { UserId = 5, ReputationScore = 100 },
            UserRole = new UserRole { UserId = 5, Role = role }
        };
        var staff = new User { Id = 7, FullName = "Staff", PhoneNumber = "0900000007", PasswordHash = "x" };
        var facility = new Facility { Id = 1, Name = "Cơ sở", Address = "Địa chỉ", Hotline = "0900000001" };
        var sport = new Sport { Id = 1, SportCode = "BAD", SportName = "Cầu lông" };
        var promotion = new Promotion
        {
            Id = 1,
            PromoCode = "FLAT20K",
            Title = "Giảm 20.000đ",
            DiscountType = "FixedAmount",
            DiscountValue = 20_000m,
            MinOrderAmount = 0,
            UsageLimitPerUser = 1,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            IsActive = true
        };
        db.AddRange(role, player, staff, facility, sport,
            new PaymentMethod { Id = 1, MethodCode = "VNPAY", MethodName = "VNPay" },
            new PaymentMethod { Id = 2, MethodCode = "QR_TRANSFER", MethodName = "Chuyển khoản" },
            new PaymentMethod { Id = 3, MethodCode = "MOCK_ONLINE", MethodName = "Thanh toán giả lập" },
            new SocialSession
            {
                Id = 1,
                FacilityId = facility.Id,
                SportId = sport.Id,
                CreatedByStaffId = staff.Id,
                Title = "Social",
                PlayDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                StartTime = new TimeOnly(18, 0),
                EndTime = new TimeOnly(20, 0),
                MaxParticipants = 8,
                FeePerSlot = 50_000m,
                Status = "Published"
            },
            promotion,
            new UserVoucher { Id = 11, UserId = player.Id, PromotionId = promotion.Id, Promotion = promotion });
        await db.SaveChangesAsync();

        var uow = new UnitOfWork(db);
        var service = new SocialTicketService(
            uow,
            new SocialTicketRepository(db),
            promotions: new PromotionService(uow));
        var onlineMethods = await service.PaymentMethodsAsync();
        Assert.Equal(["VNPAY"], onlineMethods.Select(method => method.MethodCode));
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.ReserveAsync(1, player.Id, new ReserveSocialTicketDto(2)));

        var ticket = await service.ReserveAsync(1, player.Id, new ReserveSocialTicketDto(1));

        Assert.Equal("PendingPayment", ticket.Status);
        Assert.Equal(20_000m, ticket.DiscountAmount);
        Assert.Equal("FLAT20K", ticket.PromoCode);
        Assert.Equal(30_000m, ticket.AmountDue);
        Assert.Equal(30_000m, (await db.PaymentTransactions.SingleAsync()).Amount);
        Assert.True((await db.UserVouchers.SingleAsync()).IsUsed);
    }

    [Fact]
    public void Late_cancellation_is_allowed_with_penalty_and_no_refund()
    {
        var now = DateTime.UtcNow;
        var startsInThreeHoursVn = now.AddHours(7).AddHours(3);
        var session = new SocialSession
        {
            Status = "Published",
            PlayDate = DateOnly.FromDateTime(startsInThreeHoursVn),
            StartTime = TimeOnly.FromDateTime(startsInThreeHoursVn),
            EndTime = TimeOnly.FromDateTime(startsInThreeHoursVn).AddMinutes(1)
        };
        var ticket = new SocialParticipant { Status = "Confirmed", PaidAmount = 50000, Session = session };
        var payment = new PaymentTransaction { Status = PaymentStatus.Confirmed, Amount = 50000 };

        var quote = SocialTicketService.Quote(ticket, payment, now);

        Assert.True(quote.CanCancel);
        Assert.True(quote.IsLateCancellation);
        Assert.Equal((decimal?)0m, quote.RefundAmount);
        Assert.Equal(10, quote.ReputationPenalty);
    }

    [Fact]
    public void Early_cancellation_refunds_full_amount()
    {
        var now = DateTime.UtcNow;
        var startsInTwoDaysVn = now.AddHours(7).AddDays(2);
        var session = new SocialSession
        {
            Status = "Published",
            PlayDate = DateOnly.FromDateTime(startsInTwoDaysVn),
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(20, 0)
        };
        var ticket = new SocialParticipant { Status = "Confirmed", PaidAmount = 50000, Session = session };
        var payment = new PaymentTransaction { Status = PaymentStatus.Confirmed, Amount = 50000 };

        var quote = SocialTicketService.Quote(ticket, payment, now);

        Assert.True(quote.CanCancel);
        Assert.False(quote.IsLateCancellation);
        Assert.Equal((decimal?)50000m, quote.RefundAmount);
    }

    // ── Đăng ký tài khoản ──────────────────────────────────────────
    [Fact]
    public async Task Register_duplicate_phone_returns_bad_request_and_creates_default_profile()
    {
        using var db = CreateDb();
        db.Roles.Add(new Role { Id = 3, RoleCode = "PLAYER", RoleName = "Player" });
        await db.SaveChangesAsync();
        using var uow = new UnitOfWork(db);
        var service = new AuthService(uow, new FakeJwt(), new FakeHasher(), new FakeOtp(), new FakeSender(),
            NullLogger<AuthService>.Instance);

        var created = await service.RegisterAsync(new RegisterRequest("Nguyen Van A", "0912345678", "Test@1234", "Test@1234"));
        var profile = await db.PlayerProfiles.SingleAsync(p => p.UserId == created.UserId);
        Assert.Equal(100, profile.ReputationScore);
        Assert.Equal(2.00m, profile.NumericSkillRating);
        Assert.Equal("Beginner", profile.SkillLevel);
        Assert.Equal("Bronze", profile.CurrentTier);

        var duplicate = await Assert.ThrowsAsync<DomainException>(() =>
            service.RegisterAsync(new RegisterRequest("Nguyen Van B", "+84912345678", "Test@1234", "Test@1234")));
        Assert.IsNotType<ConflictException>(duplicate);
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.RegisterAsync(new RegisterRequest("Nguyen Van C", "0912345679", "weak", "weak")));
    }

    [Fact]
    public async Task Demo_account_is_not_created_when_disabled()
    {
        using var db = CreateDb();
        db.Roles.Add(new Role { Id = 1, RoleCode = "ADMIN", RoleName = "Admin" });
        await db.SaveChangesAsync();
        using var uow = new UnitOfWork(db);
        var service = new AuthService(uow, new FakeJwt(), new FakeHasher(), new FakeOtp(), new FakeSender(),
            NullLogger<AuthService>.Instance, null, new AuthOptions { EnableDemoAccounts = false });

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.LoginAsync(new LoginRequest("0900000000", "Admin@123")));
        Assert.Empty(db.Users);
    }

    // ── Phân quyền nhân viên ───────────────────────────────────────
    [Fact]
    public async Task Permission_override_on_non_staff_account_is_bad_request()
    {
        using var db = CreateDb();
        db.Users.Add(new User
        {
            Id = 5, FullName = "Player", PhoneNumber = "0912345678", IsActive = true,
            UserRole = new UserRole { Role = new Role { Id = 3, RoleCode = "PLAYER", RoleName = "Player" } },
            PlayerProfile = new PlayerProfile()
        });
        await db.SaveChangesAsync();
        using var uow = new UnitOfWork(db);
        var service = new StaffPermissionService(uow);

        var error = await Assert.ThrowsAsync<DomainException>(() =>
            service.UpdateOverrideAsync(5, new(1, true), 1));
        Assert.IsNotType<NotFoundException>(error);
    }

    // ── Giải đấu ───────────────────────────────────────────────────
    [Theory]
    [InlineData(0, "OpenReg")]      // hạn đăng ký trùng ngày khai mạc
    [InlineData(3, "OpenReg")]      // hạn đăng ký sau ngày khai mạc
    [InlineData(-6, "Finished")]    // trạng thái khởi tạo không hợp lệ
    public async Task Create_tournament_validates_dates_and_initial_status(int deadlineOffsetFromStart, string status)
    {
        using var db = await CreateTournamentDbAsync();
        using var uow = new UnitOfWork(db);
        var service = new TournamentService(uow);
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10));

        await Assert.ThrowsAsync<ValidationException>(() => service.CreateTournamentAsync(new CreateTournamentRequest(
            1, 1, "Giải thử nghiệm", "SingleElimination",
            start.AddDays(deadlineOffsetFromStart).ToDateTime(new TimeOnly(12, 0)),
            start, start.AddDays(1), 8, 100000m, null, status), 1, true));
    }

    [Fact]
    public async Task Team_member_must_be_an_existing_player_account()
    {
        using var db = await CreateTournamentDbAsync();
        using var uow = new UnitOfWork(db);
        var service = new TournamentService(uow);

        await Assert.ThrowsAsync<NotFoundException>(() => service.RegisterTeamAsync(
            1, new RegisterTournamentTeamRequest("Team A", ["0987654321"]), 5));
        Assert.Equal(1, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Free_tournament_does_not_create_vnpay_payment()
    {
        using var db = await CreateTournamentDbAsync();
        var tournament = await db.Tournaments.SingleAsync();
        tournament.EntryFee = 0;
        db.TournamentTeams.Add(new TournamentTeam
        {
            Id = 1, TournamentId = 1, TeamName = "Team", Status = "Approved",
            Athletes = [new TournamentAthlete { UserId = 5, IsCaptain = true }]
        });
        await db.SaveChangesAsync();
        using var uow = new UnitOfWork(db);
        var service = new TournamentPaymentService(uow, new Gateway());

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateVnPayPaymentAsync(1, 1, 5, "127.0.0.1"));
        Assert.Empty(db.PaymentTransactions);
    }

    [Fact]
    public async Task Abandoned_pending_payment_older_than_a_day_can_be_replaced_and_late_ipn_is_rejected()
    {
        using var db = await CreateTournamentDbAsync();
        db.TournamentTeams.Add(new TournamentTeam
        {
            Id = 1, TournamentId = 1, TeamName = "Team", Status = "Registered",
            Athletes = [new TournamentAthlete { UserId = 5, IsCaptain = true }]
        });
        db.PaymentMethods.Add(new PaymentMethod { MethodCode = "VNPAY", MethodName = "VNPay", IsActive = true });
        await db.SaveChangesAsync();
        using var uow = new UnitOfWork(db);
        var service = new TournamentPaymentService(uow, new Gateway());
        var first = await service.CreateVnPayPaymentAsync(1, 1, 5, "127.0.0.1");
        (await db.PaymentTransactions.SingleAsync()).CreatedAt = DateTime.UtcNow.AddDays(-2);
        await db.SaveChangesAsync();

        var second = await service.CreateVnPayPaymentAsync(1, 1, 5, "127.0.0.1");

        Assert.NotEqual(first.ReferenceCode, second.ReferenceCode);
        var lateIpn = await service.ProcessVnPayIpnAsync(new Dictionary<string, string>
        {
            ["vnp_TxnRef"] = first.ReferenceCode, ["vnp_Amount"] = "10000000", ["vnp_ResponseCode"] = "00",
            ["vnp_TransactionStatus"] = "00", ["vnp_TransactionNo"] = "1", ["vnp_PayDate"] = "20261109120000"
        });
        Assert.Equal("02", lateIpn.RspCode);
        Assert.Equal("Registered", (await db.TournamentTeams.SingleAsync()).Status);
    }

    // ── Hạ tầng test ───────────────────────────────────────────────
    private static SportHubDbContext CreateDb() => new(new DbContextOptionsBuilder<SportHubDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

    private static async Task<SportHubDbContext> CreateTournamentDbAsync()
    {
        var db = CreateDb();
        var facility = new Facility { Id = 1, Name = "Cơ sở 1", IsActive = true };
        var sport = new Sport { Id = 1, SportCode = "BAD", SportName = "Cầu lông", IsActive = true };
        var captain = new User
        {
            Id = 5, FullName = "Captain", PhoneNumber = "0912345678", IsActive = true,
            PlayerProfile = new PlayerProfile { UserId = 5, ReputationScore = 100 }
        };
        db.AddRange(facility, sport, captain, new Tournament
        {
            Id = 1, Name = "Cup", Status = "OpenReg", TournamentType = "SingleElimination", MaxTeams = 8,
            EntryFee = 100000m, RegistrationDeadline = DateTime.UtcNow.AddDays(3),
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
            Facility = facility, Sport = sport, CreatedByStaff = captain
        });
        await db.SaveChangesAsync();
        return db;
    }

    private sealed class FakeJwt : IJwtTokenProvider
    {
        public (string AccessToken, DateTime ExpiresAt) GenerateToken(User user, string role, int? facilityId = null)
            => ("token", DateTime.UtcNow.AddHours(1));
        public System.Security.Claims.ClaimsPrincipal? ValidateToken(string token) => null;
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(string password) => "h:" + password;
        public bool Verify(string password, string passwordHash) => passwordHash == "h:" + password;
        public bool NeedsRehash(string passwordHash) => false;
    }

    private sealed class FakeOtp : IOtpHasher
    {
        public string GenerateOtp() => "123456";
        public string Hash(string otp, int userId) => otp + userId;
        public bool Verify(string otp, int userId, string otpHash) => otpHash == otp + userId;
    }

    private sealed class FakeSender : IPasswordResetOtpSender
    {
        public Task SendAsync(string phoneNumber, string otp, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class Gateway : IVnPayGateway
    {
        public string CreatePaymentUrl(string transactionReference, long amount, string orderInfo, string clientIp, DateTime createdAt, DateTime expiresAt)
            => "https://example.com/" + transactionReference;
        public bool IsValidSignature(IReadOnlyDictionary<string, string> parameters) => true;
        public Task<VnPayRefundResult> RefundAsync(VnPayRefundRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
