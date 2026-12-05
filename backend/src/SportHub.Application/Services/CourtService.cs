
using SportHub.Application.DTOs.Facility;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class CourtService(IUnitOfWork uow) : ICourtService
{
    // Kiểm tra nhân viên chỉ được thao tác tại cơ sở được phân công.
    private async Task EnsureFacilityAccessAsync(
        int userId,
        int facilityId)
    {
        var user = await uow.Users.GetWithProfileAsync(userId)
            ?? throw new NotFoundException("Người dùng", userId);

        var roleCode = user.UserRole?.Role?.RoleCode;

        // ADMIN được quản lý tất cả cơ sở.
        if (roleCode == "ADMIN")
            return;

        // Chỉ STAFF mới được sử dụng quyền quản lý sân.
        if (roleCode != "STAFF")
            throw new ForbiddenException(
                "Bạn không có quyền thực hiện thao tác này.");

        var managedFacilityId = user.StaffProfile?.ManagedFacilityId;

        // Nhân viên chưa được phân công cơ sở.
        if (managedFacilityId is null)
            throw new ForbiddenException(
                "Bạn chưa được phân công cơ sở quản lý.");

        // Không được thao tác tại cơ sở khác.
        if (managedFacilityId.Value != facilityId)
            throw new ForbiddenException(
                "Bạn chỉ được quản lý sân thuộc cơ sở được phân công.");
    }

    public async Task<CourtResponse> CreateCourtAsync(
        CreateCourtRequest request,
        int createdByUserId)
    {
        var created = await CreateCourtsAsync(
            new CreateCourtsRequest(
                request.FacilityId,
                request.SportId,
                request.CourtName.Trim(),
                1,
                request.CourtType),
            createdByUserId);

        return created.Single();
    }

    public async Task<IEnumerable<CourtResponse>> CreateCourtsAsync(
        CreateCourtsRequest request,
        int createdByUserId)
    {
        if (request.Count is < 1 or > 100)
            throw new ValidationException(
                ["Số lượng sân phải từ 1 đến 100."]);

        if (string.IsNullOrWhiteSpace(request.NamePrefix))
            throw new ValidationException(
                ["Tên tiền tố của sân không được để trống."]);

        var facility = await uow.Facilities.GetByIdAsync(request.FacilityId)
            ?? throw new NotFoundException("Cơ sở", request.FacilityId);

        // Kiểm tra quyền trước khi tạo sân.
        await EnsureFacilityAccessAsync(
            createdByUserId,
            facility.Id);

        if (!facility.IsActive)
            throw new ValidationException(
                ["Không thể thêm sân vào cơ sở đã ngừng hoạt động."]);

        var sport = await uow.Facilities.GetSportByIdAsync(request.SportId)
            ?? throw new NotFoundException("Môn thể thao", request.SportId);

        if (!Enum.TryParse<CourtType>(
                request.CourtType,
                true,
                out var courtType))
        {
            throw new ValidationException(
                ["Loại sân chỉ được là Indoor hoặc Outdoor."]);
        }

        var prefix = request.NamePrefix.Trim();

        string[] names = request.Count == 1
            ? [prefix]
            : Enumerable.Range(1, request.Count)
                .Select(index => $"{prefix} {index:00}")
                .ToArray();

        if (await uow.Courts.CourtNamesExistAsync(facility.Id, names))
            throw new ConflictException(
                "Một hoặc nhiều tên sân đã tồn tại tại cơ sở này.");

        var courts = names.Select(name => new Court
        {
            FacilityId = facility.Id,
            SportId = sport.Id,
            CourtName = name,
            CourtType = courtType
        }).ToList();

        foreach (var court in courts)
            await uow.Courts.AddAsync(court);

        await uow.SaveChangesAsync();

        return courts.Select(c => new CourtResponse(
            c.Id,
            c.FacilityId,
            c.SportId,
            sport.SportName,
            c.CourtName,
            c.CourtType.ToString(),
            c.IsActive));
    }

    public async Task<IEnumerable<CourtAvailabilityResponse>>
        GetAvailableCourtSlotsAsync(
            int facilityId,
            int sportId,
            DateOnly date)
    {
        var courts = await uow.Courts.GetAvailableCourtsAsync(
            facilityId, sportId, date);

        var slots = await uow.Facilities.GetTimeSlotsAsync();

        var policy = await uow.Facilities.GetPricePolicyAsync(
            facilityId, sportId, date);

        var rules = policy?.PriceRuleDetails.ToDictionary(
            r => r.TimeSlotId);

        var result = new List<CourtAvailabilityResponse>();

        foreach (var court in courts)
        {
            var values = new List<SlotAvailability>();

            foreach (var slot in slots)
            {
                var rule = rules?.GetValueOrDefault(slot.Id);
                var isPeak = rule?.IsPeakHour ?? slot.IsDefaultPeak;

                var price = SlotPriceCalculator.Calculate(policy, slot.Id, date);

                var status = await uow.Bookings.GetSlotStatusAsync(
                    court.Id, date, slot.Id);

                var available = status == "Available";

                values.Add(new SlotAvailability(
                    slot.Id,
                    slot.StartTime,
                    slot.EndTime,
                    available,
                    isPeak,
                    price,
                    status));
            }

            result.Add(new(
                court.Id,
                court.CourtName,
                values));
        }

        return result;
    }

    public async Task SetCourtActiveAsync(int courtId, bool isActive, int userId)
    {
        var court = await uow.Courts.GetByIdAsync(courtId)
            ?? throw new NotFoundException("Sân", courtId);

        await EnsureFacilityAccessAsync(userId, court.FacilityId);

        if (isActive)
        {
            var facility = await uow.Facilities.GetByIdAsync(court.FacilityId)
                ?? throw new NotFoundException("Cơ sở", court.FacilityId);
            if (!facility.IsActive)
                throw new ConflictException("Không thể kích hoạt sân thuộc cơ sở đã ngừng hoạt động.");

            if (await uow.Facilities.GetSportByIdAsync(court.SportId) is null)
                throw new ConflictException("Không thể kích hoạt sân thuộc bộ môn đã ngừng hoạt động.");
        }

        court.IsActive = isActive;
        await uow.SaveChangesAsync();
    }

    public async Task LockCourtForMaintenanceAsync(
        LockCourtRequest request,
        int createdByUserId)
    {
        if (request.StartTime >= request.EndTime)
            throw new ValidationException(
                ["Thời gian bảo trì không hợp lệ."]);

        var court = await uow.Courts.GetByIdAsync(request.CourtId)
            ?? throw new NotFoundException("Sân", request.CourtId);

        // Chỉ được khóa sân thuộc cơ sở được phân công.
        await EnsureFacilityAccessAsync(
            createdByUserId,
            court.FacilityId);

        if (await uow.Facilities.HasMaintenanceOverlapAsync(
                court.Id,
                request.MaintenanceDate,
                request.StartTime,
                request.EndTime))
        {
            throw new ConflictException(
                "Khoảng thời gian bảo trì bị trùng.");
        }

        await uow.Facilities.AddMaintenanceAsync(new CourtMaintenance
        {
            CourtId = court.Id,
            MaintenanceDate = request.MaintenanceDate,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            Reason = request.Reason.Trim(),
            CreatedByUserId = createdByUserId
        });

        await uow.SaveChangesAsync();
    }
}
