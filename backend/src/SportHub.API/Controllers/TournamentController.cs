
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Tournament;
using SportHub.Application.Interfaces.Services;
using SportHub.API.Filters;

namespace SportHub.API.Controllers;

[Route("api/tournaments")]
public class TournamentController(ITournamentService tournamentService) : ApiControllerBase
{
    private bool IsAdmin => CurrentUserRole == "ADMIN";

    [HttpGet("mine")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<List<TournamentDetailDto>>>> GetMine()
        => Ok(BaseResponse<List<TournamentDetailDto>>.Ok(
            await tournamentService.GetMyTournamentsAsync(RequiredUserId)));

    /// <summary>
    /// Lấy danh sách giải đấu.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<List<TournamentDto>>>> GetAll(
        [FromQuery] int? facilityId = null,
        [FromQuery] int? sportId = null,
        [FromQuery] string? status = null)
        => Ok(BaseResponse<List<TournamentDto>>.Ok(
            await tournamentService.GetTournamentsAsync(facilityId, sportId, status)));

    /// <summary>
    /// Xem chi tiết giải đấu, điều lệ, danh sách đội và vận động viên đã đăng ký.
    /// </summary>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<TournamentDetailDto>>> GetById(int id)
        => Ok(BaseResponse<TournamentDetailDto>.Ok(
            await tournamentService.GetTournamentByIdAsync(id)));

    /// <summary>
    /// Khởi tạo giải đấu mới (Admin / Staff).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentDto>>> Create(
        [FromBody] CreateTournamentRequest request)
    {
        var result = await tournamentService.CreateTournamentAsync(
            request,
            RequiredUserId,
            IsAdmin);

        return StatusCode(
            201,
            BaseResponse<TournamentDto>.Ok(
                result,
                "Khởi tạo giải đấu thành công!"));
    }

    /// <summary>
    /// Cập nhật trạng thái giải đấu.
    /// </summary>
    [HttpPut("{id:int}/status")]
    [Authorize(Roles = "ADMIN,STAFF")]
    [RequirePermission("TOURNAMENT")]
    public async Task<ActionResult<BaseResponse<TournamentDto>>> UpdateStatus(
        int id,
        [FromBody] UpdateTournamentStatusRequest request)
    {
        var result = await tournamentService.UpdateTournamentStatusAsync(
            id,
            request.Status,
            RequiredUserId,
            IsAdmin);

        return Ok(BaseResponse<TournamentDto>.Ok(
            result,
            "Cập nhật trạng thái giải đấu thành công!"));
    }

    /// <summary>
    /// Đăng ký đội và danh sách vận động viên tham gia giải đấu.
    /// </summary>
    [HttpPost("{id:int}/teams")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<TournamentTeamDto>>> RegisterTeam(
        int id,
        [FromBody] RegisterTournamentTeamRequest request)
    {
        var result = await tournamentService.RegisterTeamAsync(
            id,
            request,
            RequiredUserId);

        return StatusCode(
            201,
            BaseResponse<TournamentTeamDto>.Ok(
                result,
                $"Đăng ký đội '{result.TeamName}' thành công!"));
    }

    /// <summary>
    /// Xem trước số tiền được hoàn khi đội trưởng rút đội khỏi giải đấu.
    /// </summary>
    [HttpGet("{id:int}/teams/{teamId:int}/cancel-quote")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<TournamentTeamCancelQuoteDto>>> GetTeamCancelQuote(
        int id, int teamId)
        => Ok(BaseResponse<TournamentTeamCancelQuoteDto>.Ok(
            await tournamentService.GetTeamCancelQuoteAsync(id, teamId, RequiredUserId)));

    /// <summary>
    /// Đội trưởng rút đội khỏi giải đấu; hoàn lệ phí theo mốc thời gian (100% / 50% / 0%).
    /// </summary>
    [HttpPost("{id:int}/teams/{teamId:int}/cancel")]
    [Authorize]
    public async Task<ActionResult<BaseResponse<TournamentTeamCancelQuoteDto>>> CancelTeam(
        int id, int teamId)
    {
        var result = await tournamentService.CancelTeamAsync(id, teamId, RequiredUserId);
        var message = result.RefundAmount > 0
            ? $"Đã rút đội '{result.TeamName}'. Hệ thống đã hoàn {result.RefundAmount:N0} đ lệ phí."
            : $"Đã rút đội '{result.TeamName}'. Lệ phí không được hoàn theo quy định.";
        return Ok(BaseResponse<TournamentTeamCancelQuoteDto>.Ok(result, message));
    }
}
