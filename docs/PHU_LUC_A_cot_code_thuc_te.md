# Phụ lục A — Cột "Cài đặt thực tế trong Code" và vị trí chụp ảnh minh chứng

Đường dẫn tính từ thư mục `src/`. Cột *Số trang minh chứng* nhóm tự điền theo bản Word.

## 1. Bảng Phụ lục A

| STT | Tên thành phần / Mẫu | Cài đặt thực tế trong Code (Class / Hàm / Tệp) |
|---|---|---|
| 1 | Phân hệ 1 — Module 1.0 (Vận hành Cổng & Bãi xe) | `Domain/Entities/ParkingLot.cs` (`ParkingLot.AdmitVehicle/ReleaseVehicle/GetAvailableSlots`, `ParkingZone.HasSpace/Occupy/Release`); `ParkingSession.cs` (`Start`, `Complete`, `GetTotalDue`); `Employee.cs`; `Application/GateServices/GateService.cs` (`CheckInAsync`, `PreviewCheckOutAsync`, `CheckOutAsync`, `GetLotStatusAsync`, `SearchActiveSessionsAsync`); `AuthService.cs` (`AuthService.LoginAsync`, `CurrentUserContext`) |
| 2 | Phân hệ 1 — Module 1.1 (Đa hình phương tiện & Vi phạm) | `Domain/Entities/Vehicle.cs` (`Vehicle`, `Bicycle`, `Motorbike.Validate()` override, `ElectricBike`); `ParkingSession.AddViolation/AddOvernightViolation/CompleteLostCard`; `ViolationRecord.cs` (`MarkResolved`); `GateService.CheckOutLostCardAsync`, `ValidateExitLotAndPlateAsync` |
| 3 | Phân hệ 2 — Module 2.0 (Thẻ, Ví, Chính sách & Báo cáo) | `Domain/Entities/Person.cs`, `CardHolder.cs` (`Student`, `UniversityStaff`, `ValidateIdentityCode`); `ParkingCard.cs` (`EnsureUsable/Lock/Unlock/ReportLost`, `GuestCard`, `MemberCard.TopUp/Deduct`); `WalletTransaction.cs`; `Payment.cs`; `EffectivePolicy.cs` (`IsEffectiveAt`, `Validate` abstract, `PricingRule`, `ViolationType`); `Application/ManagementServices/CardService.cs`, `PolicyService.cs`, `ReportService.cs` |
| 4 | Simple Factory (TV1) | `Domain/Patterns/VehicleFactory.cs`: `VehicleFactory.Create(type, plate)` |
| 5 | Observer (TV1) | `Domain/Patterns/CapacityNotifier.cs` (`ICapacityNotifier`, `ICapacityObserver`, `CapacityChangedEventArgs`, `CapacityNotifier`); `OverloadAlertObserver.cs`; `WinForms/GateUI/CapacityDisplayBoard.cs`, `FrmMain.UpdateZoneSlots/SetZoneWarning`; mở rộng `Infrastructure/Logging/CapacityLogFileObserver.cs` |
| 6 | Strategy — tính phí (TV2) | `Domain/Patterns/PricingStrategies.cs` (`IPricingStrategy`, `TimeSlotPricingStrategy`); mở rộng `Patterns/Extensions/WeekendFlatPricingStrategy.cs` |
| 7 | Strategy — thanh toán (TV2) | `Domain/Patterns/PaymentMethods.cs` (`IPaymentMethod`, `CashPayment`, `CardBalancePayment`, `QrTransferPayment`, `IPaymentMethodResolver`, `PaymentMethodResolver`); mở rộng `Patterns/Extensions/EWalletPayment.cs` |
| 8 | Decorator (TV2) | `Domain/Patterns/PricingStrategies.cs` (`PricingStrategyDecorator._inner`, `StaffDiscountDecorator`); mở rộng `Patterns/Extensions/StudentDiscountDecorator.cs`; chuỗi bọc trong `WinForms/Bootstrap/Program.cs` |
| 9 | Ghép nối 2 phân hệ & phân quyền | `Application/ServiceContracts/IServices.cs` (`IGateService`, `IGateCardOperations` ← `ICardManagementService`, `IPolicyProvider` ← `IPolicyService`, `IReportService`, `ICurrentUser`), `Dtos.cs`; `WinForms/Bootstrap/Program.cs` |
| 10 | Đóng gói, SQLite, ngoại lệ & kiểm thử | `Infrastructure/Persistence/AppDbContext.cs`, `EfUnitOfWork.cs`, `GateRepositories.cs`, `CardPolicyRepositories.cs`, `DataSeeder.cs`; `Domain/Exceptions/ParkingDomainException.cs`; `Domain/Security/PasswordHasher.cs`; `WinForms/appsettings.json`; `tests/Parking.Tests/P1/Phase1Tests.cs` (TC01–TC10), `P2/Phase2Tests.cs` (TC11–TC20) |

## 2. Ảnh minh chứng code trong báo cáo → tệp cần mở để chụp

| Ảnh | Nội dung | Tệp |
|---|---|---|
| 2.2 | `Motorbike.Validate()`; `ParkingLot.AdmitVehicle()` / `ParkingZone.Occupy()` | `Domain/Entities/Vehicle.cs`, `Domain/Entities/ParkingLot.cs` |
| 2.3 | Vi phạm qua đêm và mất thẻ | `Application/GateServices/GateService.cs` (`CheckOutAsync`, `CheckOutLostCardAsync`) |
| 2.4 | `MemberCard.TopUp()` / `Deduct()` | `Domain/Entities/ParkingCard.cs` |
| 2.5 | `EffectivePolicy.IsEffectiveAt()`; kiểm quyền trong `IssueCardAsync()` | `Domain/Entities/EffectivePolicy.cs`, `Application/ManagementServices/CardService.cs` |
| 4.1 | Simple Factory | `Domain/Patterns/VehicleFactory.cs` |
| 4.2 | Observer | `Domain/Patterns/CapacityNotifier.cs`, `Domain/Patterns/OverloadAlertObserver.cs` |
| 4.3 | Strategy | `Domain/Patterns/PricingStrategies.cs`, `Domain/Patterns/PaymentMethods.cs` |
| 4.4 | Decorator | `Domain/Patterns/PricingStrategies.cs`, `Domain/Patterns/Extensions/StudentDiscountDecorator.cs` |
| 4.5 | Mở rộng TV1 | `Infrastructure/Logging/CapacityLogFileObserver.cs` + dòng `notifier.Subscribe(...)` trong `WinForms/Bootstrap/Program.cs` |
| 4.6 | Mở rộng TV2 | `Domain/Patterns/Extensions/WeekendFlatPricingStrategy.cs`, `EWalletPayment.cs` + dòng đăng ký trong `Program.cs` |
| 5.1 | Cây ngoại lệ; try / Commit / catch / Rollback | `Domain/Exceptions/ParkingDomainException.cs`, `Application/GateServices/GateService.cs` |
