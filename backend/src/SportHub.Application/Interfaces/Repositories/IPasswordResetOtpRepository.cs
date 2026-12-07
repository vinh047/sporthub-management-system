
using SportHub.Domain.Entities.Auth;

namespace SportHub.Application.Interfaces.Repositories;

public interface IPasswordResetOtpRepository : IRepository<PasswordResetOtp>
{
    Task<PasswordResetOtp?> GetLatestActiveAsync(int userId);

    Task<List<PasswordResetOtp>> GetActiveByUserIdAsync(int userId);
}
