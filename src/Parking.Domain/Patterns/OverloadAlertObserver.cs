namespace Parking.Domain.Patterns;

/// <summary>
/// Cảnh báo quá tải: không gọi MessageBox mà lưu vào LastWarning (tách UI, kiểm thử được ở TC05).
/// </summary>
public sealed class OverloadAlertObserver : ICapacityObserver
{
    private readonly double _threshold;
    public string? LastWarning { get; private set; }

    public OverloadAlertObserver(double threshold = 0.90)
    {
        if (threshold <= 0.0 || threshold > 1.0)
            throw new ArgumentOutOfRangeException(nameof(threshold), "Ngưỡng cảnh báo phải thuộc (0, 1].");
        _threshold = threshold;
    }

    public void OnCapacityChanged(CapacityChangedEventArgs args)
    {
        LastWarning = args.OccupancyRate >= _threshold
            ? $"Cảnh báo quá tải bãi {args.LotId} ({args.VehicleType}): {args.OccupiedCount}/{args.Capacity} ({args.OccupancyRate:P0})."
            : null;
    }
}
