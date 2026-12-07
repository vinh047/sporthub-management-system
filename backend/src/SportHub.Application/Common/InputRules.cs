using System.Text.RegularExpressions;

namespace SportHub.Application.Common;

/// <summary>Quy tắc kiểm tra dữ liệu đầu vào dùng chung (SĐT Việt Nam, mật khẩu, họ tên).</summary>
public static partial class InputRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 100;
    public const int MaxFullNameLength = 100;

    [GeneratedRegex("^0(3|5|7|8|9)[0-9]{8}$")]
    private static partial Regex VietnamMobileRegex();

    /// <summary>Bỏ khoảng trắng, dấu chấm, gạch; đổi tiền tố +84/84 thành 0.</summary>
    public static string NormalizePhone(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(c => char.IsDigit(c) || c == '+').ToArray());
        if (digits.StartsWith("+84", StringComparison.Ordinal))
            digits = "0" + digits[3..];
        else if (digits.StartsWith("84", StringComparison.Ordinal) && digits.Length == 11)
            digits = "0" + digits[2..];
        return digits.Replace("+", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>SĐT di động Việt Nam 10 số: 03x, 05x, 07x, 08x, 09x.</summary>
    public static bool IsVietnamPhone(string phone) => VietnamMobileRegex().IsMatch(phone);

    public static void ValidateFullName(string fullName, ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            errors.Add("Vui lòng nhập họ tên.");
        else if (fullName.Length is < 2 or > MaxFullNameLength)
            errors.Add($"Họ tên phải từ 2 đến {MaxFullNameLength} ký tự.");
        else if (fullName.Any(char.IsDigit))
            errors.Add("Họ tên không được chứa chữ số.");
    }

    public static void ValidatePhone(string phone, ICollection<string> errors)
    {
        if (!IsVietnamPhone(phone))
            errors.Add("Số điện thoại không hợp lệ (cần 10 số, bắt đầu bằng 03, 05, 07, 08 hoặc 09).");
    }

    /// <summary>Mật khẩu mạnh: 8–100 ký tự, có chữ hoa, chữ thường và chữ số.</summary>
    public static void ValidateNewPassword(string password, ICollection<string> errors, string label = "Mật khẩu")
    {
        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            errors.Add($"{label} phải từ {MinPasswordLength} đến {MaxPasswordLength} ký tự.");
        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
            errors.Add($"{label} phải có ít nhất một chữ hoa, một chữ thường và một chữ số.");
        if (password.Any(char.IsWhiteSpace))
            errors.Add($"{label} không được chứa khoảng trắng.");
    }

    public static void ValidateDateOfBirth(DateOnly? dateOfBirth, ICollection<string> errors)
    {
        if (!dateOfBirth.HasValue) return;
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (dateOfBirth.Value > today)
            errors.Add("Ngày sinh không được lớn hơn ngày hiện tại.");
        else if (dateOfBirth.Value < today.AddYears(-120))
            errors.Add("Ngày sinh không hợp lệ.");
    }
}
