using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>[Mở rộng TV2 – Decorator] Giảm giá cho sinh viên, bọc chồng lên StaffDiscountDecorator.</summary>
public sealed class StudentDiscountDecorator : PricingStrategyDecorator
{
    private readonly double _discountRate;

    public StudentDiscountDecorator(IPricingStrategy inner, double discountRate = 0.1) : base(inner)
    {
        if (discountRate < 0.0 || discountRate > 1.0)
            throw new ArgumentOutOfRangeException(nameof(discountRate), "Tỷ lệ giảm giá phải nằm trong đoạn [0, 1].");
        _discountRate = discountRate;
    }

    public override long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules)
    {
        long baseFee = base.CalculateFee(session, outTime, rules);
        return session.Card is MemberCard { Owner: Student }
            ? (long)Math.Round(baseFee * (1.0 - _discountRate), 0, MidpointRounding.AwayFromZero)
            : baseFee;
    }
}
