# Kế hoạch Nâng cấp Tính năng — CINEVERSE CINEMA

## 1. Mục tiêu & Nguyên tắc Thiết kế
Kế hoạch này tổng hợp các tính năng nâng cấp ưu tiên cho đồ án **CINEVERSE CINEMA** (môn *Lập trình Trực quan — IT008*), tập trung vào trực quan hóa dữ liệu, hoàn thiện quy trình vận hành thực tế và trải nghiệm trình diễn:
- **Giữ vững nền tảng cốt lõi:** SQLite nhúng (`cinema.db`), kiến trúc WPF + MVVM gọn nhẹ, Dark Theme **Warm Charcoal & Marquee Amber**, `0 Warning(s), 0 Error(s)` và kiểm thử `xUnit` tăng dần theo từng tính năng.
- **Chia lát cắt dọc (Vertical Slices):** Mỗi task tự hoàn chỉnh (`Data` → `ViewModel` → `View` → `Test`), có tiêu chí nghiệm thu rõ ràng và có thể dừng/merge sau bất kỳ Phase nào mà ứng dụng vẫn ổn định.
- **Tối thiểu thay đổi CSDL ở giai đoạn đầu:** Toàn bộ **Phase 1** và **Phase 2** vận hành trên đúng lược đồ 10 bảng hiện tại (`0` migration DB).

```mermaid
flowchart LR
    P1["Phase 1: Trực quan & Xuất/In<br/>(0 thay đổi DB)"] --> P2["Phase 2: Hồ sơ & Đổi ghế<br/>(0 thay đổi DB)"]
    P2 --> P3["Phase 3: Lưới lịch tuần & Voucher<br/>(+1 bảng Vouchers)"]
    P3 --> P4["Phase 4 (Tùy chọn): OTP & Chốt ca<br/>(+2 bảng nếu làm)"]
```

---

## 2. Lựa chọn Thư viện (Theo quy tắc [`AGENTS.md`](../AGENTS.md))

> [!IMPORTANT]
> Mọi gói NuGet mới chỉ được cài đặt sau khi thống nhất phương án trong bảng bên dưới.

| Hạng mục | Phương án A *(Khuyến nghị)* | Phương án B *(Thay thế)* | So sánh & mức rút gọn code |
| :--- | :--- | :--- | :--- |
| **1. Biểu đồ (Task 1.1)** | **Tự vẽ WPF Vector** (`Canvas`/`Path`/`Arc`, **0 NuGet**) | `LiveChartsCore.SkiaSharpView.WPF` | **A:** ~150 dòng, đồng bộ 100% bảng màu `#1C1A18`/`#E5A93C`, không tăng dung lượng.<br>**B:** ~40 dòng/biểu đồ, có tooltip hover & animation mượt, nhưng thêm ~12–15 MB SkiaSharp. |
| **2. Xuất Excel (Task 1.2)** | **`ClosedXML`** *(MIT, ~2–3 MB)* | Tự xuất `.csv` UTF-8 BOM *(0 NuGet)* | **A:** ~80 dòng cho báo cáo 3 sheet, có `AutoFilter`, định dạng `#,##0 "đ"` (rút gọn từ ~400+ dòng OpenXML tay).<br>**B:** ~25 dòng nhưng chỉ 1 sheet, không định dạng bảng/màu. |
| **3. In vé & PDF (Task 1.3)** | **WPF `FlowDocument` + `PrintDialog`** / `Microsoft Print to PDF` *(0 NuGet)* | `QuestPDF` *(Community License)* | **A:** ~100 dòng, tận dụng sẵn WPF, xuất PDF qua máy in ảo có sẵn trên Windows 10/11.<br>**B:** ~90 dòng, xuất `.pdf` độc lập không cần máy in Windows nhưng thêm ~10 MB Skia. |
| **4. Mã QR cuống vé (Task 1.3)** | **`QRCoder`** *(MIT, ~100 KB thuần C#)* | Không dùng QR *(chỉ in mã chữ `VE-...`)* | **A:** ~10 dòng tạo `BitmapImage` QR từ `TicketCode`, cực nhẹ, nối mạch trực tiếp với màn Check-in. |
| **5. Email OTP (chỉ nếu làm Task 4.1)** | `SmtpClient` + `System.Security.Cryptography.ProtectedData` | `MailKit` + `ProtectedData` | `SmtpClient` gọn (~40 dòng) nhưng đã cũ; `MailKit` chuẩn hiện đại hơn (~50 dòng) khi gửi SMTP TLS. |

---

## 3. Lộ trình Triển khai chi tiết theo 4 Phase

### Phase 1 — Trực quan hóa Doanh thu, Xuất Excel & In Cuống vé *(Ưu tiên #1 — 0 thay đổi DB)*

#### Task 1.1: Biểu đồ Doanh thu & Cơ cấu Thanh toán trên `AdminOrdersView`
- **Mô tả:** Bổ sung 2 biểu đồ trực quan ngay phía trên bảng hóa đơn của [AdminOrdersView.xaml](../CinemaManageProject/Views/Admin/AdminOrdersView.xaml) dựa trên dữ liệu đã tính trong [AdminOrdersViewModel.cs](../CinemaManageProject/ViewModels/Admin/AdminOrdersViewModel.cs): **Biểu đồ cột Doanh thu theo ngày** (nhấn màu `#E5A93C` ngày cao nhất) và **Biểu đồ Donut Cơ cấu 4 PTTT** kèm chú giải tỷ trọng.
- **Tiêu chí nghiệm thu:**
  - [ ] Cả 2 biểu đồ tự cập nhật tức thì khi đổi 5 bộ lọc (Ngày, Kênh, PTTT, Trạng thái, Từ khóa).
  - [ ] Hiển thị trạng thái rỗng gọn gàng khi bộ lọc không có đơn hiệu lực; số liệu khớp 100% KPI.
- **Tệp dự kiến chạm:** `ViewModels/Admin/AdminOrdersViewModel.cs`, `Views/Admin/AdminOrdersView.xaml`, `Helpers/ChartGeometryHelper.cs` *(nếu chọn 1A)*, `Themes/Controls.xaml`.
- **Phạm vi:** Vừa (3–4 tệp) · **Phụ thuộc:** Không.

#### Task 1.2: Xuất Báo cáo Doanh thu ra Excel (3 Sheet)
- **Mô tả:** Thêm nút **Xuất Excel** trên [AdminOrdersView.xaml](../CinemaManageProject/Views/Admin/AdminOrdersView.xaml) xuất workbook gồm 3 sheet theo đúng bộ lọc đang xem: *Tổng quan*, *Doanh thu theo phim* và *Danh sách hóa đơn* (có tiêu đề kỳ báo cáo, định dạng `#,##0 "đ"`, `AutoFilter`, hỏi mở file ngay sau khi lưu).
- **Tiêu chí nghiệm thu:**
  - [ ] Xuất được tệp `.xlsx` hợp lệ, mở trực tiếp bằng Excel không lỗi font tiếng Việt.
  - [ ] Dữ liệu 3 sheet khớp với KPI, `MovieRevenues` và `Orders` đang hiển thị; bắt lỗi nhẹ nhàng nếu tệp đích đang bị khóa.
- **Tệp dự kiến chạm:** `Helpers/ExcelReportHelper.cs`, `Views/Admin/AdminOrdersView.xaml(.cs)`, `CinemaManageProject.csproj` *(nếu chọn 2A)*, `CinemaManageProject.Tests/RoleAccessAndReportingTests.cs`.
- **Phạm vi:** Vừa (3–4 tệp) · **Phụ thuộc:** Không.

#### Task 1.3: Xem trước, In & Xuất PDF Cuống vé (kèm QR) + Phiếu Hóa đơn
- **Mô tả:** Xây dựng `Helpers/TicketPrintHelper.cs` và cửa sổ xem trước gọn `Views/PrintPreviewWindow.xaml` (in ra máy in hoặc lưu PDF qua `Microsoft Print to PDF` / `QuestPDF`) cho 3 vị trí:
  1. [StaffPosView.xaml](../CinemaManageProject/Views/Staff/StaffPosView.xaml): in phiếu hóa đơn + cuống vé ngay sau khi bán.
  2. [CustomerMyTicketsView.xaml](../CinemaManageProject/Views/Customer/CustomerMyTicketsView.xaml): in / xuất PDF cuống vé điện tử (kèm mã QR `TicketCode` nếu chọn 4A).
  3. [AdminOrdersView.xaml](../CinemaManageProject/Views/Admin/AdminOrdersView.xaml): in / xuất PDF tóm tắt báo cáo doanh thu.
- **Tiêu chí nghiệm thu:**
  - [ ] Xem trước hiển thị đủ mã đơn/mã vé, phim, phòng, ghế, giờ chiếu, giá tiền, điểm đổi/thực trả (và QR sắc nét nếu bật).
  - [ ] Bắt lỗi an toàn khi máy không có máy in hoặc người dùng hủy hộp thoại in.
- **Tệp dự kiến chạm:** `Helpers/TicketPrintHelper.cs`, `Views/PrintPreviewWindow.xaml(.cs)`, `Views/Staff/StaffPosView.xaml(.cs)`, `Views/Customer/CustomerMyTicketsView.xaml(.cs)`, `Views/Admin/AdminOrdersView.xaml(.cs)`.
- **Phạm vi:** Vừa–Lớn (5–6 tệp) · **Phụ thuộc:** Không.

#### Checkpoint 1 (Sau Phase 1)
- [ ] `dotnet build CinemaManageProject.slnx -p:UseSharedCompilation=false` → `0 Warning(s), 0 Error(s)`
- [ ] `dotnet test CinemaManageProject.slnx` → 100% pass (111 + test mới cho dữ liệu biểu đồ & xuất Excel)
- [ ] Kiểm thử giao diện WPF `0` lỗi binding XAML; mở kiểm tra file `.xlsx` và `.pdf` thực tế.

---

### Phase 2 — Hồ sơ Cá nhân, Đổi mật khẩu & Đổi ghế tại Quầy *(0 thay đổi DB)*

#### Task 2.1: Màn hình Thông tin Cá nhân & Tự đổi Mật khẩu (dùng chung 3 vai trò)
- **Mô tả:** Thêm mục **Thông tin cá nhân** ở cuối Sidebar trong [MainViewModel.cs](../CinemaManageProject/ViewModels/MainViewModel.cs) và [MainWindow.xaml.cs](../CinemaManageProject/Views/MainWindow.xaml.cs) cho cả `Admin`, `Staff`, `Customer`. Cho phép tự sửa Họ tên / Email / SĐT (đồng bộ 1-1 `Users` ↔ `Customers` trong `BEGIN IMMEDIATE`, tái sử dụng validator của `UserData`) và **Đổi mật khẩu** (bắt buộc nhập đúng mật khẩu hiện tại, xác thực & băm mới bằng `PasswordHelper`).
- **Tiêu chí nghiệm thu:**
  - [ ] Sửa thông tin cập nhật ngay tên hiển thị ở Sidebar và `App.CurrentUser` / `CustomerProfile`.
  - [ ] Đổi mật khẩu sai mật khẩu cũ bị chặn; mật khẩu mới < 6 ký tự bị chặn; đăng nhập lại bằng mật khẩu mới thành công.
- **Tệp dự kiến chạm:** `Data/UserData.cs`, `ViewModels/ProfileViewModel.cs`, `Views/ProfileView.xaml(.cs)`, `ViewModels/MainViewModel.cs`, `Views/MainWindow.xaml.cs`, `CinemaManageProject.Tests/UserAndCustomerTests.cs`.
- **Phạm vi:** Vừa (5 tệp) · **Phụ thuộc:** Không.

#### Task 2.2: Đổi ghế tại Quầy cho vé `Booked`
- **Mô tả:** Bổ sung `CheckInData.TrySwapTicketSeat(int ticketId, int newSeatId, int staffUserId)` (giao dịch `BEGIN IMMEDIATE`) và khu vực chọn ghế trống cùng suất trên [StaffCheckInView.xaml](../CinemaManageProject/Views/Staff/StaffCheckInView.xaml). Chỉ cho đổi vé đang `Booked` của hóa đơn chưa hủy, suất chưa chiếu (`OpenForSale`/`Scheduled`), sang ghế đang hoạt động (`IsActive = 1`), chưa bị đặt và **cùng hạng ghế** (`SeatType` giống ghế cũ để giữ nguyên giá vé/hóa đơn).
- **Tiêu chí nghiệm thu:**
  - [ ] Đổi ghế cập nhật `Tickets.SeatId`, giải phóng ghế cũ và khóa ghế mới nguyên tử (tận dụng `UX_Tickets_ActiveSeat`).
  - [ ] Chặn đổi vé đã `CheckedIn`/`Cancelled`, ghế bảo trì, ghế đã có người đặt hoặc ghế khác hạng.
- **Tệp dự kiến chạm:** `Data/CheckInData.cs`, `ViewModels/Staff/StaffCheckInViewModel.cs`, `Views/Staff/StaffCheckInView.xaml(.cs)`, `CinemaManageProject.Tests/CheckInTests.cs`.
- **Phạm vi:** Vừa (4 tệp) · **Phụ thuộc:** Không.

#### Checkpoint 2 (Sau Phase 2)
- [ ] `dotnet build` (`0 Warning(s), 0 Error(s)`) & `dotnet test` 100% pass (cập nhật cả test Sidebar count trong `RoleAccessAndReportingTests.cs`).
- [ ] Kiểm thử giao diện WPF tất cả màn hình cho 3 vai trò (`0` lỗi binding).

---

### Phase 3 — Lưới Lịch chiếu Tuần & Hệ thống Mã Khuyến mãi (`Vouchers`)

#### Task 3.1: Chế độ xem Lưới Lịch chiếu Tuần (7 ngày × 4 phòng)
- **Mô tả:** Trên [AdminShowtimesView.xaml](../CinemaManageProject/Views/Admin/AdminShowtimesView.xaml), thêm thanh chuyển chế độ **Danh sách | Lưới tuần** kèm nút *Tuần trước / Tuần này / Tuần sau*. Mỗi ô `(Phòng, Ngày)` liệt kê thẻ suất chiếu theo màu trạng thái (`OpenForSale`, `Scheduled`, `Completed`, `Cancelled`); bấm thẻ suất để nạp vào form sửa, bấm nút `+` trên ô ngày/phòng để mở form tạo suất điền sẵn ngày và phòng.
- **Tiêu chí nghiệm thu:**
  - [ ] Hiển thị chính xác toàn bộ suất trong 7 ngày của tuần đang chọn (dùng `CultureInfo.InvariantCulture`).
  - [ ] Thao tác tạo/sửa/xóa trên form đồng bộ ngay lại cả chế độ Danh sách lẫn Lưới tuần.
- **Tệp dự kiến chạm:** `ViewModels/Admin/AdminShowtimesViewModel.cs`, `Views/Admin/AdminShowtimesView.xaml(.cs)`.
- **Phạm vi:** Nhỏ–Vừa (2–3 tệp) · **Phụ thuộc:** Không.

#### Task 3.2: Lược đồ, Dữ liệu & Màn hình Quản trị `Vouchers` (Admin)
- **Mô tả:**
  - Cập nhật [CinemaManageDB.sql](../CinemaManageProject/Database/CinemaManageDB.sql), [SeedData.sql](../CinemaManageProject/Database/SeedData.sql) và `cinema.db`: thêm bảng `Vouchers` (`VoucherId`, `Code UNIQUE COLLATE NOCASE`, `Name`, `DiscountType` `Percent|Amount`, `DiscountValue`, `MaxDiscount`, `MinOrderAmount`, `Scope` `All|Counter|SelfService`, `StartDate`, `EndDate`, `UsageLimit`, `UsedCount`, `IsActive`) và cột liên kết trên `Orders` (`VoucherId`, `VoucherDiscountAmount`).
  - Thêm `Models/Voucher.cs`, `Data/VoucherData.cs`, `ViewModels/Admin/AdminVouchersViewModel.cs`, `Views/Admin/AdminVouchersView.xaml(.cs)` và gắn vào Sidebar Admin.
- **Tiêu chí nghiệm thu:**
  - [ ] Admin tạo/sửa/bật-tắt/xóa voucher (chặn xóa voucher đã được dùng trong `Orders` bằng `ON DELETE RESTRICT`).
  - [ ] Hiển thị tự động 5 trạng thái (*Đang hiệu lực / Sắp diễn ra / Hết lượt / Hết hạn / Tạm dừng*) và thanh tiến độ lượt dùng.
- **Tệp dự kiến chạm:** `Database/CinemaManageDB.sql`, `Database/SeedData.sql`, `Database/cinema.db`, `Models/Voucher.cs`, `Models/CinemaEnums.cs`, `Data/VoucherData.cs`, `ViewModels/Admin/AdminVouchersViewModel.cs`, `Views/Admin/AdminVouchersView.xaml(.cs)`, `ViewModels/MainViewModel.cs`, `Views/MainWindow.xaml.cs`, `CinemaManageProject.Tests/VoucherTests.cs`.
- **Phạm vi:** Lớn (tách 2 commit: DB + Data/Tests trước, ViewModel + View sau) · **Phụ thuộc:** Không.

#### Task 3.3: Áp dụng Voucher khi Đặt vé (POS & Online) + Xử lý Hủy vé
- **Mô tả:** Thêm ô nhập & nút **Áp dụng mã** trên [StaffPosView.xaml](../CinemaManageProject/Views/Staff/StaffPosView.xaml) và [CustomerBrowseView.xaml](../CinemaManageProject/Views/Customer/CustomerBrowseView.xaml). Quy ước tính rõ ràng: **Áp Voucher trước trên tạm tính → rồi đổi điểm (tối đa 50% phần còn lại sau Voucher)**. Trong `BookingData.CreateOrder` (`BEGIN IMMEDIATE`), khóa và tăng `Vouchers.UsedCount` có điều kiện `UsedCount < UsageLimit` chống vượt lượt.
- **Tiêu chí nghiệm thu:**
  - [ ] Chặn mã hết hạn, chưa tới ngày, tắt `IsActive`, đơn dưới `MinOrderAmount`, sai kênh (`Counter` vs `SelfService`) hoặc hết lượt.
  - [ ] Kiểm thử hủy một phần / hủy toàn phần cho đơn vừa có Voucher vừa có Điểm thưởng không bị âm tiền hoặc lệch hoàn điểm.
- **Tệp dự kiến chạm:** `Data/BookingData.cs`, `ViewModels/Staff/StaffPosViewModel.cs`, `ViewModels/Customer/CustomerBrowseViewModel.cs`, `Views/Staff/StaffPosView.xaml(.cs)`, `Views/Customer/CustomerBrowseView.xaml(.cs)`, `CinemaManageProject.Tests/BookingTests.cs`, `CinemaManageProject.Tests/CancelTicketTests.cs`.
- **Phạm vi:** Vừa–Lớn (5–6 tệp) · **Phụ thuộc:** Task 3.2.

#### Checkpoint 3 (Sau Phase 3)
- [ ] `dotnet build` (`0 Warning(s), 0 Error(s)`), `dotnet test` 100% pass (135+ test), kiểm thử WPF `0` lỗi binding.

---

### Phase 4 — Tùy chọn Nâng cao & Đóng gói Bảo vệ *(Chỉ làm khi đã xong Phase 1–3)*

- **Task 4.1 (Tùy chọn): Quên mật khẩu qua Email OTP (DPAPI)** — Bảng `PasswordResetOtps`, script `Configure-Gmail.ps1` mã hóa thông tin SMTP bằng Windows DPAPI, mã OTP 6 số băm `PBKDF2`, hạn 5 phút / tối đa 5 lần sai / giãn cách gửi 60 giây.
- **Task 4.2 (Tùy chọn): Bàn giao Két tiền mặt cuối ca (`CashHandovers`)** — Cho `Staff` nhập quỹ đầu ca, chi, thực đếm, đối soát tiền mặt đã bán trong ca và khóa thu tiền mặt sau khi chốt.
- **Task 4.3 (Bắt buộc sau khi hoàn tất các Phase đã chọn):** Cập nhật lại toàn bộ tài liệu ([README.md](../README.md), [REPORT.md](../REPORT.md), [AGENTS.md](../AGENTS.md), [SO_DO_LUONG.md](SO_DO_LUONG.md), [SO_DO_LUONG.html](SO_DO_LUONG.html), [erd.md](diagrams/erd.md), [use-case.md](diagrams/use-case.md)) và chụp bổ sung ảnh các màn hình mới vào `docs/screenshots/`.

---

## 4. Rủi ro & Cách Phòng ngừa

| Rủi ro | Mức độ | Biện pháp giảm thiểu |
| :--- | :---: | :--- |
| Sửa lược đồ ở Phase 3 làm lệch `cinema.db` mẫu hoặc `cinema.seed.db` trong project test | Cao | Dựng lại sạch `cinema.db` từ `CinemaManageDB.sql` + `SeedData.sql` trong cùng commit và chạy full `dotnet test` ngay lập tức. |
| Lỗi tính tiền / hoàn điểm khi đơn có **cả Voucher lẫn Điểm thưởng** rồi khách hủy 1 phần | Cao | Cố định công thức **Voucher trước → Điểm sau**, tách rõ cột giảm giá và viết unit test đối chiếu từng đồng (tương tự `CancelTicketTests`). |
| Máy chấm không cài `Microsoft Print to PDF` khi chọn Phương án 3A | Trung bình | Kiểm tra `PrinterSettings.IsValid` trước khi xuất PDF và trả thông báo hướng dẫn rõ; hoặc chọn Phương án 3B (`QuestPDF`) nếu muốn độc lập 100%. |
| Thêm mục Sidebar làm fail test đếm cứng số mục Sidebar hiện có | Thấp | Cập nhật tương ứng `RoleAccessAndReportingTests.MainViewModel_SidebarNavigation_ExposesOnlyMenusAllowedForRole` ngay trong Task 2.1 và 3.2. |

---

## 5. Quyết định cần chốt trước khi bắt đầu
1. **Phạm vi Phase muốn làm:** Làm **Phase 1 + 2**, **Phase 1 + 2 + 3**, hay chọn lẻ từng Task cụ thể?
2. **Lựa chọn thư viện ở Mục 2** *(gợi ý mặc định gọn đẹp: `1A`, `2A`, `3A`, `4A`)*.
3. **Với Task 3.3 (nếu làm Voucher):** Cho phép áp dụng **đồng thời Voucher + Đổi điểm** trên cùng 1 đơn hay mỗi đơn chỉ chọn 1 trong 2?
