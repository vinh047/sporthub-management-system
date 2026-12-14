namespace SportHub.Application.DTOs.Tournament;

/// <summary>Đội bỏ thi một trận: đội còn lại thắng (Walkover/Forfeit), trận khép lại không cần nhập set.</summary>
public record ForfeitMatchRequest(int ForfeitingTeamId, long ExpectedVersion, string? Reason = null);

/// <summary>Admin loại một đội khỏi giải giữa chừng; các trận còn lại của đội xử thua.</summary>
public record DisqualifyTeamRequest(string? Reason = null);
