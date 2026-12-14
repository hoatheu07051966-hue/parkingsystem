using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Chứng từ thanh toán lượt gửi (1 – 0..1 với ParkingSession).</summary>
public class Payment
{
    public string PaymentId { get; private set; } = null!;
    public string SessionId { get; private set; } = null!;
    public ParkingSession Session { get; private set; } = null!;
    public string MethodCode { get; private set; } = null!;
    public long Amount { get; private set; }
    public DateTime PaidAt { get; private set; }
    public PaymentStatus Status { get; private set; }
    public string? ReferenceCode { get; private set; }

    private Payment() { } // EF Core

    public static Payment CreateCompleted(string sessId, string method, long amt, DateTime at, string? refCode)
    {
        if (string.IsNullOrWhiteSpace(sessId)) throw new ParkingDomainException("Hóa đơn thiếu mã lượt gửi.");
        if (string.IsNullOrWhiteSpace(method)) throw new ParkingDomainException("Hóa đơn thiếu phương thức thanh toán.");
        if (amt < 0) throw new ParkingDomainException("Số tiền thanh toán không được âm.");

        return new Payment
        {
            PaymentId = $"PAY_{Guid.NewGuid():N}",
            SessionId = sessId,
            MethodCode = method.Trim(),
            Amount = amt,
            PaidAt = at,
            Status = PaymentStatus.Completed,
            ReferenceCode = string.IsNullOrWhiteSpace(refCode) ? null : refCode.Trim()
        };
    }
}
