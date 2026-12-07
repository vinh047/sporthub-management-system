namespace SportHub.Application.DTOs.Payment;

public record SocialVnPayPaymentLinkResponse(int TicketId, string PaymentUrl, DateTime ExpiresAt);
