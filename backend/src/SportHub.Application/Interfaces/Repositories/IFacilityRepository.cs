using SportHub.Domain.Entities.Facility;

namespace SportHub.Application.Interfaces.Repositories;

public interface IFacilityRepository : IRepository<Facility>
{
    Task<IEnumerable<Facility>> GetFacilitiesAsync(bool activeOnly);
    Task<Facility?> GetWithCourtsAsync(int id);
    Task<bool> FacilityNameExistsAsync(string name, int? exceptId = null);
    Task<PricePolicy?> GetPricePolicyAsync(int facilityId, int sportId, DateOnly playDate);
    Task<IEnumerable<TimeSlot>> GetTimeSlotsAsync();
    Task<IEnumerable<Sport>> GetActiveSportsAsync();
    Task<IEnumerable<Sport>> GetSportsAsync(bool activeOnly);
    Task<Sport?> GetSportByIdAsync(int id);
    Task<Sport?> GetSportEntityByIdAsync(int id);
    Task AddSportAsync(Sport sport);
    Task<PricePolicy?> GetPricePolicyByEffectiveDateAsync(
        int facilityId,
        int sportId,
        DateOnly effectiveFrom,
        CancellationToken cancellationToken = default);
    Task<bool> HasMaintenanceOverlapAsync(int courtId, DateOnly date, TimeOnly start, TimeOnly end);
    Task AddMaintenanceAsync(CourtMaintenance maintenance);
    Task<CourtMaintenance?> GetMaintenanceByIdAsync(int maintenanceId);
    Task<IReadOnlyList<CourtMaintenance>> GetMaintenancesAsync(int courtId, DateOnly fromDate);
    void RemoveMaintenance(CourtMaintenance maintenance);
    Task AddPricePolicyAsync(PricePolicy policy);
}
