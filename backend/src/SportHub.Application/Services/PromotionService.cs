using System.Data;
using SportHub.Application.Common;
using SportHub.Application.DTOs.Promotion;
using SportHub.Application.Interfaces.Repositories;
using SportHub.Application.Interfaces.Services;
using SportHub.Domain.Entities.Booking;
using SportHub.Domain.Entities.Loyalty;
using SportHub.Domain.Enums;
using SportHub.Domain.Exceptions;

namespace SportHub.Application.Services;

public class PromotionService(IUnitOfWork uow) : IPromotionService
{
    public const string PercentageType = "Percentage";
    public const string FixedAmountType = "FixedAmount";

    private const int MinCodeLength = 3;
    private const int MaxCodeLength = 30;
    private const int MaxTitleLength = 200;
    private const int MaxUsagePerUser = 1_000;
    private const decimal MaxMoney = 1_000_000_000m;
    private static readonly TimeOnly OffPeakStart = new(8, 0);
    private static readonly TimeOnly OffPeakEnd = new(16, 0);

    public async Task<PromotionResponse> CreateAsync(CreatePromotionRequest request)
    {
        var code = NormalizeCode(request.PromoCode);
        var discountType = NormalizeDiscountType(request.DiscountType);
        var errors = ValidateFields(code, request.Title, discountType, request.DiscountValue,
            request.MaxDiscountAmount, request.MinOrderAmount, request.UsageLimitTotal,
            request.UsageLimitPerUser, request.StartDate, request.EndDate);
        if (request.EndDate <= DateTime.UtcNow)
            errors.Add("Thời gian kết thúc phải ở tương lai.");
        if (errors.Count > 0)
            throw new ValidationException(errors);
        if (await uow.Promotions.CodeExistsAsync(code))
            throw new ConflictException($"Mã khuyến mãi '{code}' đã tồn tại.");

        var promotion = new Promotion { IsActive = true };
        ApplyFields(promotion, code, request.Title, discountType!, request.DiscountValue,
            request.MaxDiscountAmount, request.MinOrderAmount, request.UsageLimitTotal,
            request.UsageLimitPerUser, request.StartDate, request.EndDate, request.IsOffPeakOnly);
        await uow.Promotions.AddAsync(promotion);
        await uow.SaveChangesAsync();
        return ToResponse(promotion, 0);
    }

    public async Task<PromotionResponse> UpdateAsync(int id, UpdatePromotionRequest request)
    {
        var promotion = await uow.Promotions.GetByIdAsync(id)
            ?? throw new NotFoundException("Chương trình khuyến mãi", id);
        var code = NormalizeCode(request.PromoCode);
        var discountType = NormalizeDiscountType(request.DiscountType);
        var errors = ValidateFields(code, request.Title, discountType, request.DiscountValue,
            request.MaxDiscountAmount, request.MinOrderAmount, request.UsageLimitTotal,
            request.UsageLimitPerUser, request.StartDate, request.EndDate);
        var usedCount = await uow.Promotions.CountUsedAsync(id);
        if (request.UsageLimitTotal is int limit && limit < usedCount)
            errors.Add($"Giới hạn lượt dùng không được nhỏ hơn số lượt đã dùng ({usedCount}).");
        if (errors.Count > 0)
            throw new ValidationException(errors);
        if (await uow.Promotions.CodeExistsAsync(code, id))
            throw new ConflictException($"Mã khuyến mãi '{code}' đã tồn tại.");

        ApplyFields(promotion, code, request.Title, discountType!, request.DiscountValue,
            request.MaxDiscountAmount, request.MinOrderAmount, request.UsageLimitTotal,
            request.UsageLimitPerUser, request.StartDate, request.EndDate, request.IsOffPeakOnly);
        promotion.IsActive = request.IsActive;
        await uow.SaveChangesAsync();
        return ToResponse(promotion, usedCount);
    }

    public async Task<PromotionResponse> SetActiveAsync(int id, bool isActive)
    {
        var promotion = await uow.Promotions.GetByIdAsync(id)
            ?? throw new NotFoundException("Chương trình khuyến mãi", id);
        promotion.IsActive = isActive;
        await uow.SaveChangesAsync();
        return ToResponse(promotion, await uow.Promotions.CountUsedAsync(id));
    }

    public async Task<PromotionResponse> GetByIdAsync(int id)
    {
        var promotion = await uow.Promotions.GetByIdAsync(id)
            ?? throw new NotFoundException("Chương trình khuyến mãi", id);
        return ToResponse(promotion, await uow.Promotions.CountUsedAsync(id));
    }

    public async Task<IEnumerable<PromotionResponse>> GetAllAsync()
    {
        var promotions = await uow.Promotions.GetAllOrderedAsync();
        var result = new List<PromotionResponse>(promotions.Count);
        foreach (var promotion in promotions)
            result.Add(ToResponse(promotion, await uow.Promotions.CountUsedAsync(promotion.Id)));
        return result;
    }

    public async Task<IEnumerable<PromotionResponse>> GetActiveAsync()
    {
        var now = DateTime.UtcNow;
        return (await uow.Promotions.GetAllOrderedAsync())
            .Where(p => p.IsActive && p.StartDate <= now && p.EndDate >= now &&
                        !VoucherReasons.SystemAssignedPromoCodes.Contains(p.PromoCode))
            .Select(p => ToResponse(p));
    }

    public async Task<PromotionDiscountResponse> ValidateAsync(
        ValidatePromotionRequest request, int userId)
    {
        if (request.OrderAmount <= 0)
            throw new ValidationException(["Giá trị đơn hàng phải lớn hơn 0."]);
        var promotion = await FindUsableCodeAsync(request.PromoCode, userId, DateTime.UtcNow);
        await EnsureUsageAvailableAsync(promotion, userId);
        return CalculateDiscount(promotion, request.OrderAmount, request.IsOffPeak);
    }

    public async Task<IEnumerable<UserVoucherResponse>> GetWalletAsync(int userId)
    {
        await EnsurePublicVouchersAsync(userId);
        return (await uow.Promotions.GetUserVouchersAsync(userId)).Select(ToVoucherResponse);
    }

    /// <summary>
    /// Tự động nhận các chương trình công khai đang hoạt động vào ví của người chơi
    /// (trừ voucher hệ thống tặng qua CRM). Idempotent, chạy khi xem ví hoặc tính voucher áp dụng.
    /// </summary>
    private async Task EnsurePublicVouchersAsync(int userId)
    {
        var now = DateTime.UtcNow;
        var promotions = (await uow.Promotions.GetAllOrderedAsync())
            .Where(p => p.IsActive && p.StartDate <= now && p.EndDate >= now &&
                        !VoucherReasons.SystemAssignedPromoCodes.Contains(p.PromoCode));
        var added = false;
        foreach (var promotion in promotions)
        {
            if (await uow.Promotions.HasVoucherAsync(promotion.Id, userId))
                continue;
            if (promotion.UsageLimitTotal is int limit &&
                await uow.Promotions.CountUsedAsync(promotion.Id) >= limit)
                continue;

            await uow.Promotions.AddVoucherAsync(new UserVoucher
            {
                UserId = userId,
                PromotionId = promotion.Id,
                AssignedReason = VoucherReasons.SelfClaim,
                CreatedAt = now
            });
            added = true;
        }
        if (added)
            await uow.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<EligibleVoucherResponse>> GetEligibleBookingVouchersAsync(
        int bookingId, int userId)
    {
        var booking = await LoadBookingForVoucherAsync(bookingId, userId);
        await EnsurePublicVouchersAsync(userId);
        var now = DateTime.UtcNow;
        var tierDiscount = GetTierDiscount(booking);
        var isOffPeak = IsOffPeak(booking);
        var result = new List<EligibleVoucherResponse>();

        foreach (var voucher in await uow.Promotions.GetUserVouchersAsync(userId))
        {
            if (voucher.Id == booking.UserVoucherId)
            {
                result.Add(new(voucher.Id, voucher.Promotion.PromoCode, voucher.Promotion.Title,
                    Math.Max(0m, booking.DiscountAmount - tierDiscount), booking.FinalAmount,
                    voucher.Promotion.EndDate, IsApplied: true));
                continue;
            }

            var promotion = voucher.Promotion;
            if (voucher.IsUsed || !promotion.IsActive || promotion.StartDate > now || promotion.EndDate < now ||
                booking.TotalAmount < promotion.MinOrderAmount ||
                (promotion.IsOffPeakOnly && !isOffPeak) ||
                !await HasUsageAvailableAsync(promotion, userId))
                continue;

            var discount = CalculateDiscount(promotion, booking.TotalAmount, isOffPeak).DiscountAmount;
            discount = Math.Min(discount, Math.Max(0m, booking.TotalAmount - tierDiscount));
            result.Add(new(voucher.Id, promotion.PromoCode, promotion.Title, discount,
                booking.TotalAmount - tierDiscount - discount, promotion.EndDate));
        }

        return result.OrderByDescending(voucher => voucher.DiscountAmount)
            .ThenBy(voucher => voucher.ExpiresAt)
            .ToArray();
    }

    public async Task<PromotionDiscountResponse?> ApplyBestVoucherAsync(int bookingId, int userId)
    {
        var bestVoucher = (await GetEligibleBookingVouchersAsync(bookingId, userId))
            .FirstOrDefault(voucher => !voucher.IsApplied);
        if (bestVoucher is null)
            return null;

        return await RedeemAsync(new RedeemVoucherRequest(bestVoucher.UserVoucherId, bookingId), userId);
    }

    public async Task<IReadOnlyList<EligibleVoucherResponse>> GetEligibleVouchersForAmountAsync(
        decimal orderAmount, int userId, bool isOffPeak = false)
    {
        if (orderAmount <= 0)
            throw new ValidationException(["Giá trị đơn hàng phải lớn hơn 0."]);

        await EnsurePublicVouchersAsync(userId);
        var now = DateTime.UtcNow;
        var result = new List<EligibleVoucherResponse>();
        foreach (var voucher in await uow.Promotions.GetUserVouchersAsync(userId))
        {
            var promotion = voucher.Promotion;
            if (voucher.IsUsed || !promotion.IsActive || promotion.StartDate > now || promotion.EndDate < now ||
                orderAmount < promotion.MinOrderAmount ||
                (promotion.IsOffPeakOnly && !isOffPeak) ||
                !await HasUsageAvailableAsync(promotion, userId))
                continue;

            var discount = CalculateDiscount(promotion, orderAmount, isOffPeak).DiscountAmount;
            result.Add(new(voucher.Id, promotion.PromoCode, promotion.Title, discount,
                orderAmount - discount, promotion.EndDate));
        }

        return result.OrderByDescending(voucher => voucher.DiscountAmount)
            .ThenBy(voucher => voucher.ExpiresAt)
            .ToArray();
    }

    public async Task<PromotionDiscountResponse?> ApplyBestVoucherToAmountAsync(
        decimal orderAmount, int userId, int? userVoucherId = null, bool isOffPeak = false)
    {
        var eligible = await GetEligibleVouchersForAmountAsync(orderAmount, userId, isOffPeak);
        var selected = userVoucherId is int selectedId
            ? eligible.FirstOrDefault(voucher => voucher.UserVoucherId == selectedId)
                ?? throw new ValidationException(["Voucher đã chọn không hợp lệ hoặc không áp dụng được cho đơn này."])
            : eligible.FirstOrDefault();
        if (selected is null)
            return null;

        var voucher = await uow.Promotions.GetUserVoucherAsync(selected.UserVoucherId, userId)
            ?? throw new NotFoundException("Voucher", selected.UserVoucherId);
        if (voucher.IsUsed)
            throw new ConflictException("Voucher này vừa được sử dụng ở một đơn khác.");
        EnsurePromotionIsActive(voucher.Promotion, DateTime.UtcNow);
        await EnsureUsageAvailableAsync(voucher.Promotion, userId);
        voucher.IsUsed = true;
        voucher.UsedAt = DateTime.UtcNow;
        await uow.SaveChangesAsync();

        return new(voucher.Promotion.PromoCode, selected.DiscountAmount, selected.FinalAmount,
            TotalAmount: orderAmount, UserVoucherId: voucher.Id);
    }

    public async Task<UserVoucherResponse> ClaimAsync(int promotionId, int userId)
    {
        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var promotion = await uow.Promotions.GetByIdAsync(promotionId)
                ?? throw new NotFoundException("Mã khuyến mãi", promotionId);

            EnsurePromotionIsActive(promotion, DateTime.UtcNow);
            if (VoucherReasons.SystemAssignedPromoCodes.Contains(promotion.PromoCode))
                throw new ForbiddenException("Voucher này chỉ được hệ thống tặng tự động, không thể tự nhận.");

            // Không cho nhận lại chương trình đã có voucher.
            if (await uow.Promotions.HasVoucherAsync(promotion.Id, userId))
                throw new ConflictException("Bạn đã nhận voucher của chương trình này rồi.");

            await EnsureUsageAvailableAsync(promotion, userId);

            var voucher = new UserVoucher
            {
                UserId = userId,
                PromotionId = promotion.Id,
                AssignedReason = VoucherReasons.SelfClaim
            };

            await uow.Promotions.AddVoucherAsync(voucher);
            await uow.SaveChangesAsync();
            await uow.CommitTransactionAsync();

            return ToVoucherResponse(voucher, promotion);
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<PromotionDiscountResponse> RedeemAsync(
        RedeemVoucherRequest request, int userId)
    {
        if (request.UserVoucherId <= 0 || request.BookingId <= 0)
            throw new ValidationException(["Voucher hoặc đơn đặt sân không hợp lệ."]);

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var voucher = await uow.Promotions.GetUserVoucherAsync(request.UserVoucherId, userId)
                ?? throw new NotFoundException("Voucher", request.UserVoucherId);
            var booking = await LoadBookingForVoucherAsync(request.BookingId, userId);
            if (voucher.IsUsed && booking.UserVoucherId != voucher.Id)
                throw new ConflictException("Voucher này đã được sử dụng.");

            var result = await ApplyToBookingAsync(booking, voucher, voucher.Promotion, userId);
            await uow.CommitTransactionAsync();
            return result;
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task<PromotionDiscountResponse> ApplyCodeAsync(ApplyPromoCodeRequest request, int userId)
    {
        if (request.BookingId <= 0)
            throw new ValidationException(["Đơn đặt sân không hợp lệ."]);

        await uow.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var now = DateTime.UtcNow;
            var promotion = await FindUsableCodeAsync(request.PromoCode, userId, now);
            var booking = await LoadBookingForVoucherAsync(request.BookingId, userId);
            if (booking.UserVoucher?.Promotion.PromoCode == promotion.PromoCode)
                throw new ConflictException("Đơn đặt sân đang áp dụng mã giảm giá này rồi.");

            // Ưu tiên dùng voucher chưa dùng sẵn có trong ví; nếu không có thì tạo voucher từ mã nhập tay.
            var voucher = await uow.Promotions.GetUnusedVoucherAsync(promotion.Id, userId);
            if (voucher is null)
            {
                voucher = new UserVoucher
                {
                    UserId = userId,
                    PromotionId = promotion.Id,
                    Promotion = promotion,
                    AssignedReason = VoucherReasons.PromoCode
                };
                await uow.Promotions.AddVoucherAsync(voucher);
            }

            var result = await ApplyToBookingAsync(booking, voucher, promotion, userId);
            await uow.CommitTransactionAsync();
            return result;
        }
        catch
        {
            await uow.RollbackTransactionAsync();
            throw;
        }
    }

    /// <summary>
    /// FinalAmount = TotalAmount − chiết khấu hạng (đã áp khi giữ chỗ) − giảm giá voucher.
    /// Voucher tính trên giá niêm yết, không vượt quá phần còn lại sau chiết khấu hạng.
    /// </summary>
    private async Task<PromotionDiscountResponse> ApplyToBookingAsync(
        Booking booking, UserVoucher voucher, Promotion promotion, int userId)
    {
        if (booking.UserVoucherId == voucher.Id)
        {
            var currentTierDiscount = GetTierDiscount(booking);
            return new(promotion.PromoCode,
                Math.Max(0m, booking.DiscountAmount - currentTierDiscount),
                booking.FinalAmount, currentTierDiscount, booking.TotalAmount, voucher.Id);
        }

        var now = DateTime.UtcNow;
        EnsurePromotionIsActive(promotion, now);
        await EnsureUsageAvailableAsync(promotion, userId);

        var tierDiscount = GetTierDiscount(booking);
        if (booking.UserVoucherId is not null)
            await uow.Promotions.ReleaseVoucherForBookingAsync(booking);

        var voucherDiscount = CalculateDiscount(promotion, booking.TotalAmount, IsOffPeak(booking)).DiscountAmount;
        voucherDiscount = Math.Min(voucherDiscount, Math.Max(0m, booking.TotalAmount - tierDiscount));

        booking.TierDiscountAmount = tierDiscount;
        booking.DiscountAmount = tierDiscount + voucherDiscount;
        booking.FinalAmount = booking.TotalAmount - booking.DiscountAmount;
        booking.UserVoucher = voucher;
        voucher.IsUsed = true;
        voucher.UsedAt = now;
        await uow.SaveChangesAsync();

        return new PromotionDiscountResponse(
            promotion.PromoCode,
            voucherDiscount,
            booking.FinalAmount,
            tierDiscount,
            booking.TotalAmount,
            voucher.Id);
    }

    private async Task<Booking> LoadBookingForVoucherAsync(int bookingId, int userId)
    {
        var booking = await uow.Bookings.GetForVoucherAsync(bookingId)
            ?? throw new NotFoundException("Đơn đặt sân", bookingId);
        if (booking.UserId != userId)
            throw new ForbiddenException("Đơn đặt sân không thuộc tài khoản của bạn.");
        if (booking.BookingStatus != BookingStatus.Held)
            throw new ConflictException("Mã giảm giá chỉ áp dụng cho đơn đang giữ chỗ chờ thanh toán.");
        if (booking.HoldExpiresAt is null || booking.HoldExpiresAt <= DateTime.UtcNow)
            throw new DomainException("Khung giờ giữ chỗ đã hết hạn.");
        // Số tiền đã gửi sang cổng thanh toán thì không được đổi nữa.
        var latestPayment = await uow.Payments.GetLatestPaymentForBookingAsync(bookingId);
        if (latestPayment?.Status is PaymentStatus.Pending or PaymentStatus.Confirmed)
            throw new ConflictException("Đơn đã tạo giao dịch thanh toán, không thể áp dụng thêm mã giảm giá.");

        return booking;
    }

    private static decimal GetTierDiscount(Booking booking)
    {
        if (booking.TierDiscountAmount is decimal storedTierDiscount)
            return storedTierDiscount;
        if (booking.UserVoucherId is null)
            return booking.DiscountAmount;
        throw new ConflictException("Voucher trên đơn này chưa hỗ trợ đổi; vui lòng tạo đơn mới.");
    }

    private async Task<Promotion> FindUsableCodeAsync(string? promoCode, int userId, DateTime now)
    {
        var code = NormalizeCode(promoCode);
        if (code.Length is < MinCodeLength or > MaxCodeLength)
            throw new ValidationException(["Vui lòng nhập mã giảm giá hợp lệ."]);

        var promotion = await uow.Promotions.FindActiveAsync(code, now)
            ?? throw new ValidationException(["Mã giảm giá không tồn tại hoặc đã hết hạn."]);

        if (VoucherReasons.SystemAssignedPromoCodes.Contains(promotion.PromoCode) &&
            await uow.Promotions.GetUnusedVoucherAsync(promotion.Id, userId) is null)
            throw new ValidationException(["Mã này chỉ dùng được khi có voucher tương ứng trong ví của bạn."]);

        return promotion;
    }

    private static bool IsOffPeak(Booking booking)
        => booking.Details.Count > 0 && booking.Details.All(detail =>
            detail.TimeSlot.StartTime >= OffPeakStart &&
            detail.TimeSlot.EndTime <= OffPeakEnd);

    private static PromotionDiscountResponse CalculateDiscount(
        Promotion promotion, decimal orderAmount, bool isOffPeak)
    {
        if (orderAmount < promotion.MinOrderAmount)
            throw new ValidationException([$"Đơn hàng chưa đạt giá trị tối thiểu {promotion.MinOrderAmount:N0}đ để dùng mã này."]);
        if (promotion.IsOffPeakOnly && !isOffPeak)
            throw new ValidationException(["Mã chỉ áp dụng cho ca chơi trong khung giờ thấp điểm (08:00–16:00)."]);

        var discount = promotion.DiscountType.Equals(PercentageType, StringComparison.OrdinalIgnoreCase)
            ? orderAmount * promotion.DiscountValue / 100
            : promotion.DiscountValue;
        if (promotion.MaxDiscountAmount.HasValue)
            discount = Math.Min(discount, promotion.MaxDiscountAmount.Value);
        discount = Math.Min(discount, orderAmount);
        discount = decimal.Round(discount, 0, MidpointRounding.AwayFromZero);
        return new(promotion.PromoCode, discount, orderAmount - discount);
    }

    private async Task EnsureUsageAvailableAsync(Promotion promotion, int userId)
    {
        var userUses = await uow.Promotions.CountUsedByUserAsync(promotion.Id, userId);
        if (userUses >= promotion.UsageLimitPerUser)
            throw new ConflictException("Bạn đã sử dụng hết lượt ưu đãi cho chương trình này.");

        if (promotion.UsageLimitTotal is int limit &&
            await uow.Promotions.CountUsedAsync(promotion.Id) >= limit)
            throw new ConflictException("Chương trình đã hết lượt sử dụng.");
    }

    private async Task<bool> HasUsageAvailableAsync(Promotion promotion, int userId)
    {
        if (await uow.Promotions.CountUsedByUserAsync(promotion.Id, userId) >= promotion.UsageLimitPerUser)
            return false;
        return promotion.UsageLimitTotal is not int limit ||
               await uow.Promotions.CountUsedAsync(promotion.Id) < limit;
    }

    private static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    private static string? NormalizeDiscountType(string? discountType)
        => discountType?.Trim() switch
        {
            var value when string.Equals(value, PercentageType, StringComparison.OrdinalIgnoreCase) => PercentageType,
            var value when string.Equals(value, FixedAmountType, StringComparison.OrdinalIgnoreCase) => FixedAmountType,
            _ => null
        };

    private static List<string> ValidateFields(
        string code,
        string? title,
        string? discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        decimal minOrderAmount,
        int? usageLimitTotal,
        int usageLimitPerUser,
        DateTime startDate,
        DateTime endDate)
    {
        var errors = new List<string>();
        if (code.Length is < MinCodeLength or > MaxCodeLength ||
            !code.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-'))
            errors.Add($"Mã khuyến mãi gồm {MinCodeLength}–{MaxCodeLength} ký tự chữ không dấu, số, '_' hoặc '-'.");

        var trimmedTitle = title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length is 0 or > MaxTitleLength)
            errors.Add($"Tiêu đề không được để trống và tối đa {MaxTitleLength} ký tự.");

        if (discountType is null)
            errors.Add("Hình thức giảm chỉ được là Percentage (theo %) hoặc FixedAmount (số tiền cố định).");
        else if (discountValue <= 0)
            errors.Add("Mức giảm phải lớn hơn 0.");
        else if (discountType == PercentageType && discountValue > 100)
            errors.Add("Phần trăm giảm không được vượt quá 100.");
        else if (discountType == FixedAmountType && discountValue > MaxMoney)
            errors.Add("Số tiền giảm quá lớn.");

        if (maxDiscountAmount is <= 0 || maxDiscountAmount > MaxMoney)
            errors.Add("Mức giảm tối đa phải lớn hơn 0 (hoặc để trống nếu không giới hạn).");
        if (minOrderAmount < 0 || minOrderAmount > MaxMoney)
            errors.Add("Giá trị đơn tối thiểu không được âm.");
        if (usageLimitPerUser is < 1 or > MaxUsagePerUser)
            errors.Add($"Số lượt dùng mỗi người phải từ 1 đến {MaxUsagePerUser}.");
        if (usageLimitTotal is < 1)
            errors.Add("Giới hạn tổng lượt dùng phải từ 1 trở lên (hoặc để trống nếu không giới hạn).");
        if (startDate >= endDate)
            errors.Add("Thời gian bắt đầu phải trước thời gian kết thúc.");

        return errors;
    }

    private static void ApplyFields(
        Promotion promotion,
        string code,
        string title,
        string discountType,
        decimal discountValue,
        decimal? maxDiscountAmount,
        decimal minOrderAmount,
        int? usageLimitTotal,
        int usageLimitPerUser,
        DateTime startDate,
        DateTime endDate,
        bool isOffPeakOnly)
    {
        promotion.PromoCode = code;
        promotion.Title = title.Trim();
        promotion.DiscountType = discountType;
        promotion.DiscountValue = discountValue;
        // Giảm tối đa chỉ có ý nghĩa với giảm theo %.
        promotion.MaxDiscountAmount = discountType == PercentageType ? maxDiscountAmount : null;
        promotion.MinOrderAmount = minOrderAmount;
        promotion.UsageLimitTotal = usageLimitTotal;
        promotion.UsageLimitPerUser = usageLimitPerUser;
        promotion.StartDate = startDate;
        promotion.EndDate = endDate;
        promotion.IsOffPeakOnly = isOffPeakOnly;
    }

    private static void EnsurePromotionIsActive(Promotion promotion, DateTime now)
    {
        if (!promotion.IsActive || promotion.StartDate > now || promotion.EndDate < now)
            throw new ConflictException("Chương trình khuyến mãi chưa bắt đầu hoặc đã hết hạn.");
    }

    private static PromotionResponse ToResponse(Promotion promotion, int usedCount = 0)
        => new(promotion.Id, promotion.PromoCode, promotion.Title, promotion.DiscountType,
            promotion.DiscountValue, promotion.MaxDiscountAmount, promotion.MinOrderAmount,
            promotion.UsageLimitTotal, promotion.UsageLimitPerUser,
            promotion.StartDate, promotion.EndDate, promotion.IsOffPeakOnly, promotion.IsActive,
            usedCount);

    private static UserVoucherResponse ToVoucherResponse(UserVoucher voucher)
        => ToVoucherResponse(voucher, voucher.Promotion);

    private static UserVoucherResponse ToVoucherResponse(UserVoucher voucher, Promotion promotion)
        => new(voucher.Id, promotion.Id, promotion.PromoCode, promotion.Title,
            promotion.DiscountType, promotion.DiscountValue, promotion.MaxDiscountAmount,
            promotion.MinOrderAmount, promotion.EndDate, voucher.IsUsed, voucher.UsedAt);
}
