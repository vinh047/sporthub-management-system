using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Notifications;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Infrastructure.Data;

namespace SportHub.Infrastructure.Persistence.Seed;

public static class DataSeeder
{
    public const string AdminPhone = "0900000000";
    public const string AdminPassword = "Admin@123";
    public const string StaffPhone = "0900000001";
    public const string StaffPassword = "Staff@123";
    public const string PlayerPassword = "Test@1234";

    private static readonly (string Name, string Phone, int Reputation, decimal Skill, string Level, int Points, string Tier)[] PlayerSeeds =
    [
        ("Pham Minh Dung", "0922222201", 100, 3.50m, "Advanced", 250, "Bronze"),
        ("Hoang Thi Lan", "0922222202", 95, 2.10m, "Beginner", 50, "Bronze"),
        ("Vu Duc Khai", "0922222203", 100, 4.20m, "Advanced", 800, "Silver"),
        ("Ngo Thi Mai", "0922222204", 80, 2.50m, "Intermediate", 30, "Bronze"),
        ("Dinh Van Nam", "0922222205", 100, 3.80m, "Advanced", 410, "Bronze"),
        ("Bui Thi Oanh", "0922222206", 60, 2.00m, "Beginner", 10, "Bronze"),
        ("Nguyen Gia Bao", "0930000001", 100, 3.10m, "Intermediate", 120, "Bronze"),
        ("Tran Ngoc Anh", "0930000002", 92, 2.80m, "Intermediate", 85, "Bronze"),
        ("Le Quoc Huy", "0930000003", 100, 4.60m, "Pro", 1250, "Silver"),
        ("Pham Thuy Linh", "0930000004", 98, 3.40m, "Intermediate", 340, "Bronze"),
        ("Vo Minh Khang", "0930000005", 75, 2.20m, "Beginner", 40, "Bronze"),
        ("Bui Khanh Vy", "0930000006", 100, 3.90m, "Advanced", 620, "Silver"),
        ("Dang Tuan Kiet", "0930000007", 88, 3.00m, "Intermediate", 160, "Bronze"),
        ("Hoang My Duyen", "0930000008", 100, 4.10m, "Advanced", 910, "Silver"),
        ("Do Thanh Phuc", "0930000009", 55, 1.80m, "Beginner", 0, "Bronze"),
        ("Nguyen Bao Tram", "0930000010", 97, 3.30m, "Intermediate", 275, "Bronze"),
        ("Pham Duc Thinh", "0930000011", 100, 4.80m, "Pro", 1640, "Gold"),
        ("Truong Nhu Quynh", "0930000012", 82, 2.60m, "Intermediate", 65, "Bronze"),
        ("Mai Hoang Long", "0930000013", 100, 3.70m, "Advanced", 530, "Silver"),
        ("Ly Tuong Vi", "0930000014", 93, 3.20m, "Intermediate", 215, "Bronze"),
        ("Cao Anh Tuan", "0930000015", 100, 4.30m, "Advanced", 1080, "Silver"),
        ("Phan Ngoc Han", "0930000016", 69, 2.00m, "Beginner", 20, "Bronze"),
        ("Huynh Nhat Minh", "0930000017", 99, 3.60m, "Advanced", 445, "Bronze"),
        ("Ta Phuong Thao", "0930000018", 100, 4.00m, "Advanced", 770, "Silver"),
        ("Ngo Duc Anh", "0930000019", 90, 2.90m, "Intermediate", 105, "Bronze"),
        ("Luong Thu Ha", "0930000020", 100, 3.50m, "Advanced", 390, "Bronze")
    ];

    private static bool _schemaPatched;

    public static async Task EnsureSchemaUpToDateAsync(SportHubDbContext db)
    {
        if (_schemaPatched) return;

        try
        {
            await db.Database.MigrateAsync();
        }
        catch
        {
            // Nếu DB đã tạo bảng trước đó không qua lịch sử migration chuẩn thì dùng DDL bổ sung bên dưới
        }

        const string patchSql = """
            IF COL_LENGTH('PaymentTransactions', 'PaymentUrl') IS NULL
                ALTER TABLE [PaymentTransactions] ADD [PaymentUrl] nvarchar(2048) NULL;

            IF COL_LENGTH('PaymentTransactions', 'ProviderTransactionDate') IS NULL
                ALTER TABLE [PaymentTransactions] ADD [ProviderTransactionDate] datetime2 NULL;

            IF COL_LENGTH('PaymentTransactions', 'ProviderTransactionId') IS NULL
                ALTER TABLE [PaymentTransactions] ADD [ProviderTransactionId] nvarchar(100) NULL;

            IF COL_LENGTH('PaymentTransactions', 'RelatedTransactionId') IS NULL
                ALTER TABLE [PaymentTransactions] ADD [RelatedTransactionId] int NULL;

            IF COL_LENGTH('PaymentTransactions', 'TransactionType') IS NULL
                ALTER TABLE [PaymentTransactions] ADD [TransactionType] nvarchar(10) NOT NULL CONSTRAINT [DF_PaymentTransactions_TransactionType] DEFAULT N'Payment';

            IF COL_LENGTH('BookingCancellations', 'RefundFailureReason') IS NULL
                ALTER TABLE [BookingCancellations] ADD [RefundFailureReason] nvarchar(500) NULL;

            IF COL_LENGTH('BookingCancellations', 'RefundStatus') IS NULL
                ALTER TABLE [BookingCancellations] ADD [RefundStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_BookingCancellations_RefundStatus] DEFAULT N'NotRequired';

            IF COL_LENGTH('Bookings', 'UserVoucherId') IS NULL
                ALTER TABLE [Bookings] ADD [UserVoucherId] int NULL;
            """;
        if (!db.Database.IsRelational())
        {
            return;
        }
        await db.Database.ExecuteSqlRawAsync(patchSql);
        _schemaPatched = true;
    }

    public static async Task SeedDevelopmentDataAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SportHubDbContext>>();

        await EnsureSchemaUpToDateAsync(db);
        await DbSeeder.SeedSystemSettingsAsync(db, logger);
        await DbSeeder.SeedNotificationTemplatesAsync(db, logger);
        await EnsureRefundNotificationTemplateAsync(db);

        var roleSeeds = new[]
        {
            ("ADMIN", "Quản trị viên", "Toàn quyền hệ thống"),
            ("STAFF", "Nhân viên", "Vận hành quầy tại chi nhánh được phân công"),
            ("PLAYER", "Người chơi", "Khách hàng có tài khoản"),
        };
        foreach (var (code, name, description) in roleSeeds)
        {
            if (!await db.Roles.AnyAsync(role => role.RoleCode == code))
                db.Roles.Add(new Role { RoleCode = code, RoleName = name, Description = description });
        }
        await db.SaveChangesAsync();

        var roles = await db.Roles.ToDictionaryAsync(role => role.RoleCode);
        var sportSeeds = new[]
        {
            ("BADMINTON", "Cầu lông"),
            ("PICKLEBALL", "Pickleball"),
            ("FOOTBALL5", "Bóng đá 5 người"),
            ("TENNIS", "Tennis"),
        };
        foreach (var (code, name) in sportSeeds)
        {
            if (!await db.Sports.AnyAsync(sport => sport.SportCode == code))
                db.Sports.Add(new Sport { SportCode = code, SportName = name });
        }
        await db.SaveChangesAsync();

        if (!await db.TimeSlots.AnyAsync())
        {
            var peakStart = new TimeOnly(17, 0);
            var peakEnd = new TimeOnly(22, 0);
            for (int h = 6; h < 23; h++)
            {
                var slotStart = new TimeOnly(h, 0);
                var slotEnd = new TimeOnly(h + 1, 0);
                db.TimeSlots.Add(new TimeSlot
                {
                    SlotIndex = h - 6 + 1,
                    StartTime = slotStart,
                    EndTime = slotEnd,
                    IsDefaultPeak = slotStart >= peakStart && slotEnd <= peakEnd
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.PaymentMethods.AnyAsync())
        {
            db.PaymentMethods.AddRange(
                new PaymentMethod { MethodCode = "CASH", MethodName = "Tiền mặt tại quầy", IsActive = true },
                new PaymentMethod { MethodCode = "QR_TRANSFER", MethodName = "Chuyển khoản VietQR", IsActive = true },
                new PaymentMethod { MethodCode = "VNPAY", MethodName = "Cổng thanh toán VNPay", IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        var firstFacilityId = await db.Facilities
            .OrderBy(facility => facility.Id)
            .Select(facility => (int?)facility.Id)
            .FirstOrDefaultAsync();

        await EnsureDemoUserAsync(
            db,
            roles["ADMIN"],
            AdminPhone,
            AdminPassword,
            "Quản trị viên SportHub",
            hasher);
        await EnsureDemoStaffAsync(db, roles["STAFF"], firstFacilityId, hasher);
        await EnsureDemoPlayersAsync(db, roles["PLAYER"], hasher);

        var usersWithoutRole = await db.Users.Where(user => user.UserRole == null).ToListAsync();
        foreach (var user in usersWithoutRole)
            user.UserRole = new UserRole { Role = roles["PLAYER"] };

        await db.SaveChangesAsync();

        await EnsureFlexVouchersAsync(db, logger);
    }

    private static async Task EnsureRefundNotificationTemplateAsync(SportHubDbContext db)
    {
        var templates = new (string Code, string Title, string Body)[]
        {
            ("REFUND_COMPLETED", "Hoàn tiền thành công",
                "Xin chào {FullName}, đơn đặt sân #{BookingCode} đã được hoàn {RefundAmount} đ về phương thức thanh toán của bạn."),
            ("SOCIAL_REFUND_COMPLETED", "Hoàn tiền vé giao lưu thành công",
                "Vé giao lưu \"{SessionTitle}\" (#{TicketCode}) đã được hủy. Số tiền {RefundAmount} đ được hoàn bằng voucher giảm giá {VoucherCode} trong ví của bạn."),
            ("SOCIAL_CANCEL_LATE", "Hủy vé giao lưu muộn",
                "Vé giao lưu \"{SessionTitle}\" bị hủy trong vòng 6 giờ trước giờ bắt đầu nên không được hoàn tiền và bị trừ {PenaltyPoints} điểm uy tín."),
            ("TOURNAMENT_REFUND_COMPLETED", "Hoàn lệ phí giải đấu thành công",
                "Đội \"{TeamName}\" đã rút khỏi giải \"{TournamentName}\". Hệ thống đã hoàn {RefundAmount} đ lệ phí (khấu trừ {PenaltyAmount} đ theo mốc thời gian)."),
            ("TOURNAMENT_TEAM_CANCELLED", "Rút đội khỏi giải đấu",
                "Đội \"{TeamName}\" đã rút khỏi giải \"{TournamentName}\". Lệ phí {PaidAmount} đ không được hoàn do rút quá sát ngày thi đấu."),
            ("MAINTENANCE_BOOKING_CANCELLED", "Sân bảo trì – đơn đã hủy và hoàn tiền",
                "Xin chào {FullName}, sân {CourtName} phải khóa bảo trì ({Reason}). Đơn đặt sân #{BookingCode} của bạn đã được hủy và hoàn {RefundAmount} đ về phương thức thanh toán ban đầu."),
            ("TOURNAMENT_TEAM_FORFEIT", "Đội bỏ thi trận đấu",
                "Đội \"{TeamName}\" đã bỏ thi trận gặp \"{OpponentName}\" trong giải \"{TournamentName}\". Trận được xử thắng cho đối thủ và đội bị trừ {PenaltyPoints} điểm uy tín."),
            ("TOURNAMENT_TEAM_DISQUALIFIED", "Đội bị loại khỏi giải đấu",
                "Đội \"{TeamName}\" đã bị loại khỏi giải \"{TournamentName}\"{ReasonText}. Các trận còn lại được xử thắng cho đối thủ và đội bị trừ {PenaltyPoints} điểm uy tín."),
            ("TOURNAMENT_REGISTRATION_EXPIRED", "Hết hạn giữ chỗ đăng ký giải",
                "Đội \"{TeamName}\" chưa hoàn tất lệ phí giải \"{TournamentName}\" trong 10 phút giữ chỗ nên đăng ký đã tự động hủy. Bạn có thể đăng ký lại nếu giải còn nhận đội.")
        };

        var existingCodes = await db.NotificationTemplates
            .Select(template => template.TemplateCode)
            .ToListAsync();
        var added = false;
        foreach (var (code, title, body) in templates)
        {
            if (existingCodes.Contains(code)) continue;
            db.NotificationTemplates.Add(new NotificationTemplate
            {
                TemplateCode = code,
                TitlePattern = title,
                BodyPattern = body
            });
            added = true;
        }
        if (added)
            await db.SaveChangesAsync();
    }

    private const string FlexVoucherAssignedReason = "WelcomePack";

    private static readonly (string Code, string Title, string Type, decimal Value, decimal? Max, decimal Min, int PerUser)[] FlexVoucherDefs =
    [
        ("FLEX25", "Ưu đãi linh hoạt 25% (đặt sân, Social, giải đấu)", "Percentage", 25m, 50_000m, 0m, 3),
        ("FLEX50K", "Giảm thẳng 50.000đ (đặt sân, Social, giải đấu)", "FixedAmount", 50_000m, null, 20_000m, 2),
        ("TOURN100K", "Giảm 100.000đ lệ phí giải đấu & đơn từ 100k", "FixedAmount", 100_000m, null, 100_000m, 2),
    ];

    /// <summary>
    /// Bộ voucher demo dùng được cho cả 3 nghiệp vụ (đặt sân, Social, giải đấu):
    /// - Promotion để công khai (không phải voucher hệ thống tặng) nên tài khoản mới đăng ký có thể tự nhận ở /player/vouchers.
    /// - Gán sẵn vào ví của mọi tài khoản người chơi seed để demo không cần thao tác nhận.
    /// Idempotent: chạy lại nhiều lần không tạo trùng.
    /// </summary>
    private static async Task EnsureFlexVouchersAsync(SportHubDbContext db, ILogger logger)
    {
        var now = DateTime.UtcNow;
        var promotions = new List<Promotion>();
        var createdPromotions = 0;

        foreach (var def in FlexVoucherDefs)
        {
            var promotion = await db.Promotions.FirstOrDefaultAsync(item => item.PromoCode == def.Code);
            if (promotion is null)
            {
                promotion = new Promotion
                {
                    PromoCode = def.Code,
                    Title = def.Title,
                    DiscountType = def.Type,
                    DiscountValue = def.Value,
                    MaxDiscountAmount = def.Type == "Percentage" ? def.Max : null,
                    MinOrderAmount = def.Min,
                    UsageLimitTotal = null,
                    UsageLimitPerUser = def.PerUser,
                    StartDate = now.AddDays(-1),
                    EndDate = now.AddDays(180),
                    IsOffPeakOnly = false,
                    IsActive = true
                };
                db.Promotions.Add(promotion);
                await db.SaveChangesAsync();
                createdPromotions++;
            }
            promotions.Add(promotion);
        }

        var playerIds = await db.Users
            .Where(user => user.PlayerProfile != null)
            .Select(user => user.Id)
            .ToListAsync();

        var createdVouchers = 0;
        foreach (var userId in playerIds)
        {
            foreach (var promotion in promotions)
            {
                var hasVoucher = await db.UserVouchers.AnyAsync(voucher =>
                    voucher.UserId == userId && voucher.PromotionId == promotion.Id);
                if (hasVoucher) continue;

                db.UserVouchers.Add(new UserVoucher
                {
                    UserId = userId,
                    PromotionId = promotion.Id,
                    IsUsed = false,
                    AssignedReason = FlexVoucherAssignedReason,
                    CreatedAt = now
                });
                createdVouchers++;
            }
        }

        if (createdPromotions == 0 && createdVouchers == 0) return;

        await db.SaveChangesAsync();
        logger.LogInformation(
            "Ensured flexible demo vouchers: {PromotionCount} promotions, {VoucherCount} vouchers for {PlayerCount} players.",
            createdPromotions, createdVouchers, playerIds.Count);
    }

    private static async Task EnsureDemoUserAsync(
        SportHubDbContext db,
        Role role,
        string phone,
        string password,
        string fullName,
        IPasswordHasher hasher)
    {
        var user = await db.Users
            .Include(item => item.UserRole)
            .FirstOrDefaultAsync(item => item.PhoneNumber == phone);
        var passwordHash = hasher.Hash(password);

        if (user is null)
        {
            db.Users.Add(new User
            {
                FullName = fullName,
                PhoneNumber = phone,
                PasswordHash = passwordHash,
                IsActive = true,
                UserRole = new UserRole { Role = role }
            });
            return;
        }

        user.PasswordHash = passwordHash;
        user.IsActive = true;
        if (user.UserRole is null)
            user.UserRole = new UserRole { Role = role };
    }

    private static async Task EnsureDemoStaffAsync(
        SportHubDbContext db,
        Role staffRole,
        int? facilityId,
        IPasswordHasher hasher)
    {
        var staff = await db.Users
            .Include(user => user.StaffProfile)
            .Include(user => user.UserRole)
            .FirstOrDefaultAsync(user => user.PhoneNumber == StaffPhone);

        if (staff is null)
        {
            db.Users.Add(new User
            {
                FullName = "Nhân viên lễ tân SportHub",
                PhoneNumber = StaffPhone,
                PasswordHash = hasher.Hash(StaffPassword),
                IsActive = true,
                UserRole = new UserRole { Role = staffRole },
                StaffProfile = new StaffProfile { ManagedFacilityId = facilityId, Position = "Lễ tân" }
            });
            return;
        }

        staff.PasswordHash = hasher.Hash(StaffPassword);
        staff.IsActive = true;
        staff.UserRole ??= new UserRole { Role = staffRole };
        staff.StaffProfile ??= new StaffProfile { ManagedFacilityId = facilityId, Position = "Lễ tân" };
        if (staff.StaffProfile.ManagedFacilityId is null && facilityId is not null)
            staff.StaffProfile.ManagedFacilityId = facilityId;
    }

    private static async Task EnsureDemoPlayersAsync(
        SportHubDbContext db,
        Role playerRole,
        IPasswordHasher hasher)
    {
        var playerPhones = PlayerSeeds.Select(seed => seed.Phone).ToArray();
        var playersByPhone = await db.Users
            .Include(user => user.UserRole)
            .Include(user => user.PlayerProfile)
            .Where(user => playerPhones.Contains(user.PhoneNumber))
            .ToDictionaryAsync(user => user.PhoneNumber);
        var passwordHash = hasher.Hash(PlayerPassword);

        foreach (var seed in PlayerSeeds)
        {
            if (!playersByPhone.TryGetValue(seed.Phone, out var player))
            {
                db.Users.Add(new User
                {
                    FullName = seed.Name,
                    PhoneNumber = seed.Phone,
                    PasswordHash = passwordHash,
                    IsActive = true,
                    UserRole = new UserRole { Role = playerRole },
                    PlayerProfile = CreatePlayerProfile(seed)
                });
                continue;
            }

            player.PasswordHash = passwordHash;
            player.IsActive = true;
            player.UserRole ??= new UserRole { Role = playerRole };
            player.PlayerProfile ??= CreatePlayerProfile(seed);
        }

        await db.SaveChangesAsync();

    }

    private static PlayerProfile CreatePlayerProfile(
        (string Name, string Phone, int Reputation, decimal Skill, string Level, int Points, string Tier) seed)
        => new()
        {
            ReputationScore = seed.Reputation,
            NumericSkillRating = seed.Skill,
            SkillLevel = seed.Level,
            LoyaltyPoints = seed.Points,
            CurrentTier = seed.Tier
        };
}
