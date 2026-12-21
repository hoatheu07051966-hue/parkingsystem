using System.Reflection;
using Parking.Domain.Entities;
using Parking.Domain.Enums;
using Parking.Domain.Patterns;

namespace Parking.Infrastructure.Persistence;

/// <summary>
/// Nạp bộ dữ liệu mẫu liên thông đủ 11 bảng khi CSDL trống (sqlite_schema_va_efcore.md — Mục 4.3).
/// Tổng doanh thu 164.000đ, tổng phạt 150.000đ (dùng cho TC20); ví T_SV_01 còn 194.600đ.
/// Mọi thực thể được tạo qua phương thức nghiệp vụ của Domain; riêng mã chứng từ cố định
/// (TX_INIT_01, TX_DEB_01...) được gán bằng reflection chỉ trong lớp seed này.
/// </summary>
public static class DataSeeder
{
    private static readonly DateOnly PolicyStart = new(2026, 1, 1);

    public static void Seed(AppDbContext db)
    {
        db.Database.EnsureCreated(); // tạo 11 bảng nếu chưa có
        if (db.ParkingLots.Any())
            return;

        // ---------- Nhân viên (hash PBKDF2 thật: admin/Admin@123, truccong1|2/Gate@123) ----------
        var nv01 = new Employee("NV01", "Trần Minh Quản", "0912000001", "admin@parking.edu.vn", "admin",
            "PBKDF2$100000$SFVTVF9TQUxUX05WMDFfXw==$rHeltkI+BPyCyjkCVWbyvfHI2wkgvklNHl24hDWDMDc=", EmployeeRole.Manager);
        var nv02 = new Employee("NV02", "Phạm Văn Cường", "0912000002", "truccong1@parking.edu.vn", "truccong1",
            "PBKDF2$100000$SFVTVF9TQUxUX05WMDJfXw==$uf7OBq7VbV0zEgKozy+xhod6ZFyRtmYBuhQfJGfco+M=", EmployeeRole.Attendant);
        var nv03 = new Employee("NV03", "Đỗ Thị Thu", "0912000003", "truccong2@parking.edu.vn", "truccong2",
            "PBKDF2$100000$SFVTVF9TQUxUX05WMDNfXw==$zjHduj183Up5lJx/Vod7ZyC2iM8/ekejEGatYoLZxv0=", EmployeeRole.Attendant);
        db.Employees.AddRange(nv01, nv02, nv03);

        // ---------- 3 bãi xe & 9 phân khu ----------
        db.ParkingLots.AddRange(
            new ParkingLot("B01", "Bãi C7", "Khu nhà C7"),
            new ParkingLot("B02", "Bãi D8", "Khu nhà D8"),
            new ParkingLot("B03", "Bãi D3", "Khu nhà D3"));

        var zB01Mb = new ParkingZone("Z_B01_MB", "B01", VehicleType.Motorbike, 600, occupiedCount: 1); // S_20260510_005 đang gửi
        var zB02Eb = new ParkingZone("Z_B02_EB", "B02", VehicleType.ElectricBike, 150);
        var zB03Bi = new ParkingZone("Z_B03_BI", "B03", VehicleType.Bicycle, 100);
        db.ParkingZones.AddRange(
            new ParkingZone("Z_B01_BI", "B01", VehicleType.Bicycle, 200),
            zB01Mb,
            new ParkingZone("Z_B01_EB", "B01", VehicleType.ElectricBike, 200),
            new ParkingZone("Z_B02_BI", "B02", VehicleType.Bicycle, 150),
            new ParkingZone("Z_B02_MB", "B02", VehicleType.Motorbike, 450),
            zB02Eb,
            zB03Bi,
            new ParkingZone("Z_B03_MB", "B03", VehicleType.Motorbike, 300),
            new ParkingZone("Z_B03_EB", "B03", VehicleType.ElectricBike, 100));

        // ---------- 6 quy tắc giá ----------
        var day = (Start: new TimeOnly(6, 0), End: new TimeOnly(18, 0));
        var eve = (Start: new TimeOnly(18, 0), End: new TimeOnly(22, 0));
        var rules = new List<PricingRule>
        {
            new("PR_MB_DAY", "Ban ngày", VehicleType.Motorbike, day.Start, day.End, 2_000, PolicyStart),
            new("PR_MB_EVE", "Buổi tối", VehicleType.Motorbike, eve.Start, eve.End, 4_000, PolicyStart),
            new("PR_BI_DAY", "Ban ngày", VehicleType.Bicycle, day.Start, day.End, 1_000, PolicyStart),
            new("PR_BI_EVE", "Buổi tối", VehicleType.Bicycle, eve.Start, eve.End, 2_000, PolicyStart),
            new("PR_EB_DAY", "Ban ngày", VehicleType.ElectricBike, day.Start, day.End, 2_000, PolicyStart),
            new("PR_EB_EVE", "Buổi tối", VehicleType.ElectricBike, eve.Start, eve.End, 4_000, PolicyStart)
        };
        db.PricingRules.AddRange(rules);

        // ---------- 3 loại vi phạm ----------
        var vp01 = new ViolationType("VP01", ViolationType.LostCardCode, "Mất thẻ gửi xe", 100_000, PolicyStart);
        var vp02 = new ViolationType("VP02", ViolationType.OvernightCode, "Gửi xe qua đêm", 50_000, PolicyStart);
        var vp03 = new ViolationType("VP03", ViolationType.PlateMismatchCode, "Sai lệch biển số tại cổng ra", 50_000, PolicyStart);
        db.ViolationTypes.AddRange(vp01, vp02, vp03);

        // ---------- 3 chủ thẻ & 5 thẻ ----------
        var ct01 = new Student("CT01", "20215001", "Phạm Thu Hà", "0987000001", "ha.pt@student.edu.vn",
            "Công nghệ Thông tin", new DateOnly(2003, 4, 12));
        var ct02 = new Student("CT02", "20216002", "Hà Đức Quân", "0987000002", "quan.hd@student.edu.vn",
            "Điện - Điện tử", new DateOnly(2003, 9, 3));
        var ct03 = new UniversityStaff("CT03", "CB00125", "Lê Hoàng Nam", "0987000003", "nam.lh@edu.vn",
            "Phòng Quản trị Thiết bị", new DateOnly(1985, 1, 20));
        db.CardHolders.AddRange(ct01, ct02, ct03);

        var tSv01 = new MemberCard("T_SV_01", ct01);
        var tSv02 = new MemberCard("T_SV_02", ct02);
        var tCb01 = new MemberCard("T_CB_01", ct03);
        var tLuot01 = new GuestCard("T_LUOT_01");
        var tLuot02 = new GuestCard("T_LUOT_02");

        var topUpAt = new DateTime(2026, 5, 1, 9, 0, 0);
        SetId(tSv01.TopUp(200_000, TopUpChannel.BankTransfer, "VCB20260501001", "Nạp đầu kỳ", topUpAt), "TX_INIT_01");
        SetId(tSv02.TopUp(50_000, TopUpChannel.Cash, null, "Nạp tiền mặt tại cổng", topUpAt.AddMinutes(10)), "TX_INIT_02");
        SetId(tCb01.TopUp(500_000, TopUpChannel.BankTransfer, "VCB20260501003", "Nạp đầu kỳ", topUpAt.AddMinutes(20)), "TX_INIT_03");

        // ---------- 5 lượt gửi liên thông ----------
        // S1: T_SV_01 (sinh viên, ưu đãi 10%), Motorbike 08/05 16:00 → 19:30,
        //     phí gốc 2.000 + 4.000 = 6.000đ → sau StudentDiscountDecorator còn 5.400đ, trừ ví
        var in1 = new DateTime(2026, 5, 8, 16, 0, 0);
        var out1 = new DateTime(2026, 5, 8, 19, 30, 0);
        var s1 = ParkingSession.Start("S_20260508_001", zB01Mb, tSv01,
            VehicleFactory.Create(VehicleType.Motorbike, "29B1-12345"), "images/in/S_20260508_001.jpg", "NV02", in1);
        SetId(tSv01.Deduct(5_400, s1.SessionId, out1), "TX_DEB_01");
        s1.Complete(out1, "NV02", 5_400, "images/out/S_20260508_001.jpg", "Ưu đãi sinh viên 10%");
        var p1 = Payment.CreateCompleted(s1.SessionId, "CardBalance", 5_400, out1, "TX_DEB_01");

        // S2: T_CB_01 (cán bộ, ưu đãi 20%), Motorbike 08/05 08:00 → 17:00, phí 1.600đ, trừ ví
        var in2 = new DateTime(2026, 5, 8, 8, 0, 0);
        var out2 = new DateTime(2026, 5, 8, 17, 0, 0);
        var s2 = ParkingSession.Start("S_20260508_002", zB01Mb, tCb01,
            VehicleFactory.Create(VehicleType.Motorbike, "29H1-67890"), "images/in/S_20260508_002.jpg", "NV02", in2);
        SetId(tCb01.Deduct(1_600, s2.SessionId, out2), "TX_DEB_02");
        s2.Complete(out2, "NV03", 1_600, "images/out/S_20260508_002.jpg", "Ưu đãi cán bộ 20%");
        var p2 = Payment.CreateCompleted(s2.SessionId, "CardBalance", 1_600, out2, "TX_DEB_02");

        // S3: T_LUOT_01, ElectricBike 08/05 19:00 → 09/05 08:30, phí 6.000đ + qua đêm 50.000đ, QR
        var in3 = new DateTime(2026, 5, 8, 19, 0, 0);
        var out3 = new DateTime(2026, 5, 9, 8, 30, 0);
        var s3 = ParkingSession.Start("S_20260508_003", zB02Eb, tLuot01,
            VehicleFactory.Create(VehicleType.ElectricBike, null), "images/in/S_20260508_003.jpg", "NV03", in3);
        s3.AddOvernightViolation(vp02, 1, out3);
        s3.Complete(out3, "NV02", 6_000, "images/out/S_20260508_003.jpg");
        var p3 = Payment.CreateCompleted(s3.SessionId, "QrTransfer", 56_000, out3, "QR20260509083000");

        // S4: T_LUOT_02 (mất thẻ), Bicycle 09/05 07:30 → 11:30, phí 1.000đ + mất thẻ 100.000đ, tiền mặt
        var in4 = new DateTime(2026, 5, 9, 7, 30, 0);
        var out4 = new DateTime(2026, 5, 9, 11, 30, 0);
        var s4 = ParkingSession.Start("S_20260509_004", zB03Bi, tLuot02,
            VehicleFactory.Create(VehicleType.Bicycle, null), "images/in/S_20260509_004.jpg", "NV03", in4);
        tLuot02.ReportLost();
        s4.AddViolation(vp01, out4, "Khách báo mất thẻ vãng lai, đã xác minh giấy tờ xe");
        s4.CompleteLostCard(out4, "NV03", 1_000, "images/out/S_20260509_004.jpg", "Mất thẻ tại cổng");
        var p4 = Payment.CreateCompleted(s4.SessionId, "Cash", 101_000, out4, null);

        // S5: T_SV_02, Motorbike 10/05 08:15 → đang gửi
        var in5 = new DateTime(2026, 5, 10, 8, 15, 0);
        var s5 = ParkingSession.Start("S_20260510_005", zB01Mb, tSv02,
            VehicleFactory.Create(VehicleType.Motorbike, "30E1-55588"), "images/in/S_20260510_005.jpg", "NV02", in5);

        SetId(p1, "PAY_20260508_001");
        SetId(p2, "PAY_20260508_002");
        SetId(p3, "PAY_20260509_003");
        SetId(p4, "PAY_20260509_004");

        db.ParkingCards.AddRange(tSv01, tSv02, tCb01, tLuot01, tLuot02);
        db.ParkingSessions.AddRange(s1, s2, s3, s4, s5);
        db.Payments.AddRange(p1, p2, p3, p4);

        db.SaveChanges();
    }

    /// <summary>Gán mã cố định cho chứng từ mẫu (TransactionId / PaymentId có private set).</summary>
    private static void SetId(object entity, string id)
    {
        string propertyName = entity switch
        {
            WalletTransaction => nameof(WalletTransaction.TransactionId),
            Payment => nameof(Payment.PaymentId),
            _ => throw new ArgumentException($"Không hỗ trợ gán mã cho {entity.GetType().Name}.")
        };

        for (Type? t = entity.GetType(); t is not null; t = t.BaseType)
        {
            var prop = t.GetProperty(propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (prop is not null)
            {
                prop.SetValue(entity, id);
                return;
            }
        }
        throw new InvalidOperationException($"Không tìm thấy thuộc tính {propertyName}.");
    }
}
