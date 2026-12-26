# Sơ đồ Luồng Hệ thống — CINEVERSE CINEMA

Tài liệu tổng hợp **7 sơ đồ luồng nghiệp vụ cốt lõi** của ứng dụng **CINEVERSE CINEMA** (WPF `.NET 10` + SQLite `cinema.db`), phục vụ **đọc hiểu nhanh kiến trúc**, **kiểm thử quy trình** và **đưa thẳng vào slide thuyết trình**.

> **Mẹo lấy ảnh ghép slide:** Mở tệp này trên GitHub (hoặc VS Code / mermaid.live) để render Mermaid, hoặc mở [docs/SO_DO_LUONG.html](SO_DO_LUONG.html) trực tiếp trên trình duyệt (đồng bộ tông **Warm Charcoal & Marquee Amber**, có nút **In / Lưu PDF** và chuyển đổi nền tối/sáng).

---

## 1. Tổng quan Hệ thống & Phân quyền 3 Vai trò

```mermaid
flowchart TD
    Start([Mở ứng dụng App.OnStartup]) --> Login[LoginWindow<br/>Đăng nhập / Đăng ký Hội viên]
    Login -->|Xác thực PBKDF2 thành công| Session[App.CurrentUser<br/>UserId, Role, CustomerProfile]
    Session --> Shell[MainWindow<br/>MainViewModel.BuildSidebar]

    Shell -->|Role = Admin| AdminArea["6 màn hình Quản trị:<br/>Tổng quan · Phim & Thể loại<br/>Phòng & Ghế · Lịch chiếu<br/>Hóa đơn & Doanh thu · Nhân sự"]
    Shell -->|Role = Staff| StaffArea["4 màn hình Quầy:<br/>Tổng quan quầy · Bán vé POS<br/>Soát vé Check-in · Khách hàng"]
    Shell -->|Role = Customer| CustArea["3 màn hình Hội viên:<br/>Trang chủ · Phim & Lịch chiếu<br/>Vé của tôi & Hủy vé"]

    Shell -->|Đăng xuất App.Logout| Reset[Xóa App.CurrentUser<br/>Chuyển mượt về LoginWindow]
    Reset --> Login
```

---

## 2. Đăng nhập (`COLLATE NOCASE` + `PBKDF2`) & Đăng ký Hội viên

```mermaid
flowchart TD
    A([LoginWindow]) --> Mode{Chọn thao tác}

    Mode -->|Đăng nhập| B[AuthData.Authenticate<br/>Tìm Users theo Username COLLATE NOCASE]
    B --> C{Tài khoản tồn tại<br/>và IsActive = 1?}
    C -->|Không| Err1[Báo sai thông tin<br/>hoặc tài khoản đã bị khóa]
    C -->|Có| D{PasswordHelper.VerifyPassword<br/>PBKDF2-HMAC-SHA256 FixedTimeEquals}
    D -->|Sai| Err1
    D -->|Đúng| E[Tự nâng cấp hash nếu cần<br/>Cập nhật LastLoginAt<br/>Xóa User.Password khỏi RAM]
    E --> F[Nạp CustomerProfile nếu là Customer<br/>Gọi App.CompleteLogin]

    Mode -->|Đăng ký Hội viên| G[AuthData.RegisterCustomer<br/>Kiểm tra Username, Họ tên, SĐT, Mật khẩu]
    G --> H{Dữ liệu hợp lệ và<br/>chưa trùng Username / Phone?}
    H -->|Không| Err2[Trả thông báo lỗi cụ thể<br/>không ghi DB]
    H -->|Có| I[(BEGIN IMMEDIATE<br/>INSERT Users hash PBKDF2<br/>INSERT Customers Role=Customer)]
    I --> F
```

---

## 3. Đặt vé & Chống đặt trùng ghế 2 lớp (POS `Counter` & Online `SelfService`)

```mermaid
flowchart LR
    Entry[Chọn phim & suất mở bán<br/>StaffPosView / CustomerBrowseView] --> SeatMap[BookingSeatSelectionHelper<br/>Chọn 1..10 ghế trống<br/>Chặn ghế bảo trì & đã đặt]
    SeatMap --> Checkout[Gắn hội viên, đổi điểm ≤ 50%<br/>POS: 4 PTTT + tiền thối<br/>Online: 3 PTTT cấm Cash]
    Checkout --> Tx[(BookingData.CreateOrder<br/>BEGIN IMMEDIATE + busy_timeout 5000)]

    Tx --> Verify{Kiểm tra lại trong DB:<br/>Suất OpenForSale, Phòng Active,<br/>Ghế cùng phòng & chưa có vé Active?}
    Verify -->|Không hợp lệ / Ghế vừa bị đặt| Rollback[Rollback toàn bộ giao dịch<br/>Trả lỗi chi tiết]
    Verify -->|Hợp lệ| Calc[Tự tính lại UnitPrice, giảm giá,<br/>điểm tích 1 điểm / 10.000đ & hạng thẻ]
    Calc --> Write[(INSERT Orders HD-yyyyMMdd-xxxx<br/>INSERT Tickets VE-yyMMdd-xxxx-Seat<br/>Khóa DB bởi UX_Tickets_ActiveSeat<br/>UPDATE Customers điểm, chi tiêu, hạng)]
    Write --> Done([Commit thành công<br/>Làm mới sơ đồ ghế & hồ sơ hội viên])
```

---

## 4. Hủy vé & Hoàn điểm theo tỷ lệ (`CustomerMyTickets`)

```mermaid
flowchart TD
    S([Khách chọn vé trên CustomerMyTicketsView]) --> Confirm{Xác nhận hủy vé<br/>MessageBox}
    Confirm -->|Hủy bỏ| Stop([Giữ nguyên trạng thái])
    Confirm -->|Đồng ý| Tx[(BookingData.CancelCustomerTicket<br/>BEGIN IMMEDIATE)]

    Tx --> Check{Đúng CustomerId,<br/>vé Booked, đơn chưa hủy,<br/>suất OpenForSale / Scheduled?}
    Check -->|Không đạt| Fail[Rollback & báo lý do<br/>VD: vé đã Check-in hoặc đã chiếu]
    Check -->|Đạt| CancelT[(UPDATE Tickets SET Status = Cancelled<br/>Giải phóng ghế ngay lập tức)]

    CancelT --> Remain{Đơn còn vé<br/>hiệu lực khác?}
    Remain -->|Còn vé| Partial[(Orders -> PartiallyRefunded<br/>Hoàn PointsUsed theo tỷ lệ giá vé hủy<br/>Cập nhật PointsUsed, Discount, TotalAmount)]
    Remain -->|Hết vé| Full[(Orders -> Cancelled<br/>TotalAmount = 0, PointsUsed = 0<br/>DiscountAmount = 0)]

    Partial --> Cust[(Hoàn điểm đổi tương ứng,<br/>trừ điểm đã tích & TotalSpent,<br/>tính lại hạng Tier)]
    Full --> Cust
    Cust --> Sync([Commit & gọi App.RefreshCurrentMemberProfile])
```

---

## 5. Soát vé Check-in tại rạp (`StaffCheckIn`)

```mermaid
flowchart TD
    Scan([Staff nhập / quét TicketCode]) --> Lookup[CheckInData.LookupTicketByCode<br/>Không phân biệt hoa/thường & bỏ khoảng trắng]
    Lookup --> Found{Tìm thấy vé?}
    Found -->|Không| NotFound[Hiển thị không tìm thấy mã vé]
    Found -->|Có| Show[Hiển thị thẻ đối chiếu:<br/>Phim, Phòng, Ghế, Khách, Trạng thái]

    Show --> Action[Staff bấm Xác nhận Check-in<br/>CheckInData.ConfirmCheckIn - BEGIN IMMEDIATE]
    Action --> Valid{Vé = Booked,<br/>Hóa đơn != Cancelled,<br/>Suất = OpenForSale / Scheduled?}
    Valid -->|Không| Block[Chặn check-in & báo nguyên nhân<br/>Đã soát / Vé hủy / Đơn hủy / Suất Cancelled hoặc Completed]
    Valid -->|Có| Update[(UPDATE Tickets SET Status = CheckedIn,<br/>CheckedInAt = now, CheckedInByUserId = staffId)]
    Update --> OK([Commit & cập nhật hàng chờ ưu tiên vé Booked])
```

---

## 6. Quản trị Phim, Bảo trì Ghế & Lập lịch chiếu `+15 phút` (`Admin`)

```mermaid
flowchart TD
    subgraph Movies [Phim & Thể loại — MovieData]
        M1[AdminMoviesView<br/>Thêm / sửa phim, gán nhiều thể loại, chọn poster] --> M2[(BEGIN IMMEDIATE<br/>Lưu Movies + đồng bộ MovieGenres<br/>Dọn ảnh mới copy nếu lưu DB lỗi)]
        M1 -->|Xóa phim| M3{Đã có suất chiếu?}
        M3 -->|Có| M4[Chặn bởi ON DELETE RESTRICT]
        M3 -->|Chưa| M5[(Xóa phim & CASCADE MovieGenres)]
    end

    subgraph Rooms [Phòng & Bảo trì Ghế — RoomData]
        R1[AdminRoomsView<br/>Chọn ghế trên sơ đồ 4 phòng] --> R2[RoomData.TrySetSeatActive<br/>BEGIN IMMEDIATE]
        R2 --> R3{Tắt ghế đang có vé<br/>Booked / CheckedIn ở suất mở?}
        R3 -->|Có| R4[Chặn nguyên tử, giữ ghế hoạt động]
        R3 -->|Không| R5[(Cập nhật Seats.IsActive)]
    end

    subgraph Showtimes [Lịch chiếu — ShowtimeData]
        S1[AdminShowtimesView<br/>EndTime = StartTime + Duration + 15p] --> S2[ShowtimeData.SaveShowtime<br/>BEGIN IMMEDIATE]
        S2 --> S3{Giá >= 0, End > Start,<br/>Phim != Ended, Phòng Active,<br/>Không trùng giờ cùng phòng?}
        S3 -->|Vi phạm hoặc sửa suất đã có vé| S4[Trả lỗi cụ thể, không lưu]
        S3 -->|Hợp lệ| S5[(Lưu Showtimes<br/>Chặn xóa nếu đã có vé - RESTRICT)]
    end
```

---

## 7. Hóa đơn, Doanh thu & Bảo vệ Tài khoản Quản trị (`Admin`)

```mermaid
flowchart LR
    subgraph Orders [Hóa đơn & Doanh thu — OrderData]
        O1[AdminOrdersView<br/>Lọc 5 tiêu chí: Ngày, Kênh,<br/>PTTT, Trạng thái, Từ khóa] --> O2[4 KPI động theo bộ lọc<br/>Cơ cấu 4 PTTT<br/>Phân bổ doanh thu theo phim]
        O2 --> O3[Xem chi tiết phiếu &<br/>danh sách vé của đơn chọn]
    end

    subgraph Users [Nhân sự & Tài khoản — UserData]
        U1[AdminUsersView<br/>Quản lý Staff & Customer] --> U2{Tác động Admin gốc<br/>hoặc tự khóa / tự xóa?}
        U2 -->|Có| U3[Chặn tuyệt đối bảo vệ hệ thống]
        U2 -->|Không| U4[(BEGIN IMMEDIATE<br/>Lưu hash PBKDF2, đồng bộ Users ↔ Customers<br/>Chỉ xóa cứng khi chưa có lịch sử giao dịch)]
    end
```

---

## 8. Bảng Phân quyền & Checklist Trình diễn Slide

| Vai trò | Tài khoản mẫu | Màn hình hiển thị | Điểm nhấn nên trình diễn |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin` / `Admin@123` | 6 màn hình quản trị | KPI doanh thu & lấp đầy; chặn khóa bảo trì ghế `E5` đang có vé; chặn lập suất trùng giờ (`+15p`); bảo vệ tài khoản `admin` gốc |
| **Staff** | `staff1` / `Staff@123` | 4 màn hình quầy | Chặn chọn ghế bảo trì `B1`; gắn hội viên `0901000001` & đổi điểm; tính tiền thối; check-in mã vé & chặn soát trùng lần hai |
| **Customer** | `khach1` / `Khach@123` | 3 màn hình hội viên | Duyệt phim & spotlight; tự đặt 2 ghế có đổi điểm (cấm tiền mặt); hủy 1 vé thấy hoàn điểm tỷ lệ và giải phóng ghế ngay |

### Checklist 8 bước demo gọn trong 5 phút
1. **Đăng nhập (`LoginWindow`):** Thử sai mật khẩu / bấm nút điền nhanh demo cho thấy xác thực `PBKDF2` & không phân biệt hoa/thường (`COLLATE NOCASE`).
2. **Phân quyền Sidebar (`MainWindow`):** Chuyển nhanh qua `admin` (6 mục) → `staff1` (4 mục) → `khach1` (3 mục).
3. **Bán vé POS (`StaffPosView`):** Chọn phim trên dải poster, thử ghế bảo trì `B1`, gắn `0901000001`, thanh toán tiền mặt và xuất mã vé `VE-...`.
4. **Soát vé (`StaffCheckInView`):** Quét mã vé vừa xuất → Check-in thành công → bấm lại lần 2 để thấy hệ thống chặn soát trùng.
5. **Tự đặt vé Online (`CustomerBrowseView`):** Đặt 2 ghế kèm đổi 20 điểm bằng `khach1`.
6. **Hủy vé hoàn điểm tỷ lệ (`CustomerMyTicketsView`):** Hủy 1 trong 2 vé → kiểm tra đơn thành *Hoàn một phần*, điểm đổi được hoàn lại tương ứng và ghế mở lại trên sơ đồ.
7. **Lập lịch & Bảo trì ghế (`AdminRoomsView` & `AdminShowtimesView`):** Chặn bảo trì ghế có vé `E5`; chặn suất trùng khung giờ cùng phòng (`+15 phút`).
8. **Doanh thu & Kiểm thử (`AdminOrdersView` + `dotnet test`):** Xem cơ cấu PTTT/doanh thu theo phim và chạy `dotnet test` hiển thị **111/111 test xanh**.
