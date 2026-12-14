namespace SportHub.Application.Interfaces.Services;

public interface ITournamentHoldService
{
    /// <summary>
    /// Hủy các đội chờ thanh toán đã quá hạn giữ chỗ (10 phút) và nhả voucher đã áp.
    /// Trả về số đội đã chuyển sang trạng thái Expired.
    /// </summary>
    Task<int> ExpireOverdueAsync(int? tournamentId = null, CancellationToken cancellationToken = default);
}
