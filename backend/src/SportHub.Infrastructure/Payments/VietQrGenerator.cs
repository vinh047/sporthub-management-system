using System.Globalization;
using Microsoft.Extensions.Options;
using SportHub.Application.DTOs.Payment;
using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.Payments;

/// <summary>Tạo link ảnh VietQR động theo chuẩn img.vietqr.io (không gọi ra ngoài từ server).</summary>
public sealed class VietQrGenerator(IOptions<VietQrOptions> options) : IVietQrGenerator
{
    public VietQrCode Create(decimal amount, string transferContent)
    {
        var settings = options.Value;
        var roundedAmount = decimal.Round(amount, 0, MidpointRounding.AwayFromZero)
            .ToString("0", CultureInfo.InvariantCulture);
        var url = $"https://img.vietqr.io/image/{Uri.EscapeDataString(settings.BankId)}-" +
                  $"{Uri.EscapeDataString(settings.AccountNo)}-{Uri.EscapeDataString(settings.Template)}.png" +
                  $"?amount={roundedAmount}" +
                  $"&addInfo={Uri.EscapeDataString(transferContent)}" +
                  $"&accountName={Uri.EscapeDataString(settings.AccountName)}";
        return new VietQrCode(settings.BankId, settings.AccountNo, settings.AccountName, url);
    }
}
