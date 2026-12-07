using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportHub.Application.Common;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Infrastructure.BackgroundJobs;
using SportHub.Infrastructure.Identity;
using SportHub.Infrastructure.Payments;
using SportHub.Infrastructure.Persistence;
using SportHub.Infrastructure.Persistence.Repositories;
using System.Text;


namespace SportHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // EF Core — SQL Server
        services.AddDbContext<SportHubDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection"),
                b => b.MigrationsAssembly(typeof(SportHubDbContext).Assembly.FullName)));
        services.AddSingleton<IOptions<VnPayOptions>>(Options.Create(new VnPayOptions
        {
            TmnCode = configuration["VNPay:TmnCode"] ?? string.Empty,
            HashSecret = configuration["VNPay:HashSecret"] ?? string.Empty,
            PaymentUrl = configuration["VNPay:PaymentUrl"] ?? string.Empty,
            RefundUrl = configuration["VNPay:RefundUrl"] ?? "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction",
            ReturnUrl = configuration["VNPay:ReturnUrl"] ?? string.Empty,
            IpnUrl = configuration["VNPay:IpnUrl"] ?? string.Empty,
            Version = configuration["VNPay:Version"] ?? "2.1.0"
        }));
        services.AddSingleton(new HttpClient());
        services.AddScoped<IVnPayGateway, VnPayGateway>();
        services.AddSingleton<IOptions<VietQrOptions>>(Options.Create(new VietQrOptions
        {
            BankId = configuration["VietQR:BankId"] ?? "970422",
            AccountNo = configuration["VietQR:AccountNo"] ?? "0000000000",
            AccountName = configuration["VietQR:AccountName"] ?? "SPORTHUB",
            Template = configuration["VietQR:Template"] ?? "compact2"
        }));
        services.AddSingleton<IVietQrGenerator, VietQrGenerator>();

        // Unit of Work & Repositories
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IFacilityRepository, FacilityRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddScoped<ICourtRepository, CourtRepository>();
        services.AddScoped<ISocialSessionRepository, SocialSessionRepository>();
        services.AddScoped<ISocialTicketRepository, SocialTicketRepository>();
        services.AddScoped<ISocialAttendanceService, SocialAttendanceService>();
        services.AddScoped<IPlayerRatingService, PlayerRatingService>();
        services.AddScoped<ITournamentRepository, TournamentRepository>();
        services.AddScoped<ICheckInRepository, CheckInRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();

        // JWT & mật khẩu
        services.AddSingleton<IJwtTokenProvider, JwtTokenProvider>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        var passwordResetOptions = new PasswordResetOptions
        {
            OtpSecret = configuration["PasswordReset:OtpSecret"] ?? string.Empty,

            OtpExpiryMinutes = int.TryParse(
        configuration["PasswordReset:OtpExpiryMinutes"], out var expiry)
            ? expiry : 5,

            ResendCooldownSeconds = int.TryParse(
        configuration["PasswordReset:ResendCooldownSeconds"], out var cooldown)
            ? cooldown : 60,

            MaxAttempts = int.TryParse(
        configuration["PasswordReset:MaxAttempts"], out var attempts)
            ? attempts : 5,

            MaxRequestsPerHour = int.TryParse(
        configuration["PasswordReset:MaxRequestsPerHour"], out var requests)
            ? requests : 3
        };

        if (string.IsNullOrWhiteSpace(passwordResetOptions.OtpSecret) ||
            Encoding.UTF8.GetByteCount(passwordResetOptions.OtpSecret) < 32)
        {
            throw new InvalidOperationException(
                "PasswordReset:OtpSecret chưa được cấu hình hoặc ngắn hơn 32 byte. " +
                "Hãy đặt biến môi trường PasswordReset__OtpSecret hoặc dùng dotnet user-secrets.");
        }

        services.Configure<PasswordResetOptions>(options =>
        {
            options.OtpSecret = passwordResetOptions.OtpSecret;
            options.OtpExpiryMinutes = passwordResetOptions.OtpExpiryMinutes;
            options.ResendCooldownSeconds = passwordResetOptions.ResendCooldownSeconds;
            options.MaxAttempts = passwordResetOptions.MaxAttempts;
            options.MaxRequestsPerHour = passwordResetOptions.MaxRequestsPerHour;
        });


        services.AddSingleton<IOtpHasher, HmacOtpHasher>();
        services.AddSingleton(new AuthOptions
        {
            EnableDemoAccounts = string.Equals(
                configuration["Auth:EnableDemoAccounts"], "true", StringComparison.OrdinalIgnoreCase)
        });

        var useDevelopmentSender = string.Equals(
    configuration["PasswordReset:UseDevelopmentSender"],
    "true",
    StringComparison.OrdinalIgnoreCase
);

        if (useDevelopmentSender)
        {
            services.AddScoped<
                IPasswordResetOtpSender,
                DevelopmentPasswordResetOtpSender
            >();
        }
        else
        {
            services.AddScoped<
                IPasswordResetOtpSender,
                UnconfiguredPasswordResetOtpSender
            >();
        }

        // Background Jobs
        services.AddHostedService<HoldSlotExpiryJob>();
        services.AddHostedService<NoShowScannerJob>();
        services.AddHostedService<BirthdayVoucherJob>();
        services.AddHostedService<WinBackVoucherJob>();

        return services;
    }
}
