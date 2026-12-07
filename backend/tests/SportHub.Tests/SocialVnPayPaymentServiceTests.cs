using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;

namespace SportHub.Tests;

public sealed class SocialVnPayPaymentServiceTests
{
    [Fact]
    public async Task Create_uses_vnpay_and_reuses_the_existing_pending_link()
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var gateway = new Gateway();
        var service = new SocialVnPayPaymentService(uow, new SocialTicketRepository(db), gateway);

        var first = await service.CreatePaymentAsync(1, 1, "127.0.0.1");
        var second = await service.CreatePaymentAsync(1, 1, "127.0.0.1");

        Assert.Equal(first, second);
        Assert.Equal(12500000, gateway.Amount);
        Assert.Equal(1, gateway.CreateCount);
        Assert.StartsWith(SocialVnPayPaymentService.ReferencePrefix, (await db.PaymentTransactions.SingleAsync()).ReferenceCode);
    }

    [Fact]
    public async Task Ipn_requires_signature_and_exact_amount_and_is_idempotent()
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var service = new SocialVnPayPaymentService(uow, new SocialTicketRepository(db), new Gateway());
        var link = await service.CreatePaymentAsync(1, 1, "127.0.0.1");

        var invalidSignature = Parameters(link, validSignature: false);
        Assert.Equal("97", (await service.ProcessIpnAsync(invalidSignature)).RspCode);
        var wrongAmount = Parameters(link);
        wrongAmount["vnp_Amount"] = "1";
        Assert.Equal("04", (await service.ProcessIpnAsync(wrongAmount)).RspCode);
        Assert.Equal(PaymentStatus.Pending, (await db.PaymentTransactions.SingleAsync()).Status);

        var success = Parameters(link);
        var returned = await service.ValidateReturnAsync(success);
        Assert.True(returned.IsValid);
        Assert.True(returned.PaymentReportedSuccessful);
        Assert.Equal(PaymentStatus.Pending, (await db.PaymentTransactions.SingleAsync()).Status);
        Assert.Equal("00", (await service.ProcessIpnAsync(success)).RspCode);
        Assert.Equal("00", (await service.ProcessIpnAsync(success)).RspCode);
        success["vnp_ResponseCode"] = "24";
        Assert.Equal("00", (await service.ProcessIpnAsync(success)).RspCode);
        Assert.Equal(PaymentStatus.Confirmed, (await db.PaymentTransactions.SingleAsync()).Status);
        Assert.Equal("Confirmed", (await db.SocialParticipants.SingleAsync()).Status);
    }

    [Fact]
    public async Task Ipn_does_not_confirm_a_ticket_after_its_hold_expires()
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var service = new SocialVnPayPaymentService(uow, new SocialTicketRepository(db), new Gateway());
        var link = await service.CreatePaymentAsync(1, 1, "127.0.0.1");
        (await db.SocialParticipants.SingleAsync()).RegisteredAt = DateTime.UtcNow.AddMinutes(-11);
        await db.SaveChangesAsync();

        Assert.Equal("02", (await service.ProcessIpnAsync(Parameters(link))).RspCode);
        Assert.Equal(PaymentStatus.Pending, (await db.PaymentTransactions.SingleAsync()).Status);
        Assert.Equal("PendingPayment", (await db.SocialParticipants.SingleAsync()).Status);
    }

    [Fact]
    public async Task Another_player_cannot_create_a_vnpay_link_for_the_ticket()
    {
        using var db = await CreateDatabaseAsync();
        using var uow = new UnitOfWork(db);
        var service = new SocialVnPayPaymentService(uow, new SocialTicketRepository(db), new Gateway());

        await Assert.ThrowsAsync<NotFoundException>(() => service.CreatePaymentAsync(1, 2, "127.0.0.1"));
    }

    private static Dictionary<string, string> Parameters(
        SocialVnPayPaymentLinkResponse link, bool validSignature = true) => new()
    {
        ["vnp_TxnRef"] = (link.PaymentUrl.Split('/').Last()),
        ["vnp_Amount"] = "12500000",
        ["vnp_ResponseCode"] = "00",
        ["vnp_TransactionStatus"] = "00",
        ["vnp_TransactionNo"] = "social-provider-transaction",
        ["vnp_PayDate"] = DateTime.Now.ToString("yyyyMMddHHmmss"),
        ["signature-invalid"] = validSignature ? "false" : "true"
    };

    private static async Task<SportHubDbContext> CreateDatabaseAsync()
    {
        var db = new SportHubDbContext(new DbContextOptionsBuilder<SportHubDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);
        var user = new User
        {
            Id = 1, FullName = "Social player", PhoneNumber = "0900000001", PasswordHash = "test"
        };
        var facility = new Facility { Name = "Social facility", Address = "Address", Hotline = "0900000000" };
        var sport = new Sport { SportCode = "TEST", SportName = "Test" };
        var session = new SocialSession
        {
            Facility = facility, Sport = sport, CreatedByStaff = user, Title = "Social game",
            PlayDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1).AddHours(7)),
            StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 0),
            Status = "Published", MaxParticipants = 8, FeePerSlot = 125000
        };
        var ticket = new SocialParticipant
        {
            Id = 1, Session = session, User = user, Status = "PendingPayment",
            RegisteredAt = DateTime.UtcNow
        };
        var method = new PaymentMethod { Id = 1, MethodCode = "VNPAY", MethodName = "VNPay", IsActive = true };
        db.AddRange(ticket, method, new PaymentTransaction
        {
            SocialParticipant = ticket, PaymentMethod = method, Amount = 125000,
            ReferenceCode = "SOC000001", Status = PaymentStatus.Pending
        });
        await db.SaveChangesAsync();
        return db;
    }

    private sealed class Gateway : IVnPayGateway
    {
        public long Amount { get; private set; }
        public int CreateCount { get; private set; }

        public string CreatePaymentUrl(string transactionReference, long amount, string orderInfo, string clientIp, DateTime createdAt, DateTime expiresAt)
        {
            Amount = amount;
            CreateCount++;
            return "https://sandbox.example/" + transactionReference;
        }

        public bool IsValidSignature(IReadOnlyDictionary<string, string> parameters)
            => !parameters.ContainsKey("signature-invalid") || parameters["signature-invalid"] == "false";

        public Task<VnPayRefundResult> RefundAsync(VnPayRefundRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
