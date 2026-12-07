using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SportHub.Application.Interfaces.Services;

namespace SportHub.Infrastructure.Identity;

public class HmacOtpHasher(
    IOptions<PasswordResetOptions> options
) : IOtpHasher
{
    private readonly byte[] _secret =
        Encoding.UTF8.GetBytes(options.Value.OtpSecret);

    public string GenerateOtp()
    {
        // Sinh số ngẫu nhiên từ 000000 đến 999999.
        return RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");
    }

    public string Hash(string otp, int userId)
    {
        var data = Encoding.UTF8.GetBytes($"{userId}:{otp}");

        var hash = HMACSHA256.HashData(_secret, data);

        return Convert.ToHexString(hash);
    }

    public bool Verify(string otp, int userId, string otpHash)
    {
        if (string.IsNullOrWhiteSpace(otp) ||
            string.IsNullOrWhiteSpace(otpHash))
        {
            return false;
        }

        try
        {
            var expectedHash = Convert.FromHexString(
                Hash(otp, userId)
            );

            var actualHash = Convert.FromHexString(otpHash);

            return expectedHash.Length == actualHash.Length &&
                   CryptographicOperations.FixedTimeEquals(
                       expectedHash,
                       actualHash
                   );
        }
        catch (FormatException)
        {
            return false;
        }
    }
}