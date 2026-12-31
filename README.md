# CINEVERSE CINEMA

**Phần mềm quản lý rạp chiếu phim và đặt vé trên Windows**

Đồ án Lập trình trực quan (IT008) · C# · WPF · .NET 10 · SQLite

CINEVERSE CINEMA hỗ trợ trọn vòng đời vận hành rạp phim trên một ứng dụng duy nhất: quản trị viên lập lịch chiếu và theo dõi doanh thu, nhân viên quầy bán vé kiêm soát vé check-in, còn hội viên tự chọn ghế trực tuyến, tích điểm và hủy vé khi cần.

![Màn hình bán vé tại quầy với dải poster phim, chọn suất và sơ đồ ghế](docs/screenshots/04-staff-pos.png)

[Chức năng](#chức-năng) · [Cài đặt & Chạy ngay](#cài-đặt--chạy-ngay) · [Tài khoản mẫu](#tài-khoản-mẫu) · [Chạy thử](#chạy-thử) · [Cấu trúc dự án](#cấu-trúc-dự-án) · [Báo cáo kỹ thuật](REPORT.md) · [Hướng dẫn đóng góp](CONTRIBUTING.md)

---

## Chức năng

Hệ thống gồm **16 màn hình** (2 cửa sổ khung và 14 màn hình nghiệp vụ), tự động phân tách không gian làm việc theo 3 vai trò (`Admin`, `Staff`, `Customer`):

| Phân hệ | Thao tác chính |
| :--- | :--- |
| **Tổng quan & Phim** *(Admin)* | Xem KPI doanh thu, tỷ lệ lấp đầy suất chiếu; quản lý phim, thể loại và ảnh poster |
| **Phòng & Lịch chiếu** *(Admin)* | Quản lý 4 phòng chiếu (354 ghế), tạm đóng/mở lại phòng & bảo trì ghế an toàn; lập lịch chiếu **Lưới tuần 7×4**, tùy chỉnh giá vé cơ bản, tự cộng 15 phút dọn phòng và chống trùng khung giờ |
| **Doanh thu & Tài khoản** *(Admin)* | Tra cứu hóa đơn theo 5 bộ lọc, biểu đồ cột doanh thu theo ngày & Donut 4 PTTT, xuất báo cáo Excel 3 sheet (`.xlsx`), xem trước/in PDF; quản lý nhân sự, hội viên và bảo vệ quản trị gốc |
| **Bán vé tại quầy POS** *(Staff)* | Chọn phim, suất mở bán, nhiều ghế (Thường/VIP/Đôi), tra cứu hội viên theo SĐT, đổi điểm, tính tiền thối và xem trước/in hóa đơn kèm cuống vé mã QR |
| **Soát vé & Hội viên** *(Staff)* | Quét/nhập mã vé xác nhận check-in chống soát trùng, **đổi ghế cùng hạng**, **hủy vé tại quầy** (hỗ trợ cả khách vãng lai); tra cứu, cập nhật và mở hội viên mới |
| **Tự đặt vé & Vé của tôi** *(Customer)* | Duyệt phim đang/sắp chiếu, thanh tiến trình hạng hội viên, tự đặt vé trực tuyến & **in vé QR / PDF ngay sau khi đặt**, xem cuống vé điện tử và hủy vé hoàn điểm theo tỷ lệ |
| **Hồ sơ cá nhân & Mật khẩu** *(3 vai trò)* | Tự cập nhật thông tin cá nhân (đồng bộ `Users` ↔ `Customers`) và đổi mật khẩu bảo mật `PBKDF2-HMAC-SHA256` |
| **Đăng nhập 2 cột & 4 mùa hoạt ảnh** *(Toàn app)* | Màn hình đăng nhập 2 cột điện ảnh có showcase 3 poster, hiện/ẩn mật khẩu, nút chọn nhanh 5 chủ đề (**Xuân hoa anh đào · Hạ nắng & sóng · Thu lá phong · Đông tuyết băng · Nguyên bản không trang trí**) |

| Tổng quan Quản trị (Admin) | Tự đặt vé trực tuyến (Customer) |
| :---: | :---: |
| ![Dashboard Quản trị](docs/screenshots/02-admin-dashboard.png) | ![Tự đặt vé trực tuyến](docs/screenshots/06-customer-browse.png) |

[Xem đủ 6 ảnh màn hình](docs/screenshots/) · [Sơ đồ luồng nghiệp vụ](docs/SO_DO_LUONG.md) · [Bản HTML in slide](docs/SO_DO_LUONG.html) · [Sơ đồ Use Case](docs/diagrams/use-case.md) · [Sơ đồ ERD](docs/diagrams/erd.md)

---

## Cài đặt & Chạy ngay

Yêu cầu **Windows 10/11** và **.NET 10 SDK** (`net10.0-windows`). Cơ sở dữ liệu SQLite mẫu đã đóng gói sẵn trong dự án — không cần cài SQL Server hay cấu hình thêm.

```powershell
dotnet build CinemaManageProject.slnx
dotnet test CinemaManageProject.slnx
dotnet run --project CinemaManageProject\CinemaManageProject.csproj
```

- Lệnh `dotnet test` chạy trọn bộ **140 ca kiểm thử tự động (`xUnit`)** trên 12 lớp kiểm thử (xác thực, đặt vé chống trùng ghế, hủy vé hoàn điểm tỷ lệ, check-in, đổi ghế/hủy vé tại quầy, hồ sơ & đổi mật khẩu, CRUD phim/phòng/suất/lưới tuần/người dùng, phân quyền, kiểm tra dữ liệu đầu vào, tái tạo DB từ tài nguyên nhúng, nạp poster nhúng, biểu đồ, xuất Excel, mã QR/in ấn, 5 giao diện và rollback giao dịch) bằng bản sao `cinema.db` tự khôi phục sạch trước mỗi test.
- **Đóng gói bản tải ngay (Windows Portable, không cần cài .NET 10):** chạy `.\scripts\publish-release.cmd -Version 1.1.1` để tạo tệp `dist\CineverseCinema-win-x64-v1.1.1.zip` (hoặc tải trực tiếp từ mục **Releases** trên GitHub khi gắn tag `v*`). File `CinemaManageProject.exe` đã nhúng sẵn SQL & poster dự phòng và tự chuyển dữ liệu sang `%LocalAppData%\CineverseCinema\Database\cinema.db` nếu lỡ chạy lẻ trực tiếp trong file `.zip`.
- Mở solution [CinemaManageProject.slnx](CinemaManageProject.slnx) trong Visual Studio hỗ trợ .NET 10 và nhấn **F5** nếu muốn chạy qua IDE.

---

## Tài khoản mẫu

> [!NOTE]
> Toàn bộ tài khoản bên dưới nằm trong dữ liệu mẫu ([SeedData.sql](CinemaManageProject/Database/SeedData.sql)), mật khẩu lưu DB đã băm `PBKDF2-HMAC-SHA256`, **chỉ dùng cho mục đích học tập và trình diễn đồ án**. Màn hình đăng nhập cũng có sẵn 3 nút điền nhanh cho từng vai trò.

| Vai trò | Tên đăng nhập | Mật khẩu | Chức năng nên thử |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin` | `Admin@123` | Tổng quan KPI, lập lịch chiếu (`+15p`), bảo trì ghế, xem doanh thu theo phim |
| **Staff** | `staff1` | `Staff@123` | Bán vé quầy POS, tra cứu hội viên, soát vé check-in (`staff1..3`) |
| **Customer** | `khach1` | `Khach@123` | Hội viên Silver (180 điểm, SĐT `0901000001`): tự đặt vé online & hủy vé (`khach1..25`) |

---

## Chạy thử

**1. Bán vé tại quầy & Soát vé Check-in.** Đăng nhập bằng `staff1`, mở **Bán vé tại quầy**, chọn một suất đang mở bán rồi chọn ghế trống (thử bấm ghế `B1` ở Phòng 1 để thấy hệ thống chặn ghế bảo trì). Nhập SĐT `0901000001` để gắn hội viên `khach1`, chọn **Tiền mặt** và hoàn tất xuất phiếu. Lấy mã vé `VE-...` vừa tạo, mở **Soát vé check-in**, nhập mã và xác nhận check-in.

**2. Hội viên tự đặt vé & Hủy vé hoàn điểm tỷ lệ.** Đăng nhập bằng `khach1`, mở **Phim & lịch chiếu**, chọn 2 ghế trống trên suất mở bán, nhập đổi 20 điểm và thanh toán trực tuyến. Mở **Vé của tôi**, chọn 1 trong 2 vé vừa đặt và bấm **Hủy vé**: hóa đơn tự chuyển sang *Hoàn một phần*, ghế được giải phóng ngay và phần điểm đổi của vé hủy được hoàn lại tương ứng.

**3. Khóa bảo trì ghế & Chống trùng lịch chiếu.** Đăng nhập bằng `admin`, mở **Phòng & sơ đồ ghế** → chọn **Phòng 1** → bấm ghế `E5` (đang có vé đặt) rồi thử chuyển bảo trì để thấy hệ thống chặn nguyên tử. Sau đó mở **Lịch chiếu**, thử thêm suất trùng khung giờ trong cùng phòng để kiểm chứng cơ chế chống trùng lịch (`+15 phút` dọn phòng).

---

## Cấu trúc dự án

Chi tiết từng tệp mã nguồn, 49 style Dark Theme **Warm Charcoal & Marquee Amber**, ràng buộc khóa ngoại và giao dịch SQLite xem tại [REPORT.md](REPORT.md). Quy chuẩn kỹ thuật cho lập trình viên và AI agent xem tại [AGENTS.md](AGENTS.md).

| Thư mục | Nội dung |
| :--- | :--- |
| [CinemaManageProject/Views](CinemaManageProject/Views/) | 2 cửa sổ khung (`LoginWindow`, `MainWindow`) và 13 màn hình XAML phân theo 3 vai trò |
| [CinemaManageProject/ViewModels](CinemaManageProject/ViewModels/) | 17 ViewModel (`CommunityToolkit.Mvvm`), tách sạch khỏi SQL và dùng chung helper đặt ghế |
| [CinemaManageProject/Data](CinemaManageProject/Data/) | 10 lớp truy cập SQLite bằng `Dapper` (SQL tham số hóa, giao dịch ghi `BEGIN IMMEDIATE`) |
| [CinemaManageProject/Helpers](CinemaManageProject/Helpers/) & [Models](CinemaManageProject/Models/) | Kết nối DB, băm mật khẩu `PBKDF2`, định dạng, nạp poster; 11 enum và 10 lớp thực thể |
| [CinemaManageProject/Themes](CinemaManageProject/Themes/) & [Posters](CinemaManageProject/Posters/) | Hệ thống style tập trung `Controls.xaml` (`WPF-UI`) và 15 ảnh poster phim mẫu |
| [CinemaManageProject/Database](CinemaManageProject/Database/) | Lược đồ 10 bảng `CinemaManageDB.sql`, dữ liệu mẫu `SeedData.sql` và tệp chạy `cinema.db` |
| [CinemaManageProject.Tests](CinemaManageProject.Tests/) | Bộ 140 ca kiểm thử tự động `xUnit` trên 12 lớp kiểm thử |
| [scripts](scripts/) | Script dựng lại / làm mới `cinema.db` từ SQL nguồn không cần cài `sqlite3` |
| [docs](docs/) | Sơ đồ luồng nghiệp vụ (`SO_DO_LUONG.md`/`.html`), sơ đồ Use Case, ERD và ảnh màn hình |

---

## Làm mới hoặc xóa dữ liệu mẫu

Khi chạy ứng dụng, tệp [cinema.db](CinemaManageProject/Database/cinema.db) được sao chép sang thư mục thực thi `CinemaManageProject\bin\Debug\net10.0-windows\Database\cinema.db`. Bạn có thể tái tạo trực tiếp từ [CinemaManageDB.sql](CinemaManageProject/Database/CinemaManageDB.sql) và [SeedData.sql](CinemaManageProject/Database/SeedData.sql) **mà không cần cài `sqlite3.exe`**:

| Trường hợp | Thao tác |
| :--- | :--- |
| **Đưa dữ liệu thử nghiệm về trạng thái ban đầu** | Đóng ứng dụng rồi chạy `.\scripts\rebuild-db.cmd -RuntimeOnly` |
| **Dựng lại `cinema.db` kèm dữ liệu mẫu ngày hôm nay** | Đóng ứng dụng rồi chạy `.\scripts\rebuild-db.cmd` |
| **Tạo CSDL trống chỉ có 10 bảng** | Đóng ứng dụng rồi chạy `.\scripts\rebuild-db.cmd -SchemaOnly` |

```powershell
# 1. Làm mới nhanh bản runtime trong bin/ (đóng app trước)
.\scripts\rebuild-db.cmd -RuntimeOnly

# 2. Dựng lại cinema.db từ CinemaManageDB.sql + SeedData.sql (không cần sqlite3 CLI)
.\scripts\rebuild-db.cmd

# 3. Tạo CSDL trống chỉ gồm 10 bảng lược đồ
.\scripts\rebuild-db.cmd -SchemaOnly
```

---

## Xử lý lỗi thường gặp

| Hiện tượng | Cách kiểm tra |
| :--- | :--- |
| **Không build được hoặc báo sai SDK / HĐH** | Kiểm tra máy đang dùng Windows 10/11 và đã cài **.NET 10 SDK** (`dotnet --version`). Ứng dụng dùng WPF (`net10.0-windows`), không chạy trên macOS/Linux. |
| **Không xóa được `cinema.db` (file đang bị chiếm dụng)** | Đóng hoàn toàn cửa sổ CINEVERSE CINEMA (hoặc tiến trình `CinemaManageProject.exe` trong Task Manager) rồi xóa lại. |
| **Muốn khôi phục lại ghế/vé/điểm sau khi thử nghiệm** | Chạy lệnh mục 1 ở phần *Làm mới hoặc xóa dữ liệu mẫu* ở trên — dữ liệu sẽ quay về đúng trạng thái gốc. |
| **Báo không tìm thấy lệnh `sqlite3` hoặc bị chặn PowerShell script** | Dùng `.\scripts\rebuild-db.cmd` (đã bọc sẵn `-ExecutionPolicy Bypass` và dùng trực tiếp `Microsoft.Data.Sqlite`), **không cần cài `sqlite3`**. |
