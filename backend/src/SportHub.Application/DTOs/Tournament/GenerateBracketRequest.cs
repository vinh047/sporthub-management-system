namespace SportHub.Application.DTOs.Tournament;

/// <summary>
/// Tùy chọn bốc thăm khi sinh nhánh đấu.
/// SeedingMode: "Registration" (mặc định: hạt giống có sẵn rồi theo thứ tự đăng ký),
/// "Random" (bốc thăm ngẫu nhiên) hoặc "SkillRating" (xếp hạt giống theo trình độ AI trung bình của đội).
/// </summary>
public record GenerateBracketRequest(string? SeedingMode = null);
