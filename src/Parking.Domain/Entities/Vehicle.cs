using System.Text.RegularExpressions;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Entities;

/// <summary>Lớp cơ sở phương tiện (không ánh xạ thành bảng; tái tạo qua VehicleFactory).</summary>
public abstract class Vehicle
{
    public string? LicensePlate { get; protected set; }
    public abstract VehicleType Type { get; }
    public abstract bool RequiresLicensePlate { get; }

    protected Vehicle(string? licensePlate)
    {
        LicensePlate = Normalize(licensePlate);
    }

    /// <summary>BR01: phương tiện bắt buộc biển số thì biển số không được rỗng.</summary>
    public virtual void Validate()
    {
        if (RequiresLicensePlate && string.IsNullOrWhiteSpace(LicensePlate))
            throw new ParkingDomainException($"Phương tiện loại {Type} bắt buộc nhập biển số.");
    }

    private static readonly Regex SeriesAndNumber = new(@"^(\d{2}[A-Z][A-Z0-9])(\d{4,5})$", RegexOptions.Compiled);

    /// <summary>
    /// Chuẩn hóa biển số về một dạng duy nhất để so khớp (BR02, BR05): bỏ khoảng trắng, gạch, chấm; viết hoa;
    /// nếu có dạng "seri + số" thì đặt một gạch giữa. Ví dụ "29b1 12345", "29B1-123.45" → "29B1-12345".
    /// Chuỗi rỗng coi như null.
    /// </summary>
    protected static string? Normalize(string? plate) => NormalizePlate(plate);

    public static string? NormalizePlate(string? plate)
    {
        if (string.IsNullOrWhiteSpace(plate))
            return null;
        string compact = new string(plate.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (compact.Length == 0)
            return null;
        var m = SeriesAndNumber.Match(compact);
        return m.Success ? $"{m.Groups[1].Value}-{m.Groups[2].Value}" : compact;
    }
}

/// <summary>Xe đạp: không bắt buộc biển số.</summary>
public sealed class Bicycle : Vehicle
{
    public override VehicleType Type => VehicleType.Bicycle;
    public override bool RequiresLicensePlate => false;

    public Bicycle() : base(null) { }
}

/// <summary>Xe máy (gồm cả xe máy điện theo luật VN): bắt buộc biển số hợp lệ.</summary>
public sealed class Motorbike : Vehicle
{
    // Ví dụ hợp lệ: 29B1-12345, 30E1-555.88, 29H167890
    private static readonly Regex PlatePattern =
        new(@"^\d{2}[A-Z][A-Z0-9]{0,2}-?(\d{4,5}|\d{3}\.\d{2})$", RegexOptions.Compiled);

    public override VehicleType Type => VehicleType.Motorbike;
    public override bool RequiresLicensePlate => true;

    public Motorbike(string plate) : base(plate) { }

    public override void Validate()
    {
        base.Validate();
        if (!PlatePattern.IsMatch(LicensePlate!))
            throw new ParkingDomainException($"Biển số xe máy không hợp lệ: {LicensePlate}");
    }
}

/// <summary>Xe đạp điện: không bắt buộc biển số, áp dụng khung giá riêng.</summary>
public sealed class ElectricBike : Vehicle
{
    public override VehicleType Type => VehicleType.ElectricBike;
    public override bool RequiresLicensePlate => false;

    public ElectricBike(string? plate) : base(plate) { }
}
