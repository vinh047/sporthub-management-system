namespace SportHub.Application.Interfaces.Services;

public interface IBookingNoShowService
{
    /// <summary>
    /// Quét đơn Confirmed đã quá giờ bắt đầu 30 phút mà chưa check-in (UC12).
    /// Trả về số đơn đã chuyển sang NoShow.
    /// </summary>
    Task<int> ScanAsync(CancellationToken cancellationToken = default);
}
