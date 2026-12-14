using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Notifications;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Entities.System;
using SportHub.Domain.Entities.Tournament;
using SportHub.Domain.Enums;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Infrastructure.Data;

public static class DbSeeder
{
    private static readonly HashSet<string> IdentityInsertTables =
    [
        "Roles",
        "Permissions",
        "Users",
        "Sports",
        "Facilities",
        "Courts",
        "TimeSlots",
        "PricePolicies",
        "PriceRuleDetails",
        "PaymentMethods",
        "Promotions",
        "Bookings"
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SportHubDbContext>>();

        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Database migrated successfully.");

            await SeedRolesAndPermissionsAsync(db, logger);
            await SeedSportsAsync(db, logger);
            await SeedFacilitiesAsync(db, logger);
            await SeedUsersAsync(db, logger);
            await SeedCourtsAsync(db, logger);
            await SeedMaintenanceFixturesAsync(db, logger);
            await SeedTimeSlotsAsync(db, logger);
            await SeedPricePoliciesAsync(db, logger);
            await SeedPaymentMethodsAsync(db, logger);
            await SeedPromotionsAsync(db, logger);
            await SeedSystemSettingsAsync(db, logger);
            await SeedNotificationTemplatesAsync(db, logger);
            await SeedSampleBookingsAsync(db, logger);
            await SeedRealtimeConflictFixturesAsync(db, logger);
            await SeedAdditionalBookingFixturesAsync(db, logger);

            logger.LogInformation("Seeding completed successfully.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding the database.");
            throw;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // ROLES & PERMISSIONS
    // ─────────────────────────────────────────────────────────────────────────

    private static async Task SeedRolesAndPermissionsAsync(
    SportHubDbContext db,
    ILogger logger)
    {
        logger.LogInformation("Ensuring roles and module access permissions...");

        // 1. Ensure roles
        var roles = new List<Role>
    {
        new()
        {
            Id = 1,
            RoleCode = "ADMIN",
            RoleName = "Quan tri vien",
            Description = "Toan quyen quan ly he thong"
        },
        new()
        {
            Id = 2,
            RoleCode = "STAFF",
            RoleName = "Nhan vien",
            Description = "Nhan vien quan ly cac chuc nang duoc phan quyen"
        },
        new()
        {
            Id = 3,
            RoleCode = "PLAYER",
            RoleName = "Nguoi choi",
            Description = "Tai khoan khach hang dat san online"
        }
    };

        foreach (var role in roles)
        {
            if (!await db.Roles.AnyAsync(x => x.Id == role.Id))
                db.Roles.Add(role);
        }

        await SaveChangesWithIdentityInsertAsync(db, "Roles");

        // 2. Mỗi module chỉ có một quyền ACCESS
        var resources = new[]
        {
        "BOOKING",
        "CHECKIN",
        "COURT",
        "FACILITY",
        "PLAYER",
        "POS",
        "REPORT",
        "SOCIAL",
        "TOURNAMENT"
    };

        foreach (var resource in resources)
        {
            var exists = await db.Permissions.AnyAsync(p =>
                p.Resource == resource &&
                p.Action == "ACCESS");

            if (!exists)
            {
                db.Permissions.Add(new Permission
                {
                    Resource = resource,
                    Action = "ACCESS",
                    Description = $"Truy cap module {resource}"
                });
            }
        }

        await db.SaveChangesAsync();

        // 3. Lấy các quyền ACCESS
        var accessPermissions = await db.Permissions
            .Where(p => p.Action == "ACCESS")
            .ToListAsync();

        var rolePermissions = new List<RolePermission>();

        // STAFF được truy cập các module vận hành mặc định.
        // PLAYER không nằm trong danh sách này để Admin tự cấp.
        var staffDefaultAccess = new HashSet<string>
    {
        "BOOKING",
        "CHECKIN",
        "COURT",
        "FACILITY",
        "POS",
        "REPORT",
        "SOCIAL",
        "TOURNAMENT"
    };

        foreach (var permission in accessPermissions)
        {
            // ADMIN: toàn quyền truy cập tất cả module
            rolePermissions.Add(new RolePermission
            {
                RoleId = 1,
                PermissionId = permission.Id,
                IsGranted = true
            });

            // STAFF: chỉ cấp mặc định các module vận hành
            if (staffDefaultAccess.Contains(permission.Resource))
            {
                rolePermissions.Add(new RolePermission
                {
                    RoleId = 2,
                    PermissionId = permission.Id,
                    IsGranted = true
                });
            }
        }

        // 4. Chỉ thêm các RolePermission chưa tồn tại
        var existingRolePermissions = await db.RolePermissions
            .Select(x => new
            {
                x.RoleId,
                x.PermissionId
            })
            .ToListAsync();

        foreach (var item in rolePermissions)
        {
            var exists = existingRolePermissions.Any(x =>
                x.RoleId == item.RoleId &&
                x.PermissionId == item.PermissionId);

            if (!exists)
                db.RolePermissions.Add(item);
        }

        await db.SaveChangesAsync();

        logger.LogInformation(
            "Module access permissions ensured successfully.");
    }


    // ─────────────────────────────────────────────────────────────────────────
    // USERS  (password "Test@1234" – BCrypt hash pre-computed)
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedUsersAsync(SportHubDbContext db, ILogger logger)
    {
        // BCrypt hash of "Test@1234" (cost factor 12)
        const string pwHash = "$2a$12$K5G0jRCM6bkKDn5OVeT3xuiZjRoUEjDaqlJd3RJjdJ0OBWiMfyU0S";

        var users = new List<User>
        {
            // ── ADMIN ──────────────────────────────────────────────────────
            new() { Id = 1,  FullName = "Super Admin",       PhoneNumber = "0900000001", PasswordHash = pwHash, IsActive = true },

            // ── STAFF ──────────────────────────────────────────────────────
            new() { Id = 2,  FullName = "Nguyen Van An",     PhoneNumber = "0911111111", PasswordHash = pwHash, IsActive = true },
            new() { Id = 3,  FullName = "Tran Thi Binh",     PhoneNumber = "0911111112", PasswordHash = pwHash, IsActive = true },
            new() { Id = 4,  FullName = "Le Hoang Cuong",    PhoneNumber = "0911111113", PasswordHash = pwHash, IsActive = true },

            // ── PLAYERS ────────────────────────────────────────────────────
            new() { Id = 5,  FullName = "Pham Minh Dung",    PhoneNumber = "0922222201", PasswordHash = pwHash, IsActive = true },
            new() { Id = 6,  FullName = "Hoang Thi Lan",     PhoneNumber = "0922222202", PasswordHash = pwHash, IsActive = true },
            new() { Id = 7,  FullName = "Vu Duc Khai",       PhoneNumber = "0922222203", PasswordHash = pwHash, IsActive = true },
            new() { Id = 8,  FullName = "Ngo Thi Mai",       PhoneNumber = "0922222204", PasswordHash = pwHash, IsActive = true },
            new() { Id = 9,  FullName = "Dinh Van Nam",      PhoneNumber = "0922222205", PasswordHash = pwHash, IsActive = true },
            new() { Id = 10, FullName = "Bui Thi Oanh",      PhoneNumber = "0922222206", PasswordHash = pwHash, IsActive = true },
        };

        var userRoles = new List<UserRole>
        {
            new() { UserId = 1,  RoleId = 1 },
            new() { UserId = 2,  RoleId = 2 },
            new() { UserId = 3,  RoleId = 2 },
            new() { UserId = 4,  RoleId = 2 },
            new() { UserId = 5,  RoleId = 3 },
            new() { UserId = 6,  RoleId = 3 },
            new() { UserId = 7,  RoleId = 3 },
            new() { UserId = 8,  RoleId = 3 },
            new() { UserId = 9,  RoleId = 3 },
            new() { UserId = 10, RoleId = 3 },
        };

        if (!await db.Users.AnyAsync())
        {
            logger.LogInformation("Seeding users...");
            await db.Users.AddRangeAsync(users);
            await SaveChangesWithIdentityInsertAsync(db, "Users");

            await db.UserRoles.AddRangeAsync(userRoles);
            await db.SaveChangesAsync();
        }

        var staffProfiles = new List<StaffProfile>
        {
            new() { UserId = 2, ManagedFacilityId = 1, Position = "Quan ly co so" },
            new() { UserId = 3, ManagedFacilityId = 2, Position = "Quan ly co so" },
            new() { UserId = 4, ManagedFacilityId = 1, Position = "Nhan vien le tan" },
        };
        await AddMissingSeedProfilesAsync(
            db,
            staffProfiles,
            users.Where(user => user.Id is 2 or 3 or 4).ToDictionary(user => user.Id, user => user.PhoneNumber),
            db.StaffProfiles.Select(profile => profile.UserId));

        // Player profiles
        var playerProfiles = new List<PlayerProfile>
        {
            new() { UserId = 5,  ReputationScore = 100, NumericSkillRating = 3.50m, SkillLevel = "Intermediate", LoyaltyPoints = 250,  CurrentTier = "Silver" },
            new() { UserId = 6,  ReputationScore = 95,  NumericSkillRating = 2.10m, SkillLevel = "Beginner",     LoyaltyPoints = 50,   CurrentTier = "Bronze" },
            new() { UserId = 7,  ReputationScore = 100, NumericSkillRating = 4.20m, SkillLevel = "Advanced",     LoyaltyPoints = 800,  CurrentTier = "Gold"   },
            new() { UserId = 8,  ReputationScore = 80,  NumericSkillRating = 2.50m, SkillLevel = "Beginner",     LoyaltyPoints = 30,   CurrentTier = "Bronze" },
            new() { UserId = 9,  ReputationScore = 100, NumericSkillRating = 3.80m, SkillLevel = "Intermediate", LoyaltyPoints = 410,  CurrentTier = "Silver" },
            new() { UserId = 10, ReputationScore = 60,  NumericSkillRating = 2.00m, SkillLevel = "Beginner",     LoyaltyPoints = 10,   CurrentTier = "Bronze" },
        };
        await AddMissingSeedProfilesAsync(
            db,
            playerProfiles,
            users.Where(user => user.Id is >= 5 and <= 10).ToDictionary(user => user.Id, user => user.PhoneNumber),
            db.PlayerProfiles.Select(profile => profile.UserId));
    }

    private static async Task AddMissingSeedProfilesAsync<TProfile>(
        SportHubDbContext db,
        IReadOnlyCollection<TProfile> seedProfiles,
        IReadOnlyDictionary<int, string> seededUserPhones,
        IQueryable<int> existingProfileUserIds)
        where TProfile : class
    {
        var seededPhones = seededUserPhones.Values.ToList();
        var usersWithSeededPhones = await db.Users
            .Where(user => seededPhones.Contains(user.PhoneNumber))
            .Select(user => new { user.Id, user.PhoneNumber })
            .ToListAsync();
        var existingSeededUserIds = usersWithSeededPhones
            .Where(user => seededUserPhones.TryGetValue(user.Id, out var phone) &&
                           phone == user.PhoneNumber)
            .Select(user => user.Id)
            .ToList();
        var existingProfileIds = await existingProfileUserIds.ToListAsync();
        var missingProfiles = seedProfiles
            .Where(profile =>
            {
                var userId = profile switch
                {
                    StaffProfile staffProfile => staffProfile.UserId,
                    PlayerProfile playerProfile => playerProfile.UserId,
                    _ => throw new ArgumentOutOfRangeException(nameof(profile))
                };
                return existingSeededUserIds.Contains(userId) && !existingProfileIds.Contains(userId);
            })
            .ToList();

        if (missingProfiles.Count == 0) return;

        await db.AddRangeAsync(missingProfiles);
        await db.SaveChangesAsync();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SPORTS
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedSportsAsync(SportHubDbContext db, ILogger logger)
    {
        var sports = new List<Sport>
        {
            new() { Id = 1, SportCode = "BADMINTON",  SportName = "Cầu lông",        IsActive = true  },
            new() { Id = 2, SportCode = "PICKLEBALL", SportName = "Pickleball",      IsActive = true  },
            new() { Id = 3, SportCode = "FOOTBALL5",  SportName = "Bóng đá 5 người", IsActive = true  },
            new() { Id = 4, SportCode = "TENNIS",     SportName = "Tennis",          IsActive = true  },
            new() { Id = 5, SportCode = "BASKETBALL", SportName = "Bóng rổ",         IsActive = false },
        };

        var existingSports = await db.Sports
            .Select(sport => new { sport.Id, sport.SportCode })
            .ToListAsync();
        foreach (var existingSport in existingSports)
        {
            var seededSport = sports.SingleOrDefault(sport => sport.Id == existingSport.Id);
            if (seededSport is not null &&
                !string.Equals(seededSport.SportCode, existingSport.SportCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Sport ID {existingSport.Id} is already assigned to '{existingSport.SportCode}', " +
                    $"but the database seeder requires '{seededSport.SportCode}'.");
            }

            var matchingSeededSport = sports.SingleOrDefault(sport =>
                string.Equals(sport.SportCode, existingSport.SportCode, StringComparison.OrdinalIgnoreCase));
            if (matchingSeededSport is not null && matchingSeededSport.Id != existingSport.Id)
            {
                throw new InvalidOperationException(
                    $"Sport '{existingSport.SportCode}' has ID {existingSport.Id}, " +
                    $"but the database seeder requires ID {matchingSeededSport.Id}.");
            }
        }

        var existingSportIds = existingSports.Select(sport => sport.Id).ToHashSet();
        var missingSports = sports
            .Where(sport => !existingSportIds.Contains(sport.Id))
            .ToList();
        if (missingSports.Count == 0) return;

        logger.LogInformation("Seeding {SportCount} missing sports...", missingSports.Count);
        await db.Sports.AddRangeAsync(missingSports);
        await SaveChangesWithIdentityInsertAsync(db, "Sports");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // FACILITIES
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedFacilitiesAsync(SportHubDbContext db, ILogger logger)
    {
        if (await db.Facilities.AnyAsync()) return;

        logger.LogInformation("Seeding facilities...");

        var facilities = new List<Domain.Entities.Facility.Facility>
        {
            new()
            {
                Id        = 1,
                Name      = "SportHub Quận 7",
                Address   = "123 Nguyen Thi Thap, Phuong Tan Phu, Quan 7, TP.HCM",
                Hotline   = "028 1234 5678",
                OpenTime  = new TimeOnly(6, 0),
                CloseTime = new TimeOnly(23, 0),
                IsActive  = true
            },
            new()
            {
                Id        = 2,
                Name      = "SportHub Bình Thạnh",
                Address   = "456 Xo Viet Nghe Tinh, Phuong 26, Binh Thanh, TP.HCM",
                Hotline   = "028 8765 4321",
                OpenTime  = new TimeOnly(5, 30),
                CloseTime = new TimeOnly(22, 30),
                IsActive  = true
            },
        };

        await db.Facilities.AddRangeAsync(facilities);
        await SaveChangesWithIdentityInsertAsync(db, "Facilities");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // COURTS
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedCourtsAsync(SportHubDbContext db, ILogger logger)
    {
        if (await db.Courts.AnyAsync())
        {
            await EnsureBinhThanhFootballCourtsAsync(db, logger);
            return;
        }

        logger.LogInformation("Seeding courts...");

        var courts = new List<Court>
        {
            // ── Facility 1 – Quan 7 ───────────────────────────────────────
            // Cau long (Sport 1)
            new() { Id = 1,  FacilityId = 1, SportId = 1, CourtName = "San CL-01",  IsActive = true  },
            new() { Id = 2,  FacilityId = 1, SportId = 1, CourtName = "San CL-02",  IsActive = true  },
            new() { Id = 3,  FacilityId = 1, SportId = 1, CourtName = "San CL-03",  IsActive = true  },
            new() { Id = 4,  FacilityId = 1, SportId = 1, CourtName = "San CL-04",  IsActive = true  },

            // Pickleball (Sport 2)
            new() { Id = 5,  FacilityId = 1, SportId = 2, CourtName = "San PB-01",  IsActive = true  },
            new() { Id = 6,  FacilityId = 1, SportId = 2, CourtName = "San PB-02",  IsActive = true  },

            // Bong da 5 (Sport 3)
            new() { Id = 7,  FacilityId = 1, SportId = 3, CourtName = "San BD5-01", IsActive = true  },
            new() { Id = 8,  FacilityId = 1, SportId = 3, CourtName = "San BD5-02", IsActive = true  },

            // ── Facility 2 – Binh Thanh ───────────────────────────────────
            // Cau long (Sport 1)
            new() { Id = 9,  FacilityId = 2, SportId = 1, CourtName = "San CL-A1",  IsActive = true  },
            new() { Id = 10, FacilityId = 2, SportId = 1, CourtName = "San CL-A2",  IsActive = true  },

            // Pickleball (Sport 2)
            new() { Id = 11, FacilityId = 2, SportId = 2, CourtName = "San PB-A1",  IsActive = true  },
            new() { Id = 12, FacilityId = 2, SportId = 2, CourtName = "San PB-A2",  IsActive = true  },

            // Tennis (Sport 4)
            new() { Id = 13, FacilityId = 2, SportId = 4, CourtName = "San TN-01",  IsActive = true  },
            new() { Id = 14, FacilityId = 2, SportId = 4, CourtName = "San TN-02",  IsActive = true  },

            // Bong da 5 (Sport 3)
            new() { Id = 15, FacilityId = 2, SportId = 3, CourtName = "San BD5-BT-01", IsActive = true },
            new() { Id = 16, FacilityId = 2, SportId = 3, CourtName = "San BD5-BT-02", IsActive = true },
        };

        await db.Courts.AddRangeAsync(courts);
        await SaveChangesWithIdentityInsertAsync(db, "Courts");

    }

    private static async Task EnsureBinhThanhFootballCourtsAsync(SportHubDbContext db, ILogger logger)
    {
        var existingNames = await db.Courts
            .Where(court => court.FacilityId == 2 && court.SportId == 3)
            .Select(court => court.CourtName)
            .ToListAsync();
        var missingCourts = new[] { "San BD5-BT-01", "San BD5-BT-02" }
            .Where(name => !existingNames.Contains(name))
            .Select(name => new Court
            {
                FacilityId = 2,
                SportId = 3,
                CourtName = name,
                IsActive = true
            })
            .ToList();

        if (missingCourts.Count == 0) return;

        await db.Courts.AddRangeAsync(missingCourts);
        await db.SaveChangesAsync();
        logger.LogInformation("Ensured {CourtCount} five-a-side football courts at Bình Thạnh.", missingCourts.Count);
    }

    private static async Task SeedMaintenanceFixturesAsync(SportHubDbContext db, ILogger logger)
    {
        var court = await db.Courts.FirstOrDefaultAsync(item =>
            item.Id == 4 &&
            item.CourtName == "San CL-04" &&
            item.FacilityId == 1 &&
            item.SportId == 1);
        if (court is null) return;

        court.IsActive = true;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")));
        var fixtures = new[]
        {
            (Date: today, Start: new TimeOnly(6, 0), End: new TimeOnly(18, 0),
                Reason: "Thay tham san va kiem tra he thong chieu sang"),
            (Date: today.AddDays(1), Start: new TimeOnly(6, 0), End: new TimeOnly(12, 0),
                Reason: "Hoan thien thi cong tham san")
        };

        foreach (var fixture in fixtures)
        {
            var exists = await db.CourtMaintenances.AnyAsync(item =>
                item.CourtId == court.Id &&
                item.MaintenanceDate == fixture.Date &&
                item.StartTime == fixture.Start &&
                item.EndTime == fixture.End);
            if (exists) continue;

            var maintenance = new CourtMaintenance
            {
                CourtId = court.Id,
                MaintenanceDate = fixture.Date,
                StartTime = fixture.Start,
                EndTime = fixture.End,
                Reason = fixture.Reason,
                CreatedByUserId = 2
            };
            db.CourtMaintenances.Add(maintenance);
            db.Entry(maintenance).Property<int>("CreatedById").CurrentValue = maintenance.CreatedByUserId;
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Ensured maintenance fixtures for court {CourtId}.", court.Id);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // TIME SLOTS  (6:00 – 23:00, each slot = 1 hour)
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedTimeSlotsAsync(SportHubDbContext db, ILogger logger)
    {
        if (await db.TimeSlots.AnyAsync()) return;

        logger.LogInformation("Seeding time slots...");

        // Peak: 17:00 – 22:00
        var peakStart = new TimeOnly(17, 0);
        var peakEnd   = new TimeOnly(22, 0);

        var slots = new List<TimeSlot>();
        const int startHour = 6;
        const int endHour   = 23;

        for (int h = startHour; h < endHour; h++)
        {
            var slotStart = new TimeOnly(h, 0);
            var slotEnd   = new TimeOnly(h + 1, 0);
            slots.Add(new TimeSlot
            {
                Id            = h - startHour + 1,
                SlotIndex     = h - startHour + 1,
                StartTime     = slotStart,
                EndTime       = slotEnd,
                IsDefaultPeak = slotStart >= peakStart && slotEnd <= peakEnd
            });
        }

        await db.TimeSlots.AddRangeAsync(slots);
        await SaveChangesWithIdentityInsertAsync(db, "TimeSlots");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PRICE POLICIES & RULE DETAILS
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedPricePoliciesAsync(SportHubDbContext db, ILogger logger)
    {
        var effectiveFrom = new DateOnly(2024, 1, 1);

        var policyDefs = new[]
        {
            // (FacilityId, SportId, BasePrice/h, WeekendSurcharge%)
            (FacId: 1, SportId: 1, Base: 80_000m,  Weekend: 20m),  // Quan 7 – Cau long
            (FacId: 1, SportId: 2, Base: 120_000m, Weekend: 15m),  // Quan 7 – Pickleball
            (FacId: 1, SportId: 3, Base: 300_000m, Weekend: 25m),  // Quan 7 – Bong da 5
            (FacId: 1, SportId: 4, Base: 150_000m, Weekend: 30m),  // Quan 7 – Tennis
            (FacId: 2, SportId: 1, Base: 70_000m,  Weekend: 20m),  // Binh Thanh – Cau long
            (FacId: 2, SportId: 2, Base: 110_000m, Weekend: 15m),  // Binh Thanh – Pickleball
            (FacId: 2, SportId: 3, Base: 300_000m, Weekend: 25m),  // Binh Thanh – Bong da 5
            (FacId: 2, SportId: 4, Base: 150_000m, Weekend: 30m),  // Binh Thanh – Tennis
        };

        var timeSlots = await db.TimeSlots
            .AsNoTracking()
            .OrderBy(slot => slot.SlotIndex)
            .ToListAsync();
        if (timeSlots.Count == 0) return;

        var existingPolicies = await db.PricePolicies
            .Include(policy => policy.PriceRuleDetails)
            .ToListAsync();

        int createdPolicies = 0;
        int addedRules = 0;

        foreach (var def in policyDefs)
        {
            var policy = existingPolicies.FirstOrDefault(item =>
                    item.FacilityId == def.FacId &&
                    item.SportId == def.SportId &&
                    item.EffectiveFrom == effectiveFrom)
                ?? existingPolicies.FirstOrDefault(item =>
                    item.FacilityId == def.FacId &&
                    item.SportId == def.SportId);

            if (policy is null)
            {
                policy = new PricePolicy
                {
                    FacilityId = def.FacId,
                    SportId = def.SportId,
                    BasePrice = def.Base,
                    WeekendSurchargePercent = def.Weekend,
                    EffectiveFrom = effectiveFrom,
                    IsActive = true
                };
                db.PricePolicies.Add(policy);
                existingPolicies.Add(policy);
                createdPolicies++;
            }

            // Chỉ bổ sung quy tắc giá còn thiếu, không ghi đè giá đã được chỉnh trên giao diện.
            var existingSlotIds = policy.PriceRuleDetails.Select(rule => rule.TimeSlotId).ToHashSet();
            foreach (var slot in timeSlots.Where(slot => !existingSlotIds.Contains(slot.Id)))
            {
                bool isPeak = slot.IsDefaultPeak;
                decimal rate = isPeak
                    ? Math.Round(policy.BasePrice * 1.3m / 1000m) * 1000m  // round to nearest 1000 VND
                    : policy.BasePrice;

                policy.PriceRuleDetails.Add(new PriceRuleDetail
                {
                    TimeSlotId = slot.Id,
                    HourlyRate = rate,
                    IsPeakHour = isPeak
                });
                addedRules++;
            }
        }

        if (createdPolicies == 0 && addedRules == 0) return;

        await db.SaveChangesAsync();
        logger.LogInformation(
            "Ensured seeded pricing data: {PolicyCount} new price policies, {RuleCount} new slot rates.",
            createdPolicies,
            addedRules);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PAYMENT METHODS
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedPaymentMethodsAsync(SportHubDbContext db, ILogger logger)
    {
        if (!await db.PaymentMethods.AnyAsync())
        {
            logger.LogInformation("Seeding payment methods...");
            var methods = new List<PaymentMethod>
            {
                new() { Id = 1, MethodCode = "CASH",        MethodName = "Tien mat",                     IsActive = true  },
                new() { Id = 2, MethodCode = "QR_TRANSFER", MethodName = "Chuyen khoan QR (VietQR)",     IsActive = true  },
                new() { Id = 3, MethodCode = "MOCK_ONLINE", MethodName = "Thanh toan Online (Gia lap)",  IsActive = true  },
                new() { Id = 4, MethodCode = "MOMO",        MethodName = "Vi MoMo",                      IsActive = false },
            };

            await db.PaymentMethods.AddRangeAsync(methods);
            await SaveChangesWithIdentityInsertAsync(db, "PaymentMethods");
        }

        if (!await db.PaymentMethods.AnyAsync(method => method.MethodCode == "VNPAY"))
        {
            await db.PaymentMethods.AddAsync(new PaymentMethod
            {
                MethodCode = "VNPAY",
                MethodName = "VNPay",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PROMOTIONS & USER VOUCHERS
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedPromotionsAsync(SportHubDbContext db, ILogger logger)
    {
        if (await db.Promotions.AnyAsync()) return;

        logger.LogInformation("Seeding promotions and vouchers...");

        var now = DateTime.UtcNow;

        var promotions = new List<Promotion>
        {
            new()
            {
                Id                = 1,
                PromoCode         = "WELCOME20",
                Title             = "Chao mung thanh vien moi - Giam 20%",
                DiscountType      = "Percentage",
                DiscountValue     = 20m,
                MaxDiscountAmount = 50_000m,
                MinOrderAmount    = 100_000m,
                UsageLimitTotal   = 500,
                UsageLimitPerUser = 1,
                StartDate         = now.AddDays(-30),
                EndDate           = now.AddDays(60),
                IsOffPeakOnly     = false,
                IsActive          = true
            },
            new()
            {
                Id                = 2,
                PromoCode         = "OFFPEAK30",
                Title             = "Gio vang - Giam 30% gio thap diem",
                DiscountType      = "Percentage",
                DiscountValue     = 30m,
                MaxDiscountAmount = 80_000m,
                MinOrderAmount    = 0m,
                UsageLimitTotal   = null,
                UsageLimitPerUser = 5,
                StartDate         = now.AddDays(-7),
                EndDate           = now.AddDays(90),
                IsOffPeakOnly     = true,
                IsActive          = true
            },
            new()
            {
                Id                = 3,
                PromoCode         = "FLAT50K",
                Title             = "Giam thang 50.000d cho don tu 200k",
                DiscountType      = "FixedAmount",
                DiscountValue     = 50_000m,
                MaxDiscountAmount = null,
                MinOrderAmount    = 200_000m,
                UsageLimitTotal   = 200,
                UsageLimitPerUser = 2,
                StartDate         = now.AddDays(-14),
                EndDate           = now.AddDays(14),
                IsOffPeakOnly     = false,
                IsActive          = true
            },
            new()
            {
                Id                = 4,
                PromoCode         = "BIRTHDAY10",
                Title             = "Sinh nhat - Giam 10%",
                DiscountType      = "Percentage",
                DiscountValue     = 10m,
                MaxDiscountAmount = 30_000m,
                MinOrderAmount    = 0m,
                UsageLimitTotal   = null,
                UsageLimitPerUser = 1,
                StartDate         = now.AddDays(-1),
                EndDate           = now.AddDays(365),
                IsOffPeakOnly     = false,
                IsActive          = true
            },
            new()
            {
                Id                = 5,
                PromoCode         = "EXPIRED_OLD",
                Title             = "Khuyen mai da het han (test)",
                DiscountType      = "Percentage",
                DiscountValue     = 15m,
                MaxDiscountAmount = 40_000m,
                MinOrderAmount    = 0m,
                UsageLimitTotal   = 100,
                UsageLimitPerUser = 1,
                StartDate         = now.AddDays(-60),
                EndDate           = now.AddDays(-1),
                IsOffPeakOnly     = false,
                IsActive          = false
            },
        };

        await db.Promotions.AddRangeAsync(promotions);
        await SaveChangesWithIdentityInsertAsync(db, "Promotions");

        var vouchers = new List<UserVoucher>
        {
            new() { UserId = 5,  PromotionId = 1, IsUsed = false, AssignedReason = "WelcomeGift"        },
            new() { UserId = 5,  PromotionId = 2, IsUsed = true,  UsedAt = now.AddDays(-5), AssignedReason = "Manual" },
            new() { UserId = 6,  PromotionId = 1, IsUsed = false, AssignedReason = "WelcomeGift"        },
            new() { UserId = 7,  PromotionId = 3, IsUsed = false, AssignedReason = "LoyaltyTierReward"  },
            new() { UserId = 7,  PromotionId = 4, IsUsed = false, AssignedReason = "BirthdayGift"       },
            new() { UserId = 9,  PromotionId = 2, IsUsed = false, AssignedReason = "WinBack"            },
        };

        await db.UserVouchers.AddRangeAsync(vouchers);
        await db.SaveChangesAsync();
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SYSTEM SETTINGS
    // ─────────────────────────────────────────────────────────────────────────
    public static async Task SeedSystemSettingsAsync(SportHubDbContext db, ILogger logger)
    {
        var settings = new List<SystemSetting>
        {
            new() { ParamKey = "HOLD_DURATION_MINUTES",      ParamValue = "10",    Description = "Thoi gian giu cho tam (phut) truoc khi tu huy" },
            new() { ParamKey = "MIN_REPUTATION_BOOKING",     ParamValue = "60",    Description = "Diem uy tin toi thieu de duoc dat san" },
            new() { ParamKey = "LOYALTY_POINTS_PER_100K",    ParamValue = "10",    Description = "Diem loyalty tich duoc cho moi 100.000d chi tieu" },
            new() { ParamKey = "CANCELLATION_FREE_HOURS",    ParamValue = "24",    Description = "So gio truoc gio choi duoc huy mien phi" },
            new() { ParamKey = "CANCELLATION_PENALTY_50PCT", ParamValue = "6",     Description = "So gio truoc gio choi bi phat 50%" },
            new() { ParamKey = "PEAK_HOURS_START",           ParamValue = "17:00", Description = "Gio bat dau khung cao diem (HH:mm)" },
            new() { ParamKey = "PEAK_HOURS_END",             ParamValue = "22:00", Description = "Gio ket thuc khung cao diem (HH:mm)" },
            new() { ParamKey = "MAX_BOOKING_DAYS_AHEAD",     ParamValue = "30",    Description = "So ngay toi da co the dat truoc" },
            new() { ParamKey = "MAX_SLOTS_PER_BOOKING",      ParamValue = "4",     Description = "So slot toi da trong mot lan dat" },
            new() { ParamKey = "JWT_EXPIRY_MINUTES",         ParamValue = "60",    Description = "Thoi gian het han Access Token (phut)" },
            new() { ParamKey = "REFRESH_TOKEN_EXPIRY_DAYS",  ParamValue = "7",     Description = "Thoi gian het han Refresh Token (ngay)" },
        };

        var existingSettings = await db.SystemSettings.ToDictionaryAsync(setting => setting.ParamKey);
        var changed = false;
        foreach (var setting in settings)
        {
            if (!existingSettings.TryGetValue(setting.ParamKey, out var existing))
            {
                db.SystemSettings.Add(setting);
                changed = true;
                continue;
            }

            if (setting.ParamKey == "CANCELLATION_PENALTY_50PCT" &&
                existing.ParamValue == "4" &&
                existing.UpdatedAt is null)
            {
                existing.ParamValue = setting.ParamValue;
                changed = true;
            }
        }

        if (changed)
        {
            logger.LogInformation("Seeding or updating system settings...");
            await db.SaveChangesAsync();
        }
    }

    public static async Task SeedNotificationTemplatesAsync(SportHubDbContext db, ILogger logger)
    {
        var templates = new[]
        {
            new NotificationTemplate
            {
                TemplateCode = "WELCOME",
                TitlePattern = "Chào mừng đến với SportHub!",
                BodyPattern = "Xin chào {FullName}, chúc bạn có những trải nghiệm tuyệt vời tại SportHub."
            },
            new NotificationTemplate
            {
                TemplateCode = "BOOKING_CONFIRMED",
                TitlePattern = "Đặt sân thành công",
                BodyPattern = "Xin chào {FullName}, đơn đặt sân #{BookingId} của bạn đã được xác nhận."
            },
            new NotificationTemplate
            {
                TemplateCode = "BOOKING_CANCELLED",
                TitlePattern = "Đơn đặt sân đã bị hủy",
                BodyPattern = "Xin chào {FullName}, đơn đặt sân #{BookingId} của bạn đã bị hủy."
            },
            new NotificationTemplate
            {
                TemplateCode = "PAYMENT_SUCCESS",
                TitlePattern = "Thanh toán thành công",
                BodyPattern = "Xin chào {FullName}, thanh toán #{PaymentId} của bạn đã hoàn tất."
            },
            new NotificationTemplate
            {
                TemplateCode = "BIRTHDAY_VOUCHER",
                TitlePattern = "Chúc mừng sinh nhật bạn!",
                BodyPattern = "Xin chúc mừng sinh nhật {FullName}! SportHub tặng bạn voucher giảm {Discount}% nhân dịp sinh nhật. Mã ưu đãi: {PromoCode}."
            },
            new NotificationTemplate
            {
                TemplateCode = "WINBACK_VOUCHER",
                TitlePattern = "SportHub nhớ bạn!",
                BodyPattern = "Đã lâu rồi bạn chưa ghé SportHub. Chúng tôi tặng bạn voucher giảm {Discount}% để chào đón bạn quay trở lại. Mã ưu đãi: {PromoCode}."
            },
            new NotificationTemplate
            {
                TemplateCode = "ADMIN_ANNOUNCEMENT",
                TitlePattern = "{Title}",
                BodyPattern = "{Content}"
            },
            new NotificationTemplate
            {
                TemplateCode = "SOCIAL_TICKET_CONFIRMED",
                TitlePattern = "Đăng ký Social thành công",
                BodyPattern = "Bạn đã đăng ký thành công buổi chơi {SessionTitle}."
            },
            new NotificationTemplate
            {
                TemplateCode = "SOCIAL_TICKET_CANCELLED",
                TitlePattern = "Vé Social đã được hủy",
                BodyPattern = "Vé của bạn cho buổi chơi {SessionTitle} đã được hủy."
            }
        };
        var existingCodes = (await db.NotificationTemplates
            .Select(template => template.TemplateCode)
            .ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingTemplates = templates
            .Where(template => !existingCodes.Contains(template.TemplateCode))
            .ToList();

        if (missingTemplates.Count == 0)
            return;

        await db.NotificationTemplates.AddRangeAsync(missingTemplates);
        await db.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} notification templates.", missingTemplates.Count);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // SAMPLE BOOKINGS  (test all statuses)
    // ─────────────────────────────────────────────────────────────────────────
    private static async Task SeedSampleBookingsAsync(SportHubDbContext db, ILogger logger)
    {
        if (await db.Bookings.AnyAsync()) return;

        logger.LogInformation("Seeding sample bookings...");

        var today     = DateOnly.FromDateTime(DateTime.Today);
        var yesterday = today.AddDays(-1);
        var tomorrow  = today.AddDays(1);
        var now       = DateTime.UtcNow;

        // Slot reference (slotIndex = hour - 6 + 1):
        // Slot 1=06:00, Slot 2=07:00, Slot 4=09:00, Slot 5=10:00 (off-peak)
        // Slot 12=17:00, Slot 13=18:00, Slot 14=19:00, Slot 15=20:00 (peak)

        var bookings = new List<Domain.Entities.Booking.Booking>
        {
            // ── 1. Completed – Player 5, Court CL-01, yesterday ─────────
            new()
            {
                Id            = 1,
                BookingCode   = "BK20241017001",
                UserId        = 5,
                TotalAmount   = 208_000m,   // 80k * 1.3 * 2 slots peak
                DiscountAmount= 0m,
                FinalAmount   = 208_000m,
                BookingStatus = BookingStatus.Completed,
                Details =
                [
                    new() { CourtId = 1, PlayDate = yesterday, TimeSlotId = 12, SlotPrice = 104_000m },
                    new() { CourtId = 1, PlayDate = yesterday, TimeSlotId = 13, SlotPrice = 104_000m },
                ]
            },

            // ── 2. Confirmed – Player 7, Court PB-01, today (future) ────
            new()
            {
                Id            = 2,
                BookingCode   = "BK20241018001",
                UserId        = 7,
                TotalAmount   = 312_000m,   // 120k * 1.3 * 2 slots peak
                DiscountAmount= 0m,
                FinalAmount   = 312_000m,
                BookingStatus = BookingStatus.Confirmed,
                Details =
                [
                    new() { CourtId = 5, PlayDate = today, TimeSlotId = 12, SlotPrice = 156_000m },
                    new() { CourtId = 5, PlayDate = today, TimeSlotId = 13, SlotPrice = 156_000m },
                ]
            },

            // ── 3. Held – Player 6, Court CL-02, today, expires in 5min ─
            new()
            {
                Id            = 3,
                BookingCode   = "BK20241018002",
                UserId        = 6,
                TotalAmount   = 80_000m,
                DiscountAmount= 0m,
                FinalAmount   = 80_000m,
                HoldExpiresAt = now.AddMinutes(5),
                BookingStatus = BookingStatus.Held,
                Details =
                [
                    new() { CourtId = 2, PlayDate = today, TimeSlotId = 4, SlotPrice = 80_000m },
                ]
            },

            // ── 4. Cancelled – Player 8, Court BD5-01, today ───────────
            new()
            {
                Id            = 4,
                BookingCode   = "BK20241018003",
                UserId        = 8,
                TotalAmount   = 300_000m,
                DiscountAmount= 0m,
                FinalAmount   = 300_000m,
                BookingStatus = BookingStatus.Cancelled,
                Details =
                [
                    new() { CourtId = 7, PlayDate = today, TimeSlotId = 4, SlotPrice = 300_000m },
                ]
            },

            // ── 5. Confirmed with discount – Player 9, tomorrow ─────────
            new()
            {
                Id            = 5,
                BookingCode   = "BK20241019001",
                UserId        = 9,
                TotalAmount   = 240_000m,
                DiscountAmount= 48_000m,    // 20% WELCOME20
                FinalAmount   = 192_000m,
                BookingStatus = BookingStatus.Confirmed,
                Details =
                [
                    new() { CourtId = 5, PlayDate = tomorrow, TimeSlotId = 4, SlotPrice = 120_000m },
                    new() { CourtId = 5, PlayDate = tomorrow, TimeSlotId = 5, SlotPrice = 120_000m },
                ]
            },

            // ── 6. Guest booking – Staff created at front desk ──────────
            new()
            {
                Id               = 6,
                BookingCode      = "BK20241018004",
                UserId           = null,
                GuestName        = "Khach vang lai A",
                GuestPhone       = "0999888777",
                TotalAmount      = 160_000m,
                DiscountAmount   = 0m,
                FinalAmount      = 160_000m,
                BookingStatus    = BookingStatus.Confirmed,
                CreatedByStaffId = 2,
                Details =
                [
                    new() { CourtId = 1, PlayDate = today, TimeSlotId = 2, SlotPrice = 80_000m },
                    new() { CourtId = 1, PlayDate = today, TimeSlotId = 3, SlotPrice = 80_000m },
                ]
            },

            // ── 7. NoShow – Player 10, Facility 2, yesterday ────────────
            new()
            {
                Id            = 7,
                BookingCode   = "BK20241017002",
                UserId        = 10,
                TotalAmount   = 70_000m,
                DiscountAmount= 0m,
                FinalAmount   = 70_000m,
                BookingStatus = BookingStatus.NoShow,
                Details =
                [
                    new() { CourtId = 9, PlayDate = yesterday, TimeSlotId = 4, SlotPrice = 70_000m },
                ]
            },
        };

        await db.Bookings.AddRangeAsync(bookings);
        await SaveChangesWithIdentityInsertAsync(db, "Bookings");

        // ── Payment transactions ─────────────────────────────────────────────
        var transactions = new List<PaymentTransaction>
        {
            // BK1 – Completed, paid cash
            new() { BookingId = 1, PaymentMethodId = 1, Amount = 208_000m, Status = PaymentStatus.Confirmed, ProcessedAt = now.AddDays(-1) },
            // BK2 – Confirmed, paid QR
            new() { BookingId = 2, PaymentMethodId = 2, Amount = 312_000m, Status = PaymentStatus.Confirmed, ProcessedAt = now.AddHours(-3), ReferenceCode = "VQR20241018001" },
            // BK3 – Held, payment pending
            new() { BookingId = 3, PaymentMethodId = 3, Amount = 80_000m,  Status = PaymentStatus.Pending,   ProcessedAt = null },
            // BK5 – Confirmed with discount, paid online
            new() { BookingId = 5, PaymentMethodId = 3, Amount = 192_000m, Status = PaymentStatus.Confirmed, ProcessedAt = now.AddHours(-2), ReferenceCode = "ONLINE20241019001" },
            // BK6 – Guest, paid cash by staff
            new() { BookingId = 6, PaymentMethodId = 1, Amount = 160_000m, Status = PaymentStatus.Confirmed, ProcessedAt = now.AddHours(-1), StaffVerifierId = 2 },
        };

        await db.PaymentTransactions.AddRangeAsync(transactions);
        await db.SaveChangesAsync();

        // ── Cancellation for BK4 ────────────────────────────────────────────
        await db.BookingCancellations.AddAsync(new BookingCancellation
        {
            BookingId         = 4,
            CancelledByUserId = 8,
            CancelledAt       = now.AddHours(-6),
            CancelReason      = "Ban dot xuat khong the den san",
            RefundPercent     = 100m,
            RefundAmount      = 300_000m,
            PenaltyAmount     = 0m
        });
        await db.SaveChangesAsync();

        // ── Check-in log for BK1 (completed) ───────────────────────────────
        var detail1 = await db.BookingDetails.FirstAsync(d => d.BookingId == 1);
        await db.CheckInLogs.AddAsync(new CheckInLog
        {
            BookingDetailId   = detail1.Id,
            ParticipantUserId = 5,
            StaffUserId       = 2,
            CheckInAt         = now.AddDays(-1).AddHours(11),  // ~17:00 yesterday
            CheckInChannel    = CheckInChannel.QRCode
        });
        await db.SaveChangesAsync();

        // ── Loyalty history ─────────────────────────────────────────────────
        var loyaltyHistories = new List<LoyaltyHistory>
        {
            new() { UserId = 5,  PointsChanged = +20,  Reason = "Tich diem don BK20241017001", RelatedBookingId = 1 },
            new() { UserId = 7,  PointsChanged = +31,  Reason = "Tich diem don BK20241018001", RelatedBookingId = 2 },
            new() { UserId = 9,  PointsChanged = +19,  Reason = "Tich diem don BK20241019001", RelatedBookingId = 5 },
            new() { UserId = 5,  PointsChanged = -100, Reason = "Doi diem lay voucher FLAT50K",  RelatedBookingId = null },
        };
        await db.LoyaltyHistories.AddRangeAsync(loyaltyHistories);
        await db.SaveChangesAsync();
    }

    private static async Task SeedRealtimeConflictFixturesAsync(SportHubDbContext db, ILogger logger)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")));

        if (!await db.SocialSessions.AnyAsync(session => session.Title == "TV1-DEMO-SOCIAL"))
        {
            var session = new SocialSession
            {
                FacilityId = 1,
                SportId = 1,
                CreatedByStaffId = 2,
                Title = "TV1-DEMO-SOCIAL",
                PlayDate = today.AddDays(2),
                StartTime = new TimeOnly(18, 0),
                EndTime = new TimeOnly(20, 0),
                MaxParticipants = 12,
                FeePerSlot = 25_000m,
                MinSkill = 1.00m,
                MaxSkill = 5.00m,
                Status = "Published",
                Description = "Buổi giao lưu mẫu để kiểm thử trạng thái sân Social."
            };
            session.SessionCourts.Add(new SocialSessionCourt { CourtId = 3 });
            db.SocialSessions.Add(session);
            await db.SaveChangesAsync();
        }

    }

    // ─────────────────────────────────────────────────────────────────────────
    // TOURNAMENT FIXTURES (1 OpenReg + 2 Finished with 8 teams, full bracket & ratings)
    // ─────────────────────────────────────────────────────────────────────────
    private static readonly string[] LegacySeedTournamentNames =
    [
        "TV1-DEMO-TOURNAMENT",
        "SportHub Badminton Open 2026",
        "Pickleball Masters Cup 2026",
        "SportHub Badminton Open Mùa Đông 2026"
    ];

    private const string FinishedBadmintonName = "SportHub Badminton Championship 2026";
    private const string FinishedPickleballName = "SportHub Pickleball League 2026";
    // Giải đang mở đăng ký: Tennis đơn (mỗi đội/người tham gia chỉ cần 1 vận động viên).
    private const string OpenTennisName = "SportHub Tennis Open Mùa Đông 2026";

    private static readonly string[] DemoPlayerPhones =
    [
        "0922222201", "0922222202", "0922222203", "0922222204", "0922222205", "0922222206",
        "0930000001", "0930000002", "0930000003", "0930000004", "0930000005", "0930000006",
        "0930000007", "0930000008", "0930000009", "0930000010", "0930000011", "0930000012",
        "0930000013", "0930000014", "0930000015", "0930000016", "0930000017", "0930000018",
        "0930000019", "0930000020"
    ];

    /// <summary>
    /// Seed dữ liệu giải đấu demo đầy đủ: 1 giải đang mở đăng ký, 2 giải đã kết thúc (8 đội/giải)
    /// với lịch đấu, tỉ số từng set trong quá khứ và chạy logic tính trình độ/uy tín sau mỗi trận.
    /// Gọi sau khi đã seed users/players/courts/payment methods.
    /// </summary>
    public static async Task SeedTournamentFixturesAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportHubDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SportHubDbContext>>();
        var ratings = scope.ServiceProvider.GetRequiredService<IPlayerRatingService>();

        try
        {
            await SeedTournamentFixturesInternalAsync(db, ratings, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding tournament fixtures.");
            throw;
        }
    }

    private static async Task SeedTournamentFixturesInternalAsync(
        SportHubDbContext db,
        IPlayerRatingService ratings,
        ILogger logger)
    {
        await RemoveLegacySeedTournamentsAsync(db, logger);

        var vnpayMethod = await db.PaymentMethods.FirstOrDefaultAsync(method => method.MethodCode == "VNPAY");
        if (vnpayMethod is null)
        {
            vnpayMethod = new PaymentMethod { MethodCode = "VNPAY", MethodName = "VNPay", IsActive = true };
            db.PaymentMethods.Add(vnpayMethod);
            await db.SaveChangesAsync();
        }

        var recorderId = await db.Users
            .Where(user => user.PhoneNumber == "0900000000" || user.PhoneNumber == "0900000001")
            .OrderBy(user => user.Id)
            .Select(user => (int?)user.Id)
            .FirstOrDefaultAsync()
            ?? await db.Users.OrderBy(user => user.Id).Select(user => user.Id).FirstAsync();

        var players = await LoadTournamentPlayersAsync(db);
        if (players.Count < 16)
        {
            logger.LogWarning(
                "Skip tournament fixtures seeding: need 16 active player profiles, found {PlayerCount}.",
                players.Count);
            return;
        }

        await SeedSingleEliminationFinishedAsync(db, ratings, logger, players, vnpayMethod.Id, recorderId);
        await SeedRoundRobinFinishedAsync(db, ratings, logger, players, vnpayMethod.Id, recorderId);
        await SeedOpenRegistrationTournamentAsync(db, logger, players, vnpayMethod.Id, recorderId);
    }

    private static async Task RemoveLegacySeedTournamentsAsync(SportHubDbContext db, ILogger logger)
    {
        var legacy = await db.Tournaments
            .Where(tournament => LegacySeedTournamentNames.Contains(tournament.Name))
            .ToListAsync();
        if (legacy.Count == 0) return;

        foreach (var tournament in legacy)
        {
            var tournamentId = tournament.Id;
            var teamIds = await db.TournamentTeams
                .Where(team => team.TournamentId == tournamentId)
                .Select(team => team.Id)
                .ToListAsync();
            var matchIds = await db.TournamentMatches
                .Where(match => match.TournamentId == tournamentId)
                .Select(match => match.Id)
                .ToListAsync();

            if (matchIds.Count > 0)
            {
                var histories = await db.SkillRatingHistories
                    .Where(history => history.TournamentMatchId != null && matchIds.Contains(history.TournamentMatchId.Value))
                    .ToListAsync();
                if (histories.Count > 0) db.SkillRatingHistories.RemoveRange(histories);

                await db.Set<TournamentMatchSet>()
                    .Where(set => matchIds.Contains(set.MatchId))
                    .ExecuteDeleteAsync();
            }

            if (teamIds.Count > 0)
            {
                var payments = await db.PaymentTransactions
                    .Where(payment => payment.TournamentTeamId != null && teamIds.Contains(payment.TournamentTeamId.Value))
                    .ToListAsync();
                if (payments.Count > 0) db.PaymentTransactions.RemoveRange(payments);
            }

            if (matchIds.Count > 0)
            {
                var matches = await db.TournamentMatches
                    .Where(match => match.TournamentId == tournamentId)
                    .ToListAsync();
                db.TournamentMatches.RemoveRange(matches);
            }

            await db.SaveChangesAsync();

            if (teamIds.Count > 0)
            {
                var athletes = await db.TournamentAthletes
                    .Where(athlete => teamIds.Contains(athlete.TeamId))
                    .ToListAsync();
                if (athletes.Count > 0) db.TournamentAthletes.RemoveRange(athletes);
                var teams = await db.TournamentTeams
                    .Where(team => team.TournamentId == tournamentId)
                    .ToListAsync();
                db.TournamentTeams.RemoveRange(teams);
                await db.SaveChangesAsync();
            }

            db.Tournaments.Remove(tournament);
            await db.SaveChangesAsync();
            logger.LogInformation("Removed legacy seeded tournament '{Name}' (id {Id}).", tournament.Name, tournamentId);
        }
    }

    private static async Task<List<User>> LoadTournamentPlayersAsync(SportHubDbContext db)
    {
        var candidates = await db.Users
            .Include(user => user.PlayerProfile)
            .Where(user => user.IsActive && user.PlayerProfile != null)
            .ToListAsync();

        var ordered = new List<User>();
        foreach (var phone in DemoPlayerPhones)
        {
            var found = candidates.FirstOrDefault(user => user.PhoneNumber == phone);
            if (found is not null && ordered.All(user => user.Id != found.Id))
                ordered.Add(found);
        }

        if (ordered.Count < 16)
        {
            foreach (var extra in candidates.OrderBy(user => user.Id))
            {
                if (ordered.Count >= 16) break;
                if (ordered.All(user => user.Id != extra.Id))
                    ordered.Add(extra);
            }
        }
        return ordered;
    }

    private static List<User> SlicePlayers(IReadOnlyList<User> players, int start, int count)
    {
        var result = new List<User>(count);
        for (var i = 0; i < count; i++)
            result.Add(players[(start + i) % players.Count]);
        return result;
    }

    private static async Task AddConfirmedTeamPaymentsAsync(
        SportHubDbContext db,
        Tournament tournament,
        IReadOnlyCollection<TournamentTeam> teams,
        int paymentMethodId,
        int recorderId,
        string prefix)
    {
        if (tournament.EntryFee <= 0 || teams.Count == 0) return;
        var existingTeamIds = await db.PaymentTransactions
            .Where(transaction => transaction.TournamentTeamId != null &&
                teams.Select(team => team.Id).Contains(transaction.TournamentTeamId.Value) &&
                transaction.TransactionType == PaymentTransactionType.Payment &&
                transaction.Status == PaymentStatus.Confirmed)
            .Select(transaction => transaction.TournamentTeamId!.Value)
            .ToListAsync();
        var existing = existingTeamIds.ToHashSet();

        foreach (var team in teams.Where(team => !existing.Contains(team.Id)))
        {
            var createdAt = tournament.RegistrationDeadline.AddDays(-2);
            db.PaymentTransactions.Add(new PaymentTransaction
            {
                TournamentTeamId = team.Id,
                PaymentMethodId = paymentMethodId,
                Amount = tournament.EntryFee,
                ReferenceCode = $"{prefix}{team.Id:D5}",
                ProviderTransactionId = $"VNP{team.Id:D7}",
                ProviderTransactionDate = createdAt,
                Status = PaymentStatus.Confirmed,
                ProcessedAt = createdAt.AddMinutes(5),
                TransactionType = PaymentTransactionType.Payment,
                StaffVerifierId = recorderId,
                CreatedAt = createdAt
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task<List<int>> GetActiveCourtIdsAsync(
        SportHubDbContext db, int facilityId, int sportId)
        => await db.Courts
            .AsNoTracking()
            .Where(court => court.FacilityId == facilityId && court.SportId == sportId && court.IsActive)
            .OrderBy(court => court.Id)
            .Select(court => court.Id)
            .ToListAsync();

    private static async Task<List<TournamentTeam>> CreateTeamsAsync(
        SportHubDbContext db,
        Tournament tournament,
        IReadOnlyList<string> teamNames,
        IReadOnlyList<User> players,
        bool approved,
        DateTime registrationDate,
        int athletesPerTeam = 2)
    {
        athletesPerTeam = Math.Clamp(athletesPerTeam, 1, 2);
        var teams = new List<TournamentTeam>();
        for (var i = 0; i < teamNames.Count; i++)
        {
            var team = new TournamentTeam
            {
                TournamentId = tournament.Id,
                TeamName = teamNames[i],
                SeedNumber = i + 1,
                Status = approved ? "Approved" : "Registered",
                RegistrationDate = registrationDate.AddHours(-i)
            };
            if (athletesPerTeam == 1)
            {
                // Môn đơn: mỗi người tham gia là 1 "đội" với duy nhất 1 vận động viên.
                var solo = players[i % players.Count];
                team.Athletes.Add(new TournamentAthlete { UserId = solo.Id, IsCaptain = true });
            }
            else
            {
                var first = players[(i * 2) % players.Count];
                var second = players[(i * 2 + 1) % players.Count];
                team.Athletes.Add(new TournamentAthlete { UserId = first.Id, IsCaptain = true });
                if (second.Id != first.Id)
                    team.Athletes.Add(new TournamentAthlete { UserId = second.Id, IsCaptain = false });
            }
            teams.Add(team);
        }
        await db.TournamentTeams.AddRangeAsync(teams);
        await db.SaveChangesAsync();
        return teams;
    }

    private static void AddMatchSets(
        TournamentMatch match,
        bool team1Wins,
        int variation,
        int recorderId,
        DateTime recordedAt)
    {
        var straightSets = variation % 3 == 0;
        var winnerGames = straightSets
            ? new[]
            {
                (Winner: 21, Loser: 14 + variation % 5),
                (Winner: 21, Loser: 16 + variation % 4)
            }
            : new[]
            {
                (Winner: 21, Loser: 18 - variation % 4),
                (Winner: 14 + variation % 4, Loser: 21),
                (Winner: 21, Loser: 15 + variation % 5)
            };

        for (var i = 0; i < winnerGames.Length; i++)
        {
            var (winnerPoints, loserPoints) = winnerGames[i];
            var team1Points = team1Wins ? winnerPoints : loserPoints;
            var team2Points = team1Wins ? loserPoints : winnerPoints;
            // Keep each set non-draw and above minimum valid winning score.
            if (team1Points == team2Points) team2Points += 1;
            match.Sets.Add(new TournamentMatchSet
            {
                SetNumber = i + 1,
                Team1Points = team1Points,
                Team2Points = team2Points,
                RecordedByUserId = recorderId,
                RecordedAt = recordedAt.AddMinutes(15 * (i + 1))
            });
        }
    }

    private static void CompleteMatch(
        TournamentMatch match,
        bool team1Wins,
        int variation,
        int recorderId,
        DateTime recordedAt)
    {
        AddMatchSets(match, team1Wins, variation, recorderId, recordedAt);
        var team1Sets = match.Sets.Count(set => set.Team1Points > set.Team2Points);
        var team2Sets = match.Sets.Count - team1Sets;
        match.WinnerTeamId = team1Wins ? match.Team1Id : match.Team2Id;
        match.Status = "Completed";
        match.ScoreSummary = $"{team1Sets}-{team2Sets} ({string.Join(", ", match.Sets.OrderBy(set => set.SetNumber).Select(set => $"{set.Team1Points}-{set.Team2Points}"))})";
    }

    private static async Task ApplyMissingTournamentRatingsAsync(
        SportHubDbContext db,
        IPlayerRatingService ratings,
        int tournamentId,
        ILogger logger)
    {
        var matchIds = await db.TournamentMatches
            .AsNoTracking()
            .Where(match => match.TournamentId == tournamentId && match.Status == "Completed")
            .OrderBy(match => match.RoundNumber)
            .ThenBy(match => match.MatchOrder)
            .Select(match => match.Id)
            .ToListAsync();
        if (matchIds.Count == 0) return;

        var histories = await db.SkillRatingHistories
            .AsNoTracking()
            .Where(history => history.TournamentMatchId != null && matchIds.Contains(history.TournamentMatchId.Value))
            .Select(history => new { MatchId = history.TournamentMatchId!.Value, history.ChangeReason })
            .ToListAsync();
        var rated = histories
            .Where(history => !(history.ChangeReason ?? string.Empty).StartsWith(SkillRatingPolicy.FlaggedReasonPrefix, StringComparison.Ordinal))
            .Select(history => history.MatchId)
            .ToHashSet();

        foreach (var matchId in matchIds.Where(id => !rated.Contains(id)))
        {
            try
            {
                await ratings.ApplyTournamentMatchAsync(matchId);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not apply skill rating for seeded tournament match {MatchId}.", matchId);
            }
        }
    }

    private static async Task SeedSingleEliminationFinishedAsync(
        SportHubDbContext db,
        IPlayerRatingService ratings,
        ILogger logger,
        IReadOnlyList<User> allPlayers,
        int paymentMethodId,
        int recorderId)
    {
        var existing = await db.Tournaments.FirstOrDefaultAsync(tournament => tournament.Name == FinishedBadmintonName);
        if (existing is not null)
        {
            await ApplyMissingTournamentRatingsAsync(db, ratings, existing.Id, logger);
            return;
        }

        var startDate = new DateOnly(2026, 10, 17);
        var endDate = new DateOnly(2026, 10, 19);
        var registrationDeadline = new DateTime(2026, 10, 10, 10, 0, 0, DateTimeKind.Utc);
        var tournament = new Tournament
        {
            FacilityId = 1,
            SportId = 1,
            Name = FinishedBadmintonName,
            TournamentType = "SingleElimination",
            RegistrationDeadline = registrationDeadline,
            StartDate = startDate,
            EndDate = endDate,
            MaxTeams = 8,
            EntryFee = 200_000m,
            PrizeDescription = "Giải Nhất: 5.000.000đ + Cúp vàng | Giải Nhì: 2.500.000đ | Đồng Giải Ba: 1.000.000đ. Điều lệ: Đấu loại trực tiếp best-of-3, mỗi set 21 điểm, đội thắng 2 set đi tiếp.",
            Status = "Finished",
            CreatedByStaffId = recorderId,
            CreatedAt = registrationDeadline.AddDays(-7),
            BracketVersion = 1
        };
        db.Tournaments.Add(tournament);
        await db.SaveChangesAsync();

        var teamNames = new[]
        {
            "Thunder Smash Q7", "Golden Shuttle", "Saigon Smashers", "Bình Thạnh Badminton",
            "Phoenix Racket", "Sunrise Shuttlecock", "District 7 Aces", "Redwood Rally"
        };
        var players = SlicePlayers(allPlayers, 0, 16);
        var teams = await CreateTeamsAsync(db, tournament, teamNames, players, approved: true, registrationDeadline.AddDays(-5));
        await AddConfirmedTeamPaymentsAsync(db, tournament, teams, paymentMethodId, recorderId, "TNSE");

        var teamIds = teams.OrderBy(team => team.SeedNumber).Select(team => team.Id).ToList();
        var seedByTeamId = teams.ToDictionary(team => team.Id, team => team.SeedNumber ?? int.MaxValue);
        var courtIds = await GetActiveCourtIdsAsync(db, tournament.FacilityId, tournament.SportId);
        var matches = BinaryBracketGenerator.Generate(tournament.Id, teamIds);

        foreach (var roundGroup in matches.GroupBy(match => match.RoundNumber).OrderBy(group => group.Key))
        {
            var roundDate = startDate.AddDays(Math.Min(roundGroup.Key - 1, 2));
            var slotHour = 17;
            foreach (var match in roundGroup.OrderBy(match => match.MatchOrder))
            {
                match.CourtId = courtIds.Count > 0 ? courtIds[(match.MatchOrder - 1) % courtIds.Count] : null;
                match.ScheduledStartTime = roundDate.ToDateTime(new TimeOnly(Math.Min(slotHour, 22), 0));
                slotHour++;
                if (match.Team1Id is null || match.Team2Id is null)
                {
                    match.Status = "Walkover";
                    if (match.WinnerTeamId is not null)
                        BinaryBracketGenerator.Advance(matches, match);
                    continue;
                }

                var team1Seed = seedByTeamId[match.Team1Id.Value];
                var team2Seed = seedByTeamId[match.Team2Id.Value];
                var team1Wins = team1Seed <= team2Seed;
                CompleteMatch(match, team1Wins, match.RoundNumber * 10 + match.MatchOrder, recorderId,
                    match.ScheduledStartTime.Value.AddHours(1));
                BinaryBracketGenerator.Advance(matches, match);
            }
        }

        await db.TournamentMatches.AddRangeAsync(matches);
        tournament.BracketVersion = 1 + matches.Sum(match => match.Sets.Count);
        await db.SaveChangesAsync();

        await ApplyMissingTournamentRatingsAsync(db, ratings, tournament.Id, logger);
        logger.LogInformation("Seeded finished single-elimination tournament '{Name}' with {MatchCount} matches.",
            tournament.Name, matches.Count);
    }

    private static async Task SeedRoundRobinFinishedAsync(
        SportHubDbContext db,
        IPlayerRatingService ratings,
        ILogger logger,
        IReadOnlyList<User> allPlayers,
        int paymentMethodId,
        int recorderId)
    {
        var existing = await db.Tournaments.FirstOrDefaultAsync(tournament => tournament.Name == FinishedPickleballName);
        if (existing is not null)
        {
            await ApplyMissingTournamentRatingsAsync(db, ratings, existing.Id, logger);
            return;
        }

        var startDate = new DateOnly(2026, 11, 14);
        var endDate = new DateOnly(2026, 11, 16);
        var registrationDeadline = new DateTime(2026, 11, 7, 10, 0, 0, DateTimeKind.Utc);
        var tournament = new Tournament
        {
            FacilityId = 1,
            SportId = 2,
            Name = FinishedPickleballName,
            TournamentType = "RoundRobin",
            RegistrationDeadline = registrationDeadline,
            StartDate = startDate,
            EndDate = endDate,
            MaxTeams = 8,
            EntryFee = 150_000m,
            PrizeDescription = "Giải Nhất: 3.000.000đ + Vợt Pickleball Pro | Giải Nhì: 1.500.000đ. Điều lệ: Thi đấu vòng tròn một lượt, mỗi cặp gặp nhau 1 lần, best-of-3, xếp hạng theo số trận thắng, hiệu số set và hiệu số điểm.",
            Status = "Finished",
            CreatedByStaffId = recorderId,
            CreatedAt = registrationDeadline.AddDays(-6),
            BracketVersion = 1
        };
        db.Tournaments.Add(tournament);
        await db.SaveChangesAsync();

        var teamNames = new[]
        {
            "Saigon Dinkers", "Pickleball Warriors", "Quận 7 Spin Masters", "Bình Thạnh Smashers",
            "Golden Paddle", "Sài Gòn Volley", "The Kitchen Kings", "Sunset Court Club"
        };
        var players = SlicePlayers(allPlayers, 6, 16);
        var teams = await CreateTeamsAsync(db, tournament, teamNames, players, approved: true, registrationDeadline.AddDays(-4));
        await AddConfirmedTeamPaymentsAsync(db, tournament, teams, paymentMethodId, recorderId, "TNRR");

        var teamIds = teams.OrderBy(team => team.SeedNumber).Select(team => team.Id).ToList();
        var seedByTeamId = teams.ToDictionary(team => team.Id, team => team.SeedNumber ?? int.MaxValue);
        var courtIds = await GetActiveCourtIdsAsync(db, tournament.FacilityId, tournament.SportId);
        var matches = RoundRobinGenerator.Generate(tournament.Id, teamIds);

        foreach (var match in matches.OrderBy(match => match.RoundNumber).ThenBy(match => match.MatchOrder))
        {
            var dayOffset = Math.Min((match.RoundNumber - 1) / 3, 2);
            var roundDate = startDate.AddDays(dayOffset);
            var courtCount = Math.Max(1, courtIds.Count);
            var slotIndex = (match.MatchOrder - 1) / courtCount;
            var hour = Math.Min(17 + slotIndex, 22);
            match.CourtId = courtIds.Count > 0 ? courtIds[(match.MatchOrder - 1) % courtIds.Count] : null;
            match.ScheduledStartTime = roundDate.ToDateTime(new TimeOnly(hour, 0));

            if (match.Team1Id is null || match.Team2Id is null)
            {
                match.Status = "Walkover";
                continue;
            }

            var team1Seed = seedByTeamId[match.Team1Id.Value];
            var team2Seed = seedByTeamId[match.Team2Id.Value];
            var variation = match.RoundNumber * 7 + match.MatchOrder * 3;
            var upset = variation % 5 == 0;
            var lowerSeedWins = team1Seed <= team2Seed;
            var team1Wins = upset ? !lowerSeedWins : lowerSeedWins;
            CompleteMatch(match, team1Wins, variation, recorderId, match.ScheduledStartTime.Value.AddHours(1));
        }

        await db.TournamentMatches.AddRangeAsync(matches);
        tournament.BracketVersion = 1 + matches.Sum(match => match.Sets.Count);
        await db.SaveChangesAsync();

        await ApplyMissingTournamentRatingsAsync(db, ratings, tournament.Id, logger);
        logger.LogInformation("Seeded finished round-robin tournament '{Name}' with {MatchCount} matches.",
            tournament.Name, matches.Count);
    }

    private static async Task SeedOpenRegistrationTournamentAsync(
        SportHubDbContext db,
        ILogger logger,
        IReadOnlyList<User> allPlayers,
        int paymentMethodId,
        int recorderId)
    {
        if (await db.Tournaments.AnyAsync(tournament => tournament.Name == OpenTennisName)) return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var startDate = today.AddDays(14);
        var endDate = today.AddDays(16);
        var registrationDeadline = DateTime.UtcNow.AddDays(10);
        var tournament = new Tournament
        {
            // Tennis đơn tại SportHub Bình Thạnh (sân Tennis 13–14): mỗi người tham gia là 1 đội 1 vận động viên.
            FacilityId = 2,
            SportId = 4,
            Name = OpenTennisName,
            TournamentType = "SingleElimination",
            RegistrationDeadline = registrationDeadline,
            StartDate = startDate,
            EndDate = endDate,
            MaxTeams = 8,
            EntryFee = 200_000m,
            PrizeDescription = "Giải Nhất: 5.000.000đ + Cúp vàng | Giải Nhì: 2.500.000đ | Đồng Giải Ba: 1.000.000đ. Điều lệ: Tennis đơn (1 người tham gia/đội), đấu loại trực tiếp best-of-3, mỗi set 21 điểm, điểm uy tín đội trưởng >= 60.",
            Status = "OpenReg",
            CreatedByStaffId = recorderId,
            CreatedAt = DateTime.UtcNow.AddDays(-2),
            BracketVersion = 0
        };
        db.Tournaments.Add(tournament);
        await db.SaveChangesAsync();

        var teamNames = new[]
        {
            "Tennis Ace Quận 7", "Sài Gòn Baseline", "Bình Thạnh Forehand", "Mùa Đông Volley"
        };
        var players = SlicePlayers(allPlayers, 2, 4);
        var teams = await CreateTeamsAsync(db, tournament, teamNames, players, approved: true,
            DateTime.UtcNow.AddDays(-1), athletesPerTeam: 1);
        await AddConfirmedTeamPaymentsAsync(db, tournament, teams, paymentMethodId, recorderId, "TNOP");
        logger.LogInformation("Seeded open-registration tennis singles tournament '{Name}' with {TeamCount} approved teams (1 athlete each).",
            tournament.Name, teams.Count);
    }

    private static async Task SeedAdditionalBookingFixturesAsync(SportHubDbContext db, ILogger logger)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")));
        var now = DateTime.UtcNow;
        var existingCodes = await db.Bookings
            .AsNoTracking()
            .Where(booking => booking.BookingCode.StartsWith("TV1DEMO"))
            .Select(booking => booking.BookingCode)
            .ToListAsync();
        var existingCodeSet = existingCodes.ToHashSet(StringComparer.Ordinal);

        var courts = await db.Courts.AsNoTracking().ToDictionaryAsync(court => court.Id);
        var policies = await db.PricePolicies
            .AsNoTracking()
            .Include(policy => policy.PriceRuleDetails)
            .Where(policy => policy.IsActive)
            .ToListAsync();
        var fixtures = new List<(int UserId, int CourtId, DateOnly Date, int SlotId, BookingStatus Status, int HoldMinutes)>();

        for (var index = 0; index < 24; index++)
        {
            var dayOffset = -(index + 1);
            var courtId = new[] { 1, 2, 5, 7, 9, 10 }[index % 6];
            var slotId = new[] { 4, 5, 8, 12, 13, 14 }[index % 6];
            var status = (index % 8) switch
            {
                0 => BookingStatus.NoShow,
                1 => BookingStatus.Cancelled,
                _ => BookingStatus.Completed
            };
            fixtures.Add((5 + index % 6, courtId, today.AddDays(dayOffset), slotId, status, 0));
        }

        fixtures.AddRange(
        [
            (5, 1, today.AddDays(1), 12, BookingStatus.Held, 9),
            (6, 1, today.AddDays(1), 13, BookingStatus.Confirmed, 0),
            (7, 2, today.AddDays(1), 14, BookingStatus.Confirmed, 0),
            (8, 9, today.AddDays(2), 12, BookingStatus.Confirmed, 0),
            (9, 10, today.AddDays(4), 1, BookingStatus.Held, 9),
            (10, 7, today.AddDays(5), 16, BookingStatus.Confirmed, 0)
        ]);

        var bookings = new List<Domain.Entities.Booking.Booking>();
        for (var index = 0; index < fixtures.Count; index++)
        {
            var fixture = fixtures[index];
            var bookingCode = $"TV1DEMO{today:yyyyMMdd}{index + 1:000}";
            if (existingCodeSet.Contains(bookingCode)) continue;
            if (!courts.TryGetValue(fixture.CourtId, out var court))
                throw new InvalidOperationException($"Seed court {fixture.CourtId} does not exist.");

            var policy = policies
                .Where(candidate =>
                    candidate.FacilityId == court.FacilityId &&
                    candidate.SportId == court.SportId &&
                    candidate.EffectiveFrom <= fixture.Date)
                .OrderByDescending(candidate => candidate.EffectiveFrom)
                .ThenByDescending(candidate => candidate.Id)
                .FirstOrDefault();
            var rule = policy?.PriceRuleDetails.FirstOrDefault(detail => detail.TimeSlotId == fixture.SlotId)
                ?? throw new InvalidOperationException(
                    $"Seed price is missing for court {fixture.CourtId}, date {fixture.Date}, slot {fixture.SlotId}.");
            var isWeekend = fixture.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var price = decimal.Round(
                rule.HourlyRate * (isWeekend ? 1m + policy!.WeekendSurchargePercent / 100m : 1m),
                2,
                MidpointRounding.AwayFromZero);

            bookings.Add(new Domain.Entities.Booking.Booking
            {
                BookingCode = bookingCode,
                UserId = fixture.UserId,
                TotalAmount = price,
                DiscountAmount = 0m,
                FinalAmount = price,
                HoldExpiresAt = fixture.Status == BookingStatus.Held ? now.AddMinutes(fixture.HoldMinutes) : null,
                BookingStatus = fixture.Status,
                Details =
                [
                    new()
                    {
                        CourtId = fixture.CourtId,
                        PlayDate = fixture.Date,
                        TimeSlotId = fixture.SlotId,
                        SlotPrice = price
                    }
                ]
            });
        }

        if (bookings.Count == 0) return;

        logger.LogInformation("Seeding {Count} additional booking fixtures.", bookings.Count);
        await db.Bookings.AddRangeAsync(bookings);
        await db.SaveChangesAsync();
    }

    private static async Task SaveChangesWithIdentityInsertAsync(
        SportHubDbContext db,
        string tableName)
    {
        if (!IdentityInsertTables.Contains(tableName))
            throw new ArgumentOutOfRangeException(nameof(tableName), "Unsupported identity table.");

        await db.Database.OpenConnectionAsync();
        var identityInsertEnabled = false;

        try
        {
            var enableCommand = string.Concat("SET IDENTITY_INSERT [dbo].[", tableName, "] ON");
            await db.Database.ExecuteSqlRawAsync(enableCommand);
            identityInsertEnabled = true;
            await db.SaveChangesAsync();
        }
        finally
        {
            try
            {
                if (identityInsertEnabled)
                {
                    var disableCommand = string.Concat("SET IDENTITY_INSERT [dbo].[", tableName, "] OFF");
                    await db.Database.ExecuteSqlRawAsync(disableCommand);
                }
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }
}
