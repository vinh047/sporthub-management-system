using Microsoft.EntityFrameworkCore;
using SportHub.Application.Common;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Loyalty;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class PromotionRepository(SportHubDbContext context)
    : Repository<Promotion>(context), IPromotionRepository
{
    public Task<Promotion?> FindActiveAsync(string code, DateTime now)
        => _dbSet.FirstOrDefaultAsync(p => p.PromoCode == code && p.IsActive &&
            p.StartDate <= now && p.EndDate >= now);

    public async Task<IReadOnlyList<Promotion>> GetAllOrderedAsync()
        => await _dbSet
            .AsNoTracking()
            .OrderByDescending(p => p.IsActive)
            .ThenByDescending(p => p.StartDate)
            .ThenBy(p => p.PromoCode)
            .ToListAsync();

    public Task<bool> CodeExistsAsync(string code, int? exceptId = null)
    {
        var normalized = code.Trim().ToUpper();
        return _dbSet.AnyAsync(p =>
            (exceptId == null || p.Id != exceptId) &&
            p.PromoCode.ToUpper() == normalized);
    }

    public async Task<IEnumerable<UserVoucher>> GetUserVouchersAsync(int userId)
        => await _context.UserVouchers.Include(v => v.Promotion)
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync();

    public Task<UserVoucher?> GetUserVoucherAsync(int voucherId, int userId)
        => _context.UserVouchers.Include(v => v.Promotion)
            .FirstOrDefaultAsync(v => v.Id == voucherId && v.UserId == userId);

    public Task<UserVoucher?> GetUnusedVoucherAsync(int promotionId, int userId)
        => _context.UserVouchers.Include(v => v.Promotion)
            .Where(v => v.PromotionId == promotionId && v.UserId == userId && !v.IsUsed)
            .OrderBy(v => v.CreatedAt)
            .FirstOrDefaultAsync();

    public Task<int> CountUsedAsync(int promotionId)
        => _context.UserVouchers.CountAsync(v => v.PromotionId == promotionId && v.IsUsed);

    public Task<int> CountUsedByUserAsync(int promotionId, int userId)
        => _context.UserVouchers.CountAsync(v =>
            v.PromotionId == promotionId && v.UserId == userId && v.IsUsed);

    public Task AddVoucherAsync(UserVoucher voucher)
        => _context.UserVouchers.AddAsync(voucher).AsTask();

    public Task<bool> HasVoucherAsync(int promotionId, int userId)
        => _context.UserVouchers.AnyAsync(v =>
            v.PromotionId == promotionId &&
            v.UserId == userId);

    public async Task ReleaseVoucherForBookingAsync(Booking booking)
    {
        if (booking.UserVoucherId is not int voucherId)
            return;

        var voucher = booking.UserVoucher
            ?? await _context.UserVouchers.FirstOrDefaultAsync(v => v.Id == voucherId);
        booking.UserVoucherId = null;
        booking.UserVoucher = null;
        if (voucher is null)
            return;

        if (voucher.AssignedReason == VoucherReasons.PromoCode)
        {
            _context.UserVouchers.Remove(voucher);
            return;
        }

        voucher.IsUsed = false;
        voucher.UsedAt = null;
    }
}
