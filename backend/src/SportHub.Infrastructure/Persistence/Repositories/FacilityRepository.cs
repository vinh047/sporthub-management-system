using Microsoft.EntityFrameworkCore;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Entities.Payment;
using SportHub.Infrastructure.Persistence.Seed;

namespace SportHub.Infrastructure.Persistence.Repositories;

public class FacilityRepository(SportHubDbContext context)
    : Repository<Facility>(context), IFacilityRepository
{
    public async Task<IEnumerable<Facility>> GetFacilitiesAsync(bool activeOnly)
    {
        IQueryable<Facility> query = _dbSet.Include(f => f.Courts).ThenInclude(c => c.Sport);
        if (activeOnly)
            query = query.Where(f => f.IsActive);

        return await query.OrderBy(f => f.Name).ToListAsync();
    }

    public Task<Facility?> GetWithCourtsAsync(int id)
        => _dbSet.Include(f => f.Courts).ThenInclude(c => c.Sport)
            .FirstOrDefaultAsync(f => f.Id == id);

    public Task<bool> FacilityNameExistsAsync(string name, int? exceptId = null)
    {
        var normalizedName = name.Trim().ToLower();
        return _dbSet.AnyAsync(f =>
            (exceptId == null || f.Id != exceptId) &&
            f.Name.ToLower() == normalizedName);
    }

    public async Task<IEnumerable<TimeSlot>> GetTimeSlotsAsync()
    {
        await DataSeeder.EnsureSchemaUpToDateAsync(_context);

        var slots = await _context.TimeSlots.OrderBy(s => s.SlotIndex).ToListAsync();
        if (slots.Count == 0)
        {
            var peakStart = new TimeOnly(17, 0);
            var peakEnd = new TimeOnly(22, 0);

            for (int h = 6; h < 23; h++)
            {
                var slotStart = new TimeOnly(h, 0);
                var slotEnd = new TimeOnly(h + 1, 0);
                slots.Add(new TimeSlot
                {
                    SlotIndex = h - 6 + 1,
                    StartTime = slotStart,
                    EndTime = slotEnd,
                    IsDefaultPeak = slotStart >= peakStart && slotEnd <= peakEnd
                });
            }

            await _context.TimeSlots.AddRangeAsync(slots);
            await _context.SaveChangesAsync();
        }

        if (!await _context.PaymentMethods.AnyAsync())
        {
            await _context.PaymentMethods.AddRangeAsync(
                new PaymentMethod { MethodCode = "CASH", MethodName = "Tiền mặt tại quầy", IsActive = true },
                new PaymentMethod { MethodCode = "QR_TRANSFER", MethodName = "Chuyển khoản VietQR", IsActive = true },
                new PaymentMethod { MethodCode = "VNPAY", MethodName = "Cổng thanh toán VNPay", IsActive = true }
            );
            await _context.SaveChangesAsync();
        }

        return slots;
    }

    public async Task<IEnumerable<Sport>> GetActiveSportsAsync()
        => await _context.Sports.Where(s => s.IsActive)
            .OrderBy(s => s.SportName).ToListAsync();

    public async Task<IEnumerable<Sport>> GetSportsAsync(bool activeOnly)
    {
        IQueryable<Sport> query = _context.Sports;
        if (activeOnly)
            query = query.Where(s => s.IsActive);
        return await query.OrderBy(s => s.SportName).ToListAsync();
    }

    public Task<Sport?> GetSportByIdAsync(int id)
        => _context.Sports.FirstOrDefaultAsync(s => s.Id == id && s.IsActive);

    public Task<Sport?> GetSportEntityByIdAsync(int id)
        => _context.Sports.FirstOrDefaultAsync(s => s.Id == id);

    public Task AddSportAsync(Sport sport)
        => _context.Sports.AddAsync(sport).AsTask();

    public Task<PricePolicy?> GetPricePolicyAsync(int facilityId, int sportId, DateOnly playDate)
        => _context.PricePolicies
            .Include(p => p.PriceRuleDetails)
            .Where(p => p.FacilityId == facilityId && p.SportId == sportId &&
                        p.IsActive && p.EffectiveFrom <= playDate)
            .OrderByDescending(p => p.EffectiveFrom)
            .FirstOrDefaultAsync();

    public Task<PricePolicy?> GetPricePolicyByEffectiveDateAsync(
        int facilityId,
        int sportId,
        DateOnly effectiveFrom,
        CancellationToken cancellationToken = default)
        => _context.PricePolicies.Include(p => p.PriceRuleDetails)
            .FirstOrDefaultAsync(p => p.FacilityId == facilityId &&
                p.SportId == sportId && p.EffectiveFrom == effectiveFrom,
                cancellationToken);

    public Task<bool> HasMaintenanceOverlapAsync(
        int courtId, DateOnly date, TimeOnly start, TimeOnly end)
        => _context.CourtMaintenances.AnyAsync(m =>
            m.CourtId == courtId && m.MaintenanceDate == date &&
            m.StartTime < end && start < m.EndTime);

    public async Task AddMaintenanceAsync(CourtMaintenance maintenance)
    {
        await _context.CourtMaintenances.AddAsync(maintenance);
        // FK CreatedById là shadow property theo quy ước của navigation CreatedBy; phải đồng bộ với CreatedByUserId
        // nếu không SaveChanges sẽ vi phạm FK_CourtMaintenances_Users_CreatedById (giá trị mặc định 0).
        _context.Entry(maintenance).Property<int>("CreatedById").CurrentValue = maintenance.CreatedByUserId;
    }

    public Task<CourtMaintenance?> GetMaintenanceByIdAsync(int maintenanceId)
        => _context.CourtMaintenances
            .Include(m => m.Court)
            .FirstOrDefaultAsync(m => m.Id == maintenanceId);

    public async Task<IReadOnlyList<CourtMaintenance>> GetMaintenancesAsync(int courtId, DateOnly fromDate)
        => await _context.CourtMaintenances
            .AsNoTracking()
            .Include(m => m.Court)
            .Where(m => m.CourtId == courtId && m.MaintenanceDate >= fromDate)
            .OrderBy(m => m.MaintenanceDate)
            .ThenBy(m => m.StartTime)
            .ToListAsync();

    public void RemoveMaintenance(CourtMaintenance maintenance)
        => _context.CourtMaintenances.Remove(maintenance);

    public Task AddPricePolicyAsync(PricePolicy policy)
        => _context.PricePolicies.AddAsync(policy).AsTask();
}
