namespace SportHub.Application.DTOs.Payment;

public record SocialVnPayReturnResult(bool IsValid, bool PaymentReportedSuccessful, int? TicketId);
