using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/player-ratings")]
public sealed class PlayerRatingsController(IPlayerRatingService ratings) : ApiControllerBase
{
    [HttpGet("mine")]
    [Authorize(Roles = "PLAYER")]
    public async Task<IActionResult> Mine(CancellationToken ct) =>
        Ok(await ratings.GetMyDashboardAsync(RequiredUserId, ct));

    // Admin tính lại / chấp nhận trận bị gắn cờ sau khi kiểm tra thủ công. Không sửa kết quả trận.
    [HttpPost("tournament-matches/{matchId:int}/calculate")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Calculate(int matchId, [FromQuery] bool acceptFlagged, CancellationToken ct) =>
        Ok(await ratings.ApplyTournamentMatchAsync(matchId, acceptFlagged, ct));
}
