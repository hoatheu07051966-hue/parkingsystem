# Kế hoạch Git theo Mục 5.4 của báo cáo (≥ 20 commit, chia đều 2 thành viên)

Nhánh đúng như báo cáo: `main`, `develop`, `feature/tv1-gate-observer` (Lê Gia Huân), `feature/tv2-card-pricing-payment`
(Nguyễn Khánh Ngọc). Mỗi người **tự commit bằng tài khoản Git của mình**; bảng dưới chỉ gợi ý chia tệp để lịch sử phản ánh
đúng phân công.

```bash
git init && git checkout -b main
git add .gitignore README.md ParkingSystem.sln && git commit -m "chore: khởi tạo solution"
git checkout -b develop
# Chốt hợp đồng chung trước khi tách nhánh
git add src/Parking.Domain/Parking.Domain.csproj src/Parking.Domain/Enums src/Parking.Domain/Exceptions \
        src/Parking.Domain/Repositories src/Parking.Application/Parking.Application.csproj src/Parking.Application/ServiceContracts
git commit -m "feat(contract): enum, ngoại lệ, giao diện repository/service và DTO"
git checkout -b feature/tv1-gate-observer       # TV1
git checkout develop && git checkout -b feature/tv2-card-pricing-payment   # TV2
```

## TV1 — `feature/tv1-gate-observer` (10 commit)

| # | Commit | Tệp (trong `src/` trừ khi ghi khác) |
|---|---|---|
| 1 | `feat(tv1): cây Vehicle và VehicleFactory` | `Domain/Entities/Vehicle.cs`, `Domain/Patterns/VehicleFactory.cs` |
| 2 | `feat(tv1): ParkingLot hợp thành ParkingZone` | `Domain/Entities/ParkingLot.cs` |
| 3 | `feat(tv1): ParkingSession, ViolationRecord, Employee` | `Domain/Entities/ParkingSession.cs`, `ViolationRecord.cs`, `Employee.cs` |
| 4 | `feat(tv1): Observer CapacityNotifier, OverloadAlertObserver` | `Domain/Patterns/CapacityNotifier.cs`, `OverloadAlertObserver.cs` |
| 5 | `feat(tv1): AuthService, CurrentUserContext, PasswordHasher` | `Application/GateServices/AuthService.cs`, `Domain/Security/PasswordHasher.cs` |
| 6 | `feat(tv1): GateService vào/ra/mất thẻ` | `Application/GateServices/GateService.cs` |
| 7 | `feat(tv1): repository phiên gửi, bãi, nhân viên và EfUnitOfWork` | `Infrastructure/Persistence/GateRepositories.cs`, `EfUnitOfWork.cs` |
| 8 | `feat(tv1): FrmLogin, FrmMain, CapacityDisplayBoard, UiKit` | `WinForms/GateUI/FrmLogin.cs`, `FrmMain.cs`, `CapacityDisplayBoard.cs`, `WinForms/Bootstrap/UiKit.cs` |
| 9 | `feat(tv1): UcGateControl + mở rộng CapacityLogFileObserver` | `WinForms/GateUI/UcGateControl.cs`, `Infrastructure/Logging/` |
| 10 | `test(tv1): TC01–TC10` | `tests/Parking.Tests/P1/`, `tests/Parking.Tests/TestData.cs` |

## TV2 — `feature/tv2-card-pricing-payment` (10 commit)

| # | Commit | Tệp |
|---|---|---|
| 1 | `feat(tv2): Person, CardHolder, Student, UniversityStaff` | `Domain/Entities/Person.cs`, `CardHolder.cs` |
| 2 | `feat(tv2): ParkingCard, GuestCard, MemberCard, WalletTransaction` | `Domain/Entities/ParkingCard.cs`, `WalletTransaction.cs` |
| 3 | `feat(tv2): EffectivePolicy, PricingRule, ViolationType, Payment` | `Domain/Entities/EffectivePolicy.cs`, `Payment.cs` |
| 4 | `feat(tv2): Strategy tính phí và Decorator ưu đãi` | `Domain/Patterns/PricingStrategies.cs` |
| 5 | `feat(tv2): Strategy thanh toán + PaymentMethodResolver` | `Domain/Patterns/PaymentMethods.cs` |
| 6 | `feat(tv2): mở rộng WeekendFlat, StudentDiscount, EWallet` | `Domain/Patterns/Extensions/` |
| 7 | `feat(tv2): CardService, PolicyService, ReportService` | `Application/ManagementServices/` |
| 8 | `feat(tv2): AppDbContext 11 bảng, repository thẻ/chính sách, DataSeeder` | `Infrastructure/Persistence/AppDbContext.cs`, `DataSeeder.cs`, `CardPolicyRepositories.cs`, `.csproj` |
| 9 | `feat(tv2): UcCardManagement, UcPricingAndViolation, UcReport, Program.cs` | `WinForms/ManagementUI/`, `WinForms/Bootstrap/Program.cs`, `appsettings.json`, `.csproj` |
| 10 | `test(tv2): TC11–TC20` | `tests/Parking.Tests/P2/`, `tests/Parking.Tests/Parking.Tests.csproj` |

Kết thúc: Pull Request 2 nhánh vào `develop` → commit `docs: README, kịch bản demo` → merge `develop` vào `main`, gắn tag `v1.0`.
Kiểm tra: `git shortlog -sn --all` (mỗi người ≥ 10 commit) và `git log --graph --oneline --all` để chụp Ảnh 5.6.
