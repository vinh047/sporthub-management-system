
using Microsoft.Extensions.Logging;
using SportHub.Application.DTOs.Auth;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Auth;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class AuthService(
    IUnitOfWork uow,
    IJwtTokenProvider jwt,
    IPasswordHasher passwordHasher,
    IOtpHasher otpHasher,
    IPasswordResetOtpSender otpSender,
    ILogger<AuthService> logger,
    INotificationService? notificationService = null) : IAuthService
{
    private const string PlayerRole = "PLAYER";
    private const string StaffRole = "STAFF";
    private const int OtpExpiryMinutes = 5;
    private const int ResendCooldownSeconds = 60;
    private const int MaxOtpAttempts = 5;
    private const int MaxOtpRequestsPerHour = 3;

    // Tài khoản Demo
    private static readonly Dictionary<string, (string FullName, string RoleCode, string[] Passwords)>
        DemoAccounts = new()
        {
            ["0900000000"] = ("Quản trị viên SportHub", "ADMIN",
                ["Admin@123", "Test@1234"]),

            ["0900000001"] = ("Super Admin", "ADMIN",
                ["Test@1234", "Admin@123"]),

            ["0900000002"] = ("Nhân viên lễ tân SportHub", "STAFF",
                ["Staff@123", "Test@1234"]),

            ["0911111111"] = ("Nguyen Van An (Lễ tân)", "STAFF",
                ["Test@1234", "Staff@123"]),

            ["0922222201"] = ("Phạm Minh Dũng", "PLAYER",
                ["Test@1234"]),

            ["0922222202"] = ("Hoàng Thị Lan", "PLAYER",
                ["Test@1234"])
        };

    // Đăng ký
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var phone = request.PhoneNumber?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;
        var confirmPassword = request.ConfirmPassword ?? string.Empty;

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(fullName))
            errors.Add("Vui lòng nhập họ tên.");

        if (fullName.Length > 100)
            errors.Add("Họ tên không được vượt quá 100 ký tự.");

        if (phone.Length < 9 || phone.Length > 15 ||
            !phone.All(char.IsDigit))
        {
            errors.Add("Số điện thoại không hợp lệ.");
        }

        if (password.Length < 6)
            errors.Add("Mật khẩu phải có ít nhất 6 ký tự.");

        if (password != confirmPassword)
            errors.Add("Mật khẩu xác nhận không khớp.");

        if (request.DateOfBirth.HasValue && request.DateOfBirth.Value > DateOnly.FromDateTime(DateTime.Today))
        {
            errors.Add("Ngày sinh không được lớn hơn ngày hiện tại.");
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (await uow.Users.GetByPhoneNumberAsync(phone) is not null)
            throw new ConflictException("Số điện thoại đã được đăng ký.");

        var playerRole = await uow.Users.GetRoleByCodeAsync(PlayerRole)
            ?? throw new InvalidOperationException(
                "Chưa có vai trò PLAYER trong database.");

        var user = new User
        {
            FullName = fullName,
            PhoneNumber = phone,
            PasswordHash = passwordHasher.Hash(password),
            IsActive = true,

            UserRole = new UserRole
            {
                Role = playerRole
            },

            PlayerProfile = new PlayerProfile
            {
                DateOfBirth = request.DateOfBirth,
                ReputationScore = 100,
                NumericSkillRating = 2.00m,
                SkillLevel = "Beginner",
                TotalMatchesPlayed = 0,
                TotalNoShows = 0,
                LoyaltyPoints = 0,
                CurrentTier = "Bronze"
            }
        };

        await uow.Users.AddAsync(user);
        await uow.SaveChangesAsync();

        if (notificationService is not null)
        {
            try
            {
                await notificationService.SendToUserAsync(
                    user.Id,
                    "WELCOME",
                    new Dictionary<string, string> { ["FullName"] = user.FullName });
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not create welcome notification for user {UserId}.", user.Id);
            }
        }

        logger.LogInformation(
            "User {Phone} registered successfully", phone);

        return BuildAuthResponse(user, PlayerRole, null);
    }

    // Đăng nhập
    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var phone = request.PhoneNumber?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        var user = await uow.Users.GetForLoginAsync(phone);

        // Kiểm tra và tạo tài khoản Demo nếu chưa tồn tại
        if (DemoAccounts.TryGetValue(phone, out var demo) &&
            demo.Passwords.Contains(password))
        {
            var roleEntity = await uow.Users.GetRoleByCodeAsync(demo.RoleCode);

            if (user is null && roleEntity is not null)
            {
                var firstFacility =
                    (await uow.Facilities.GetFacilitiesAsync(activeOnly: false))
                    .FirstOrDefault();

                user = new User
                {
                    FullName = demo.FullName,
                    PhoneNumber = phone,
                    PasswordHash = passwordHasher.Hash(password),
                    IsActive = true,

                    UserRole = new UserRole
                    {
                        Role = roleEntity
                    },

                    PlayerProfile = demo.RoleCode == PlayerRole
                        ? new PlayerProfile()
                        : null,

                    StaffProfile = demo.RoleCode == StaffRole
                        ? new StaffProfile
                        {
                            ManagedFacilityId = firstFacility?.Id ?? 1,
                            Position = "Lễ tân"
                        }
                        : null
                };

                await uow.Users.AddAsync(user);
                await uow.SaveChangesAsync();
            }
            else if (user is not null)
            {
                // Chỉ bổ sung Role nếu tài khoản chưa có.
                // Không đồng bộ hoặc ghi đè mật khẩu Demo.
                if (user.UserRole is null && roleEntity is not null)
                {
                    user.UserRole = new UserRole
                    {
                        Role = roleEntity
                    };

                    await uow.SaveChangesAsync();
                }
            }
        }

        // Kiểm tra tài khoản và mật khẩu
        if (user is null ||
            !passwordHasher.Verify(password, user.PasswordHash))
        {
            throw new UnauthorizedException(
                "Sai số điện thoại hoặc mật khẩu.");
        }

        // Kiểm tra điểm uy tín
        if (user.PlayerProfile is not null &&
            user.PlayerProfile.ReputationScore < 40)
        {
            if (user.IsActive)
            {
                user.IsActive = false;
                await uow.SaveChangesAsync();
            }

            throw new ForbiddenException(
                "Tài khoản bị khóa do điểm uy tín dưới 40.");
        }

        // Kiểm tra tài khoản bị Admin khóa
        if (!user.IsActive)
        {
            throw new ForbiddenException(
                "Tài khoản đã bị vô hiệu hóa. Vui lòng liên hệ Admin.");
        }

        // Nâng cấp mật khẩu SHA256 cũ lên BCrypt
        if (passwordHasher.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = passwordHasher.Hash(password);
            await uow.SaveChangesAsync();
        }

        var role = RoleOf(user);
        var facilityId = FacilityOf(user, role);

        return BuildAuthResponse(user, role, facilityId);
    }

    // Lấy thông tin người dùng hiện tại
    public async Task<MeResponse> GetMeAsync(int userId)
    {
        var user = await uow.Users.GetWithProfileAsync(userId)
            ?? throw new NotFoundException("Tài khoản", userId);

        var role = RoleOf(user);
        var p = user.PlayerProfile;

        var player = p is null
            ? null
            : new PlayerSummary(
                p.ReputationScore,
                p.NumericSkillRating,
                p.SkillLevel,
                p.LoyaltyPoints,
                p.CurrentTier,
                p.TotalMatchesPlayed);

        return new MeResponse(
            user.Id,
            user.FullName,
            user.PhoneNumber,
            role,
            FacilityOf(user, role),
            player,
            user.AvatarUrl);
    }

    // Cập nhật thông tin môn thể thao
    public async Task UpdateSportProfileAsync(
        int userId,
        UpdateSportProfileRequest request)
    {
        if (!request.Sports.Any())
        {
            throw new ValidationException(
                ["Phải chọn ít nhất 1 môn thể thao."]);
        }

        // TODO: Upsert UserFavoriteSport records
        await uow.SaveChangesAsync();
    }

    // Cập nhật thông tin tài khoản
    public async Task<MeResponse> UpdateAccountAsync(
        int userId,
        UpdateAccountRequest request)
    {
        var user = await uow.Users.GetWithProfileAsync(userId)
            ?? throw new NotFoundException("Tài khoản", userId);

        var fullName = request.FullName?.Trim() ?? string.Empty;
        var phone = request.PhoneNumber?.Trim() ?? string.Empty;

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(fullName))
            errors.Add("Vui lòng nhập họ tên.");

        if (fullName.Length > 100)
            errors.Add("Họ tên không được vượt quá 100 ký tự.");

        if (phone.Length < 9 || phone.Length > 15 ||
            !phone.All(char.IsDigit))
        {
            errors.Add("Số điện thoại không hợp lệ.");
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (phone != user.PhoneNumber)
        {
            var existingUser =
                await uow.Users.GetByPhoneNumberAsync(phone);

            if (existingUser is not null)
            {
                throw new ConflictException(
                    "Số điện thoại đã được tài khoản khác sử dụng.");
            }
        }

        user.FullName = fullName;
        user.PhoneNumber = phone;

        uow.Users.Update(user);
        await uow.SaveChangesAsync();

        logger.LogInformation(
            "User {UserId} updated account information", userId);

        return await GetMeAsync(userId);
    }

    // Đổi mật khẩu
    public async Task ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request)
    {
        var user = await uow.Users.GetByIdAsync(userId)
            ?? throw new NotFoundException("Tài khoản", userId);

        var currentPassword = request.CurrentPassword ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;
        var confirmPassword = request.ConfirmNewPassword ?? string.Empty;

        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(currentPassword))
            errors.Add("Vui lòng nhập mật khẩu hiện tại.");

        if (newPassword.Length < 6)
            errors.Add("Mật khẩu mới phải có ít nhất 6 ký tự.");

        if (newPassword != confirmPassword)
            errors.Add("Mật khẩu xác nhận không khớp.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (!passwordHasher.Verify(currentPassword, user.PasswordHash))
        {
            throw new UnauthorizedException(
                "Mật khẩu hiện tại không chính xác.");
        }

        if (passwordHasher.Verify(newPassword, user.PasswordHash))
        {
            throw new ValidationException(
                ["Mật khẩu mới phải khác mật khẩu hiện tại."]);
        }

        user.PasswordHash = passwordHasher.Hash(newPassword);

        uow.Users.Update(user);
        await uow.SaveChangesAsync();

        logger.LogInformation(
            "User {UserId} changed password successfully", userId);
    }

    // Yêu cầu OTP đặt lại mật khẩu
    public async Task RequestPasswordResetAsync(
        ForgotPasswordRequest request)
    {
        var phone = request.PhoneNumber?.Trim() ?? string.Empty;

        if (phone.Length < 9 || phone.Length > 15 ||
            !phone.All(char.IsDigit))
        {
            // Không tiết lộ thông tin tài khoản.
            return;
        }

        // Chỉ tìm tài khoản có thật, không tạo tài khoản Demo.
        var user = await uow.Users.GetForLoginAsync(phone);

        if (user is null ||
            !user.IsActive ||
            user.PlayerProfile is null ||
            user.UserRole?.Role?.RoleCode != PlayerRole)
        {
            return;
        }

        var now = DateTime.UtcNow;

        var existingOtps =
            await uow.PasswordResetOtps.GetActiveByUserIdAsync(user.Id);

        // Giới hạn tối đa 3 yêu cầu trong 1 giờ.
        var recentRequests = existingOtps.Count(x =>
            x.CreatedAt >= now.AddHours(-1));

        if (recentRequests >= MaxOtpRequestsPerHour)
            return;

        // Giới hạn thời gian gửi lại OTP.
        var latestRequest = existingOtps
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefault();

        if (latestRequest is not null &&
            latestRequest.CreatedAt.AddSeconds(ResendCooldownSeconds) > now)
        {
            return;
        }

        // Thu hồi tất cả OTP cũ chưa sử dụng.
        foreach (var oldOtp in existingOtps)
        {
            oldOtp.RevokedAt = now;
            uow.PasswordResetOtps.Update(oldOtp);
        }

        var otp = otpHasher.GenerateOtp();

        var resetOtp = new PasswordResetOtp
        {
            UserId = user.Id,
            OtpHash = otpHasher.Hash(otp, user.Id),
            ExpiresAt = now.AddMinutes(OtpExpiryMinutes),
            FailedAttempts = 0
        };

        await uow.PasswordResetOtps.AddAsync(resetOtp);
        await uow.SaveChangesAsync();

        // Lưu OTP trước khi gửi SMS.
        try
        {
            await otpSender.SendAsync(user.PhoneNumber, otp);
        }
        catch (Exception exception)
        {
            // Nếu gửi SMS thất bại, thu hồi OTP vừa tạo.
            resetOtp.RevokedAt = DateTime.UtcNow;

            uow.PasswordResetOtps.Update(resetOtp);
            await uow.SaveChangesAsync();

            logger.LogError(
                exception,
                "Could not send password reset OTP for user {UserId}.",
                user.Id);

            throw new InvalidOperationException(
                "Không thể gửi mã xác minh. Vui lòng thử lại sau.");
        }

        logger.LogInformation(
            "Password reset OTP requested for user {UserId}.",
            user.Id);
    }

    // Xác minh OTP và đặt lại mật khẩu
    public async Task ResetPasswordAsync(
        ResetPasswordRequest request)
    {
        var phone = request.PhoneNumber?.Trim() ?? string.Empty;
        var otp = request.Otp?.Trim() ?? string.Empty;
        var newPassword = request.NewPassword ?? string.Empty;
        var confirmPassword = request.ConfirmNewPassword ?? string.Empty;

        var errors = new List<string>();

        if (phone.Length < 9 || phone.Length > 15 ||
            !phone.All(char.IsDigit))
        {
            errors.Add("Số điện thoại không hợp lệ.");
        }

        if (otp.Length != 6 || !otp.All(char.IsDigit))
            errors.Add("Mã xác minh phải gồm 6 chữ số.");

        if (newPassword.Length < 6)
            errors.Add("Mật khẩu mới phải có ít nhất 6 ký tự.");

        if (newPassword != confirmPassword)
            errors.Add("Mật khẩu xác nhận không khớp.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var user = await uow.Users.GetForLoginAsync(phone);

        if (user is null ||
            !user.IsActive ||
            user.PlayerProfile is null ||
            user.UserRole?.Role?.RoleCode != PlayerRole)
        {
            throw new UnauthorizedException(
                "Mã xác minh không hợp lệ hoặc đã hết hạn.");
        }

        var resetOtp =
            await uow.PasswordResetOtps.GetLatestActiveAsync(user.Id);

        if (resetOtp is null)
        {
            throw new UnauthorizedException(
                "Mã xác minh không hợp lệ hoặc đã hết hạn.");
        }

        // Kiểm tra OTP.
        if (!otpHasher.Verify(otp, user.Id, resetOtp.OtpHash))
        {
            resetOtp.FailedAttempts++;

            if (resetOtp.FailedAttempts >= MaxOtpAttempts)
            {
                resetOtp.RevokedAt = DateTime.UtcNow;
            }

            uow.PasswordResetOtps.Update(resetOtp);
            await uow.SaveChangesAsync();

            throw new UnauthorizedException(
                "Mã xác minh không chính xác hoặc đã hết lượt thử.");
        }

        // Không cho phép đặt lại bằng mật khẩu hiện tại.
        if (passwordHasher.Verify(newPassword, user.PasswordHash))
        {
            throw new ValidationException(
                ["Mật khẩu mới phải khác mật khẩu hiện tại."]);
        }

        var now = DateTime.UtcNow;

        // Cập nhật mật khẩu.
        user.PasswordHash = passwordHasher.Hash(newPassword);

        // Đánh dấu OTP đã sử dụng.
        resetOtp.UsedAt = now;

        uow.Users.Update(user);
        uow.PasswordResetOtps.Update(resetOtp);

        // Thu hồi các OTP khác còn tồn tại.
        var otherOtps =
            await uow.PasswordResetOtps.GetActiveByUserIdAsync(user.Id);

        foreach (var otherOtp in otherOtps.Where(x => x.Id != resetOtp.Id))
        {
            otherOtp.RevokedAt = now;
            uow.PasswordResetOtps.Update(otherOtp);
        }

        await uow.SaveChangesAsync();

        logger.LogInformation(
            "User {UserId} reset password successfully.",
            user.Id);
    }

    // Xác định Role
    private static string RoleOf(User user)
    {
        return user.UserRole?.Role?.RoleCode
            ?? throw new ForbiddenException(
                "Tài khoản chưa được phân quyền.");
    }

    // Lấy FacilityId nếu là Staff
    private static int? FacilityOf(User user, string role)
        => role == StaffRole
            ? user.StaffProfile?.ManagedFacilityId
            : null;

    // Tạo AuthResponse
    private AuthResponse BuildAuthResponse(
        User user,
        string role,
        int? facilityId)
    {
        var token = jwt.GenerateToken(user, role, facilityId);

        return new AuthResponse(
            user.Id,
            user.FullName,
            user.PhoneNumber,
            role,
            facilityId,
            token.AccessToken,
            token.ExpiresAt,
            user.AvatarUrl);
    }
}
