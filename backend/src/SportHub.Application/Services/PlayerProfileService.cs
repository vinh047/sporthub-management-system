using SportHub.Application.Common;
using SportHub.Application.DTOs.Player;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Player;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class PlayerProfileService(
    IUnitOfWork uow,
    IAvatarStorage avatarStorage
) : IPlayerProfileService

{
    private static readonly string[] AllowedSkillLevels =
    [
        "Beginner",
        "Intermediate",
        "Advanced",
        "Pro"
    ];

    // Lấy hồ sơ người chơi
    public async Task<PlayerProfileResponse> GetByUserIdAsync(int userId)
    {
        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        if (profile == null)
        {
            throw new NotFoundException("Hồ sơ người chơi", userId);
        }

        return MapToResponse(profile);
    }

    // Cập nhật hồ sơ người chơi
    public async Task<PlayerProfileResponse> UpdateAsync(
    int userId,
    UpdatePlayerProfileRequest request)
    {
        var profile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        if (profile == null)
        {
            throw new NotFoundException("Hồ sơ người chơi", userId);
        }

        var errors = new List<string>();
        InputRules.ValidateDateOfBirth(request.DateOfBirth, errors);

        var skillLevel = request.SkillLevel?.Trim();
        if (!string.IsNullOrEmpty(skillLevel) &&
            !string.Equals(skillLevel, profile.SkillLevel, StringComparison.Ordinal))
        {
            if (!AllowedSkillLevels.Contains(skillLevel))
                errors.Add("Trình độ phải là Beginner, Intermediate, Advanced hoặc Pro.");
            // Trình độ do AI Rating hiệu chỉnh sau mỗi trận; chỉ được tự khai báo khi chưa có trận nào.
            else if (profile.TotalMatchesPlayed > 0)
                errors.Add("Trình độ đã được hệ thống AI hiệu chỉnh theo kết quả thi đấu, không thể tự thay đổi.");
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (!string.IsNullOrEmpty(skillLevel) &&
            !string.Equals(skillLevel, profile.SkillLevel, StringComparison.Ordinal))
        {
            // Giữ nhãn và điểm số khớp nhau: điểm khởi điểm là mốc dưới của dải trình độ.
            profile.NumericSkillRating = SkillRatingPolicy.InitialRating(skillLevel);
            profile.SkillLevel = SkillRatingPolicy.Level(profile.NumericSkillRating);
        }

        profile.DateOfBirth = request.DateOfBirth;

        await uow.SaveChangesAsync();

        var updatedProfile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        return MapToResponse(updatedProfile!);
    }

    // Chuyển Entity thành DTO
    private static PlayerProfileResponse MapToResponse(PlayerProfile profile)
    {
        return new PlayerProfileResponse(
            profile.UserId,
            profile.User.FullName,
            profile.User.PhoneNumber,
            profile.ReputationScore,
            profile.NumericSkillRating,
            profile.SkillLevel,
            profile.TotalMatchesPlayed,
            profile.TotalNoShows,
            profile.LoyaltyPoints,
            profile.CurrentTier,
            profile.User.AvatarUrl,
            profile.User.IsActive,
            profile.DateOfBirth
        );
    }

    // Thay đổi ảnh đại diện
    public async Task<PlayerProfileResponse> UpdateAvatarAsync(
        int userId,
        Stream fileStream,
        string extension)
    {
        var user = await uow.Users.GetWithProfileAsync(userId);

        if (user == null || user.PlayerProfile == null)
        {
            throw new NotFoundException("Hồ sơ người chơi", userId);
        }

        var oldAvatarUrl = user.AvatarUrl;
        var newAvatarUrl = await avatarStorage.SaveAsync(
            fileStream,
            extension,
            userId
        );

        try
        {
            user.AvatarUrl = newAvatarUrl;

            uow.Users.Update(user);

            await uow.SaveChangesAsync();
        }
        catch
        {
            await avatarStorage.DeleteAsync(newAvatarUrl);
            throw;
        }

        // Chỉ xóa ảnh cũ sau khi cập nhật database thành công.
        if (!string.IsNullOrWhiteSpace(oldAvatarUrl))
        {
            await avatarStorage.DeleteAsync(oldAvatarUrl);
        }

        var updatedProfile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        return MapToResponse(updatedProfile!);
    }

    // Xóa ảnh đại diện
    public async Task<PlayerProfileResponse> RemoveAvatarAsync(int userId)
    {
        var user = await uow.Users.GetWithProfileAsync(userId);

        if (user == null || user.PlayerProfile == null)
        {
            throw new NotFoundException("Hồ sơ người chơi", userId);
        }

        var oldAvatarUrl = user.AvatarUrl;

        user.AvatarUrl = null;

        uow.Users.Update(user);

        await uow.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(oldAvatarUrl))
        {
            await avatarStorage.DeleteAsync(oldAvatarUrl);
        }

        var updatedProfile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        return MapToResponse(updatedProfile!);
    }

    // Admin lấy danh sách tất cả người chơi
    public async Task<IEnumerable<PlayerProfileResponse>> GetAllAsync()
    {
        var profiles = await uow.PlayerProfiles.GetAllWithUserAsync();

        return profiles.Select(MapToResponse);
    }

    // Admin khóa hoặc mở khóa tài khoản người chơi
    public async Task<PlayerProfileResponse> UpdateStatusAsync(
        int userId,
        UpdatePlayerStatusRequest request)
    {
        var user = await uow.Users.GetWithProfileAsync(userId);

        if (user == null || user.PlayerProfile == null)
        {
            throw new NotFoundException("Hồ sơ người chơi", userId);
        }

        user.IsActive = request.IsActive;

        // Uy tín < 40 sẽ bị khoá lại ngay khi đăng nhập; Admin mở khoá thì khôi phục về mức tối thiểu 40.
        if (request.IsActive && user.PlayerProfile.ReputationScore < ReputationRules.AccountLockThreshold)
        {
            var delta = ReputationRules.AccountLockThreshold - user.PlayerProfile.ReputationScore;
            user.PlayerProfile.ReputationScore = ReputationRules.AccountLockThreshold;
            user.PlayerProfile.ReputationHistories.Add(new ReputationHistory
            {
                UserId = userId,
                ScoreDelta = delta,
                Reason = "Admin mở khoá tài khoản (khôi phục uy tín tối thiểu 40)"
            });
        }

        uow.Users.Update(user);

        await uow.SaveChangesAsync();

        var updatedProfile = await uow.PlayerProfiles.GetByUserIdAsync(userId);

        return MapToResponse(updatedProfile!);
    }
}