
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Filters;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/tournaments/{tournamentId:int}/bracket")]
public class TournamentBracketController(ITournamentBracketService service) : ApiControllerBase
{
    /// <summary>
    /// Xem nhánh đấu.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<TournamentBracketDto>>> Get(int tournamentId)
        => Ok(BaseResponse<TournamentBracketDto>.Ok(
            await service.GetAsync(tournamentId)));

    /// <summary>
    /// Khóa đăng ký và sinh nhánh đấu. Body tùy chọn: { "seedingMode": "Registration" | "Random" | "SkillRating" }.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentBracketDto>>> Generate(
        int tournamentId,
        [FromBody] GenerateBracketRequest? request = null)
        => Ok(BaseResponse<TournamentBracketDto>.Ok(
            await service.GenerateAsync(
                tournamentId,
                RequiredUserId,
                CurrentUserRole == "ADMIN",
                request?.SeedingMode)));

    /// <summary>
    /// Ghi nhận kết quả từng set.
    /// </summary>
    [HttpPut("matches/{matchId:int}/sets/{setNumber:int}")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentBracketDto>>> RecordSet(
        int tournamentId,
        int matchId,
        int setNumber,
        [FromBody] RecordTournamentSetRequest request)
        => Ok(BaseResponse<TournamentBracketDto>.Ok(
            await service.RecordSetAsync(
                tournamentId,
                matchId,
                setNumber,
                request,
                RequiredUserId,
                CurrentUserRole == "ADMIN")));

    /// <summary>
    /// Xử thua do một đội bỏ thi: đội còn lại thắng, trận khép lại không cần nhập set.
    /// </summary>
    [HttpPut("matches/{matchId:int}/forfeit")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentBracketDto>>> ForfeitMatch(
        int tournamentId,
        int matchId,
        [FromBody] ForfeitMatchRequest request)
        => Ok(BaseResponse<TournamentBracketDto>.Ok(
            await service.ForfeitMatchAsync(
                tournamentId,
                matchId,
                request,
                RequiredUserId,
                CurrentUserRole == "ADMIN"),
            "Đã xử thua đội bỏ thi."));

    /// <summary>
    /// Loại một đội khỏi giải giữa chừng; các trận còn lại của đội xử thua cho đối thủ.
    /// </summary>
    [HttpPost("teams/{teamId:int}/disqualify")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentBracketDto>>> DisqualifyTeam(
        int tournamentId,
        int teamId,
        [FromBody] DisqualifyTeamRequest? request = null)
        => Ok(BaseResponse<TournamentBracketDto>.Ok(
            await service.DisqualifyTeamAsync(
                tournamentId,
                teamId,
                request ?? new DisqualifyTeamRequest(null),
                RequiredUserId,
                CurrentUserRole == "ADMIN"),
            "Đã loại đội khỏi giải đấu."));
}
