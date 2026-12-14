using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Lớp cơ sở quản lý hiệu lực theo ngày cho quy tắc giá và mức phạt.</summary>
public abstract class EffectivePolicy
{
    public DateOnly EffectiveFrom { get; protected set; }
    public DateOnly? EffectiveTo { get; protected set; }

    protected EffectivePolicy() { } // EF Core

    protected EffectivePolicy(DateOnly effectiveFrom, DateOnly? effectiveTo)
    {
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public bool IsEffectiveAt(DateOnly at)
        => at >= EffectiveFrom && (EffectiveTo is null || at <= EffectiveTo.Value);

    /// <summary>Mỗi loại chính sách tự kiểm định dữ liệu của mình (đa hình).</summary>
    public abstract void Validate();

    /// <summary>BR08: EffectiveTo &gt;= EffectiveFrom — lớp con gọi trong Validate().</summary>
    protected void ValidateEffectiveRange()
    {
        if (EffectiveTo is not null && EffectiveTo.Value < EffectiveFrom)
            throw new ParkingDomainException("Ngày kết thúc hiệu lực phải lớn hơn hoặc bằng ngày bắt đầu.");
    }
}

/// <summary>Đơn giá theo loại xe và khung giờ nửa mở [StartTime, EndTime).</summary>
public class PricingRule : EffectivePolicy
{
    public string RuleId { get; private set; } = null!;
    public string SlotName { get; private set; } = null!;
    public VehicleType VehicleType { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public long UnitPrice { get; private set; }

    private PricingRule() { } // EF Core

    public PricingRule(string ruleId, string slotName, VehicleType vehicleType,
        TimeOnly startTime, TimeOnly endTime, long unitPrice,
        DateOnly effectiveFrom, DateOnly? effectiveTo = null)
        : base(effectiveFrom, effectiveTo)
    {
        RuleId = ruleId?.Trim() ?? string.Empty;
        SlotName = slotName?.Trim() ?? string.Empty;
        VehicleType = vehicleType;
        StartTime = startTime;
        EndTime = endTime;
        UnitPrice = unitPrice;
        Validate();
    }

    /// <summary>Khung giờ nửa mở: chứa StartTime, không chứa EndTime.</summary>
    public bool ContainsTime(TimeOnly t) => t >= StartTime && t < EndTime;

    public override void Validate()
    {
        ValidateEffectiveRange();
        if (string.IsNullOrWhiteSpace(RuleId)) throw new ParkingDomainException("Mã quy tắc giá không được rỗng.");
        if (string.IsNullOrWhiteSpace(SlotName)) throw new ParkingDomainException("Tên khung giờ không được rỗng.");
        if (EndTime <= StartTime) throw new ParkingDomainException("Giờ kết thúc phải lớn hơn giờ bắt đầu.");
        if (UnitPrice < 0) throw new ParkingDomainException("Đơn giá không được âm.");
    }
}

/// <summary>Danh mục vi phạm (LostCard, Overnight, PlateMismatch) kèm mức phạt theo giai đoạn.</summary>
public class ViolationType : EffectivePolicy
{
    public const string LostCardCode = "LostCard";
    public const string OvernightCode = "Overnight";
    public const string PlateMismatchCode = "PlateMismatch";

    public string ViolationTypeId { get; private set; } = null!;
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public long FineAmount { get; private set; }

    private ViolationType() { } // EF Core

    public ViolationType(string violationTypeId, string code, string name, long fineAmount,
        DateOnly effectiveFrom, DateOnly? effectiveTo = null)
        : base(effectiveFrom, effectiveTo)
    {
        ViolationTypeId = violationTypeId?.Trim() ?? string.Empty;
        Code = code?.Trim() ?? string.Empty;
        Name = name?.Trim() ?? string.Empty;
        FineAmount = fineAmount;
        Validate();
    }

    public override void Validate()
    {
        ValidateEffectiveRange();
        if (string.IsNullOrWhiteSpace(ViolationTypeId)) throw new ParkingDomainException("Mã dòng vi phạm không được rỗng.");
        if (string.IsNullOrWhiteSpace(Code)) throw new ParkingDomainException("Mã nghiệp vụ vi phạm không được rỗng.");
        if (string.IsNullOrWhiteSpace(Name)) throw new ParkingDomainException("Tên vi phạm không được rỗng.");
        if (FineAmount < 0) throw new ParkingDomainException("Mức phạt không được âm.");
    }
}
