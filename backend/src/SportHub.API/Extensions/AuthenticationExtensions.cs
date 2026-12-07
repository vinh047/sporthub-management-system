using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using SportHub.Application.Interfaces.Repositories;
using System.Security.Claims;
using System.Text;

namespace SportHub.API.Extensions;

public static class AuthenticationExtensions
{
    private const int MinimumSecretBytes = 32;
    private static readonly TimeSpan AccountStateCacheDuration = TimeSpan.FromSeconds(15);

    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwtConfig = configuration.GetSection("Jwt");
        var secret = jwtConfig["Secret"];

        // Production không chứa khoá trong appsettings.json: đọc từ biến môi trường
        // (Jwt__Secret) hoặc user-secrets. Thiếu thì dừng ngay khi khởi động.
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < MinimumSecretBytes)
            throw new InvalidOperationException(
                "Jwt:Secret chưa được cấu hình hoặc ngắn hơn 32 byte. " +
                "Hãy đặt biến môi trường Jwt__Secret hoặc dùng 'dotnet user-secrets set Jwt:Secret <chuỗi ngẫu nhiên>'.");

        services.AddMemoryCache();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtConfig["Issuer"],
                    ValidateAudience = true,
                    ValidAudience = jwtConfig["Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                options.Events = new JwtBearerEvents
                {
                    // Cho phép SignalR gửi token qua query string 'access_token'
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    },

                    // Token còn hạn nhưng tài khoản đã bị khoá / đổi vai trò / đổi cơ sở giữa phiên
                    // thì từ chối ngay (401) để người dùng đăng nhập lại.
                    OnTokenValidated = async context =>
                    {
                        var failure = await GetSessionFailureAsync(context.HttpContext, context.Principal);
                        if (failure is not null)
                            context.Fail(failure);
                    }
                };
            });

        services.AddAuthorization();

        return services;
    }

    private sealed record AccountState(bool Exists, bool IsActive, int? ReputationScore, string? Role, int? FacilityId);

    private static async Task<string?> GetSessionFailureAsync(HttpContext httpContext, ClaimsPrincipal? principal)
    {
        if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return "Token không chứa định danh người dùng.";

        var cache = httpContext.RequestServices.GetRequiredService<IMemoryCache>();
        var state = await cache.GetOrCreateAsync($"auth-state-{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = AccountStateCacheDuration;
            var uow = httpContext.RequestServices.GetRequiredService<IUnitOfWork>();
            var user = await uow.Users.GetWithProfileAsync(userId);
            if (user is null)
                return new AccountState(false, false, null, null, null);
            var role = user.UserRole?.Role?.RoleCode;
            return new AccountState(true, user.IsActive, user.PlayerProfile?.ReputationScore, role,
                role == "STAFF" ? user.StaffProfile?.ManagedFacilityId : null);
        });

        if (state is null || !state.Exists)
            return "Tài khoản không tồn tại.";
        if (!state.IsActive)
            return "Tài khoản đã bị vô hiệu hóa.";
        if (state.ReputationScore is < 40)
            return "Tài khoản bị khóa do điểm uy tín dưới 40.";
        if (!string.Equals(state.Role, principal!.FindFirstValue(ClaimTypes.Role), StringComparison.Ordinal))
            return "Vai trò tài khoản đã thay đổi. Vui lòng đăng nhập lại.";

        var facilityClaim = principal.FindFirstValue("facilityId");
        var claimFacility = int.TryParse(facilityClaim, out var parsedFacility) ? parsedFacility : (int?)null;
        if (state.Role == "STAFF" && claimFacility != state.FacilityId)
            return "Cơ sở được phân công đã thay đổi. Vui lòng đăng nhập lại.";

        return null;
    }
}
