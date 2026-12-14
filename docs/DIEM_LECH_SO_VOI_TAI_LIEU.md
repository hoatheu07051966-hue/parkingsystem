# Đối chiếu code ↔ báo cáo (BaiTapLonCKOOP.docx) ↔ hình

## A. Code đã sửa để khớp báo cáo

| # | Báo cáo | Code sau khi sửa |
|---|---|---|
| A1 | Bảng 5.3: 20 ca TC01–TC20 với đối tượng/kịch bản cụ thể | Viết lại `P1/Phase1Tests.cs`, `P2/Phase2Tests.cs`: mỗi `[Fact]` mang đúng mã và nội dung một dòng của bảng (ví dụ TC06 = `CapacityLogFileObserver`, TC12 = `WeekendFlatPricingStrategy`, TC16 = `EWalletPayment`, TC19 = Lock/Unlock) |
| A2 | Mục 4.2: các lớp mở rộng "đăng ký thêm 01 dòng tại Program.cs" | `CapacityLogFileObserver`, `EWalletPayment`, chuỗi `StudentDiscountDecorator(StaffDiscountDecorator(...))` đã đăng ký thật; `WeekendFlatPricingStrategy` bật bằng `WeekendFlatRate` |
| A3 | Tên tệp ở các ô "Ảnh …" (Vehicle.cs, ParkingCard.cs, EffectivePolicy.cs, CapacityNotifier.cs, OverloadAlertObserver.cs, WeekendFlatPricingStrategy.cs, EWalletPayment.cs, ParkingDomainException.cs…) | Đổi tên / tách tệp cho trùng; mỗi thực thể của TV1 và TV2 nằm ở tệp riêng |
| A4 | Mục 3.1: Program.cs thuộc gói Bootstrap | Chuyển sang `Parking.WinForms/Bootstrap/Program.cs` |
| A5 | Bảng 2.2 dòng 19: `EffectivePolicy.Validate()` *(abstract)* | Đổi thành `abstract`; lớp con gọi `ValidateEffectiveRange()` |
| A6 | Bảng 2.3: đánh số BR01–BR10 (BR02 = chống trùng, BR03 = sức chứa, BR06 = mất thẻ, BR07 = thẻ & ví, BR08 = phí & thời hiệu…) | Chú thích trong code đổi theo đúng số của báo cáo |
| A7 | Mục 5.1: "DataSeeder gọi EnsureCreated()" | `DataSeeder.Seed()` tự gọi `EnsureCreated()` |
| A8 | Mục 5.4: nhánh `feature/tv1-gate-observer`, `feature/tv2-card-pricing-payment` | `docs/KE_HOACH_GIT.md` dùng đúng tên nhánh này |
| A9 | Thành viên nhóm là Nguyễn Khánh Ngọc | Dữ liệu mẫu đổi chủ thẻ `CT01` sang tên giả "Phạm Thu Hà" để không trùng tên thành viên |
| A10 | BR02 / BR05: chống trùng biển số và đối chiếu biển số cổng ra | Sửa lỗi phát hiện khi kiểm thử chấp nhận: biển số nhập khác kiểu ("29b1 12345" / "29B1-123.45") nay cùng chuẩn hóa về "29B1-12345" (`Vehicle.NormalizePlate`), dùng chung ở cổng vào, cổng ra và tìm kiếm mất thẻ |

## B. Báo cáo cần sửa (code không đổi được)

> **Trạng thái (14/12/2026):** B1, B2, B3, B4, B5, B8 và B10 đã được sửa trong `BaiTapLonCKOOP_dasua.docx`; bản gốc `BaiTapLonCKOOP.docx` giữ nguyên.
> B5 có một ngoại lệ: Hình 5.6 (lịch sử Git) còn là dòng tô vàng chờ chèn, vì cần làm B9 trước. Xem `HUONG_DAN_GITHUB.md`.
> B6 giữ nguyên. B7 là tùy chọn.

| # | Vị trí trong báo cáo | Nên sửa thành |
|---|---|---|
| B1 | Mục lục đầu báo cáo còn của môn CSDL (ERD, MySQL, đại số quan hệ, trang 1–43) | Xóa mục lục cũ, chèn lại *References → Table of Contents* theo Chương 1–5 rồi *Update Field* |
| B2 | Bảng 2.2 dòng 17: `CreateCompleted(sessId, method, amt, at, ref)` | `refCode` (`ref` là từ khóa C#) |
| B3 | Bảng 2.2 dòng 18: `Create(cardId, type, ch, amt, bal, at, ref, sessId, note)` | `bankRef` thay cho `ref` |
| B4 | Chữ thừa trong ô bảng: "03_class_diagram_domain.jpg", "04_class_diagram_patterns_modules.jpg", "…jpg+ 4" | Xóa |
| B5 | Các đoạn "[VỊ TRÍ CHÈN ẢNH …]" | Thay bằng ảnh chụp thật (tệp cần chụp ở `PHU_LUC_A_cot_code_thuc_te.md`, mục 2) |
| B6 | Mục 2.1.C: tên mục ghi "04 Use Case trọng tâm" | Đúng 4 ca (UC01, UC02, UC06, UC07) — giữ nguyên |
| B7 | BR08 / Bảng 4.1 | Có thể bổ sung tỷ lệ: cán bộ −20%, sinh viên −10%, ngưỡng quá tải 90% (cấu hình trong `appsettings.json`) |
| B8 | Mục 2.1.C (UC02 bước 3) và BR05: "tự động lập vi phạm PlateMismatch nếu sai lệch" | "lập vi phạm PlateMismatch khi nhân viên xác nhận ngoại lệ kèm lý do" — code từ chối xuất xe nếu chưa xác nhận |
| B9 | Mục 5.4 + Ảnh 5.6: nhánh Git và ≥ 20 commit | Thư mục dự án chưa là git repository — cần `git init` và commit theo `KE_HOACH_GIT.md` trước khi chụp ảnh |
| B10 | Ảnh 5.3 – 5.5 (chụp giao diện) | Giao diện đã đổi sang theme mới (header xanh, khối dạng thẻ, nút màu) — chụp lại bản mới nhất |

## C. Hình UML cần xem lại (từ lần đối chiếu trước)

| # | Hình | Khác biệt | Gợi ý |
|---|---|---|---|
| C1 | 03 | `ref` trong `WalletTransaction.Create` và `Payment.CreateCompleted` | Đổi thành `bankRef` / `refCode` (giống B2, B3) |
| C2 | 03 | `ParkingLot` có constructor nhận danh sách phân khu; `ViolationType` có 3 hằng mã | Thêm nếu muốn, hoặc giữ (hình không vẽ constructor/hằng) |
| C3 | 03 | `EffectivePolicy.Validate()` | Ghi `{abstract}` cho khớp code và báo cáo |
| C4 | 04 | `WeekendFlatPricingStrategy` có thêm `- _weekdayStrategy` | Thêm 1 dòng thuộc tính |
| C5 | 08 | `IssueCardAsync` với `HolderId = null` phát hành `GuestCard` | Thêm nhánh `alt` hoặc bỏ qua |
| C6 | 02 | `PasswordHasher` (Domain/Security), `CapacityLogFileObserver` (Infrastructure/Logging), `UiKit` (Bootstrap) | Ghi thêm vào khối gói tương ứng |

Tên tham số có kiểu trên Hình 03/04 đã giữ đúng (`CalculateFee(session, outTime, rules)`, `Pay(..., refCode)`,
`TopUp(amt, ch, bankRef, note, at)`, `AddViolation(t, at, note)`, `Subscribe(obs)`…); trường của `GateService` dùng đúng tên
`_sessionRepo, _lotRepo, _cardOps, _policyProv, _pricing, _payResolver, _notifier, _currentUser, _timeProvider, _uow`.
