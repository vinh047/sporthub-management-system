using Microsoft.Extensions.DependencyInjection;
using SportHub.Application.Interfaces.Services;
using SportHub.Application.Services;

namespace SportHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IStaffProfileService, StaffProfileService>();
        services.AddScoped<IPlayerProfileService, PlayerProfileService>();
        services.AddScoped<IFacilityService, FacilityService>();
        services.AddScoped<ICourtService, CourtService>();
        services.AddScoped<IPricingService, PricingService>();
        services.AddScoped<IPromotionService, PromotionService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<ITournamentPaymentService, TournamentPaymentService>();
        services.AddScoped<ICheckInService, CheckInService>();
        services.AddScoped<IPosService, PosService>();
        services.AddScoped<ITournamentService, TournamentService>();
        services.AddScoped<ITournamentBracketService, TournamentBracketService>();
        services.AddScoped<ITournamentHoldService, TournamentHoldService>();
        services.AddScoped<IReputationService, ReputationService>();
        services.AddScoped<IBookingNoShowService, BookingNoShowService>();
        services.AddScoped<ILoyaltyService, LoyaltyService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<ISystemSettingService, SystemSettingService>();
        services.AddScoped<ISystemAuditLogService, SystemAuditLogService>();
        services.AddScoped<INotificationTemplateService, NotificationTemplateService>();
        services.AddScoped<IAdminNotificationService, AdminNotificationService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IStaffPermissionService, StaffPermissionService>();
        services.AddScoped<ISocialSessionService, SocialSessionService>();
        services.AddScoped<ISocialTicketService, SocialTicketService>();
        services.AddScoped<ISocialVnPayPaymentService, SocialVnPayPaymentService>();

        return services;
    }
}
