using Parking.Domain.Entities;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>
/// [Mở rộng TV2 – Strategy tính phí] Đồng giá theo ngày cuối tuần.
/// Xét TỪNG NGÀY trong khoảng gửi: ngày Thứ Bảy / Chủ nhật thu đồng giá _flatRate,
/// phần thuộc ngày thường tính theo khung giờ như TimeSlotPricingStrategy.
/// Ví dụ (xe máy, đồng giá 3.000đ): Thứ Sáu 16:00 → Chủ nhật 10:00 = 6.000 + 3.000 + 3.000 = 12.000đ;
/// Chủ nhật 20:00 → Thứ Hai 08:00 = 3.000 + 2.000 = 5.000đ.
/// </summary>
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
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rules);
        if (outTime < session.CheckInTime)
            throw new ParkingDomainException("Thời gian ra không được nhỏ hơn thời gian vào.");

        bool anyWeekendDay = false;
        for (var d = session.CheckInTime.Date; d <= outTime.Date; d = d.AddDays(1))
            anyWeekendDay |= IsWeekend(d);

        // Gửi trọn trong ngày thường: giữ nguyên cách tính khung giờ (kể cả quy tắc đơn giá thấp nhất)
        if (!anyWeekendDay)
            return _weekdayStrategy.CalculateFee(session, outTime, rules);

        long total = 0L;
        for (var day = session.CheckInTime.Date; day <= outTime.Date; day = day.AddDays(1))
        {
            if (IsWeekend(day))
            {
                total += _flatRate;
                continue;
            }

            // Phần của ngày thường: [max(vào, 00:00), min(ra, 23:59:59.9999999)]
            var segStart = session.CheckInTime > day ? session.CheckInTime : day;
            var dayLast = day.AddDays(1).AddTicks(-1);
            var segEnd = outTime < dayLast ? outTime : dayLast;
            total += TimeSlotPricingStrategy.SumSlotFees(session.VehicleType, segStart, segEnd, rules);
        }

        return total;
    }

    private static bool IsWeekend(DateTime day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
}
