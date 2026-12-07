using System.Data;
using Microsoft.Extensions.Logging;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Booking;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Payment;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

/// <summary>
/// Thanh toán đơn đặt sân bằng VietQR động + nút "Xác nhận đã chuyển khoản" (UC08 d–e, UC23 f–g, UC28).
/// Số tiền luôn lấy từ đơn trong DB, không nhận từ client.
/// </summary>
public class VietQrPaymentService(
    IUnitOfWork uow,
    IVietQrGenerator qrGenerator,
    ICourtStatusNotifier courtStatusNotifier,
    ILoyaltyService loyaltyService,
    INotificationService? notificationService = null,
    ILogger<VietQrPaymentService>? logger = null) : IVietQrPaymentService
{
    public const string QrTransferMethodCode = "QR_TRANSFER";
    public const string HoldExpiredMessage = "Khung giờ giữ chỗ đã hết hạn.";

    public async Task<VietQrPaymentResponse> CreateBookingQrAsync(
        int bookingId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);
        EnsureOwner(booking, userId);
        if (booking.BookingStatus is BookingStatus.Confirmed or BookingStatus.Completed)
            throw new ConflictException("Đơn này đã được thanh toán.");
        EnsureHoldIsValid(booking);

        var transferContent = $"SPORTHUB {booking.BookingCode}";
        var qr = qrGenerator.Create(booking.FinalAmount, transferContent);
        return new VietQrPaymentResponse(
            booking.Id,
            booking.BookingCode,
            booking.TotalAmount,
            booking.DiscountAmount,
            booking.FinalAmount,
            qr.BankId,
            qr.AccountNo,
            qr.AccountName,
            transferContent,
            qr.QrImageUrl,
            booking.HoldExpiresAt!.Value);
    }

    public async Task<BookingPaymentStatusResponse> ConfirmBookingTransferAsync(
        int bookingId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        Booking booking;
        PaymentTransaction payment;
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            booking = await uow.Bookings.GetByIdWithDetailsAsync(bookingId)
                ?? throw new NotFoundException("Đơn đặt sân", bookingId);
            EnsureOwner(booking, userId);

            // Bấm hai lần / hai tab cùng lúc: lượt sau thấy đơn đã xác nhận và trả kết quả cũ.
            if (booking.BookingStatus is BookingStatus.Confirmed or BookingStatus.Completed)
            {
                await uow.CommitTransactionAsync();
                return MapStatus(booking);
            }

            EnsureHoldIsValid(booking);

            var method = await uow.Payments.GetMethodByCodeAsync(QrTransferMethodCode)
                ?? throw new ValidationException(["Phương thức chuyển khoản VietQR chưa được kích hoạt."]);

            var now = DateTime.UtcNow;
            payment = new PaymentTransaction
            {
                BookingId = booking.Id,
                PaymentMethodId = method.Id,
                Amount = booking.FinalAmount,
                ReferenceCode = $"QR{Guid.NewGuid():N}"[..26].ToUpperInvariant(),
                Status = PaymentStatus.Confirmed,
                TransactionType = PaymentTransactionType.Payment,
                ProcessedAt = now
            };
            booking.PaymentTransactions.Add(payment);
            booking.BookingStatus = BookingStatus.Confirmed;

            if (booking.UserId is int memberId)
                await loyaltyService.AwardPointsAsync(memberId, booking.Id, booking.FinalAmount, cancellationToken);

            await uow.SaveChangesAsync(cancellationToken);
            await uow.CommitTransactionAsync();
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }

        foreach (var detail in booking.Details)
        {
            await courtStatusNotifier.NotifySlotUpdatedAsync(
                detail.Court.FacilityId,
                detail.CourtId,
                detail.PlayDate,
                detail.TimeSlotId,
                SlotStatuses.Confirmed);
        }

        await TryNotifyAsync(booking, payment, cancellationToken);
        return MapStatus(booking);
    }

    private static void EnsureHoldIsValid(Booking booking)
    {
        // Đơn bị job tự hủy do hết hạn (không có bản ghi hủy) cũng báo hết hạn giữ chỗ.
        if (booking.BookingStatus == BookingStatus.Cancelled && booking.Cancellation is null)
            throw new DomainException(HoldExpiredMessage);
        if (booking.BookingStatus != BookingStatus.Held)
            throw new ConflictException("Đơn không còn ở trạng thái chờ thanh toán.");
        if (booking.HoldExpiresAt is null || booking.HoldExpiresAt <= DateTime.UtcNow)
            throw new DomainException(HoldExpiredMessage);
    }

    private static void EnsureOwner(Booking booking, int userId)
    {
        if (booking.UserId != userId)
            throw new ForbiddenException("Bạn không có quyền thanh toán đơn đặt sân này.");
    }

    private async Task TryNotifyAsync(Booking booking, PaymentTransaction payment, CancellationToken cancellationToken)
    {
        if (booking.UserId is not int userId || notificationService is null)
            return;

        try
        {
            await notificationService.SendToUserAsync(
                userId,
                "BOOKING_CONFIRMED",
                new Dictionary<string, string>
                {
                    ["FullName"] = booking.User?.FullName ?? "bạn",
                    ["BookingId"] = booking.BookingCode
                },
                cancellationToken);
            await notificationService.SendToUserAsync(
                userId,
                "PAYMENT_SUCCESS",
                new Dictionary<string, string>
                {
                    ["FullName"] = booking.User?.FullName ?? "bạn",
                    ["PaymentId"] = payment.Id.ToString()
                },
                cancellationToken);
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Could not create confirmation notification for booking {BookingId}.", booking.Id);
        }
    }

    private static BookingPaymentStatusResponse MapStatus(Booking booking)
    {
        var payment = booking.PaymentTransactions
            .Where(transaction => transaction.TransactionType == PaymentTransactionType.Payment)
            .OrderByDescending(transaction => transaction.CreatedAt)
            .FirstOrDefault();
        return new BookingPaymentStatusResponse(
            booking.Id,
            booking.BookingCode,
            booking.BookingStatus.ToString(),
            payment?.Status.ToString(),
            booking.Cancellation?.RefundStatus.ToString(),
            booking.Cancellation?.RefundAmount ?? 0m,
            null);
    }
}
