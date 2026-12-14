using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>Strategy thanh toán (TV2). BR06 dùng AllowedForLostCard thay vì kiểm kiểu cụ thể.</summary>
public interface IPaymentMethod
{
    string MethodCode { get; }
    string DisplayName { get; }
    bool AllowedForLostCard { get; }
    Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null);
}

/// <summary>Bộ chọn phương thức thanh toán đăng ký qua DI (thêm phương thức mới không sửa GateService).</summary>
public interface IPaymentMethodResolver
{
    IPaymentMethod Resolve(string methodCode);
    IReadOnlyList<IPaymentMethod> GetAll();
}

public sealed class PaymentMethodResolver : IPaymentMethodResolver
{
    private readonly Dictionary<string, IPaymentMethod> _methods;

    public PaymentMethodResolver(IEnumerable<IPaymentMethod> methods)
        => _methods = methods.ToDictionary(m => m.MethodCode, StringComparer.OrdinalIgnoreCase);

    public IPaymentMethod Resolve(string methodCode)
        => !string.IsNullOrWhiteSpace(methodCode) && _methods.TryGetValue(methodCode.Trim(), out var method)
            ? method
            : throw new ParkingDomainException($"Phương thức thanh toán không hợp lệ: {methodCode}");

    public IReadOnlyList<IPaymentMethod> GetAll() => _methods.Values.ToList();
}

/// <summary>Thu tiền mặt tại cổng.</summary>
public sealed class CashPayment : IPaymentMethod
{
    public string MethodCode => "Cash";
    public string DisplayName => "Tiền mặt";
    public bool AllowedForLostCard => true;

    public Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (amount < 0)
            throw new ParkingDomainException("Số tiền thanh toán không hợp lệ.");
        return Payment.CreateCompleted(session.SessionId, MethodCode, amount, at, refCode);
    }
}

/// <summary>Trừ ví thẻ định danh — không dùng được khi mất thẻ.</summary>
public sealed class CardBalancePayment : IPaymentMethod
{
    public string MethodCode => "CardBalance";
    public string DisplayName => "Trừ ví thẻ định danh";
    public bool AllowedForLostCard => false;

    public Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (amount < 0)
            throw new ParkingDomainException("Số tiền thanh toán không hợp lệ.");
        if (session.Card is not MemberCard memberCard || !memberCard.SupportsAutoDebit)
            throw new ParkingDomainException("Thẻ hiện tại không hỗ trợ thanh toán trừ ví.");

        memberCard.EnsureUsable(); // BR07: kiểm tra cả khi tổng phí bằng 0
        WalletTransaction? debitTx = amount > 0
            ? memberCard.Deduct(amount, session.SessionId, at)
            : null;

        return Payment.CreateCompleted(session.SessionId, MethodCode, amount, at, debitTx?.TransactionId);
    }
}

/// <summary>Chuyển khoản qua mã QR tại cổng.</summary>
public sealed class QrTransferPayment : IPaymentMethod
{
    public string MethodCode => "QrTransfer";
    public string DisplayName => "Chuyển khoản QR";
    public bool AllowedForLostCard => true;

    public Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (amount < 0)
            throw new ParkingDomainException("Số tiền thanh toán không hợp lệ.");
        return Payment.CreateCompleted(session.SessionId, MethodCode, amount, at, refCode);
    }
}
