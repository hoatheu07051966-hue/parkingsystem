using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>[Mở rộng TV2 – Strategy tính phí] Đồng giá theo ngày cuối tuần.</summary>
public sealed class WeekendFlatPricingStrategy : IPricingStrategy
{
    private readonly long _flatRate;
    private readonly TimeSlotPricingStrategy _weekdayStrategy = new();

    public WeekendFlatPricingStrategy(long flatRate)
    {
        if (flatRate < 0)
            throw new ArgumentOutOfRangeException(nameof(flatRate), "Đơn giá đồng giá không được âm.");
        _flatRate = flatRate;
    }

    public long CalculateFee(ParkingSession session, DateTime outTime, IReadOnlyList<PricingRule> rules)
    {
        var checkInDay = session.CheckInTime.DayOfWeek;
        bool isWeekend = checkInDay is DayOfWeek.Saturday or DayOfWeek.Sunday;
        if (!isWeekend)
            return _weekdayStrategy.CalculateFee(session, outTime, rules);

        int days = (outTime.Date - session.CheckInTime.Date).Days + 1;
        return _flatRate * days;
    }
}
