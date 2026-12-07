namespace SportHub.Domain.Enums;

public enum CheckInChannel
{
    Phone,      // Check-in bằng SĐT
    QRCode,     // Check-in bằng QR
    Manual,     // Check-in thủ công bởi Staff
    BookingCode // Check-in bằng mã đơn (giữ ở cuối để không đổi giá trị số đã lưu)
}
