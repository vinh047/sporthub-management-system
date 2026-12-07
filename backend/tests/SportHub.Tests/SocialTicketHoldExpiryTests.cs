using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Enums;
using SportHub.Infrastructure.BackgroundJobs;
using SportHub.Infrastructure.Persistence;

namespace SportHub.Tests;

public sealed class SocialTicketHoldExpiryTests
{
    [Fact]
    public async Task Expiry_job_cancels_stale_holds_and_releases_vouchers_but_preserves_confirmed_payments()
    {
        var databaseName = $"social-hold-expiry-{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        using (var setupContext = new SportHubDbContext(options))
        {
            await setupContext.Database.EnsureCreatedAsync();
            setupContext.SocialSessions.Add(new SocialSession { Id = 1, Title = "Expiry test session" });
            setupContext.UserVouchers.AddRange(
                new UserVoucher { Id = 1, UserId = 1, PromotionId = 1, IsUsed = true },
                new UserVoucher { Id = 2, UserId = 2, PromotionId = 1, IsUsed = true });
            setupContext.SocialParticipants.AddRange(
                new SocialParticipant
                {
                    Id = 1,
                    SessionId = 1,
                    UserId = 1,
                    Status = "PendingPayment",
                    RegisteredAt = DateTime.UtcNow.AddMinutes(-20),
                    UserVoucherId = 1
                },
                new SocialParticipant
                {
                    Id = 2,
                    SessionId = 1,
                    UserId = 2,
                    Status = "PendingPayment",
                    RegisteredAt = DateTime.UtcNow.AddMinutes(-20),
                    UserVoucherId = 2
                });
            setupContext.PaymentTransactions.AddRange(
                new PaymentTransaction
                {
                    Id = 1,
                    SocialParticipantId = 1,
                    PaymentMethodId = 1,
                    Amount = 100,
                    Status = PaymentStatus.Pending
                },
                new PaymentTransaction
                {
                    Id = 2,
                    SocialParticipantId = 2,
                    PaymentMethodId = 1,
                    Amount = 100,
                    Status = PaymentStatus.Confirmed
                });
            await setupContext.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddDbContext<SportHubDbContext>(builder => builder.UseInMemoryDatabase(databaseName));
        using var provider = services.BuildServiceProvider();
        var job = new SocialTicketHoldExpiryJob(
            provider,
            NullLogger<SocialTicketHoldExpiryJob>.Instance);

        await job.ProcessExpiredHoldsAsync();

        using var resultContext = new SportHubDbContext(options);
        var expired = await resultContext.SocialParticipants.SingleAsync(item => item.Id == 1);
        var payment = await resultContext.PaymentTransactions.SingleAsync(item => item.Id == 1);
        var voucher = await resultContext.UserVouchers.SingleAsync(item => item.Id == 1);
        var confirmedPaymentParticipant = await resultContext.SocialParticipants.SingleAsync(item => item.Id == 2);
        var preservedVoucher = await resultContext.UserVouchers.SingleAsync(item => item.Id == 2);

        Assert.Equal("Cancelled", expired.Status);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.False(voucher.IsUsed);
        Assert.Equal("PendingPayment", confirmedPaymentParticipant.Status);
        Assert.True(preservedVoucher.IsUsed);
    }
}
