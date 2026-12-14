using System.Diagnostics;
using Parking.Domain.Enums;

namespace Parking.Domain.Patterns;

/// <summary>Dữ liệu sự kiện biến động chỗ trống của một phân khu.</summary>
public sealed record CapacityChangedEventArgs(
    string LotId,
    VehicleType VehicleType,
    int Capacity,
    int OccupiedCount)
{
    public int AvailableSlots => Capacity - OccupiedCount;
    public double OccupancyRate => Capacity > 0 ? (double)OccupiedCount / Capacity : 0.0;
}

/// <summary>Observer (TV1) — chủ thể phát thông báo.</summary>
public interface ICapacityNotifier
{
    void Subscribe(ICapacityObserver obs);
    void Unsubscribe(ICapacityObserver obs);
    void Notify(CapacityChangedEventArgs args);
}

/// <summary>Observer (TV1) — bên nhận thông báo.</summary>
public interface ICapacityObserver
{
    void OnCapacityChanged(CapacityChangedEventArgs args);
}

/// <summary>Kết tập (o──) danh sách ICapacityObserver; lỗi của 1 observer không chặn observer khác.</summary>
public sealed class CapacityNotifier : ICapacityNotifier
{
    private readonly List<ICapacityObserver> _observers = new();
    private readonly object _sync = new();

    public void Subscribe(ICapacityObserver obs)
    {
        ArgumentNullException.ThrowIfNull(obs);
        lock (_sync)
        {
            if (!_observers.Contains(obs))
                _observers.Add(obs);
        }
    }

    public void Unsubscribe(ICapacityObserver obs)
    {
        lock (_sync)
        {
            _observers.Remove(obs);
        }
    }

    public void Notify(CapacityChangedEventArgs args)
    {
        List<ICapacityObserver> snapshot;
        lock (_sync)
        {
            snapshot = _observers.ToList();
        }

        foreach (var obs in snapshot)
        {
            try { obs.OnCapacityChanged(args); }
            catch (Exception ex) { Trace.WriteLine($"Observer {obs.GetType().Name} lỗi: {ex.Message}"); }
        }
    }
}
