using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Entities.Social;
using SportHub.Domain.Entities.Tournament;

namespace SportHub.Application.Interfaces.Repositories;

public interface IPromotionRepository : IRepository<Promotion>
{
    Task<Promotion?> FindActiveAsync(string code, DateTime now);
    Task<IReadOnlyList<Promotion>> GetAllOrderedAsync();
    Task<bool> CodeExistsAsync(string code, int? exceptId = null);
    Task<IEnumerable<UserVoucher>> GetUserVouchersAsync(int userId);
    Task<UserVoucher?> GetUserVoucherAsync(int voucherId, int userId);
    Task<UserVoucher?> GetUnusedVoucherAsync(int promotionId, int userId);
    Task<int> CountUsedAsync(int promotionId);
    Task<int> CountUsedByUserAsync(int promotionId, int userId);
    Task<bool> HasVoucherAsync(int promotionId, int userId);
    Task AddVoucherAsync(UserVoucher voucher);

    /// <summary>
    /// Nhả voucher của đơn chưa thanh toán bị hủy/hết hạn: voucher trong ví được dùng lại,
    /// voucher tạo từ mã nhập tay bị xóa. Không gọi SaveChanges.
    /// </summary>
    Task ReleaseVoucherForBookingAsync(Booking booking);
    Task ReleaseVoucherForSocialParticipantAsync(SocialParticipant participant);
    Task ReleaseVoucherForTournamentTeamAsync(TournamentTeam team);
}
