using SportHub.Application.DTOs.Social;

namespace SportHub.Application.Interfaces.Services;

public interface ISocialTicketService
{
    Task<IReadOnlyList<SocialPaymentMethodDto>> PaymentMethodsAsync();
    Task<SocialTicketDto> ReserveAsync(int sessionId, int userId, ReserveSocialTicketDto input);
    Task<IReadOnlyList<SocialTicketDto>> MyTicketsAsync(int userId);
    Task<SocialCancellationQuoteDto> QuoteAsync(int ticketId, int userId);
    Task<SocialTicketDto> CancelAsync(int ticketId, int userId);
    /// <summary>Giả lập xác nhận chuyển khoản VietQR cho vé của chính người chơi (UC28).</summary>
    Task<SocialTicketDto> SimulatePaymentAsync(int ticketId, int userId);
    // Trusted server-side payment adapter: xác nhận theo số tiền/mã tham chiếu đã kiểm chứng.
    Task ConfirmPaidAsync(int transactionId, decimal verifiedAmount, string referenceCode);
}
