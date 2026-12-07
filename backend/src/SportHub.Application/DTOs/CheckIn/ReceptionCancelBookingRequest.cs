namespace SportHub.Application.DTOs.CheckIn;

/// <param name="RefundPercent">Tỷ lệ hoàn trên số tiền khách đã trả: 0 (mặc định), 50 hoặc 100 — nhân viên hoàn thủ công.</param>
public record ReceptionCancelBookingRequest(
    string Reason,
    decimal? RefundPercent = null
);
