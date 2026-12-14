using Microsoft.Extensions.Time.Testing;
using Moq;
using Parking.Application.GateServices;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Patterns;
using Parking.Domain.Repositories;

namespace Parking.Tests;

/// <summary>Dữ liệu dùng chung khớp mức giá mẫu: Motorbike 2.000/4.000đ, Overnight 50.000đ, LostCard 100.000đ, PlateMismatch 50.000đ.</summary>
internal static class TestData
{
    public static readonly DateOnly PolicyStart = new(2026, 1, 1);

    public static IReadOnlyList<PricingRule> MotorbikeRules() => new List<PricingRule>
    {
        new("PR_MB_DAY", "Ban ngày", VehicleType.Motorbike, new TimeOnly(6, 0), new TimeOnly(18, 0), 2_000, PolicyStart),
        new("PR_MB_EVE", "Buổi tối", VehicleType.Motorbike, new TimeOnly(18, 0), new TimeOnly(22, 0), 4_000, PolicyStart)
    };

    public static IReadOnlyList<PricingRule> BicycleRules() => new List<PricingRule>
    {
        new("PR_BI_DAY", "Ban ngày", VehicleType.Bicycle, new TimeOnly(6, 0), new TimeOnly(18, 0), 1_000, PolicyStart),
        new("PR_BI_EVE", "Buổi tối", VehicleType.Bicycle, new TimeOnly(18, 0), new TimeOnly(22, 0), 2_000, PolicyStart)
    };

    public static ViolationType Overnight() => new("VP02", ViolationType.OvernightCode, "Gửi xe qua đêm", 50_000, PolicyStart);
    public static ViolationType LostCard() => new("VP01", ViolationType.LostCardCode, "Mất thẻ gửi xe", 100_000, PolicyStart);
    public static ViolationType PlateMismatch() => new("VP03", ViolationType.PlateMismatchCode, "Sai lệch biển số", 50_000, PolicyStart);

    public static Student NewStudent() => new("CT01", "20215001", "Phạm Thu Hà", "0987000001",
        "ha.pt@student.edu.vn", "Công nghệ Thông tin");

    public static UniversityStaff NewStaff() => new("CT03", "CB00125", "Lê Hoàng Nam", "0987000003",
        "nam.lh@edu.vn", "Phòng Quản trị Thiết bị");

    public static ParkingZone MotorbikeZone(int capacity = 600, int occupied = 1)
        => new("Z_B01_MB", "B01", VehicleType.Motorbike, capacity, occupied);

    public static ParkingLot LotB01(ParkingZone motorbikeZone)
        => new("B01", "Bãi C7", "Khu nhà C7", new[]
        {
            new ParkingZone("Z_B01_BI", "B01", VehicleType.Bicycle, 200),
            motorbikeZone
        });

    /// <summary>Lượt gửi xe máy đang hoạt động tại B01.</summary>
    public static ParkingSession MotorbikeSession(ParkingCard card, DateTime checkIn, string plate = "29B1-12345")
        => ParkingSession.Start("S_TEST_MB", MotorbikeZone(), card,
            VehicleFactory.Create(VehicleType.Motorbike, plate), "images/in/test.jpg", "NV02", checkIn);

    public static ParkingSession BicycleSession(ParkingCard card, DateTime checkIn)
        => ParkingSession.Start("S_TEST_BI", new ParkingZone("Z_B01_BI", "B01", VehicleType.Bicycle, 200, 1), card,
            VehicleFactory.Create(VehicleType.Bicycle, null), "images/in/test.jpg", "NV02", checkIn);

    public static Mock<ICurrentUser> User(EmployeeRole role)
    {
        var emp = new Employee(role == EmployeeRole.Manager ? "NV01" : "NV02", "Nhân viên test", "0912000009",
            "test@parking.edu.vn", "tester", "PBKDF2$1$AA==$AA==", role);
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(true);
        user.SetupGet(u => u.EmployeeId).Returns(emp.Id);
        user.SetupGet(u => u.FullName).Returns(emp.FullName);
        user.SetupGet(u => u.Role).Returns(role);
        user.Setup(u => u.CanManageCards()).Returns(emp.CanManageCards());
        user.Setup(u => u.CanManagePricing()).Returns(emp.CanManagePricing());
        user.Setup(u => u.CanViewReports()).Returns(emp.CanViewReports());
        return user;
    }
}

/// <summary>Dựng GateService với các phụ thuộc giả lập (Moq + FakeTimeProvider).</summary>
internal sealed class GateFixture
{
    public Mock<ISessionRepository> Sessions { get; } = new();
    public Mock<ILotRepository> Lots { get; } = new();
    public Mock<IGateCardOperations> CardOps { get; } = new();
    public Mock<IPolicyProvider> Policy { get; } = new();
    public Mock<IUnitOfWork> Uow { get; } = new();
    public Mock<ICurrentUser> User { get; } = TestData.User(EmployeeRole.Attendant);
    public CapacityNotifier Notifier { get; } = new();
    public FakeTimeProvider Time { get; }
    public IGateCardOperations? RealCardOps { get; set; }
    public IPricingStrategy Pricing { get; set; } = new TimeSlotPricingStrategy();
    public List<IPaymentMethod> PaymentMethods { get; } = new() { new CashPayment(), new CardBalancePayment(), new QrTransferPayment() };

    public GateFixture(DateTime now)
    {
        Time = new FakeTimeProvider(new DateTimeOffset(now, TimeSpan.Zero));
        Time.SetLocalTimeZone(TimeZoneInfo.Utc);

        Policy.Setup(p => p.GetViolationTypeByCodeAsync(ViolationType.OvernightCode, It.IsAny<DateOnly>()))
              .ReturnsAsync(TestData.Overnight());
        Policy.Setup(p => p.GetViolationTypeByCodeAsync(ViolationType.LostCardCode, It.IsAny<DateOnly>()))
              .ReturnsAsync(TestData.LostCard());
        Policy.Setup(p => p.GetViolationTypeByCodeAsync(ViolationType.PlateMismatchCode, It.IsAny<DateOnly>()))
              .ReturnsAsync(TestData.PlateMismatch());
        Policy.Setup(p => p.GetPricingRulesInRangeAsync(VehicleType.Motorbike, It.IsAny<DateOnly>(), It.IsAny<DateOnly>()))
              .ReturnsAsync(TestData.MotorbikeRules());
        Policy.Setup(p => p.GetPricingRulesInRangeAsync(VehicleType.Bicycle, It.IsAny<DateOnly>(), It.IsAny<DateOnly>()))
              .ReturnsAsync(TestData.BicycleRules());
    }

    public GateService Create() => new(
        Sessions.Object,
        Lots.Object,
        RealCardOps ?? CardOps.Object,
        Policy.Object,
        Pricing,
        new PaymentMethodResolver(PaymentMethods),
        Notifier,
        User.Object,
        Time,
        Uow.Object);
}

/// <summary>Observer ghi lại các sự kiện nhận được (kiểm Notify chỉ chạy sau Commit).</summary>
internal sealed class RecordingObserver : ICapacityObserver
{
    public List<CapacityChangedEventArgs> Events { get; } = new();
    public void OnCapacityChanged(CapacityChangedEventArgs args) => Events.Add(args);
}
