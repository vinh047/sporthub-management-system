using System.Data;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Facility;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Facility;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class CourtService(
    IUnitOfWork uow,
    ICourtStatusNotifier? courtStatusNotifier = null,
    IPaymentService? paymentService = null,
    INotificationService? notificationService = null,
    ILogger<CourtService>? logger = null) : ICourtService
{
    private const int MaxCourtNameLength = 100;
    private const int MinReasonLength = 3;
    private const int MaxReasonLength = 500;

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
                request.CourtName ?? string.Empty,
                1),
            createdByUserId);

        return created.Single();
    }

    public async Task<IEnumerable<CourtResponse>> CreateCourtsAsync(
        CreateCourtsRequest request,
        int createdByUserId)
    {
        var prefix = request.NamePrefix?.Trim() ?? string.Empty;
        var errors = new List<string>();
        if (request.FacilityId <= 0)
            errors.Add("Vui lòng chọn cơ sở.");
        if (request.SportId <= 0)
            errors.Add("Vui lòng chọn môn thể thao.");
        if (request.Count is < 1 or > 100)
            errors.Add("Số lượng sân phải từ 1 đến 100.");
        if (prefix.Length == 0)
            errors.Add("Tên sân (hoặc tiền tố tên sân) không được để trống.");
        else if (prefix.Length > MaxCourtNameLength - 3)
            errors.Add($"Tên sân tối đa {MaxCourtNameLength - 3} ký tự.");
        if (errors.Count > 0)
            throw new ValidationException(errors);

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
            CourtName = name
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
            c.IsActive));
    }

    public async Task<IEnumerable<CourtAvailabilityResponse>>
        GetAvailableCourtSlotsAsync(
            int facilityId,
            int sportId,
            DateOnly date)
    {
        if (facilityId <= 0 || sportId <= 0)
            throw new ValidationException(["Vui lòng chọn cơ sở và môn thể thao."]);
        if (date < VietnamTime.Today.AddDays(-1) || date > VietnamTime.Today.AddYears(1))
            throw new ValidationException(["Ngày xem lịch không hợp lệ."]);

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

                values.Add(new SlotAvailability(
                    slot.Id,
                    slot.StartTime,
                    slot.EndTime,
                    status == SlotStatuses.Available,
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

    public async Task<CourtMaintenanceResponse> PreviewMaintenanceAsync(
        LockCourtRequest request,
        int userId)
    {
        var (court, _) = await ValidateMaintenanceRequestAsync(request, userId);
        var affected = await GetAffectedBookingsAsync(request);
        return ToMaintenanceResponse(0, court, request, request.Reason?.Trim() ?? string.Empty, affected);
    }

    public async Task<CourtMaintenanceResponse> LockCourtForMaintenanceAsync(
        LockCourtRequest request,
        int createdByUserId)
    {
        var (court, _) = await ValidateMaintenanceRequestAsync(request, createdByUserId);
        var reason = request.Reason.Trim();
        CourtMaintenance maintenance;
        IReadOnlyList<MaintenanceAffectedBookingDto> affected;

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            if (await uow.Facilities.HasMaintenanceOverlapAsync(
                    court.Id,
                    request.MaintenanceDate,
                    request.StartTime,
                    request.EndTime))
                throw new ConflictException("Khoảng thời gian bảo trì bị trùng với lịch bảo trì đã có.");

            // UC06: có khách đã đặt thì phải cảnh báo danh sách trước, nhân viên xác nhận mới khóa.
            affected = await GetAffectedBookingsAsync(request);
            if (affected.Count > 0 && !request.ConfirmAffectedBookings)
            {
                var codes = string.Join(", ", affected.Select(item => item.BookingCode).Distinct().Take(10));
                throw new ConflictException(
                    $"Khung giờ bảo trì có {affected.Select(item => item.BookingId).Distinct().Count()} đơn đặt sân bị ảnh hưởng ({codes}). " +
                    "Hãy dời sân/hoàn tiền cho khách, hoặc gửi lại với confirmAffectedBookings = true để vẫn khóa.");
            }

            maintenance = new CourtMaintenance
            {
                CourtId = court.Id,
                MaintenanceDate = request.MaintenanceDate,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Reason = reason,
                CreatedByUserId = createdByUserId
            };
            await uow.Facilities.AddMaintenanceAsync(maintenance);
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        await AutoCancelAffectedBookingsAsync(affected, court, request, reason, createdByUserId);
        await NotifyMaintenanceSlotsAsync(court, request.MaintenanceDate, request.StartTime, request.EndTime);
        return ToMaintenanceResponse(maintenance.Id, court, request, reason, affected);
    }

    /// <summary>
    /// Đơn của khách bị ảnh hưởng khi khóa sân bảo trì được tự động hủy và hoàn 100% số tiền đã trả,
    /// kèm thông báo cho khách (không bắt khách chịu phí hủy hay bị No-Show).
    /// </summary>
    private async Task AutoCancelAffectedBookingsAsync(
        IReadOnlyList<MaintenanceAffectedBookingDto> affected,
        Court court,
        LockCourtRequest request,
        string reason,
        int createdByUserId)
    {
        foreach (var bookingId in affected.Select(item => item.BookingId).Distinct())
        {
            var booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId);
            if (booking is null || booking.BookingStatus is not (BookingStatus.Held or BookingStatus.Confirmed))
                continue;
            if (booking.Details.Any(detail => detail.CheckInLogs.Count > 0))
                continue;

            var wasConfirmed = booking.BookingStatus == BookingStatus.Confirmed;
            var paidAmount = wasConfirmed ? CalculateNetPaidAmount(booking) : 0m;

            if (!wasConfirmed)
                await uow.Promotions.ReleaseVoucherForBookingAsync(booking);

            booking.BookingStatus = BookingStatus.Cancelled;
            booking.HoldExpiresAt = null;
            var cancelReason = $"Sân khóa bảo trì ({request.StartTime:HH\\:mm}–{request.EndTime:HH\\:mm}): {reason}";
            booking.Cancellation ??= new BookingCancellation
            {
                BookingId = booking.Id,
                CancelledByUserId = createdByUserId,
                CancelledAt = DateTime.UtcNow,
                CancelReason = cancelReason.Length <= 500 ? cancelReason : cancelReason[..500],
                RefundPercent = paidAmount > 0m ? 100m : 0m,
                RefundAmount = paidAmount,
                PenaltyAmount = 0m,
                RefundStatus = paidAmount > 0m ? RefundStatus.Pending : RefundStatus.NotRequired
            };
            await uow.SaveChangesAsync();

            if (paidAmount > 0m && booking.UserId is int ownerId && paymentService is not null)
            {
                try
                {
                    await paymentService.ProcessCancellationRefundAsync(booking.Id, ownerId, "127.0.0.1");
                }
                catch (Exception exception)
                {
                    logger?.LogError(exception, "Could not process maintenance refund for booking {BookingId}.", booking.Id);
                }
            }

            await NotifyMaintenanceCancellationAsync(booking, court, reason, paidAmount);
        }
    }

    private async Task NotifyMaintenanceCancellationAsync(
        Booking booking,
        Court court,
        string reason,
        decimal refundAmount)
    {
        if (notificationService is null || booking.UserId is not int userId)
            return;
        try
        {
            if (refundAmount > 0m)
            {
                var vn = CultureInfo.GetCultureInfo("vi-VN");
                await notificationService.SendToUserAsync(
                    userId,
                    "MAINTENANCE_BOOKING_CANCELLED",
                    new Dictionary<string, string>
                    {
                        ["FullName"] = booking.User?.FullName ?? "bạn",
                        ["CourtName"] = court.CourtName,
                        ["Reason"] = reason,
                        ["BookingCode"] = booking.BookingCode,
                        ["RefundAmount"] = refundAmount.ToString("N0", vn)
                    });
            }
            else
            {
                await notificationService.SendToUserAsync(
                    userId,
                    "BOOKING_CANCELLED",
                    new Dictionary<string, string>
                    {
                        ["FullName"] = booking.User?.FullName ?? "bạn",
                        ["BookingId"] = booking.BookingCode
                    });
            }
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Could not create maintenance cancellation notification for booking {BookingId}.", booking.Id);
        }
    }

    private static decimal CalculateNetPaidAmount(Booking booking)
    {
        var paid = booking.PaymentTransactions
            .Where(t => t.TransactionType == PaymentTransactionType.Payment && t.Status == PaymentStatus.Confirmed)
            .Sum(t => t.Amount);
        var refunded = booking.PaymentTransactions
            .Where(t => t.TransactionType == PaymentTransactionType.Refund &&
                        (t.Status == PaymentStatus.Confirmed || t.Status == PaymentStatus.Refunded))
            .Sum(t => t.Amount);
        return Math.Max(0m, paid - refunded);
    }

    public async Task<IReadOnlyList<CourtMaintenanceResponse>> GetMaintenancesAsync(
        int courtId,
        DateOnly? fromDate,
        int userId)
    {
        var court = await uow.Courts.GetByIdAsync(courtId)
            ?? throw new NotFoundException("Sân", courtId);
        await EnsureFacilityAccessAsync(userId, court.FacilityId);

        var maintenances = await uow.Facilities.GetMaintenancesAsync(courtId, fromDate ?? VietnamTime.Today);
        return maintenances
            .Select(item => new CourtMaintenanceResponse(
                item.Id,
                item.CourtId,
                court.CourtName,
                item.MaintenanceDate,
                item.StartTime,
                item.EndTime,
                item.Reason,
                []))
            .ToList();
    }

    public async Task UnlockMaintenanceAsync(int maintenanceId, int userId)
    {
        var maintenance = await uow.Facilities.GetMaintenanceByIdAsync(maintenanceId)
            ?? throw new NotFoundException("Lịch bảo trì", maintenanceId);
        await EnsureFacilityAccessAsync(userId, maintenance.Court.FacilityId);

        var endsAt = maintenance.MaintenanceDate.ToDateTime(maintenance.EndTime);
        if (endsAt <= VietnamTime.Now)
            throw new ConflictException("Lịch bảo trì đã kết thúc, không cần mở khóa.");

        uow.Facilities.RemoveMaintenance(maintenance);
        await uow.SaveChangesAsync();
        await NotifyMaintenanceSlotsAsync(
            maintenance.Court,
            maintenance.MaintenanceDate,
            maintenance.StartTime,
            maintenance.EndTime);
    }

    private async Task<(Court Court, Facility Facility)> ValidateMaintenanceRequestAsync(
        LockCourtRequest request,
        int userId)
    {
        var errors = new List<string>();
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (request.CourtId <= 0)
            errors.Add("Vui lòng chọn sân cần bảo trì.");
        if (request.StartTime >= request.EndTime)
            errors.Add("Giờ bắt đầu bảo trì phải trước giờ kết thúc.");
        if (reason.Length is < MinReasonLength or > MaxReasonLength)
            errors.Add($"Lý do bảo trì phải từ {MinReasonLength} đến {MaxReasonLength} ký tự.");
        var now = VietnamTime.Now;
        if (request.MaintenanceDate < DateOnly.FromDateTime(now) ||
            request.MaintenanceDate.ToDateTime(request.EndTime) <= now)
            errors.Add("Không thể khóa bảo trì cho khung giờ đã qua.");
        if (errors.Count > 0)
            throw new ValidationException(errors);

        var court = await uow.Courts.GetByIdAsync(request.CourtId)
            ?? throw new NotFoundException("Sân", request.CourtId);

        // Chỉ được khóa sân thuộc cơ sở được phân công.
        await EnsureFacilityAccessAsync(userId, court.FacilityId);

        var facility = await uow.Facilities.GetByIdAsync(court.FacilityId)
            ?? throw new NotFoundException("Cơ sở", court.FacilityId);
        if (request.StartTime < facility.OpenTime || request.EndTime > facility.CloseTime)
            throw new ValidationException(
                [$"Khung giờ bảo trì phải nằm trong giờ mở cửa {facility.OpenTime:HH\\:mm}–{facility.CloseTime:HH\\:mm}."]);

        return (court, facility);
    }

    private async Task<IReadOnlyList<MaintenanceAffectedBookingDto>> GetAffectedBookingsAsync(LockCourtRequest request)
    {
        var details = await uow.Bookings.GetActiveDetailsOverlappingAsync(
            request.CourtId,
            request.MaintenanceDate,
            request.StartTime,
            request.EndTime);
        return details
            .Select(detail => new MaintenanceAffectedBookingDto(
                detail.BookingId,
                detail.Booking.BookingCode,
                detail.Booking.BookingStatus.ToString(),
                detail.Booking.User?.FullName ?? detail.Booking.GuestName ?? "Khách vãng lai",
                detail.Booking.User?.PhoneNumber ?? detail.Booking.GuestPhone,
                detail.TimeSlot.StartTime,
                detail.TimeSlot.EndTime,
                detail.Booking.FinalAmount))
            .ToList();
    }

    private async Task NotifyMaintenanceSlotsAsync(Court court, DateOnly date, TimeOnly start, TimeOnly end)
    {
        if (courtStatusNotifier is null)
            return;

        var slots = await uow.Facilities.GetTimeSlotsAsync();
        foreach (var slot in slots.Where(slot => slot.StartTime < end && slot.EndTime > start))
        {
            var status = await uow.Bookings.GetSlotStatusAsync(court.Id, date, slot.Id);
            await courtStatusNotifier.NotifySlotUpdatedAsync(court.FacilityId, court.Id, date, slot.Id, status);
        }
    }

    private static CourtMaintenanceResponse ToMaintenanceResponse(
        int id,
        Court court,
        LockCourtRequest request,
        string reason,
        IReadOnlyList<MaintenanceAffectedBookingDto> affected)
        => new(
            id,
            court.Id,
            court.CourtName,
            request.MaintenanceDate,
            request.StartTime,
            request.EndTime,
            reason,
            affected);
}
