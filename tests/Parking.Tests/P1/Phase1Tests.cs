using Moq;
using Parking.Application.ManagementServices;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Patterns;
using Parking.Domain.Repositories;
using Parking.Infrastructure.Logging;

namespace Parking.Tests.P1;

/// <summary>TC01–TC10 — Phân hệ 1 (TV1), đúng bảng 5.3 của báo cáo.</summary>
public class Phase1Tests
{
    private static readonly DateTime Now = new(2026, 5, 10, 9, 0, 0);

    private static CheckInRequest MotorbikeIn(string cardId, string plate = "29B1-12345")
        => new(cardId, "B01", VehicleType.Motorbike, plate, "images/in/test.jpg");

    // TC01 — VehicleFactory & Motorbike.Validate (BR01)
    [Fact]
    public void TC01_VehicleFactory_MotorbikeEmptyPlateThrows_BicycleWithoutPlateValid()
    {
        Assert.Throws<ParkingDomainException>(() => VehicleFactory.Create(VehicleType.Motorbike, ""));
        Assert.Throws<ParkingDomainException>(() => VehicleFactory.Create(VehicleType.Motorbike, null));
        Assert.Throws<ParkingDomainException>(() => VehicleFactory.Create(VehicleType.Motorbike, "ABC"));

        var bicycle = VehicleFactory.Create(VehicleType.Bicycle, null);
        Assert.IsType<Bicycle>(bicycle);
        Assert.False(bicycle.RequiresLicensePlate);
        Assert.Null(bicycle.LicensePlate);

        Assert.IsType<ElectricBike>(VehicleFactory.Create(VehicleType.ElectricBike, null)); // biển số tùy chọn
        var motorbike = VehicleFactory.Create(VehicleType.Motorbike, " 29b1-12345 ");
        Assert.IsType<Motorbike>(motorbike);
        Assert.Equal("29B1-12345", motorbike.LicensePlate); // đã chuẩn hóa

        // Cùng một biển số nhập theo nhiều cách phải chuẩn hóa về một dạng (để BR02/BR05 so khớp đúng)
        Assert.Equal("29B1-12345", VehicleFactory.Create(VehicleType.Motorbike, "29b1 12345").LicensePlate);
        Assert.Equal("29B1-12345", VehicleFactory.Create(VehicleType.Motorbike, "29B112345").LicensePlate);
        Assert.Equal("30E1-55588", VehicleFactory.Create(VehicleType.Motorbike, "30E1-555.88").LicensePlate);
    }

    // TC02 — GateService.CheckInAsync thành công
    [Fact]
    public async Task TC02_CheckIn_Valid_CreatesSession_IncrementsOccupied_Notifies()
    {
        var f = new GateFixture(Now);
        var zone = TestData.MotorbikeZone(capacity: 600, occupied: 1);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(zone));
        f.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_01")).ReturnsAsync(new GuestCard("T_LUOT_01"));
        var observer = new RecordingObserver();
        f.Notifier.Subscribe(observer);

        var session = await f.Create().CheckInAsync(MotorbikeIn("T_LUOT_01"));

        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.Equal("B01", session.LotId);
        Assert.Equal("Z_B01_MB", session.ZoneId);
        Assert.Equal("29B1-12345", session.LicensePlate);
        Assert.Equal(Now, session.CheckInTime);       // lấy từ TimeProvider
        Assert.Equal("NV02", session.StaffInId);      // lấy từ ICurrentUser
        Assert.Equal(2, zone.OccupiedCount);

        f.Sessions.Verify(s => s.AddAsync(session), Times.Once);
        f.Uow.Verify(u => u.CommitAsync(), Times.Once);
        f.Uow.Verify(u => u.RollbackAsync(), Times.Never);
        var evt = Assert.Single(observer.Events);
        Assert.Equal(598, evt.AvailableSlots);
    }

    // TC03 — trùng thẻ hoặc trùng biển số đang gửi (BR02)
    [Fact]
    public async Task TC03_CheckIn_CardOrPlateAlreadyActive_RollsBackAndThrows()
    {
        // (a) Thẻ đang có lượt Active
        var f1 = new GateFixture(Now);
        f1.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_01")).ReturnsAsync(new GuestCard("T_LUOT_01"));
        f1.Sessions.Setup(s => s.HasActiveSessionByCardAsync("T_LUOT_01")).ReturnsAsync(true);

        await Assert.ThrowsAsync<ParkingDomainException>(() => f1.Create().CheckInAsync(MotorbikeIn("T_LUOT_01")));
        f1.Uow.Verify(u => u.RollbackAsync(), Times.Once);
        f1.Uow.Verify(u => u.CommitAsync(), Times.Never);
        f1.Sessions.Verify(s => s.AddAsync(It.IsAny<ParkingSession>()), Times.Never);

        // (b) Biển số đang gửi (so sánh sau khi chuẩn hóa)
        var f2 = new GateFixture(Now);
        f2.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_02")).ReturnsAsync(new GuestCard("T_LUOT_02"));
        f2.Sessions.Setup(s => s.HasActiveSessionByPlateAsync("29B1-12345")).ReturnsAsync(true);

        var ex = await Assert.ThrowsAsync<ParkingDomainException>(() =>
            f2.Create().CheckInAsync(MotorbikeIn("T_LUOT_02", "29b1 -12345")));
        Assert.Contains("29B1-12345", ex.Message);
        f2.Uow.Verify(u => u.RollbackAsync(), Times.Once);
        f2.Sessions.Verify(s => s.AddAsync(It.IsAny<ParkingSession>()), Times.Never);
    }

    // TC04 — ParkingLot.AdmitVehicle khi phân khu đầy (BR03)
    [Fact]
    public async Task TC04_AdmitVehicle_ZoneFull_ThrowsLotFull_NoSessionOpened()
    {
        var fullZone = TestData.MotorbikeZone(capacity: 1, occupied: 1);
        var lot = TestData.LotB01(fullZone);

        Assert.Throws<LotFullException>(() => lot.AdmitVehicle(VehicleType.Motorbike));
        Assert.Equal(1, fullZone.OccupiedCount);
        Assert.Equal(0, lot.GetAvailableSlots(VehicleType.Motorbike));

        // Bãi tạm dừng cũng không nhận xe
        var paused = new ParkingLot("B09", "Bãi tạm dừng", "Khu thử", new[]
        {
            new ParkingZone("Z_B09_MB", "B09", VehicleType.Motorbike, 10)
        }, LotStatus.Paused);
        Assert.Throws<LotFullException>(() => paused.AdmitVehicle(VehicleType.Motorbike));

        // Qua GateService: không mở phiên, có Rollback
        var f = new GateFixture(Now);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(lot);
        f.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_09")).ReturnsAsync(new GuestCard("T_LUOT_09"));
        var observer = new RecordingObserver();
        f.Notifier.Subscribe(observer);

        await Assert.ThrowsAsync<LotFullException>(() => f.Create().CheckInAsync(MotorbikeIn("T_LUOT_09", "29B1-11111")));
        f.Sessions.Verify(s => s.AddAsync(It.IsAny<ParkingSession>()), Times.Never);
        f.Uow.Verify(u => u.RollbackAsync(), Times.Once);
        Assert.Empty(observer.Events);
    }

    // TC05 — OverloadAlertObserver sau CheckInAsync đạt 90% (BR04)
    [Fact]
    public async Task TC05_OverloadAlert_ReachesNinetyPercentAfterCheckIn_SetsLastWarning()
    {
        var f = new GateFixture(Now);
        var zone = TestData.MotorbikeZone(capacity: 10, occupied: 8);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(zone));
        f.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_01")).ReturnsAsync(new GuestCard("T_LUOT_01"));
        var alert = new OverloadAlertObserver(0.90);
        f.Notifier.Subscribe(alert);
        Assert.Null(alert.LastWarning);

        await f.Create().CheckInAsync(MotorbikeIn("T_LUOT_01"));

        Assert.Equal(9, zone.OccupiedCount);           // 9/10 = 90%
        Assert.NotNull(alert.LastWarning);
        Assert.Contains("B01", alert.LastWarning);
        Assert.Contains("9/10", alert.LastWarning);

        // Dưới ngưỡng thì xóa cảnh báo; ngưỡng ngoài (0, 1] bị từ chối
        alert.OnCapacityChanged(new CapacityChangedEventArgs("B01", VehicleType.Motorbike, 10, 5));
        Assert.Null(alert.LastWarning);
        Assert.Throws<ArgumentOutOfRangeException>(() => new OverloadAlertObserver(1.5));
    }

    // TC06 — CapacityLogFileObserver (mở rộng OCP của TV1)
    [Fact]
    public async Task TC06_CapacityLogFileObserver_WritesOneLinePerCheckInAndCheckOut()
    {
        string logPath = Path.Combine(Path.GetTempPath(), $"parking_capacity_{Guid.NewGuid():N}.log");
        try
        {
            var f = new GateFixture(Now);
            var zone = TestData.MotorbikeZone(capacity: 600, occupied: 0);
            f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(zone));
            f.CardOps.Setup(c => c.GetUsableCardAsync("T_LUOT_01")).ReturnsAsync(new GuestCard("T_LUOT_01"));

            ParkingSession? created = null;
            f.Sessions.Setup(s => s.AddAsync(It.IsAny<ParkingSession>()))
                      .Callback<ParkingSession>(s => created = s)
                      .Returns(Task.CompletedTask);
            f.Sessions.Setup(s => s.GetActiveByCardWithOwnerAsync("T_LUOT_01")).ReturnsAsync(() => created);

            f.Notifier.Subscribe(new CapacityLogFileObserver(logPath)); // chỉ thêm 1 dòng Subscribe
            var gate = f.Create();

            await gate.CheckInAsync(MotorbikeIn("T_LUOT_01"));
            await gate.CheckOutAsync(new CheckOutRequest("T_LUOT_01", "B01", "29B1-12345", "Cash"));

            var lines = File.ReadAllLines(logPath);
            Assert.Equal(2, lines.Length);
            Assert.Contains("B01", lines[0]);
            Assert.Contains("1/600", lines[0]);
            Assert.Contains("0/600", lines[1]);
        }
        finally
        {
            if (File.Exists(logPath)) File.Delete(logPath);
        }
    }

    // TC07 — Xuất xe sang ngày hôm sau → vi phạm Overnight (BR05)
    [Fact]
    public async Task TC07_CheckOut_NextDays_AddsOvernightViolation_ToTotalFine()
    {
        // Vào 08/05 10:00, ra 10/05 09:00 → 2 đêm
        var f = new GateFixture(Now);
        var session = TestData.MotorbikeSession(new GuestCard("T_LUOT_01"), new DateTime(2026, 5, 8, 10, 0, 0));
        var zone = TestData.MotorbikeZone(600, 1);
        f.Sessions.Setup(s => s.GetActiveByCardWithOwnerAsync("T_LUOT_01")).ReturnsAsync(session);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(zone));

        var payment = await f.Create().CheckOutAsync(new CheckOutRequest("T_LUOT_01", "B01", "29B1-12345", "Cash"));

        var overnight = Assert.Single(session.Violations);
        Assert.Equal("VP02", overnight.ViolationTypeId);
        Assert.Equal(2 * 50_000, overnight.FineApplied);
        Assert.Equal(100_000, session.TotalFine);
        // Phí: 08/05 (2.000 + 4.000) + 09/05 (2.000 + 4.000) + 10/05 00:00–09:00 (2.000) = 14.000đ
        Assert.Equal(14_000, session.ParkingFee);
        Assert.Equal(114_000, payment.Amount);
        Assert.Equal(ViolationStatus.Resolved, overnight.Status);
        Assert.Equal(SessionStatus.Completed, session.Status);
        f.Uow.Verify(u => u.CommitAsync(), Times.Once);
        f.Sessions.Verify(s => s.AddPaymentAsync(payment), Times.Once);
    }

    // TC08 — Sai lệch biển số → PlateMismatch, thanh toán, ReleaseVehicle
    [Fact]
    public async Task TC08_CheckOut_PlateMismatch_RecordsViolation_ReleasesSlot()
    {
        var checkIn = new DateTime(2026, 5, 10, 8, 0, 0);

        // Chưa xác nhận ngoại lệ → từ chối, không lập biên bản
        var f1 = new GateFixture(Now);
        var s1 = TestData.MotorbikeSession(new GuestCard("T_LUOT_03"), checkIn);
        f1.Sessions.Setup(s => s.GetActiveByCardWithOwnerAsync("T_LUOT_03")).ReturnsAsync(s1);
        await Assert.ThrowsAsync<ParkingDomainException>(() => f1.Create().CheckOutAsync(
            new CheckOutRequest("T_LUOT_03", "B01", "29B1-99999", "Cash")));
        Assert.Empty(s1.Violations);
        f1.Uow.Verify(u => u.RollbackAsync(), Times.Once);

        // Nhân viên xác nhận kèm lý do → lập PlateMismatch 50.000đ, giải phóng chỗ
        var f2 = new GateFixture(Now);
        var s2 = TestData.MotorbikeSession(new GuestCard("T_LUOT_04"), checkIn);
        var zone = TestData.MotorbikeZone(10, 1);
        f2.Sessions.Setup(s => s.GetActiveByCardWithOwnerAsync("T_LUOT_04")).ReturnsAsync(s2);
        f2.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(zone));

        var payment = await f2.Create().CheckOutAsync(new CheckOutRequest(
            "T_LUOT_04", "B01", "29B1-99999", "Cash",
            ConfirmPlateMismatch: true, MismatchReason: "Đã kiểm tra cà vẹt xe"));

        var rec = Assert.Single(s2.Violations);
        Assert.Equal("VP03", rec.ViolationTypeId);
        Assert.Equal(50_000, rec.FineApplied);
        Assert.Equal(2_000, s2.ParkingFee);            // 08:00 → 09:00 khung Ban ngày
        Assert.Equal(52_000, payment.Amount);
        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal(0, zone.OccupiedCount);           // ReleaseVehicle giảm 1
        f2.Uow.Verify(u => u.CommitAsync(), Times.Once);
    }

    // TC09 — Mất thẻ, trả tiền mặt (BR06)
    [Fact]
    public async Task TC09_LostCard_Cash_MarksLost_AddsLostCardViolation_Completes()
    {
        var f = new GateFixture(Now);
        var guest = new GuestCard("T_LUOT_05");
        var session = TestData.MotorbikeSession(guest, new DateTime(2026, 5, 9, 20, 0, 0)); // qua 1 đêm
        f.Sessions.Setup(s => s.GetActiveByIdWithOwnerAsync("S_TEST_MB")).ReturnsAsync(session);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(TestData.MotorbikeZone(600, 1)));
        f.RealCardOps = new CardService(new Mock<ICardRepository>().Object, f.User.Object, f.Time, f.Uow.Object);

        var payment = await f.Create().CheckOutLostCardAsync(
            new LostCardRequest("S_TEST_MB", "B01", "Cash", "Đã xác minh cà vẹt, CCCD chủ xe"));

        Assert.Equal(CardStatus.Lost, guest.Status);    // MarkCardLost()
        Assert.Contains(session.Violations, v => v.ViolationTypeId == "VP01" && v.FineApplied == 100_000);
        Assert.Contains(session.Violations, v => v.ViolationTypeId == "VP02" && v.FineApplied == 50_000);
        Assert.Equal(150_000, session.TotalFine);
        Assert.Equal(6_000, session.ParkingFee);         // 09/05 18–22h: 4.000 + 10/05 06–09h: 2.000
        Assert.Equal(156_000, payment.Amount);
        Assert.Equal("Cash", payment.MethodCode);
        Assert.Equal(SessionStatus.LostCardCompleted, session.Status);
        f.Uow.Verify(u => u.CommitAsync(), Times.Once);

        // MarkCardLost lũy đẳng: thẻ đã Lost không ném lỗi
        new CardService(new Mock<ICardRepository>().Object, f.User.Object, f.Time, f.Uow.Object).MarkCardLost(guest);
        Assert.Equal(CardStatus.Lost, guest.Status);
    }

    // TC10 — Mất thẻ nhưng chọn trừ ví (BR06)
    [Fact]
    public async Task TC10_LostCard_CardBalance_RejectedAndRolledBack()
    {
        var f = new GateFixture(Now);
        var member = new MemberCard("T_SV_01", TestData.NewStudent());
        member.TopUp(500_000, TopUpChannel.Cash, null, null, Now.AddDays(-5));
        var session = TestData.MotorbikeSession(member, new DateTime(2026, 5, 10, 7, 0, 0));
        f.Sessions.Setup(s => s.GetActiveByIdWithOwnerAsync("S_TEST_MB")).ReturnsAsync(session);

        var ex = await Assert.ThrowsAsync<ParkingDomainException>(() => f.Create().CheckOutLostCardAsync(
            new LostCardRequest("S_TEST_MB", "B01", "CardBalance", "Khách báo mất thẻ")));

        Assert.Contains("không áp dụng", ex.Message);
        Assert.False(new CardBalancePayment().AllowedForLostCard);
        Assert.Equal(CardStatus.Active, member.Status);   // chưa bị đánh dấu mất
        Assert.Equal(500_000, member.Balance);            // không bị trừ ví
        Assert.Empty(session.Violations);
        f.Uow.Verify(u => u.RollbackAsync(), Times.Once);
        f.Uow.Verify(u => u.CommitAsync(), Times.Never);
        f.Sessions.Verify(s => s.AddPaymentAsync(It.IsAny<Payment>()), Times.Never);
    }
}
