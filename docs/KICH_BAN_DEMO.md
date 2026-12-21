# Kịch bản demo (≈ 12 phút)

Chuẩn bị: xóa `bin\...\Data\parking.db` để có dữ liệu mẫu sạch. Muốn thấy cảnh báo quá tải ngay, tạm đặt
`"OverloadThreshold": 0.001` trong `appsettings.json` (bên cạnh `.exe`) rồi đặt lại `0.90` sau khi demo.

## Phần 1 — Nhân viên trực cổng (`truccong1` / `Gate@123`) — TV1 trình bày

| Bước | Thao tác | Kết quả mong đợi | Minh chứng |
|---|---|---|---|
| 1 | Đăng nhập `truccong1` | Chỉ thấy tab *Cổng vào / ra* và *Nạp ví*; không có *Biểu phí*, *Báo cáo* | BR-10 (lớp giao diện) |
| 2 | Xem bảng sức chứa phía dưới | B01 Xe máy: 1/600 | UC-05, `GetLotStatusAsync` |
| 3 | Vào bãi: thẻ `T_LUOT_01`, Xe máy, biển `29B1-55555` | Nhật ký "VÀO", B01 Xe máy tăng lên 2/600 ngay lập tức | UC-01, SD-01, Observer |
| 4 | Vào bãi lại thẻ `T_LUOT_01` | Báo "thẻ đang được dùng…" | BR-03 |
| 5 | Vào bãi thẻ `T_LUOT_02` | Báo "thẻ đã báo mất" | BR-06 |
| 6 | Vào bãi Xe máy, để trống biển số | Báo "bắt buộc nhập biển số" | BR-01, Simple Factory |
| 7 | Ra bãi `T_LUOT_01`, biển `29B1-55556`, *Xem trước phí* rồi *Xuất xe* | Báo biển số không khớp | BR-04 |
| 8 | Tích *Xác nhận ngoại lệ*, nhập lý do, *Xuất xe* (chọn *Ví điện tử*, mã `MOMO123`) | Thu phí + 50.000đ PlateMismatch, B01 giảm 1 | UC-02, UC-04 |
| 9 | Ra bãi `T_SV_02` (gửi từ 10/05/2026), *Xem trước phí* | Hiện số đêm và phạt qua đêm rất lớn | BR-05 |
| 10 | Chọn *Trừ ví thẻ định danh*, *Xuất xe* | Báo thiếu số dư (ví chỉ 50.000đ) | BR-07, rollback |
| 11 | Đổi sang *Tiền mặt*, *Xuất xe* lại | Thu đúng một lần tiền phạt qua đêm (không cộng 2 lần) | `ChangeTracker.Clear()` |
| 12 | Vào bãi `T_SV_01` Xe máy `29B1-12345`; khung UC-03 tìm "Hà" | Thấy lượt vừa vào (tìm theo tên chủ thẻ) | `SearchActiveSessionsAsync` |
| 13 | Chọn lượt, thanh toán chỉ có Tiền mặt/QR, nhập lý do, *Xử lý mất thẻ* | Thu phí + 100.000đ LostCard; thẻ `T_SV_01` chuyển `Lost` | UC-03, SD-05, BR-08 |

## Phần 2 — Quản lý (`admin` / `Admin@123`) — TV2 trình bày

| Bước | Thao tác | Kết quả mong đợi | Minh chứng |
|---|---|---|---|
| 14 | Tab *Thẻ & Ví* → *Đăng ký chủ thẻ*: `CT04`, Sinh viên, MSSV `20217004`… | Đăng ký thành công | UC-07 |
| 15 | *Phát hành thẻ* `T_SV_04` cho `CT04` | Thành công; phát hành trùng mã báo lỗi | SD-04 |
| 16 | *Nạp ví* `T_SV_04` 100.000đ *Chuyển khoản* bỏ trống mã NH | Báo bắt buộc có mã tham chiếu | BR-07 |
| 17 | Nhập mã `VCB999`, nạp lại; *Xem lịch sử ví* | Số dư 100.000đ, có 1 giao dịch | UC-06, SD-03 |
| 18 | *Khóa* `T_SV_04` → thử nạp → *Mở khóa* | Nạp bị từ chối khi khóa, mở khóa được | UC-08, BR-06 |
| 19 | *Báo mất (ngoài bãi)* `T_SV_04`; thử *Mở khóa* | Mở khóa bị từ chối (Lost là vĩnh viễn) | UC-08 |
| 20 | Tab *Biểu phí*: thêm `PR_MB_X` Xe máy 17:00–19:00 | Báo chồng lấn khung giờ | BR-09 |
| 21 | Thêm `PR_MB_LATE` 22:00–23:00, 5.000đ | Lưu thành công (khung nửa mở) | UC-09 |
| 22 | Tra mức phạt `Overnight` tại ngày bất kỳ | 50.000đ, hiệu lực từ 01/01/2026 | `GetViolationTypeByCodeAsync(code, at)` |
| 23 | Tab *Báo cáo*: 01/05/2026 → 31/05/2026, *Doanh thu* | 164.000đ, phạt 150.000đ, 4 hóa đơn (lượt S1 của `T_SV_01` đã giảm 10%: 5.400đ) | UC-10, khớp TC20 |
| 24 | Chọn ngày đến hôm nay, *Doanh thu* và *Vi phạm* | Có thêm các khoản vừa thu ở Phần 1 | UC-10 |

## Phần 3 — Code & mở rộng (mỗi người ≈ 2 phút)

1. Chạy `dotnet test` → 20/20 ca đạt (TV1: TC01–TC10, TV2: TC11–TC20).
2. TV1 chỉ ra dòng `notifier.Subscribe(new CapacityLogFileObserver(...))` trong `Bootstrap/Program.cs`, cho xe vào → mở `Logs/capacity.log` cạnh `.exe`.
3. TV2 chỉ ra dòng `AddScoped<IPaymentMethod, EWalletPayment>()`: combobox thanh toán có "Ví điện tử" mà `GateService`/`UcGateControl` không sửa; đặt `"WeekendFlatRate": 3000` để chạy `WeekendFlatPricingStrategy` (xét từng ngày: T6 16:00 → CN 10:00 = 12.000đ; CN 20:00 → T2 08:00 = 5.000đ — TC12).
4. **Demo mở rộng `BankCardPayment` (đã chuẩn bị sẵn, không gõ code trực tiếp):** mở `Domain/Patterns/Extensions/BankCardPayment.cs` và dòng `AddScoped<IPaymentMethod, BankCardPayment>()` trong `Program.cs`. Chạy app → khung UC-02 có thêm "Thẻ ngân hàng (POS)". Xuất xe bằng phương thức này, **bỏ trống** *Mã tham chiếu* → báo cần mã chuẩn chi; nhập `POS-0012345` → thu thành công. Nếu cần dự phòng: `dotnet test --filter "FullyQualifiedName~TC16"` (TC16 kiểm `BankCard`).
5. Mỗi người giải thích một hàm của người kia (ví dụ TV1 giải thích `StaffDiscountDecorator`, TV2 giải thích `CheckOutAsync`).
