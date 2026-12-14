using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>[Mở rộng TV2 – Strategy thanh toán] Ví điện tử MoMo/ZaloPay.</summary>
public sealed class EWalletPayment : IPaymentMethod
{
    public string MethodCode => "EWallet";
    public string DisplayName => "Ví điện tử (MoMo/ZaloPay)";
    public bool AllowedForLostCard => true;

    public Payment Pay(ParkingSession session, long amount, DateTime at, string? refCode = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (amount < 0)
            throw new ParkingDomainException("Số tiền thanh toán không hợp lệ.");
        if (amount > 0 && string.IsNullOrWhiteSpace(refCode))
            throw new ParkingDomainException("Thanh toán ví điện tử bắt buộc có mã giao dịch.");
        return Payment.CreateCompleted(session.SessionId, MethodCode, amount, at, refCode);
    }
}
