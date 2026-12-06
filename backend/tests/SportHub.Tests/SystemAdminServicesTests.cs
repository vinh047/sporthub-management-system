using Microsoft.EntityFrameworkCore;
using SportHub.Application.DTOs.Notifications;
using SportHub.Application.DTOs.System;
using SportHub.Application.Services;
using SportHub.Domain.Entities.System;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

public sealed class SystemAdminServicesTests
{
    [Fact]
    public async Task Updating_a_setting_persists_the_value()
    {
        using var db = CreateDatabase();
        db.SystemSettings.Add(new SystemSetting
        {
            ParamKey = "HOLD_DURATION_MINUTES",
            ParamValue = "10"
        });
        await db.SaveChangesAsync();
        using var unitOfWork = new UnitOfWork(db);
        var service = new SystemSettingService(unitOfWork);

        var updated = await service.UpdateAsync(
            "hold_duration_minutes",
            new UpdateSystemSettingRequest { ParamValue = "15" });

        Assert.Equal("15", updated.ParamValue);
        Assert.True(updated.IsRuntimeApplied);
    }

    [Fact]
    public async Task Cancellation_setting_cannot_make_partial_refund_window_equal_free_refund_window()
    {
        using var db = CreateDatabase();
        db.SystemSettings.AddRange(
            new SystemSetting { ParamKey = "CANCELLATION_FREE_HOURS", ParamValue = "24" },
            new SystemSetting { ParamKey = "CANCELLATION_PENALTY_50PCT", ParamValue = "6" });
        await db.SaveChangesAsync();
        using var unitOfWork = new UnitOfWork(db);
        var service = new SystemSettingService(unitOfWork);

        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateAsync(
            "CANCELLATION_PENALTY_50PCT",
            new UpdateSystemSettingRequest { ParamValue = "24" }));
    }

    [Fact]
    public async Task Notification_template_code_is_normalized_and_text_can_be_updated()
    {
        using var db = CreateDatabase();
        using var unitOfWork = new UnitOfWork(db);
        var service = new NotificationTemplateService(unitOfWork);
        var created = await service.CreateAsync(new CreateNotificationTemplateRequest
        {
            TemplateCode = "social_reminder",
            TitlePattern = "Nhắc lịch",
            BodyPattern = "Xin chào {FullName}"
        });

        var updated = await service.UpdateAsync(
            "social_reminder",
            new UpdateNotificationTemplateRequest
            {
                TitlePattern = "Nhắc lịch chơi",
                BodyPattern = "Chào {FullName}, buổi chơi sắp bắt đầu."
            });

        Assert.Equal("SOCIAL_REMINDER", created.TemplateCode);
        Assert.Equal("Nhắc lịch chơi", updated.TitlePattern);
        Assert.Equal("SOCIAL_REMINDER", (await db.NotificationTemplates.SingleAsync()).TemplateCode);
    }

    private static SportHubDbContext CreateDatabase()
        => new(new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
}
