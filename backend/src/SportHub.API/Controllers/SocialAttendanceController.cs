
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Filters;
using SportHub.Application.DTOs.Social;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Authorize(Roles = "ADMIN,STAFF")]
[Route("api/social-sessions/{sessionId:int}/attendance")]
public class SocialAttendanceController(
    ISocialAttendanceService attendance) : ApiControllerBase
{
    [HttpGet]
    [RequirePermission("SOCIAL")]
    public async Task<IActionResult> List(
        int sessionId,
        CancellationToken ct) =>
        Ok(await attendance.ListAsync(
            sessionId,
            RequiredUserId,
            ct));

    /// <summary>Điểm danh bằng mã vé điện tử (SOC-000123) hoặc số điện thoại người chơi.</summary>
    [HttpPost("check-in")]
    [RequirePermission("SOCIAL")]
    public async Task<IActionResult> CheckInByKeyword(
        int sessionId,
        [FromBody] SocialCheckInLookupDto input,
        CancellationToken ct) =>
        Ok(await attendance.CheckInByKeywordAsync(
            sessionId,
            input.Keyword,
            RequiredUserId,
            ct));

    [HttpPost("{ticketId:int}/check-in")]
    [RequirePermission("SOCIAL")]
    public async Task<IActionResult> CheckIn(
        int sessionId,
        int ticketId,
        CancellationToken ct) =>
        Ok(await attendance.CheckInAsync(
            sessionId,
            ticketId,
            RequiredUserId,
            ct));
}
