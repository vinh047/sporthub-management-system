using System.Data;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Enums;

namespace SportHub.Application.Services;

public class BookingNoShowService(
    IUnitOfWork uow,
    ICourtStatusNotifier courtStatusNotifier,
    ILogger<BookingNoShowService>? logger = null) : IBookingNoShowService
{
    public static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(30);

    public async Task<int> ScanAsync(CancellationToken cancellationToken = default)
    {
        var now = VietnamTime.Now;
        var today = DateOnly.FromDateTime(now);
        // Job chạy mỗi phút nên chỉ cần quét hôm qua và hôm nay; tránh phạt dồn dữ liệu cũ.
        var candidateIds = await uow.Bookings.GetNoShowCandidateIdsAsync(today.AddDays(-1), today);
        var processed = new List<Booking>();

        foreach (var bookingId in candidateIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await uow.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                // Đọc lại trong transaction: nhân viên có thể vừa check-in cùng lúc.
                var booking = await uow.CheckIns.GetBookingForReceptionAsync(bookingId);
                if (booking is null || !IsNoShow(booking, now))
                {
                    await uow.CommitTransactionAsync();
                    continue;
                }

                await BookingNoShowPenalty.ApplyAsync(
                    uow,
                    booking,
                    $"Vắng mặt không check-in (No-Show) đơn {booking.BookingCode}");
                await uow.SaveChangesAsync(cancellationToken);
                await uow.CommitTransactionAsync();
                processed.Add(booking);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                await uow.RollbackTransactionAsync();
                logger?.LogError(exception, "Could not mark booking {BookingId} as no-show.", bookingId);
                // Dừng lượt quét: DbContext còn giữ thay đổi dở, lượt sau (scope mới) sẽ xử lý lại.
                break;
            }
        }

        foreach (var detail in processed.SelectMany(booking => booking.Details))
        {
            var status = await uow.Bookings.GetSlotStatusAsync(detail.CourtId, detail.PlayDate, detail.TimeSlotId);
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                status);
        }

        return processed.Count;
    }

    /// <summary>Đơn Confirmed, chưa ca nào check-in và đã quá giờ bắt đầu ca đầu tiên 30 phút.</summary>
    public static bool IsNoShow(Booking booking, DateTime vietnamNow)
    {
        if (booking.BookingStatus != BookingStatus.Confirmed ||
            booking.Details.Count == 0 ||
            booking.Details.Any(detail => detail.CheckInLogs.Count > 0))
            return false;

        var firstStart = booking.Details.Min(detail => detail.PlayDate.ToDateTime(detail.TimeSlot.StartTime));
        return vietnamNow >= firstStart + GracePeriod;
    }
}
