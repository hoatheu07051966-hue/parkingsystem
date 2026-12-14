using System.ComponentModel.DataAnnotations.Schema;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Patterns;

namespace Parking.Domain.Entities;

/// <summary>Lượt gửi xe từ lúc vào đến lúc xuất bãi — hợp thành (◆) các ViolationRecord.</summary>
public sealed class ParkingSession
{
    private readonly List<ViolationRecord> _violations = new();

    public string SessionId { get; private set; } = null!;
    public string LotId { get; private set; } = null!;
    public string ZoneId { get; private set; } = null!;
    public string CardId { get; private set; } = null!;
    public ParkingCard Card { get; private set; } = null!;
    public VehicleType VehicleType { get; private set; }
    public string? LicensePlate { get; private set; }
    public DateTime CheckInTime { get; private set; }
    public DateTime? CheckOutTime { get; private set; }
    public string CheckInImageUrl { get; private set; } = null!;
    public string? CheckOutImageUrl { get; private set; }
    public string StaffInId { get; private set; } = null!;
    public Employee StaffIn { get; private set; } = null!;
    public string? StaffOutId { get; private set; }
    public Employee? StaffOut { get; private set; }
    public long ParkingFee { get; private set; }
    public long TotalFine { get; private set; }
    public SessionStatus Status { get; private set; }
    public string? Note { get; private set; }
    public IReadOnlyList<ViolationRecord> Violations => _violations.AsReadOnly();

    /// <summary>Đối tượng đa hình tái tạo qua Simple Factory (không lưu CSDL).</summary>
    [NotMapped]
    public Vehicle Vehicle => VehicleFactory.Create(VehicleType, LicensePlate);

    private ParkingSession() { } // EF Core

    public static ParkingSession Start(string sessionId, ParkingZone zone, ParkingCard card,
        Vehicle vehicle, string checkInImageUrl, string staffInId, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) throw new ParkingDomainException("Mã lượt gửi không được rỗng.");
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(vehicle);
        if (zone.AllowedType != vehicle.Type)
            throw new ParkingDomainException($"Phân khu {zone.ZoneId} không nhận loại xe {vehicle.Type}.");
        if (string.IsNullOrWhiteSpace(checkInImageUrl))
            throw new ParkingDomainException("Thiếu ảnh chụp phương tiện lúc vào.");
        if (string.IsNullOrWhiteSpace(staffInId))
            throw new ParkingDomainException("Thiếu mã nhân viên trực cổng vào.");

        return new ParkingSession
        {
            SessionId = sessionId,
            LotId = zone.LotId,
            ZoneId = zone.ZoneId,
            CardId = card.CardId,
            Card = card,
            VehicleType = vehicle.Type,
            LicensePlate = vehicle.LicensePlate,
            CheckInTime = now,
            CheckInImageUrl = checkInImageUrl.Trim(),
            StaffInId = staffInId,
            Status = SessionStatus.Active
        };
    }

    public ViolationRecord AddViolation(ViolationType t, DateTime at, string? note = null)
    {
        ArgumentNullException.ThrowIfNull(t);
        EnsureActive();
        var rec = new ViolationRecord(SessionId, t.ViolationTypeId, at, t.FineAmount, note);
        _violations.Add(rec);
        TotalFine += t.FineAmount;
        return rec;
    }

    /// <summary>Phạt qua đêm = nights × FineAmount (BR05).</summary>
    public ViolationRecord AddOvernightViolation(ViolationType t, int nights, DateTime at)
    {
        ArgumentNullException.ThrowIfNull(t);
        EnsureActive();
        if (nights <= 0)
            throw new ParkingDomainException("Số đêm gửi xe phải lớn hơn 0.");

        long fine = t.FineAmount * nights;
        var rec = new ViolationRecord(SessionId, t.ViolationTypeId, at, fine,
            $"Gửi xe qua {nights} đêm");
        _violations.Add(rec);
        TotalFine += fine;
        return rec;
    }

    public void Complete(DateTime outTime, string staffOutId, long fee,
        string? imgUrl = null, string? note = null)
    {
        if (Status != SessionStatus.Active)
            throw new ParkingDomainException("Lượt gửi đã được đóng trước đó.");
        if (outTime < CheckInTime)
            throw new ParkingDomainException("Thời gian ra không được nhỏ hơn thời gian vào.");
        if (fee < 0)
            throw new ParkingDomainException("Phí gửi xe không được âm.");
        if (string.IsNullOrWhiteSpace(staffOutId))
            throw new ParkingDomainException("Thiếu mã nhân viên chốt lượt ra.");

        CheckOutTime = outTime;
        StaffOutId = staffOutId;
        ParkingFee = fee;
        CheckOutImageUrl = string.IsNullOrWhiteSpace(imgUrl) ? null : imgUrl.Trim();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Status = SessionStatus.Completed;
        foreach (var v in _violations) v.MarkResolved();
    }

    public void CompleteLostCard(DateTime outTime, string staffOutId, long fee,
        string? imgUrl = null, string? note = null)
    {
        Complete(outTime, staffOutId, fee, imgUrl, note);
        Status = SessionStatus.LostCardCompleted;
    }

    public long GetTotalDue() => ParkingFee + TotalFine;

    private void EnsureActive()
    {
        if (Status != SessionStatus.Active)
            throw new ParkingDomainException("Chỉ ghi nhận vi phạm cho lượt gửi đang hoạt động.");
    }
}
