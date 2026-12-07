using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Facility;

namespace SportHub.Application.Interfaces.Repositories;

public interface IBookingRepository : IRepository<Booking>
{
    Task<Booking?> GetByCodeAsync(string bookingCode);
    Task<Booking?> GetByIdWithDetailsAsync(int bookingId);
    Task<IEnumerable<Booking>> GetUserBookingsAsync(int userId);
    Task<IReadOnlyList<TimeSlot>> GetTimeSlotsAsync(IReadOnlyCollection<int> timeSlotIds);
    Task LockSlotAsync(int courtId, DateOnly playDate, int timeSlotId);
    Task<bool> IsSlotAvailableAsync(int courtId, DateOnly playDate, int timeSlotId);

    /// <summary>Trả về một giá trị trong <see cref="Common.SlotStatuses"/>.</summary>
    Task<string> GetSlotStatusAsync(int courtId, DateOnly playDate, int timeSlotId);

    Task<Booking?> GetForVoucherAsync(int bookingId);

    /// <summary>Chi tiết đơn còn hiệu lực (giữ chỗ chưa hết hạn hoặc đã xác nhận) giao với khoảng giờ.</summary>
    Task<IReadOnlyList<BookingDetail>> GetActiveDetailsOverlappingAsync(
        int courtId,
        DateOnly playDate,
        TimeOnly startTime,
        TimeOnly endTime);

    /// <summary>Đơn Confirmed chưa có check-in nào, có ca chơi trong khoảng ngày.</summary>
    Task<IReadOnlyList<int>> GetNoShowCandidateIdsAsync(DateOnly fromDate, DateOnly toDate);
}
