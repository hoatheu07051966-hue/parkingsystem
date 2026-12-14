using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;

namespace Parking.Domain.Patterns;

/// <summary>
/// Simple Factory (phương thức tạo tĩnh — TV1): điểm khởi tạo duy nhất cho lớp con Vehicle,
/// luôn gọi Validate() trước khi trả đối tượng (BR01).
/// Mở rộng loại xe mới: thêm giá trị enum + 1 lớp con + 1 nhánh switch tại đây.
/// </summary>
public static class VehicleFactory
{
    public static Vehicle Create(VehicleType type, string? plate)
    {
        Vehicle vehicle = type switch
        {
            VehicleType.Bicycle => new Bicycle(),
            VehicleType.Motorbike => new Motorbike(plate ?? string.Empty),
            VehicleType.ElectricBike => new ElectricBike(plate),
            _ => throw new ParkingDomainException($"Loại phương tiện không được hỗ trợ: {type}")
        };
        vehicle.Validate();
        return vehicle;
    }
}
