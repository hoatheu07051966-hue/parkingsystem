using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>
/// [Mở rộng TV2 – Strategy thanh toán] Quẹt thẻ ngân hàng (ATM/Visa/Master) qua máy POS tại cổng.
/// Thêm lớp này + 1 dòng đăng ký DI trong Program.cs; GateService, PaymentMethodResolver và CSDL không đổi.
/// </summary>
public sealed class BankCardPayment : IPaymentMethod
{
    public string MethodCode => "BankCard";
    public string DisplayName => "Thẻ ngân hàng (POS)";
    public bool AllowedForLostCard => true; // chủ xe mất thẻ gửi xe vẫn quẹt thẻ ngân hàng được

    public Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (amount < 0)
            throw new ParkingDomainException("Số tiền thanh toán không hợp lệ.");
        if (amount > 0 && string.IsNullOrWhiteSpace(refCode))
            throw new ParkingDomainException(
                "Thanh toán thẻ ngân hàng cần nhập mã chuẩn chi in trên hóa đơn POS vào ô \"Mã tham chiếu\".");
        return Payment.CreateCompleted(session.SessionId, MethodCode, amount, at, refCode?.Trim());
    }
}
