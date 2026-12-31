# CINEVERSE CINEMA

**Phần mềm quản lý rạp chiếu phim và đặt vé trên Windows**

Đồ án Lập trình trực quan (IT008) · C# · WPF · .NET 10 · SQLite

CINEVERSE CINEMA hỗ trợ trọn vòng đời vận hành rạp phim trên một ứng dụng duy nhất: quản trị viên lập lịch chiếu và theo dõi doanh thu, nhân viên quầy bán vé kiêm soát vé check-in, còn hội viên tự chọn ghế trực tuyến, tích điểm và hủy vé khi cần.

![Màn hình bán vé tại quầy với dải poster phim, chọn suất và sơ đồ ghế](docs/screenshots/04-staff-pos.png)

[Chức năng](#chức-năng) · [Cài đặt & Chạy ngay](#cài-đặt--chạy-ngay) · [Tài khoản mẫu](#tài-khoản-mẫu) · [Chạy thử](#chạy-thử) · [Cấu trúc dự án](#cấu-trúc-dự-án) · [Báo cáo kỹ thuật](REPORT.md)

---

## Chức năng

Hệ thống gồm **15 màn hình** (2 cửa sổ khung và 13 màn hình nghiệp vụ), tự động phân tách không gian làm việc theo 3 vai trò (`Admin`, `Staff`, `Customer`):

| Phân hệ | Thao tác chính |
| :--- | :--- |
| **Tổng quan & Phim** *(Admin)* | Xem KPI doanh thu, tỷ lệ lấp đầy suất chiếu; quản lý phim, thể loại và ảnh poster |
| **Phòng & Lịch chiếu** *(Admin)* | Quản lý 4 phòng chiếu (354 ghế), bật/tắt bảo trì ghế an toàn; lập lịch chiếu tự cộng 15 phút dọn phòng và chống trùng khung giờ |
| **Doanh thu & Tài khoản** *(Admin)* | Tra cứu hóa đơn theo 5 bộ lọc, biểu đồ cột doanh thu theo ngày & Donut 4 PTTT, xuất báo cáo Excel 3 sheet (`.xlsx`), xem trước/in PDF; quản lý nhân sự, hội viên và bảo vệ quản trị gốc |
| **Bán vé tại quầy POS** *(Staff)* | Chọn phim, suất mở bán, nhiều ghế (Thường/VIP/Đôi), tra cứu hội viên theo SĐT, đổi điểm, tính tiền thối và xem trước/in hóa đơn kèm cuống vé mã QR |
| **Soát vé & Hội viên** *(Staff)* | Quét/nhập mã vé xác nhận check-in chống soát trùng; tra cứu, cập nhật và mở hội viên mới tại quầy |
| **Tự đặt vé & Vé của tôi** *(Customer)* | Duyệt phim đang/sắp chiếu, tự đặt vé trực tuyến, xem cuống vé điện tử kèm mã QR check-in, in/xuất PDF vé và hủy vé chưa chiếu có hoàn điểm theo tỷ lệ |
| **5 Giao diện 4 mùa + Nguyên bản** *(Toàn app)* | Chuyển đổi tức thì 5 chủ đề (**Xuân · Hạ · Thu · Đông · Nguyên bản**) ngay trên thanh trên cùng và màn hình đăng nhập, tự lưu lựa chọn |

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

- Lệnh `dotnet test` chạy trọn bộ **116 ca kiểm thử tự động (`xUnit`)** trên 11 lớp kiểm thử (xác thực, đặt vé chống trùng ghế, hủy vé hoàn điểm tỷ lệ, check-in, CRUD phim/phòng/suất/người dùng, phân quyền, biểu đồ, xuất Excel, mã QR/in ấn, 5 giao diện và rollback giao dịch) bằng bản sao `cinema.db` tự khôi phục sạch trước mỗi test.
- **Đóng gói bản tải ngay (Windows Portable, không cần cài .NET 10):** chạy `.\scripts\publish-release.cmd` để tạo tệp `dist\CineverseCinema-win-x64-v1.0.0.zip` (hoặc tải trực tiếp từ mục **Releases** trên GitHub khi gắn tag `v*`).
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
| [CinemaManageProject.Tests](CinemaManageProject.Tests/) | Bộ 111 ca kiểm thử tự động `xUnit` trên 10 lớp kiểm thử |
| [docs](docs/) | Sơ đồ luồng nghiệp vụ (`SO_DO_LUONG.md`/`.html`), sơ đồ Use Case, ERD và ảnh màn hình |

---

## Làm mới hoặc xóa dữ liệu mẫu

Khi chạy ứng dụng, tệp [cinema.db](CinemaManageProject/Database/cinema.db) được sao chép sang thư mục thực thi `CinemaManageProject\bin\Debug\net10.0-windows\Database\cinema.db`.

| Trường hợp | Thao tác |
| :--- | :--- |
| **Đưa dữ liệu thử nghiệm về trạng thái ban đầu** | Đóng ứng dụng, xóa bản sao runtime trong `bin\Debug\...\Database\cinema.db` rồi chạy lại `dotnet run` |
| **Tạo CSDL trống chỉ có 10 bảng** | Đóng ứng dụng, xóa cả 2 tệp `cinema.db` rồi chạy `CinemaManageDB.sql` qua `sqlite3` |
| **Nạp lại toàn bộ dữ liệu mẫu** | Chạy tiếp `SeedData.sql` vào tệp `cinema.db` trống vừa tạo |

```powershell
# 1. Làm mới nhanh dữ liệu demo ban đầu (đóng app trước)
Remove-Item -Force CinemaManageProject\bin\Debug\net10.0-windows\Database\cinema.db
dotnet run --project CinemaManageProject\CinemaManageProject.csproj

# 2. Tạo CSDL trống từ lược đồ (cần sqlite3 CLI)
Remove-Item -Force CinemaManageProject\Database\cinema.db -ErrorAction SilentlyContinue
Remove-Item -Force CinemaManageProject\bin\Debug\net10.0-windows\Database\cinema.db -ErrorAction SilentlyContinue
Get-Content -Raw CinemaManageProject\Database\CinemaManageDB.sql | sqlite3 CinemaManageProject\Database\cinema.db

# 3. (Tùy chọn) Nạp lại toàn bộ dữ liệu mẫu
Get-Content -Raw CinemaManageProject\Database\SeedData.sql | sqlite3 CinemaManageProject\Database\cinema.db
```

---

## Xử lý lỗi thường gặp

| Hiện tượng | Cách kiểm tra |
| :--- | :--- |
| **Không build được hoặc báo sai SDK / HĐH** | Kiểm tra máy đang dùng Windows 10/11 và đã cài **.NET 10 SDK** (`dotnet --version`). Ứng dụng dùng WPF (`net10.0-windows`), không chạy trên macOS/Linux. |
| **Không xóa được `cinema.db` (file đang bị chiếm dụng)** | Đóng hoàn toàn cửa sổ CINEVERSE CINEMA (hoặc tiến trình `CinemaManageProject.exe` trong Task Manager) rồi xóa lại. |
| **Muốn khôi phục lại ghế/vé/điểm sau khi thử nghiệm** | Chạy lệnh mục 1 ở phần *Làm mới hoặc xóa dữ liệu mẫu* ở trên — dữ liệu sẽ quay về đúng trạng thái gốc. |
| **Báo không tìm thấy lệnh `sqlite3`** | Chỉ cần `sqlite3` CLI nếu muốn tự tạo DB trống; để chạy ứng dụng và chạy `dotnet test` thông thường **không cần cài `sqlite3`**. |
