
using System.ComponentModel.DataAnnotations;

namespace SportHub.Application.DTOs.Social;

public class CreateSocialSessionDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int FacilityId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int SportId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên buổi Social.")]
    [StringLength(200, MinimumLength = 3, ErrorMessage = "Tên buổi Social phải từ 3 đến 200 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [Required]
    public DateOnly PlayDate { get; set; }

    [Required]
    public TimeOnly StartTime { get; set; }

    [Required]
    public TimeOnly EndTime { get; set; }

    [Range(2, 1000, ErrorMessage = "Số slot tối đa phải từ 2 đến 1000.")]
    public int MaxParticipants { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "Giá vé phải từ 0 đến 999.999.999đ.")]
    public decimal FeePerSlot { get; set; }

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Trình độ tối thiểu phải từ 1.00 đến 5.00.")]
    public decimal MinSkill { get; set; } = 1m;

    [Range(typeof(decimal), "1", "5", ErrorMessage = "Trình độ tối đa phải từ 1.00 đến 5.00.")]
    public decimal MaxSkill { get; set; } = 5m;

    [StringLength(2000, ErrorMessage = "Mô tả không được vượt quá 2000 ký tự.")]
    public string? Description { get; set; }

    [Required]
    [MinLength(1, ErrorMessage = "Vui lòng chọn ít nhất một sân con.")]
    public List<int> CourtIds { get; set; } = [];
}
