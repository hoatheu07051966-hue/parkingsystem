using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Biên bản vi phạm cụ thể trong một lượt gửi; FineApplied cố định tại thời điểm lập.</summary>
public class ViolationRecord
{
    public int RecordId { get; private set; }
    public string SessionId { get; private set; } = null!;
    public string ViolationTypeId { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }
    public long FineApplied { get; private set; }
    public ViolationStatus Status { get; private set; }
    public string? Note { get; private set; }

    private ViolationRecord() { } // EF Core

    public ViolationRecord(string sessionId, string violationTypeId, DateTime occurredAt,
        long fineApplied, string? note = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId)) throw new ParkingDomainException("Biên bản thiếu mã lượt gửi.");
        if (string.IsNullOrWhiteSpace(violationTypeId)) throw new ParkingDomainException("Biên bản thiếu loại vi phạm.");
        if (fineApplied < 0) throw new ParkingDomainException("Tiền phạt không được âm.");

        SessionId = sessionId;
        ViolationTypeId = violationTypeId;
        OccurredAt = occurredAt;
        FineApplied = fineApplied;
        Status = ViolationStatus.Unpaid;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    public void MarkResolved() => Status = ViolationStatus.Resolved;
}
