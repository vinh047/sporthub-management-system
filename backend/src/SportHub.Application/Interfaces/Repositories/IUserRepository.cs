using SportHub.Domain.Entities.Auth;

namespace SportHub.Application.Interfaces.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByPhoneNumberAsync(string phoneNumber);
    Task<User?> GetWithProfileAsync(int userId);
    Task<User?> GetForLoginAsync(string phoneNumber);
    Task<Role?> GetRoleByCodeAsync(string roleCode);
    Task<List<User>> SearchByPhoneOrNameAsync(string keyword);
    Task<List<User>> SearchActiveRecipientsAsync(string keyword, CancellationToken cancellationToken = default);
    Task<List<int>> GetActiveUserIdsAsync(CancellationToken cancellationToken = default);
    Task<List<User>> GetActiveUsersAsync(CancellationToken cancellationToken = default);
    Task<List<User>> GetActiveUsersByIdsAsync(
        IReadOnlyCollection<int> userIds,
        CancellationToken cancellationToken = default);
}
