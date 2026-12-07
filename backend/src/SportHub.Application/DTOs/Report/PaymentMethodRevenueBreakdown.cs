namespace SportHub.Application.DTOs.Report;

/// <summary>Tiền đã thu (giao dịch Confirmed) theo phương thức thanh toán cho các đơn/vé/đội trong kỳ báo cáo.</summary>
public record PaymentMethodRevenueBreakdown(
    string MethodCode,
    string MethodName,
    decimal Amount,
    int TransactionCount
);
