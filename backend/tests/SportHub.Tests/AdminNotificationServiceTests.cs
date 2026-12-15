using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Notifications;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

public sealed class AdminNotificationServiceTests
{
    [Fact]
    public async Task Announcement_to_all_active_accounts_is_persisted_and_sent_to_the_same_audience()
    {
        using var db = CreateDatabase();
        await SeedAsync(db);
        using var unitOfWork = new UnitOfWork(db);
        var publisher = new RecordingPublisher();
        var service = new AdminNotificationService(
            unitOfWork,
            publisher,
            NullLogger<AdminNotificationService>.Instance);

        var result = await service.SendAnnouncementAsync(new SendAnnouncementRequest
        {
            Title = "Bảo trì hệ thống",
            Content = "Hệ thống tạm ngừng lúc 23:00.",
            RecipientMode = "AllActiveUsers"
        });

        Assert.Equal(2, result.RecipientCount);
        Assert.Equal(2, await db.UserNotifications.CountAsync());
        Assert.Equal([1, 2], publisher.SentUserIds.Order().ToArray());
        Assert.All(await db.UserNotifications.ToListAsync(), notification =>
        {
            Assert.Equal("Bảo trì hệ thống", notification.Title);
            Assert.False(notification.IsRead);
        });
    }

    [Fact]
    public async Task Announcement_to_selected_users_rejects_inactive_accounts()
    {
        using var db = CreateDatabase();
        await SeedAsync(db);
        using var unitOfWork = new UnitOfWork(db);
        var publisher = new RecordingPublisher();
        var service = new AdminNotificationService(
            unitOfWork,
            publisher,
            NullLogger<AdminNotificationService>.Instance);

        await Assert.ThrowsAsync<SportHub.Domain.Exceptions.ValidationException>(() =>
            service.SendAnnouncementAsync(new SendAnnouncementRequest
            {
                Title = "Thông báo",
                Content = "Nội dung",
                RecipientMode = "SelectedUsers",
                RecipientIds = [1, 3]
            }));

        Assert.Empty(await db.UserNotifications.ToListAsync());
        Assert.Empty(publisher.SentUserIds);
    }

    [Fact]
    public async Task Announcement_uses_selected_template_and_replaces_full_name()
    {
        using var db = CreateDatabase();
        await SeedAsync(db);
        db.NotificationTemplates.Add(new NotificationTemplate
        {
            Id = 2,
            TemplateCode = "PLAYER_REMINDER",
            TitlePattern = "Lời nhắc dành cho {FullName}",
            BodyPattern = "Chào {FullName}, hãy quay lại đặt sân."
        });
        await db.SaveChangesAsync();
        using var unitOfWork = new UnitOfWork(db);
        var publisher = new RecordingPublisher();
        var service = new AdminNotificationService(
            unitOfWork,
            publisher,
            NullLogger<AdminNotificationService>.Instance);

        await service.SendAnnouncementAsync(new SendAnnouncementRequest
        {
            TemplateCode = "PLAYER_REMINDER",
            RecipientMode = "SelectedUsers",
            RecipientIds = [1]
        });

        var notification = await db.UserNotifications.SingleAsync();
        Assert.Equal(2, notification.TemplateId);
        Assert.Equal("Lời nhắc dành cho Player One", notification.Title);
        Assert.Equal("Chào Player One, hãy quay lại đặt sân.", notification.Content);
    }

    private static async Task SeedAsync(SportHubDbContext db)
    {
        db.Roles.Add(new Role { Id = 1, RoleCode = "PLAYER", RoleName = "Player" });
        db.Users.AddRange(
            new User
            {
                Id = 1,
                FullName = "Player One",
                PhoneNumber = "0900000001",
                PasswordHash = "hash",
                IsActive = true,
                UserRole = new UserRole { RoleId = 1 }
            },
            new User
            {
                Id = 2,
                FullName = "Player Two",
                PhoneNumber = "0900000002",
                PasswordHash = "hash",
                IsActive = true,
                UserRole = new UserRole { RoleId = 1 }
            },
            new User
            {
                Id = 3,
                FullName = "Inactive Player",
                PhoneNumber = "0900000003",
                PasswordHash = "hash",
                IsActive = false,
                UserRole = new UserRole { RoleId = 1 }
            });
        db.NotificationTemplates.Add(new NotificationTemplate
        {
            Id = 1,
            TemplateCode = "ADMIN_ANNOUNCEMENT",
            TitlePattern = "{Title}",
            BodyPattern = "{Content}"
        });
        await db.SaveChangesAsync();
    }

    private static SportHubDbContext CreateDatabase()
        => new(new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private sealed class RecordingPublisher : INotificationPublisher
    {
        public List<int> SentUserIds { get; } = [];

        public Task SendToUserAsync(int userId, string title, string content)
        {
            SentUserIds.Add(userId);
            return Task.CompletedTask;
        }

        public Task SendToUsersAsync(IEnumerable<int> userIds, string title, string content)
        {
            SentUserIds.AddRange(userIds);
            return Task.CompletedTask;
        }

        public Task BroadcastCourtStatusAsync(int courtId, string status) => Task.CompletedTask;
    }
}
