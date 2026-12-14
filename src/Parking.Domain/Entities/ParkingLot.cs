using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Bãi xe vật lý (C7, D8, D3) — hợp thành (◆) các ParkingZone.</summary>
public class ParkingLot
{
    private readonly List<ParkingZone> _zones = new();

    public string LotId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Location { get; private set; } = null!;
    public LotStatus Status { get; private set; }
    public IReadOnlyList<ParkingZone> Zones => _zones.AsReadOnly();

    private ParkingLot() { } // EF Core

    /// <param name="zones">Các phân khu ban đầu (mỗi loại xe tối đa 1 phân khu, cùng LotId).</param>
    public ParkingLot(string lotId, string name, string location,
        IEnumerable<ParkingZone>? zones = null, LotStatus status = LotStatus.Operational)
    {
        if (string.IsNullOrWhiteSpace(lotId)) throw new ParkingDomainException("Mã bãi xe không được rỗng.");
        if (string.IsNullOrWhiteSpace(name)) throw new ParkingDomainException("Tên bãi xe không được rỗng.");
        LotId = lotId.Trim();
        Name = name.Trim();
        Location = location?.Trim() ?? string.Empty;
        Status = status;

        foreach (var zone in zones ?? Enumerable.Empty<ParkingZone>())
        {
            if (!string.Equals(zone.LotId, LotId, StringComparison.Ordinal))
                throw new ParkingDomainException($"Phân khu {zone.ZoneId} không thuộc bãi {LotId}.");
            if (_zones.Any(z => z.AllowedType == zone.AllowedType))
                throw new ParkingDomainException($"Bãi {LotId} đã có phân khu cho loại xe {zone.AllowedType}.");
            _zones.Add(zone);
        }
    }

    /// <summary>BR03: chỉ nhận xe khi bãi Operational và phân khu còn chỗ.</summary>
    public ParkingZone AdmitVehicle(VehicleType t)
    {
        if (Status != LotStatus.Operational)
            throw new LotFullException($"Bãi {Name} đang {Status}, không nhận xe mới.");

        var zone = FindZone(t);
        zone.Occupy(); // ném LotFullException nếu đầy
        return zone;
    }

    public ParkingZone ReleaseVehicle(VehicleType t)
    {
        var zone = FindZone(t);
        zone.Release();
        return zone;
    }

    public int GetAvailableSlots(VehicleType t)
    {
        var zone = _zones.FirstOrDefault(z => z.AllowedType == t);
        return zone is null ? 0 : zone.Capacity - zone.OccupiedCount;
    }

    private ParkingZone FindZone(VehicleType t)
        => _zones.FirstOrDefault(z => z.AllowedType == t)
           ?? throw new ParkingDomainException($"Bãi {Name} không có phân khu cho loại xe {t}.");
}


/// <summary>Phân khu đỗ theo loại xe; luôn bảo toàn 0 &lt;= OccupiedCount &lt;= Capacity.</summary>
public class ParkingZone
{
    public string ZoneId { get; private set; } = null!;
    public string LotId { get; private set; } = null!;
    public VehicleType AllowedType { get; private set; }
    public int Capacity { get; private set; }
    public int OccupiedCount { get; private set; }

    private ParkingZone() { } // EF Core

    public ParkingZone(string zoneId, string lotId, VehicleType allowedType, int capacity, int occupiedCount = 0)
    {
        if (string.IsNullOrWhiteSpace(zoneId)) throw new ParkingDomainException("Mã phân khu không được rỗng.");
        if (string.IsNullOrWhiteSpace(lotId)) throw new ParkingDomainException("Mã bãi không được rỗng.");
        if (capacity <= 0) throw new ParkingDomainException("Sức chứa phân khu phải lớn hơn 0.");
        if (occupiedCount < 0 || occupiedCount > capacity)
            throw new ParkingDomainException("Số xe đang đỗ phải nằm trong [0, Capacity].");

        ZoneId = zoneId.Trim();
        LotId = lotId.Trim();
        AllowedType = allowedType;
        Capacity = capacity;
        OccupiedCount = occupiedCount;
    }

    public bool HasSpace() => OccupiedCount < Capacity;

    public void Occupy()
    {
        if (!HasSpace())
            throw new LotFullException($"Phân khu {ZoneId} ({AllowedType}) đã đầy {OccupiedCount}/{Capacity}.");
        OccupiedCount++;
    }

    public void Release()
    {
        if (OccupiedCount <= 0)
            throw new ParkingDomainException($"Phân khu {ZoneId} không còn xe để xuất.");
        OccupiedCount--;
    }
}
