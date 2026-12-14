using Parking.Domain.Patterns;

namespace Parking.Infrastructure.Logging;

/// <summary>
/// [Mở rộng TV1 – Observer] Ghi nhật ký biến động chỗ trống ra tệp .log.
/// Bật bằng 1 dòng notifier.Subscribe(new CapacityLogFileObserver(...)) trong Program.cs — 0 dòng sửa ở GateService.
/// </summary>
public sealed class CapacityLogFileObserver : ICapacityObserver
{
    private readonly string _logPath;
    private readonly object _sync = new();

    public CapacityLogFileObserver(string logPath)
    {
        if (string.IsNullOrWhiteSpace(logPath))
            throw new ArgumentException("Đường dẫn tệp log không được rỗng.", nameof(logPath));
        _logPath = logPath;
        var dir = Path.GetDirectoryName(Path.GetFullPath(_logPath));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    public void OnCapacityChanged(CapacityChangedEventArgs args)
    {
        string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{args.LotId}\t{args.VehicleType}\t" +
                      $"{args.OccupiedCount}/{args.Capacity}\tcòn trống {args.AvailableSlots}";
        lock (_sync)
        {
            File.AppendAllText(_logPath, line + Environment.NewLine);
        }
    }
}
