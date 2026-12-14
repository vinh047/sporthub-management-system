namespace SportHub.Application.DTOs.Tournament;

/// <summary>Xem trước / kết quả rút đội khỏi giải đấu (hoàn lệ phí theo mốc thời gian).</summary>
public record TournamentTeamCancelQuoteDto(
    int TournamentId,
    int TeamId,
    string TeamName,
    string TeamStatus,
    bool CanCancel,
    string? CannotCancelReason,
    decimal EntryFee,
    decimal PaidAmount,
    decimal DiscountAmount,
    string? PromoCode,
    decimal RefundPercent,
    decimal RefundAmount,
    decimal PenaltyAmount,
    int DaysUntilStart,
    int FullRefundDays,
    int HalfRefundDays,
    bool VoucherNotRefunded
);
