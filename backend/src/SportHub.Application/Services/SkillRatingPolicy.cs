namespace SportHub.Application.Services;

/// <summary>
/// Heuristic Elo/DUPR trên thang 1.00..5.00 (không phải mô hình ML hay công thức DUPR chính thức).
/// - Xác suất thắng kỳ vọng: E = 1 / (1 + 10^(đối thủ - bản thân)), dùng trung bình rating của đội.
/// - Biên độ cách biệt (Margin of Victory): hệ số 1..2 theo chênh lệch tổng điểm các set.
/// - Delta = K × MOV × (kết quả - E), K = 0.16.
/// </summary>
public static class SkillRatingPolicy
{
    public const decimal Minimum = 1.00m;
    public const decimal Maximum = 5.00m;
    public const decimal KFactor = 0.16m;
    public const decimal DefaultRating = 2.00m;

    /// <summary>Tiền tố lý do của bản ghi lịch sử khi trận bất thường: giữ nguyên điểm, chờ kiểm tra thủ công.</summary>
    public const string FlaggedReasonPrefix = "[CẦN KIỂM TRA]";

    /// <summary>Điểm thắng tối thiểu của một set hợp lệ (dưới mức này coi như bỏ cuộc giữa chừng).</summary>
    public const int MinimumWinningSetPoints = 5;

    public static decimal Calculate(decimal ownRating, decimal opponentTeamAverage, bool won)
        => Calculate(ownRating, opponentTeamAverage, won, 1m);

    public static decimal Calculate(decimal ownRating, decimal opponentTeamAverage, bool won, decimal marginMultiplier)
    {
        ownRating = Math.Clamp(ownRating, Minimum, Maximum);
        opponentTeamAverage = Math.Clamp(opponentTeamAverage, Minimum, Maximum);
        marginMultiplier = Math.Clamp(marginMultiplier, 1m, 2m);
        var expected = ExpectedWinProbability(ownRating, opponentTeamAverage);
        var delta = KFactor * marginMultiplier * ((won ? 1m : 0m) - expected);
        return Math.Clamp(Math.Round(ownRating + delta, 2, MidpointRounding.AwayFromZero), Minimum, Maximum);
    }

    public static decimal ExpectedWinProbability(decimal ownRating, decimal opponentRating)
        => (decimal)(1d / (1d + Math.Pow(10d, (double)(opponentRating - ownRating))));

    /// <summary>
    /// Hệ số cách biệt tỉ số: 1 + (điểm đội thắng - điểm đội thua) / tổng điểm, trong khoảng [1, 2].
    /// Ví dụ thắng 11-1 cho hệ số lớn hơn thắng 11-9.
    /// </summary>
    public static decimal MarginMultiplier(IReadOnlyCollection<(int Team1Points, int Team2Points)> sets, bool team1Won)
    {
        var winner = sets.Sum(s => team1Won ? s.Team1Points : s.Team2Points);
        var loser = sets.Sum(s => team1Won ? s.Team2Points : s.Team1Points);
        var total = winner + loser;
        if (total <= 0) return 1m;
        return Math.Clamp(1m + (decimal)(winner - loser) / total, 1m, 2m);
    }

    /// <summary>
    /// Trả về lý do nếu trận có dấu hiệu bất thường (tỉ số sai quy chuẩn / bỏ cuộc), null nếu hợp lệ.
    /// Thể thức hiện tại: best-of-3, đội thắng phải thắng đúng 2 set.
    /// </summary>
    public static string? DetectAnomaly(IReadOnlyCollection<(int Team1Points, int Team2Points)> sets, bool team1Won)
    {
        if (sets.Count is < 2 or > 3)
            return "Số set không đúng thể thức best-of-3.";
        var team1Sets = sets.Count(s => s.Team1Points > s.Team2Points);
        var team2Sets = sets.Count(s => s.Team2Points > s.Team1Points);
        if (sets.Any(s => s.Team1Points == s.Team2Points))
            return "Có set hòa.";
        if ((team1Won ? team1Sets : team2Sets) != 2 || (team1Won ? team2Sets : team1Sets) > 1)
            return "Đội thắng không thắng đúng 2 set.";
        if (sets.Any(s => Math.Max(s.Team1Points, s.Team2Points) < MinimumWinningSetPoints))
            return "Có set kết thúc với điểm thắng quá thấp (nghi bỏ cuộc giữa chừng).";
        return null;
    }

    /// <summary>Nhãn trình độ theo đặc tả 3.5: &lt;2.50 Beginner, &lt;3.50 Intermediate, &lt;4.50 Advanced, còn lại Pro.</summary>
    public static string Level(decimal rating) => rating switch
    {
        < 2.50m => "Beginner",
        < 3.50m => "Intermediate",
        < 4.50m => "Advanced",
        _ => "Pro"
    };

    /// <summary>Điểm khởi điểm khi người chơi tự khai báo trình độ lúc chưa có trận nào.</summary>
    public static decimal InitialRating(string level) => level switch
    {
        "Intermediate" => 2.50m,
        "Advanced" => 3.50m,
        "Pro" => 4.50m,
        _ => DefaultRating
    };
}
