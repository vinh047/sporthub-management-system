using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Auth;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Đăng ký tài khoản Player mới</summary>
    [HttpPost("register")]
    public async Task<ActionResult<BaseResponse<AuthResponse>>> Register([FromBody] RegisterRequest request)
    {
        var result = await authService.RegisterAsync(request);
        return StatusCode(201, BaseResponse<AuthResponse>.Ok(result, "Đăng ký thành công!"));
    }

    /// <summary>Đăng nhập (Player, Staff, Admin)</summary>
    [HttpPost("login")]
    public async Task<ActionResult<BaseResponse<AuthResponse>>> Login([FromBody] LoginRequest request)
    {
        var result = await authService.LoginAsync(request);
        return Ok(BaseResponse<AuthResponse>.Ok(result));
    }

    /// <summary>Thông tin người đang đăng nhập (kèm hồ sơ người chơi nếu có)</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<MeResponse>>> Me()
        => Ok(BaseResponse<MeResponse>.Ok(await authService.GetMeAsync(RequiredUserId)));

    /// <summary>Cập nhật hồ sơ thể thao (môn + trình độ)</summary>
    [HttpPut("sport-profile")]
    [Authorize]
    public async Task<ActionResult<BaseResponse>> UpdateSportProfile([FromBody] UpdateSportProfileRequest request)
    {
        await authService.UpdateSportProfileAsync(RequiredUserId, request);
        return Ok(BaseResponse.Ok("Cập nhật hồ sơ thành công!"));
    }


    /// <summary>Cập nhật họ tên và số điện thoại</summary>
    [HttpPut("me")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<MeResponse>>> UpdateAccount(
        [FromBody] UpdateAccountRequest request)
    {
        var result = await authService.UpdateAccountAsync(
            RequiredUserId,
            request
        );

        return Ok(BaseResponse<MeResponse>.Ok(
            result,
            "Cập nhật thông tin tài khoản thành công!"
        ));
    }

    /// <summary>Đổi mật khẩu tài khoản</summary>
    [HttpPut("change-password")]
    [Authorize]
    public async Task<ActionResult<BaseResponse>> ChangePassword(
        [FromBody] ChangePasswordRequest request)
    {
        await authService.ChangePasswordAsync(
            RequiredUserId,
            request
        );

        return Ok(BaseResponse.Ok(
            "Đổi mật khẩu thành công!"
        ));
    }

    // Yêu cầu mã OTP đặt lại mật khẩu
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request)
    {
        await authService.RequestPasswordResetAsync(request);

        return Ok(BaseResponse.Ok(
            "Nếu tài khoản người chơi tồn tại, mã xác minh sẽ được gửi đến số điện thoại đã đăng ký."
        ));
    }

    // Đặt lại mật khẩu bằng OTP
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse>> ResetPassword(
        [FromBody] ResetPasswordRequest request)
    {
        await authService.ResetPasswordAsync(request);

        return Ok(BaseResponse.Ok(
            "Đặt lại mật khẩu thành công!"
        ));
    }

}
