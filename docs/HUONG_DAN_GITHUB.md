# Hướng dẫn đưa dự án lên GitHub (Nhóm 7)

Mục tiêu theo Mục 5.4 của báo cáo:
- 4 nhánh: `main`, `develop`, `feature/tv1-gate-observer`, `feature/tv2-card-pricing-payment`.
- Tối thiểu 20 commit, mỗi thành viên 10 commit bằng **tài khoản GitHub của chính mình**.

Danh sách commit chi tiết (tệp nào thuộc commit nào) nằm trong [KE_HOACH_GIT.md](KE_HOACH_GIT.md). Tài liệu này hướng dẫn thao tác từng bước.

> Quy ước: **TV1** = Lê Gia Huân (chủ repo); **TV2** = Nguyễn Khánh Ngọc.
> Lệnh chạy trong *Git Bash* hoặc *PowerShell*. Thư mục dự án: `C:\ParkingSystem`.

> **Cách dễ hơn, không cần gõ lệnh:** dùng thư mục `C:\ParkingSystem_UpGitHub`. Mỗi thư mục con là 01 commit, và bạn chỉ cần kéo thả lên web GitHub theo thứ tự.
> Hướng dẫn từng bước nằm trong `C:\ParkingSystem_UpGitHub\HUONG_DAN_UP_TUNG_BUOC.md`. Tài liệu bên dưới dành cho cách dùng lệnh `git`.

---

## Bước 0 — Chuẩn bị (cả 2 người, mỗi người trên máy mình)

1. Cài Git: https://git-scm.com/download/win. Khi cài, giữ mặc định; Git Credential Manager được cài kèm để đăng nhập GitHub qua trình duyệt.
2. Tạo tài khoản GitHub tại https://github.com nếu chưa có.
3. Khai báo danh tính. Email phải trùng email tài khoản GitHub thì commit mới hiện avatar và được tính cho đúng người:
   ```bash
   git config --global user.name  "Lê Gia Huân"          # TV2 ghi "Nguyễn Khánh Ngọc"
   git config --global user.email "email-github-cua-ban@example.com"
   git config --global init.defaultBranch main
   ```
4. Kiểm tra: `git config --global --list`.

## Bước 1 — TV1 tạo repository trên GitHub (web)

1. Vào GitHub, chọn **New repository**.
2. Đặt tên, ví dụ `ParkingSystem`, chọn **Private** hoặc Public tùy yêu cầu giảng viên.
3. **Không** tích "Add a README" hay ".gitignore", vì dự án đã có sẵn hai file này.
4. Bấm **Create repository**, rồi chép URL dạng `https://github.com/<tai-khoan-tv1>/ParkingSystem.git`.
5. Mời TV2: vào **Settings → Collaborators → Add people**, nhập tài khoản của TV2. TV2 mở email hoặc thông báo trên GitHub và bấm **Accept**.

## Bước 2 — TV1 khởi tạo repo và đẩy phần khung chung

```bash
cd /c/ParkingSystem
git init
git add .gitignore README.md ParkingSystem.sln
git commit -m "chore: khởi tạo solution"

git checkout -b develop
git add src/Parking.Domain/Parking.Domain.csproj src/Parking.Domain/Enums src/Parking.Domain/Exceptions \
        src/Parking.Domain/Repositories src/Parking.Application/Parking.Application.csproj src/Parking.Application/ServiceContracts
git commit -m "feat(contract): enum, ngoại lệ, giao diện repository/service và DTO"

git remote add origin https://github.com/<tai-khoan-tv1>/ParkingSystem.git
git push -u origin main develop        # lần đầu sẽ mở trình duyệt để đăng nhập GitHub
```

Kiểm tra trước khi commit: chạy `git status`. Phải **không** thấy `bin/`, `obj/`, `publish/`, `*.db` hay `Logs/`, vì `.gitignore` đã loại các mục này.

## Bước 3 — TV1 làm 10 commit trên nhánh của mình

```bash
git checkout develop
git checkout -b feature/tv1-gate-observer
# Lặp 10 lần theo bảng "TV1" trong KE_HOACH_GIT.md, ví dụ commit 1:
git add src/Parking.Domain/Entities/Vehicle.cs src/Parking.Domain/Patterns/VehicleFactory.cs
git commit -m "feat(tv1): cây Vehicle và VehicleFactory"
# ... commit 2 → 10 ...
git push -u origin feature/tv1-gate-observer
```

Chỉ `git add` đúng tệp của phần TV1. **Không** dùng `git add .` ở bước này, vì sẽ lẫn tệp của TV2.

## Bước 4 — TV2 lấy repo về và làm 10 commit

1. TV1 gửi cho TV2 bản nén toàn bộ thư mục `C:\ParkingSystem`, bỏ `bin`, `obj` và `publish`. TV2 cần mã nguồn phần mình để commit.
2. TV2 làm trên máy của mình:
   ```bash
   cd /c
   git clone https://github.com/<tai-khoan-tv1>/ParkingSystem.git ParkingSystem-git
   cd ParkingSystem-git
   git checkout develop
   git checkout -b feature/tv2-card-pricing-payment
   ```
3. Chép các tệp phần TV2 từ bản nén vào đúng vị trí trong `ParkingSystem-git`, rồi commit lần lượt theo bảng "TV2" trong KE_HOACH_GIT.md:
   ```bash
   git add src/Parking.Domain/Entities/Person.cs src/Parking.Domain/Entities/CardHolder.cs
   git commit -m "feat(tv2): Person, CardHolder, Student, UniversityStaff"
   # ... commit 2 → 10 ...
   git push -u origin feature/tv2-card-pricing-payment
   ```

> Mỗi tệp chỉ thuộc đúng một commit, nên khi merge sẽ không có xung đột. Repository đã được tách thành `GateRepositories.cs` (TV1) và `CardPolicyRepositories.cs` (TV2).

## Bước 5 — Pull Request và merge (trên web GitHub)

1. Vào tab **Pull requests → New pull request**, chọn base `develop` ← compare `feature/tv1-gate-observer` → **Create** → **Merge**.
2. Làm tương tự với `feature/tv2-card-pricing-payment`. Nên để **TV2 tự bấm tạo PR**, để lịch sử ghi đúng người.
3. Trên máy TV1, đồng bộ để chắc chắn `develop` đầy đủ và chạy được:
   ```bash
   cd /c/ParkingSystem
   git checkout develop && git pull
   git status                     # nếu còn tệp chưa theo dõi (ví dụ docs/), thêm ở commit dưới
   git add docs README.md
   git commit -m "docs: README, kịch bản demo, kế hoạch Git"
   dotnet test                    # phải ra 20/20 Passed
   git push
   ```
4. Tạo PR `main` ← `develop` rồi Merge. Sau đó gắn tag phiên bản:
   ```bash
   git checkout main && git pull
   git tag v1.0 && git push origin v1.0
   ```

## Bước 6 — Kiểm tra và chụp Hình 5.6 cho báo cáo

```bash
git shortlog -sn --all              # mỗi người >= 10 commit
git log --graph --oneline --all     # cây nhánh
```

Có hai cách chụp: dùng cửa sổ terminal ở lệnh cuối, hoặc trang GitHub **Insights → Network** (hay **Commits** của từng nhánh). Dán ảnh vào chỗ **tô vàng** ở Mục 5.4 của `BaiTapLonCKOOP_dasua.docx`, rồi xóa dòng tô vàng.

---

## Ảnh còn phải tự chụp

| Hình | Vị trí trong báo cáo | Lý do chưa có | Cách chụp |
|---|---|---|---|
| **Hình 5.6** — Lịch sử nhánh và commit của 02 thành viên | Mục 5.4, dòng tô vàng ngay trên chú thích "Hình 5.6" | Chỉ có sau khi hai người đã commit và đẩy lên GitHub | Bước 6 ở trên |

Các hình khác (2.2–2.5, 4.1–4.6, 5.1–5.5) **đã được chèn sẵn**:
- Ảnh mã nguồn được dựng từ đúng code trong `src/`.
- Ảnh giao diện chụp từ ứng dụng chạy với dữ liệu mẫu.
- Ảnh 5.2 là kết quả `dotnet test` thật (20/20).

Nếu muốn tự chụp lại cho "thật tay" hơn, hãy giữ nguyên số hiệu và chú thích hình.

## Sau khi chèn Hình 5.6

Trong Word: bấm chuột phải vào **Mục lục → Update Field → Update page numbers only** để cập nhật số trang (phòng khi ảnh làm dịch trang).
