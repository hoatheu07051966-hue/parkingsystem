# Hệ thống Quản lý Bãi đỗ xe Đại học (C# .NET 8 · WinForms · EF Core 8 + SQLite)

Ứng dụng desktop quản lý trông giữ 3 loại phương tiện (`Bicycle`, `Motorbike`, `ElectricBike`) tại các bãi C7, D8, D3.
Cài đặt theo bộ thiết kế OOP (21 lớp thực thể + `VehicleFactory`, 4 mẫu thiết kế chia 2 + 2, kiến trúc 4 tầng).

## 1. Yêu cầu

| Thành phần | Phiên bản |
|---|---|
| Hệ điều hành | Windows 10/11 (WinForms) |
| SDK | .NET 8 SDK (`dotnet --version` ≥ 8.0) |
| IDE (tùy chọn) | Visual Studio 2022 17.8+ (workload *.NET desktop development*) |
| Mạng | Cần mạng ở lần build đầu để tải gói NuGet |

## 2. Cấu trúc solution

```
ParkingSystem.sln
├─ src/
│  ├─ Parking.Domain/          Thuần OOP, không gói ngoài
│  │  ├─ Entities/             21 lớp thực thể (Vehicle…, ParkingLot, ParkingSession, MemberCard, PricingRule…)
│  │  ├─ Enums/ Exceptions/    9 enum, 4 lớp ngoại lệ nghiệp vụ
│  │  ├─ Patterns/             VehicleFactory, Observer, Strategy, Decorator (+ Extensions/ lớp mở rộng OCP)
│  │  ├─ Repositories/         ISessionRepository, ICardRepository, ILotRepository, IPolicyRepository, IEmployeeRepository, IUnitOfWork
│  │  └─ Security/             PasswordHasher (PBKDF2-SHA256)
│  ├─ Parking.Application/     ServiceContracts (giao diện + DTO), GateServices, ManagementServices
│  ├─ Parking.Infrastructure/  AppDbContext (11 bảng), repository SQLite, EfUnitOfWork, DataSeeder, CapacityLogFileObserver
│  └─ Parking.WinForms/        Bootstrap (Program.cs, UiKit), GateUI (FrmLogin, FrmMain, UcGateControl, CapacityDisplayBoard),
│                              ManagementUI (UcCardManagement, UcPricingAndViolation, UcReport)
├─ tests/Parking.Tests/        20 ca kiểm thử xUnit (P1/ = TV1, P2/ = TV2)
└─ docs/                       Kịch bản demo, Phụ lục A (cột code thực tế), kế hoạch Git, danh sách điểm lệch so với hình
```

## 3. Build, chạy, kiểm thử

```powershell
dotnet restore
dotnet build ParkingSystem.sln
dotnet test tests/Parking.Tests            # 20 ca đúng bảng 5.3 của báo cáo: TC01–TC10 (TV1), TC11–TC20 (TV2)
dotnet run --project src/Parking.WinForms
```

Trong Visual Studio: mở `ParkingSystem.sln` → chuột phải `Parking.WinForms` → *Set as Startup Project* → F5.
Chạy riêng test của từng người: `dotnet test --filter "FullyQualifiedName~P1"` (hoặc `~P2`).

Lần chạy đầu, ứng dụng tự tạo `Data/parking.db` cạnh `ParkingApp.exe` (11 bảng, 2 partial unique index, các ràng buộc `CHECK`)
và nạp dữ liệu mẫu liên thông. **Khi đổi entity hoặc `AppDbContext`, xóa `bin\...\Data\parking.db` để tạo lại.**

### Tài khoản demo

| Tài khoản | Mật khẩu | Vai trò |
|---|---|---|
| `admin` | `Admin@123` | Quản lý bãi xe (toàn quyền) |
| `truccong1` | `Gate@123` | Nhân viên trực cổng |
| `truccong2` | `Gate@123` | Nhân viên trực cổng |

Thẻ mẫu: `T_SV_01` (194.600đ — lượt S1 đã được giảm 10% cho sinh viên), `T_SV_02` (50.000đ, đang gửi xe `30E1-55588` tại B01), `T_CB_01` (cán bộ, 498.400đ),
`T_LUOT_01` (vãng lai, dùng được), `T_LUOT_02` (vãng lai, đã mất).

## 4. Đóng gói chạy trên máy khác

```powershell
dotnet publish src/Parking.WinForms -c Release -r win-x64 --self-contained -o publish/ParkingApp
```

Chép cả thư mục `publish/ParkingApp` sang máy chấm, đặt ở nơi có quyền ghi (ví dụ `D:\ParkingApp`, **không** đặt trong
`Program Files`), chạy `ParkingApp.exe`. Không cần cài .NET hay SQL Server. Cấu hình nằm trong `appsettings.json`:

```json
"ParkingOptions": {
  "StaffDiscountRate": 0.2,      // ưu đãi cán bộ (StaffDiscountDecorator)
  "StudentDiscountRate": 0.1,    // ưu đãi sinh viên (StudentDiscountDecorator)
  "WeekendFlatRate": 0,          // > 0 thì dùng WeekendFlatPricingStrategy
  "OverloadThreshold": 0.90,     // ngưỡng cảnh báo quá tải (Observer)
  "LotIds": [ "B01", "B02", "B03" ],
  "DefaultGateLotId": "B01",
  "CapacityLogPath": "Logs/capacity.log"
}
```

## 5. Các lớp mở rộng OCP (tiêu chí 12) — đã đăng ký sẵn

Đúng như Mục 4.2 của báo cáo, mỗi lớp mở rộng chỉ cần **thêm 1 dòng đăng ký** trong
`src/Parking.WinForms/Bootstrap/Program.cs`; `GateService`, `CapacityNotifier`, `UcGateControl` và CSDL không sửa:

| TV | Mẫu | Lớp (tệp) | Dòng đăng ký trong Program.cs |
|---|---|---|---|
| TV1 | Observer | `CapacityLogFileObserver` (`Infrastructure/Logging/CapacityLogFileObserver.cs`) | `notifier.Subscribe(new CapacityLogFileObserver(...))` → ghi `Logs/capacity.log` |
| TV2 | Strategy thanh toán | `EWalletPayment` (`Domain/Patterns/Extensions/EWalletPayment.cs`) | `services.AddScoped<IPaymentMethod, EWalletPayment>()` → combobox tự có "Ví điện tử" |
| TV2 | Strategy thanh toán | `BankCardPayment` (`Domain/Patterns/Extensions/BankCardPayment.cs`) | `services.AddScoped<IPaymentMethod, BankCardPayment>()` → combobox tự có "Thẻ ngân hàng (POS)" (bắt buộc mã chuẩn chi) |
| TV2 | Strategy tính phí | `WeekendFlatPricingStrategy` (`.../WeekendFlatPricingStrategy.cs`) | Bật bằng `"WeekendFlatRate": 3000` trong `appsettings.json` (0 = tắt, dùng `TimeSlotPricingStrategy`); xét **từng ngày**: ngày T7/CN thu đồng giá, phần ngày thường tính theo khung giờ |
| TV2 | Decorator | `StudentDiscountDecorator` (`.../StudentDiscountDecorator.cs`) | Chuỗi `StudentDiscountDecorator(StaffDiscountDecorator(gốc))`, tỷ lệ `"StudentDiscountRate": 0.1` |

> Tiêu chí 12 và 20 chấm việc **mỗi người tự mở rộng và hiểu code của người kia**: mỗi người nên tự gõ lại lớp mở rộng
> của mình (hoặc viết thêm một lớp khác) và tự giải thích luồng `Program.cs → DI → GateService`.

## 6. Ánh xạ 4 mẫu thiết kế

| TV | Mẫu | Lớp chính |
|---|---|---|
| TV1 | Simple Factory | `Parking.Domain.Patterns.VehicleFactory` |
| TV1 | Observer | `ICapacityNotifier`, `CapacityNotifier`, `ICapacityObserver`, `OverloadAlertObserver`, `GateUI.CapacityDisplayBoard` |
| TV2 | Strategy (tính phí + thanh toán) | `IPricingStrategy`, `TimeSlotPricingStrategy`; `IPaymentMethod`, `CashPayment`, `CardBalancePayment`, `QrTransferPayment`, `PaymentMethodResolver` |
| TV2 | Decorator | `PricingStrategyDecorator`, `StaffDiscountDecorator` |

## 7. Ghi chú kỹ thuật

- `Main` chạy trên luồng STA, đồng bộ (không `async Main`) trước `Application.Run`.
- Trong namespace `Parking.*`, chữ `Application` trỏ về namespace `Parking.Application`, vì vậy `Program.cs` dùng alias
  `WinFormsApp = System.Windows.Forms.Application`.
- Mỗi thao tác bấm nút tạo một `IServiceScope` riêng; `EfUnitOfWork.RollbackAsync()` gọi `ChangeTracker.Clear()` để không
  cộng phạt qua đêm hai lần khi thanh toán thất bại rồi thử lại.
- Lỗi nghiệp vụ (`ParkingDomainException` và lớp con) được bắt tập trung ở `UiKit.SafeRunAsync` và hiện thông báo thân thiện,
  không hiện stack trace.
