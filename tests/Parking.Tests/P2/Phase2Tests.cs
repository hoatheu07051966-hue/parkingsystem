using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Parking.Application.ManagementServices;
using Parking.Application.ServiceContracts;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Exceptions;
using Parking.Domain.Patterns;
using Parking.Domain.Repositories;
using Parking.Infrastructure.Persistence;

namespace Parking.Tests.P2;

/// <summary>TC11–TC20 — Phân hệ 2 (TV2), đúng bảng 5.3 của báo cáo.</summary>
public class Phase2Tests
{
    private static readonly DateTime May10 = new(2026, 5, 10, 0, 0, 0);
    private readonly TimeSlotPricingStrategy _pricing = new();

    private static ParkingSession GuestSession(DateTime checkIn)
        => TestData.MotorbikeSession(new GuestCard("T_LUOT_01"), checkIn);

    private static FakeTimeProvider Clock(DateTime now)
    {
        var t = new FakeTimeProvider(new DateTimeOffset(now, TimeSpan.Zero));
        t.SetLocalTimeZone(TimeZoneInfo.Utc);
        return t;
    }

    // TC11 — TimeSlotPricingStrategy cộng dồn theo từng khung giờ hiệu lực (BR08)
    [Fact]
    public void TC11_TimeSlot_AcrossTwoSlots_SumsEachEffectiveRule()
    {
        var rules = TestData.MotorbikeRules();

        Assert.Equal(6_000, _pricing.CalculateFee(GuestSession(May10.AddHours(16)), May10.AddHours(20), rules)); // 2.000 + 4.000
        Assert.Equal(2_000, _pricing.CalculateFee(GuestSession(May10.AddHours(16)), May10.AddHours(18), rules)); // ra đúng 18:00
        Assert.Equal(4_000, _pricing.CalculateFee(GuestSession(May10.AddHours(18)), May10.AddHours(19), rules)); // vào đúng 18:00
        Assert.Equal(2_000, _pricing.CalculateFee(GuestSession(May10.AddHours(4)), May10.AddHours(5.5), rules)); // khoảng trống đêm

        // Đổi biểu phí qua ngày: Ban ngày 2.000đ (đến 10/05) → 3.000đ (từ 11/05)
        var changed = new List<PricingRule>
        {
            new("PR_MB_DAY_V1", "Ban ngày", VehicleType.Motorbike, new TimeOnly(6, 0), new TimeOnly(18, 0), 2_000,
                TestData.PolicyStart, new DateOnly(2026, 5, 10)),
            new("PR_MB_DAY_V2", "Ban ngày", VehicleType.Motorbike, new TimeOnly(6, 0), new TimeOnly(18, 0), 3_000,
                new DateOnly(2026, 5, 11)),
            new("PR_MB_EVE", "Buổi tối", VehicleType.Motorbike, new TimeOnly(18, 0), new TimeOnly(22, 0), 4_000,
                TestData.PolicyStart)
        };
        // 10/05 10:00 → 11/05 10:00 = (2.000 + 4.000) + 3.000
        Assert.Equal(9_000, _pricing.CalculateFee(GuestSession(May10.AddHours(10)), May10.AddDays(1).AddHours(10), changed));

        Assert.Throws<ParkingDomainException>(() =>
            _pricing.CalculateFee(GuestSession(May10.AddHours(10)), May10.AddHours(9), rules));
    }

    // TC12 — WeekendFlatPricingStrategy (mở rộng OCP của TV2)
    [Fact]
    public void TC12_WeekendFlat_ReturnsFlatRatePerWeekendDay()
    {
        var rules = TestData.MotorbikeRules();
        var weekend = new WeekendFlatPricingStrategy(3_000);
        var saturday = new DateTime(2026, 5, 9, 0, 0, 0);  // Thứ Bảy
        var friday = new DateTime(2026, 5, 8, 0, 0, 0);    // Thứ Sáu

        Assert.Equal(3_000, weekend.CalculateFee(GuestSession(saturday.AddHours(8)), saturday.AddHours(21), rules));
        Assert.Equal(6_000, weekend.CalculateFee(GuestSession(saturday.AddHours(8)), saturday.AddDays(1).AddHours(10), rules)); // T7 → CN
        // Ngày thường vẫn tính theo khung giờ: 16:00 → 20:00 = 6.000đ
        Assert.Equal(6_000, weekend.CalculateFee(GuestSession(friday.AddHours(16)), friday.AddHours(20), rules));

        // Gửi vắt qua cuối tuần — xét từng ngày, không chỉ ngày vào:
        // Thứ Sáu 16:00 → Chủ nhật 10:00 = T6 (2.000 + 4.000) + T7 3.000 + CN 3.000 = 12.000đ
        Assert.Equal(12_000, weekend.CalculateFee(GuestSession(friday.AddHours(16)), friday.AddDays(2).AddHours(10), rules));
        // Chủ nhật 20:00 → Thứ Hai 08:00 = CN 3.000 + T2 ban ngày 2.000 = 5.000đ
        var sunday = saturday.AddDays(1);
        Assert.Equal(5_000, weekend.CalculateFee(GuestSession(sunday.AddHours(20)), sunday.AddDays(1).AddHours(8), rules));

        // Tương thích ngay với Decorator: cán bộ được giảm 20% trên đồng giá
        var staffSession = TestData.MotorbikeSession(new MemberCard("T_CB_01", TestData.NewStaff()), saturday.AddHours(8));
        Assert.Equal(2_400, new StaffDiscountDecorator(weekend, 0.2).CalculateFee(staffSession, saturday.AddHours(9), rules));

        Assert.Throws<ArgumentOutOfRangeException>(() => new WeekendFlatPricingStrategy(-1));
    }

    // TC13 — StudentDiscountDecorator & StaffDiscountDecorator
    [Fact]
    public void TC13_DiscountDecorators_ApplyRatePerHolderType_FineNotDiscounted()
    {
        var rules = TestData.MotorbikeRules();
        IPricingStrategy chain = new StudentDiscountDecorator(
            new StaffDiscountDecorator(new TimeSlotPricingStrategy(), 0.2), 0.1);
        var checkIn = new DateTime(2026, 5, 8, 8, 0, 0);
        var checkOut = new DateTime(2026, 5, 8, 17, 0, 0);   // khung Ban ngày = 2.000đ

        var staffSession = TestData.MotorbikeSession(new MemberCard("T_CB_01", TestData.NewStaff()), checkIn);
        staffSession.AddViolation(TestData.PlateMismatch(), checkOut, "test");
        Assert.Equal(1_600, chain.CalculateFee(staffSession, checkOut, rules));   // −20%
        Assert.Equal(50_000, staffSession.TotalFine);                               // không giảm tiền phạt

        var studentSession = TestData.MotorbikeSession(new MemberCard("T_SV_01", TestData.NewStudent()), checkIn);
        Assert.Equal(1_800, chain.CalculateFee(studentSession, checkOut, rules));  // −10%

        Assert.Equal(2_000, chain.CalculateFee(GuestSession(checkIn), checkOut, rules)); // khách vãng lai giữ nguyên

        Assert.Throws<ArgumentOutOfRangeException>(() => new StaffDiscountDecorator(new TimeSlotPricingStrategy(), 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StudentDiscountDecorator(new TimeSlotPricingStrategy(), -0.1));
    }

    // TC14 — CardBalancePayment.Pay đủ số dư
    [Fact]
    public void TC14_CardBalancePayment_SufficientBalance_DeductsAndCreatesRecords()
    {
        var card = new MemberCard("T_SV_01", TestData.NewStudent());
        card.TopUp(200_000, TopUpChannel.BankTransfer, "VCB1", null, May10);
        var session = TestData.MotorbikeSession(card, May10.AddHours(8));

        var payment = new CardBalancePayment().Pay(session, 6_000, May10.AddHours(10));

        Assert.Equal(194_000, card.Balance);
        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal("CardBalance", payment.MethodCode);
        Assert.Equal(6_000, payment.Amount);
        var debit = card.Transactions.Last();
        Assert.Equal(TransactionType.ParkingDebit, debit.Type);
        Assert.Equal(6_000, debit.Amount);
        Assert.Equal(194_000, debit.BalanceAfter);
        Assert.Equal(session.SessionId, debit.SessionId);
        Assert.Equal(debit.TransactionId, payment.ReferenceCode);

        // Thẻ khóa bị từ chối kể cả khi số tiền bằng 0 (BR07)
        card.Lock();
        Assert.Throws<InvalidCardException>(() => new CardBalancePayment().Pay(session, 0, May10));
    }

    // TC15 — Thiếu số dư → InsufficientBalanceException, GateService RollbackAsync (BR07)
    [Fact]
    public async Task TC15_CardBalancePayment_InsufficientBalance_Throws_GateServiceRollsBack()
    {
        var card = new MemberCard("T_SV_02", TestData.NewStudent());
        card.TopUp(5_000, TopUpChannel.Cash, null, null, May10);
        var session = TestData.MotorbikeSession(card, May10.AddHours(8));

        var ex = Assert.Throws<InsufficientBalanceException>(() => new CardBalancePayment().Pay(session, 6_000, May10.AddHours(9)));
        Assert.Equal(5_000, ex.Balance);
        Assert.Equal(6_000, ex.Required);
        Assert.Equal(5_000, card.Balance);

        // Qua GateService.CheckOutAsync: 08:00 → 20:00 = 6.000đ > 5.000đ
        var f = new GateFixture(May10.AddHours(20));
        f.Sessions.Setup(s => s.GetActiveByCardWithOwnerAsync("T_SV_02")).ReturnsAsync(session);
        f.Lots.Setup(l => l.GetByIdWithZonesAsync("B01")).ReturnsAsync(TestData.LotB01(TestData.MotorbikeZone(600, 1)));

        await Assert.ThrowsAsync<InsufficientBalanceException>(() => f.Create().CheckOutAsync(
            new CheckOutRequest("T_SV_02", "B01", "29B1-12345", "CardBalance")));
        f.Uow.Verify(u => u.RollbackAsync(), Times.Once);
        f.Uow.Verify(u => u.CommitAsync(), Times.Never);
        Assert.Equal(SessionStatus.Active, session.Status);
        Assert.Equal(5_000, card.Balance);
    }

    // TC16 — PaymentMethodResolver & EWalletPayment (mở rộng OCP)
    [Fact]
    public void TC16_Resolver_WithEWalletRegistered_ResolvesAndPays()
    {
        var resolver = new PaymentMethodResolver(new IPaymentMethod[]
        {
            new CashPayment(), new CardBalancePayment(), new QrTransferPayment(), new EWalletPayment(),
            new BankCardPayment()
        });

        var ewallet = Assert.IsType<EWalletPayment>(resolver.Resolve("EWallet"));
        Assert.True(ewallet.AllowedForLostCard);
        Assert.Equal(5, resolver.GetAll().Count);
        Assert.IsType<QrTransferPayment>(resolver.Resolve("qrtransfer")); // không phân biệt hoa thường

        var session = GuestSession(May10.AddHours(8));
        var payment = ewallet.Pay(session, 6_000, May10.AddHours(10), "MOMO123456");
        Assert.Equal("EWallet", payment.MethodCode);
        Assert.Equal("MOMO123456", payment.ReferenceCode);
        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Throws<ParkingDomainException>(() => ewallet.Pay(session, 6_000, May10, null)); // thiếu mã giao dịch

        // Mở rộng thêm cho phần demo: thẻ ngân hàng qua POS, cùng cơ chế Resolver
        var bankCard = Assert.IsType<BankCardPayment>(resolver.Resolve("BankCard"));
        var posPayment = bankCard.Pay(session, 6_000, May10.AddHours(10), " POS-0012345 ");
        Assert.Equal("BankCard", posPayment.MethodCode);
        Assert.Equal("POS-0012345", posPayment.ReferenceCode);
        Assert.Throws<ParkingDomainException>(() => bankCard.Pay(session, 6_000, May10, "")); // thiếu mã chuẩn chi

        var withoutExtension = new PaymentMethodResolver(new IPaymentMethod[] { new CashPayment() });
        Assert.Throws<ParkingDomainException>(() => withoutExtension.Resolve("EWallet"));
    }

    // TC17 — CardService.TopUpAsync (BR07)
    [Fact]
    public async Task TC17_CardService_TopUp_MemberCardSucceeds_GuestCardRejected()
    {
        var repo = new Mock<ICardRepository>();
        var uow = new Mock<IUnitOfWork>();
        var member = new MemberCard("T_SV_02", TestData.NewStudent());
        repo.Setup(r => r.GetByIdWithTransactionsAsync("T_SV_02")).ReturnsAsync(member);
        repo.Setup(r => r.GetByIdWithTransactionsAsync("T_LUOT_01")).ReturnsAsync(new GuestCard("T_LUOT_01"));
        var svc = new CardService(repo.Object, TestData.User(EmployeeRole.Attendant).Object, Clock(May10.AddHours(9)), uow.Object);

        var cash = await svc.TopUpAsync(new TopUpRequest("T_SV_02", 50_000, TopUpChannel.Cash));
        var bank = await svc.TopUpAsync(new TopUpRequest("T_SV_02", 100_000, TopUpChannel.BankTransfer, "VCB999"));

        Assert.Equal(150_000, member.Balance);
        Assert.Equal(TransactionType.TopUp, cash.Type);
        Assert.Equal(50_000, cash.BalanceAfter);
        Assert.Equal("VCB999", bank.BankReference);
        Assert.Equal(May10.AddHours(9), bank.CreatedAt);
        Assert.Equal(2, member.Transactions.Count);
        uow.Verify(u => u.CommitAsync(), Times.Exactly(2));

        // Chuyển khoản thiếu mã tham chiếu, thẻ vãng lai, thẻ không tồn tại → rollback
        await Assert.ThrowsAsync<ParkingDomainException>(() =>
            svc.TopUpAsync(new TopUpRequest("T_SV_02", 10_000, TopUpChannel.BankTransfer)));
        await Assert.ThrowsAsync<ParkingDomainException>(() =>
            svc.TopUpAsync(new TopUpRequest("T_LUOT_01", 10_000, TopUpChannel.Cash)));
        await Assert.ThrowsAsync<InvalidCardException>(() =>
            svc.TopUpAsync(new TopUpRequest("T_KHONG_CO", 10_000, TopUpChannel.Cash)));
        uow.Verify(u => u.RollbackAsync(), Times.Exactly(3));
        Assert.Equal(150_000, member.Balance);
    }

    // TC18 — CardService.IssueCardAsync (BR10)
    [Fact]
    public async Task TC18_CardService_IssueCard_ManagerSucceeds_AttendantBlocked()
    {
        var time = Clock(May10.AddHours(9));
        var holder = TestData.NewStudent();

        var repoA = new Mock<ICardRepository>();
        var uowA = new Mock<IUnitOfWork>();
        var attendant = new CardService(repoA.Object, TestData.User(EmployeeRole.Attendant).Object, time, uowA.Object);
        await Assert.ThrowsAsync<ParkingDomainException>(() => attendant.IssueCardAsync(new IssueCardDto("T_NEW_01", "CT01")));
        repoA.Verify(r => r.AddCardAsync(It.IsAny<ParkingCard>()), Times.Never);
        uowA.Verify(u => u.BeginTransactionAsync(), Times.Never);

        var repoM = new Mock<ICardRepository>();
        var uowM = new Mock<IUnitOfWork>();
        repoM.Setup(r => r.GetHolderByIdAsync("CT01")).ReturnsAsync(holder);
        var manager = new CardService(repoM.Object, TestData.User(EmployeeRole.Manager).Object, time, uowM.Object);

        var issued = await manager.IssueCardAsync(new IssueCardDto("T_NEW_01", "CT01"));
        var member = Assert.IsType<MemberCard>(issued);
        Assert.Same(holder, member.Owner);
        Assert.Equal(0, member.Balance);
        Assert.Equal(CardStatus.Active, member.Status);
        repoM.Verify(r => r.AddCardAsync(issued), Times.Once);
        uowM.Verify(u => u.CommitAsync(), Times.Once);

        // Trùng mã thẻ hoặc chủ thẻ không tồn tại → từ chối
        repoM.Setup(r => r.ExistsCardAsync("T_DUP")).ReturnsAsync(true);
        await Assert.ThrowsAsync<ParkingDomainException>(() => manager.IssueCardAsync(new IssueCardDto("T_DUP", "CT01")));
        await Assert.ThrowsAsync<ParkingDomainException>(() => manager.IssueCardAsync(new IssueCardDto("T_NEW_02", "CT99")));
    }

    // TC19 — CardService.LockCardAsync / UnlockCardAsync
    [Fact]
    public async Task TC19_CardService_LockThenUnlock_EnsureUsableFollowsStatus()
    {
        var repo = new Mock<ICardRepository>();
        var uow = new Mock<IUnitOfWork>();
        var card = new MemberCard("T_SV_01", TestData.NewStudent());
        repo.Setup(r => r.GetByIdAsync("T_SV_01")).ReturnsAsync(card);
        var time = Clock(May10.AddHours(9));
        var manager = new CardService(repo.Object, TestData.User(EmployeeRole.Manager).Object, time, uow.Object);

        await manager.LockCardAsync("T_SV_01");
        Assert.Equal(CardStatus.Locked, card.Status);
        Assert.Throws<InvalidCardException>(() => card.EnsureUsable());
        await Assert.ThrowsAsync<InvalidCardException>(() => manager.GetUsableCardAsync("T_SV_01")); // bị chặn tại cổng

        await manager.UnlockCardAsync("T_SV_01");
        Assert.Equal(CardStatus.Active, card.Status);
        Assert.Same(card, await manager.GetUsableCardAsync("T_SV_01"));
        uow.Verify(u => u.CommitAsync(), Times.Exactly(2));

        // Nhân viên trực cổng không được khóa thẻ; thẻ đã Lost không mở khóa được
        var attendant = new CardService(repo.Object, TestData.User(EmployeeRole.Attendant).Object, time, uow.Object);
        await Assert.ThrowsAsync<ParkingDomainException>(() => attendant.LockCardAsync("T_SV_01"));
        card.ReportLost();
        await Assert.ThrowsAsync<InvalidCardException>(() => manager.UnlockCardAsync("T_SV_01"));
        Assert.Equal(CardStatus.Lost, card.Status);
    }

    // TC20 — PolicyService & ReportService trên SQLite in-memory với dữ liệu mẫu (BR08, BR10)
    [Fact]
    public async Task TC20_PolicyAndReport_SaveRule_RevenueAndFinesMatchSeed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        using var db = new AppDbContext(options);
        db.Database.EnsureCreated();
        DataSeeder.Seed(db);

        var managerUser = TestData.User(EmployeeRole.Manager).Object;

        // PolicyService: lưu quy tắc mới, từ chối quy tắc chồng lấn, tra mức phạt theo ngày
        var policy = new PolicyService(new SqlitePolicyRepository(db), managerUser);
        await policy.SavePricingRuleAsync(new PricingRule("PR_MB_LATE", "Đêm muộn", VehicleType.Motorbike,
            new TimeOnly(22, 0), new TimeOnly(23, 0), 5_000, new DateOnly(2026, 6, 1)));
        await Assert.ThrowsAsync<ParkingDomainException>(() => policy.SavePricingRuleAsync(new PricingRule(
            "PR_MB_X", "Chồng lấn", VehicleType.Motorbike, new TimeOnly(17, 0), new TimeOnly(19, 0), 3_000, TestData.PolicyStart)));

        Assert.Equal(5_000, db.PricingRules.Single(r => r.RuleId == "PR_MB_LATE").UnitPrice);
        Assert.Equal(3, (await policy.GetPricingRulesInRangeAsync(VehicleType.Motorbike,
            new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30))).Count);
        Assert.Equal(50_000, (await policy.GetViolationTypeByCodeAsync("Overnight", new DateOnly(2026, 5, 10))).FineAmount);

        var attendantPolicy = new PolicyService(new SqlitePolicyRepository(db), TestData.User(EmployeeRole.Attendant).Object);
        await Assert.ThrowsAsync<ParkingDomainException>(() => attendantPolicy.SavePricingRuleAsync(new PricingRule(
            "PR_MB_Y", "Thử", VehicleType.Bicycle, new TimeOnly(22, 0), new TimeOnly(23, 0), 1_000, TestData.PolicyStart)));

        // ReportService: tháng 05/2026
        var repo = new SqliteSessionRepository(db);
        var query = new ReportQuery(new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 31));
        var attendantReport = new ReportService(repo, TestData.User(EmployeeRole.Attendant).Object);
        await Assert.ThrowsAsync<ParkingDomainException>(() => attendantReport.GetRevenueSummaryAsync(query));

        var report = new ReportService(repo, managerUser);
        var revenue = await report.GetRevenueSummaryAsync(query);
        Assert.Equal(164_000, revenue.TotalRevenue);   // 5.400 + 1.600 + 56.000 + 101.000
        Assert.Equal(150_000, revenue.TotalFine);
        Assert.Equal(14_000, revenue.TotalParkingFee);
        Assert.Equal(4, revenue.PaymentCount);
        Assert.Equal(7_000, revenue.ByMethod.Single(m => m.MethodCode == "CardBalance").Amount); // 5.400 (SV) + 1.600 (CB)

        // Dữ liệu mẫu đồng bộ với chuỗi Decorator: T_SV_01 nạp 200.000đ, trừ 5.400đ (giảm 10%) → còn 194.600đ
        var tSv01 = (MemberCard)db.ParkingCards.Single(c => c.CardId == "T_SV_01");
        Assert.Equal(194_600, tSv01.Balance);
        Assert.Equal(5_400, db.ParkingSessions.Single(s => s.SessionId == "S_20260508_001").ParkingFee);
        Assert.Equal(56_000, revenue.ByMethod.Single(m => m.MethodCode == "QrTransfer").Amount);
        Assert.Equal(101_000, revenue.ByMethod.Single(m => m.MethodCode == "Cash").Amount);

        var violations = await report.GetViolationReportAsync(query);
        Assert.Equal(2, violations.TotalRecords);
        Assert.Equal(150_000, violations.TotalFine);
        Assert.Contains(violations.ByType, v => v.Code == "Overnight" && v.TotalFine == 50_000);
        Assert.Contains(violations.ByType, v => v.Code == "LostCard" && v.TotalFine == 100_000);

        var june = await report.GetRevenueSummaryAsync(new ReportQuery(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30)));
        Assert.Equal(0, june.TotalRevenue);
    }
}
