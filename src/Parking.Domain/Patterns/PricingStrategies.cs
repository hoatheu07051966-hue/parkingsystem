using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>Strategy tính phí (TV2).</summary>
public interface IPricingStrategy
{
    long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules);
}

/// <summary>
/// BR08: cộng đơn giá của mọi khung giờ [StartTime, EndTime) giao với khoảng gửi trên từng ngày hiệu lực.
/// Vào và ra cùng ngày nằm trọn ngoài khung giờ thì thu đơn giá thấp nhất trong ngày.
/// </summary>
public sealed class TimeSlotPricingStrategy : IPricingStrategy
{
    public long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rules);
        if (outTime < session.CheckInTime)
            throw new ParkingDomainException("Thời gian ra không được nhỏ hơn thời gian vào.");

        long total = 0L;
        var currentDate = DateOnly.FromDateTime(session.CheckInTime);
        var endDate = DateOnly.FromDateTime(outTime);

        while (currentDate <= endDate)
        {
            var dayFloor = currentDate.ToDateTime(TimeOnly.MinValue);
            var dayCeil = currentDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var dayStart = session.CheckInTime > dayFloor ? session.CheckInTime : dayFloor;
            var dayEnd = outTime < dayCeil ? outTime : dayCeil;

            var activeDayRules = rules
                .Where(r => r.VehicleType == session.VehicleType && r.IsEffectiveAt(currentDate))
                .OrderBy(r => r.StartTime)
                .ToList();

            if (activeDayRules.Count == 0)
                throw new ParkingDomainException(
                    $"Chưa cấu hình biểu phí cho loại xe {session.VehicleType} ngày {currentDate:dd/MM/yyyy}.");

            foreach (var rule in activeDayRules)
            {
                var slotStart = currentDate.ToDateTime(rule.StartTime);
                var slotEnd = currentDate.ToDateTime(rule.EndTime);

                bool overlaps = dayStart < slotEnd && dayEnd > slotStart;
                bool instantInsideSlot = dayStart == dayEnd && rule.ContainsTime(TimeOnly.FromDateTime(dayStart));
                if (overlaps || instantInsideSlot)
                    total += rule.UnitPrice;
            }

            currentDate = currentDate.AddDays(1);
        }

        // Vào và ra cùng ngày nằm trọn ngoài khung giờ ([22:00, 24:00) hoặc [00:00, 06:00)): thu đơn giá thấp nhất
        if (total == 0L && session.CheckInTime.Date == outTime.Date)
        {
            var checkInDate = DateOnly.FromDateTime(session.CheckInTime);
            total = rules
                .Where(r => r.VehicleType == session.VehicleType && r.IsEffectiveAt(checkInDate))
                .Min(r => r.UnitPrice);
        }

        return total;
    }
}

/// <summary>Decorator (TV2): kết tập (o──) một IPricingStrategy bên trong và ủy quyền cho nó.</summary>
public abstract class PricingStrategyDecorator : IPricingStrategy
{
    protected readonly IPricingStrategy _inner;

    protected PricingStrategyDecorator(IPricingStrategy inner)
        => _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public virtual long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules)
        => _inner.CalculateFee(session, outTime, rules);
}

/// <summary>Ưu đãi cho cán bộ/giảng viên: chỉ giảm trên ParkingFee, không giảm tiền phạt.</summary>
public sealed class StaffDiscountDecorator : PricingStrategyDecorator
{
    private readonly double _discountRate;

    public StaffDiscountDecorator(IPricingStrategy inner, double discountRate = 0.2) : base(inner)
    {
        if (discountRate < 0.0 || discountRate > 1.0)
            throw new ArgumentOutOfRangeException(nameof(discountRate), "Tỷ lệ giảm giá phải nằm trong đoạn [0, 1].");
        _discountRate = discountRate;
    }

    public override long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules)
    {
        long baseFee = base.CalculateFee(session, outTime, rules);
        return session.Card is MemberCard { Owner: UniversityStaff }
            ? (long)Math.Round(baseFee * (1.0 - _discountRate), 0, MidpointRounding.AwayFromZero)
            : baseFee;
    }
}
