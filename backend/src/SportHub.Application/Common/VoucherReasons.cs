namespace SportHub.Application.Common;

/// <summary>Giá trị UserVoucher.AssignedReason.</summary>
public static class VoucherReasons
{
    /// <summary>Người chơi tự bấm nhận voucher trong ví.</summary>
    public const string SelfClaim = "SelfClaim";

    /// <summary>Voucher tạo tự động khi người chơi nhập thẳng mã ở bước thanh toán; bị xóa nếu đơn không được thanh toán.</summary>
    public const string PromoCode = "PromoCode";

    /// <summary>
    /// Mã chỉ phát qua kịch bản CRM tự động (BirthdayVoucherJob, WinBackVoucherJob):
    /// người chơi không tự nhận hay nhập thẳng được, chỉ dùng voucher đã có trong ví.
    /// </summary>
    public static readonly IReadOnlySet<string> SystemAssignedPromoCodes =
        new HashSet<string>(["BIRTHDAY50", "WINBACK20"], StringComparer.OrdinalIgnoreCase);
}
