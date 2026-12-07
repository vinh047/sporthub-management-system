namespace SportHub.Application.Common;

/// <summary>Tuỳ chọn xác thực đọc từ cấu hình (mục "Auth").</summary>
public sealed class AuthOptions
{
    /// <summary>
    /// Cho phép tự tạo tài khoản demo khi đăng nhập bằng SĐT/mật khẩu demo.
    /// Chỉ bật ở môi trường Development (appsettings.Development.json); mặc định tắt.
    /// </summary>
    public bool EnableDemoAccounts { get; init; }
}
