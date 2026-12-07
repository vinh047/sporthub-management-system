
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportHub.API.Filters;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Facility;
using SportHub.Application.Interfaces.Services;

namespace SportHub.API.Controllers;

[Route("api/[controller]")]
public class FacilityController(
    IFacilityService facilityService) : ApiControllerBase
{
    // Lấy danh sách cơ sở - công khai; Admin thêm ?includeInactive=true để xem cả cơ sở đã ngừng.
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<IEnumerable<FacilityResponse>>>> GetAll(
        [FromQuery] bool includeInactive = false)
    {
        var activeOnly = !(includeInactive && User.IsInRole("ADMIN"));
        var result = await facilityService.GetAllFacilitiesAsync(activeOnly);

        return Ok(BaseResponse<IEnumerable<FacilityResponse>>.Ok(result));
    }

    // Xem chi tiết cơ sở - công khai
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<BaseResponse<FacilityDetailResponse>>> GetById(
        int id)
    {
        var result = await facilityService.GetFacilityDetailAsync(id);

        return Ok(BaseResponse<FacilityDetailResponse>.Ok(result));
    }

    // Chỉ ADMIN được tạo cơ sở
    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<FacilityResponse>>> Create(
        [FromBody] CreateFacilityRequest request)
    {
        var result = await facilityService.CreateFacilityAsync(request);

        return StatusCode(
            201,
            BaseResponse<FacilityResponse>.Ok(result));
    }

    // Chỉ ADMIN được cập nhật cơ sở
    [HttpPut("{id:int}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse<FacilityResponse>>> Update(
        int id,
        [FromBody] UpdateFacilityRequest request)
    {
        var result = await facilityService.UpdateFacilityAsync(id, request);

        return Ok(BaseResponse<FacilityResponse>.Ok(result));
    }

    // Ngừng hoạt động / mở lại cơ sở (không xóa vật lý để giữ lịch sử đơn).
    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = "ADMIN")]
    public async Task<ActionResult<BaseResponse>> SetActive(
        int id,
        [FromBody] SetFacilityActiveRequest request)
    {
        await facilityService.SetFacilityActiveAsync(id, request.IsActive);
        return Ok(BaseResponse.Ok(request.IsActive
            ? "Đã mở lại hoạt động cơ sở."
            : "Đã chuyển cơ sở sang ngừng hoạt động."));
    }
}
