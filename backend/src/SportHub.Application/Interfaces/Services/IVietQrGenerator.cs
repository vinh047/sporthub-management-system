using SportHub.Application.DTOs.Payment;

namespace SportHub.Application.Interfaces.Services;

public interface IVietQrGenerator
{
    VietQrCode Create(decimal amount, string transferContent);
}
