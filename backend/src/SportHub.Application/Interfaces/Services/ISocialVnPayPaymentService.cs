using SportHub.Application.DTOs.Payment;

namespace SportHub.Application.Interfaces.Services;

public interface ISocialVnPayPaymentService
{
    Task<SocialVnPayPaymentLinkResponse> CreatePaymentAsync(
        int ticketId, int userId, string clientIp, CancellationToken cancellationToken = default);

    Task<VnPayIpnResponse> ProcessIpnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default);

    Task<SocialVnPayReturnResult> ValidateReturnAsync(
        IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default);
}
