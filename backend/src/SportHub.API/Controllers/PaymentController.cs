using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Booking;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/payment")]
public class PaymentController(
    IPaymentService paymentService,
    ITournamentPaymentService tournamentPaymentService,
    ISocialVnPayPaymentService socialVnPayPaymentService,
    IConfiguration configuration) : ApiControllerBase
{
    [HttpPost("social-tickets/{ticketId:int}/vnpay")]
    [Authorize(Roles = "PLAYER")]
    public async Task<ActionResult<BaseResponse<SocialVnPayPaymentLinkResponse>>> CreateSocialTicketPayment(
        int ticketId, CancellationToken cancellationToken)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var result = await socialVnPayPaymentService.CreatePaymentAsync(
            ticketId, RequiredUserId, clientIp, cancellationToken);
        return Ok(BaseResponse<SocialVnPayPaymentLinkResponse>.Ok(result, "Đã tạo liên kết thanh toán VNPay."));
    }

    [HttpPost("tournaments/{tournamentId:int}/teams/{teamId:int}/vnpay")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<TournamentVnPayPaymentLinkResponse>>> CreateTournamentPayment(
        int tournamentId, int teamId, CancellationToken cancellationToken,
        [FromQuery] int? userVoucherId)
    {
        var result = await tournamentPaymentService.CreateVnPayPaymentAsync(tournamentId, teamId, RequiredUserId,
            HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1", cancellationToken, userVoucherId);
        return Ok(BaseResponse<TournamentVnPayPaymentLinkResponse>.Ok(result));
    }

    [HttpGet("tournaments/{tournamentId:int}/teams/{teamId:int}/status")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<TournamentFeePaymentResponse?>>> GetTournamentPaymentStatus(
        int tournamentId, int teamId, CancellationToken cancellationToken)
    {
        var result = await tournamentPaymentService.GetPaymentStatusAsync(tournamentId, teamId, RequiredUserId, cancellationToken);
        return Ok(BaseResponse<TournamentFeePaymentResponse?>.Ok(result));
    }

    [HttpPost("bookings/{bookingId:int}/vnpay")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<VnPayPaymentLinkResponse>>> CreateBookingPayment(
        int bookingId,
        CancellationToken cancellationToken)
    {
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var result = await paymentService.CreateVnPayPaymentAsync(
            bookingId,
            RequiredUserId,
            clientIp,
            cancellationToken);
        return Ok(BaseResponse<VnPayPaymentLinkResponse>.Ok(result, "Đã tạo liên kết thanh toán VNPay."));
    }

    [HttpGet("bookings/{bookingId:int}/status")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<BookingPaymentStatusResponse>>> GetBookingPaymentStatus(
        int bookingId,
        CancellationToken cancellationToken)
    {
        var result = await paymentService.GetBookingPaymentStatusAsync(
            bookingId,
            RequiredUserId,
            cancellationToken);
        return Ok(BaseResponse<BookingPaymentStatusResponse>.Ok(result));
    }

[HttpGet("vnpay/ipn")]
[AllowAnonymous]
public async Task<ActionResult<VnPayIpnResponse>> HandleVnPayIpn(
    CancellationToken cancellationToken)
{

    var parameters = Request.Query.ToDictionary(
        parameter => parameter.Key,
        parameter => parameter.Value.ToString(),
        StringComparer.Ordinal);

    var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        ?? "127.0.0.1";

    var result = IsTournamentReference(parameters)
        ? await tournamentPaymentService.ProcessVnPayIpnAsync(parameters, cancellationToken)
        : IsSocialReference(parameters)
            ? await socialVnPayPaymentService.ProcessIpnAsync(parameters, cancellationToken)
            : await paymentService.ProcessVnPayIpnAsync(parameters, clientIp, cancellationToken);

    HttpContext.RequestServices.GetRequiredService<ILogger<PaymentController>>()
        .LogInformation("VNPay IPN {TxnRef} -> {RspCode}", parameters.GetValueOrDefault("vnp_TxnRef"), result.RspCode);

    return Ok(result);
}

    [HttpGet("vnpay/return")]
    [AllowAnonymous]
    public async Task<IActionResult> HandleVnPayReturn(CancellationToken cancellationToken)
    {
        var parameters = Request.Query.ToDictionary(
            parameter => parameter.Key,
            parameter => parameter.Value.ToString(),
            StringComparer.Ordinal);
        if (IsTournamentReference(parameters))
        {
            var tournamentResult = await tournamentPaymentService.ValidateVnPayReturnAsync(parameters, cancellationToken);
            var tournamentUrl = configuration["VNPay:TournamentFrontendReturnUrl"]
                ?? "http://localhost:5173/player/my-tournaments";
            return Redirect(QueryHelpers.AddQueryString(tournamentUrl, new Dictionary<string, string?>
            {
                ["paymentResult"] = !tournamentResult.IsValid ? "invalid" : tournamentResult.PaymentReportedSuccessful ? "processing" : "failed",
                ["tournamentId"] = tournamentResult.TournamentId?.ToString(),
                ["teamId"] = tournamentResult.TeamId?.ToString()
            }));
        }
        if (IsSocialReference(parameters))
        {
            var socialResult = await socialVnPayPaymentService.ValidateReturnAsync(parameters, cancellationToken);
            var socialUrl = configuration["VNPay:SocialFrontendReturnUrl"]
                ?? "http://localhost:5173/player/social-tickets";
            return Redirect(QueryHelpers.AddQueryString(socialUrl, new Dictionary<string, string?>
            {
                ["paymentResult"] = !socialResult.IsValid ? "invalid" : socialResult.PaymentReportedSuccessful ? "processing" : "failed",
                ["ticketId"] = socialResult.TicketId?.ToString()
            }));
        }
        var result = await paymentService.ValidateVnPayReturnAsync(parameters, cancellationToken);
        var frontendUrl = configuration["VNPay:FrontendReturnUrl"]
            ?? "http://localhost:5173/player/my-bookings";
        var query = new Dictionary<string, string?>
        {
            ["paymentResult"] = !result.IsValid
                ? "invalid"
                : result.PaymentReportedSuccessful
                    ? "processing"
                    : "failed"
        };
        if (result.BookingId is not null)
            query["bookingId"] = result.BookingId.Value.ToString();

        return Redirect(QueryHelpers.AddQueryString(frontendUrl, query));
    }
    private static bool IsTournamentReference(IReadOnlyDictionary<string, string> parameters)
        => parameters.TryGetValue("vnp_TxnRef", out var reference) && reference.StartsWith("TN", StringComparison.Ordinal);

    private static bool IsSocialReference(IReadOnlyDictionary<string, string> parameters)
        => parameters.TryGetValue("vnp_TxnRef", out var reference) &&
            reference.StartsWith("SC", StringComparison.Ordinal);
}
