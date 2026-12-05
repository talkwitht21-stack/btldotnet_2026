# ROADMAP TRIỂN KHAI HỆ THỐNG QUẢN LÝ QUÁN BI-A (ASP.NET Core MVC)

* **Phong cách mã nguồn:** Cơ bản, tường minh, dễ đọc cho người mới học ASP.NET Core MVC.
* **Quy chuẩn cố định:**
  * **Chuẩn MVC:** Thư mục `Models/` **chỉ chứa đúng 13 lớp Model** dùng `List<T>`; ViewModel đặt tại `Views/ViewModels/`.
  * **Giao diện:** **100% HTML thuần không CSS** (`<table>`, `<form>`, `<input>`, `<select>`, `<button>`, `onclick="return confirm(...)"`) — thuận tiện tự bổ sung CSS về sau.
  * **Cơ sở dữ liệu:** SQL Server (`(localdb)\MSSQLLocalDB` — `BilliardManagerDb`, 13 bảng chuẩn 3NF, tệp `BilliardManager_Database.sql`).
  * **Đáp ứng đủ 100% Yêu cầu sản phẩm:** 5 nhóm chức năng, đủ 5 tình huống LINQ, Validation Client & Server, EF Core Transaction, `try-catch`, Đăng nhập & Phân quyền, Phân trang, Chart.js & Xuất Excel.

---

## Sơ đồ lộ trình tổng thể

```mermaid
flowchart LR
    G0["GĐ 0: Nền tảng MVC (Xong)"] --> G1["GĐ 1: Đăng nhập & Nhân sự (Xong)"]
    G1 --> G2["GĐ 2: Bàn, Giá, Món, Khách (Xong)"]
    G2 --> G3["GĐ 3: Đặt bàn, Phiên & Hóa đơn (Xong)"]
    G3 --> G4["GĐ 4: Bảo trì & Sự cố (Xong)"]
    G4 --> G5["GĐ 5: Thống kê & Xuất Excel (Xong)"]
    G5 --> G6["GĐ 6: Rà soát tổng thể (Xong)"]
```

---

## Cấu trúc thư mục dự án (`MANAGERBILLARD/`)

```text
MANAGERBILLARD/
├── Data/
│   └── AppDbContext.cs              # Kết nối SQL Server + cấu hình khóa ngoại ngắn gọn (~69 dòng)
├── Models/                          # CHỈ CHỨA ĐÚNG 13 LỚP MODEL (dùng List<T>)
├── Services/                        # 2 lớp nghiệp vụ viết dạng class thường dễ đọc (không cần Interface)
│   ├── BillingService.cs            # Tính tiền giờ/combo, mở/chốt bàn, thanh toán (Transaction)
│   └── ReportService.cs             # Thống kê LINQ & xuất báo cáo Excel
├── Controllers/                     # Viết trực tiếp với AppDbContext, LINQ, ModelState, try-catch
└── Views/                           # Tầng View (100% HTML thuần không CSS)
    ├── ViewModels/                  # Các lớp ViewModel đơn giản phục vụ LINQ .Select() & Báo cáo
    ├── Shared/                      # _Layout.cshtml, _Alert.cshtml, _ValidationScriptsPartial.cshtml, Error.cshtml
    └── ...                          # Các thư mục View theo từng Controller
```

---

## Giai đoạn 0: Nền tảng cơ bản & Khung dự án MVC *(Đã hoàn thành 100%)*

* **[x] 0.1:** Dọn bỏ toàn bộ thư mục/tệp phức tạp thừa (`Common/`, `Filters/`, `Interfaces/`, `DbInitializer`).
* **[x] 0.2:** Chuẩn hóa 13 lớp Model trong `Models/` dùng `List<T>` và Data Annotations cơ bản.
* **[x] 0.3:** Viết lại `Data/AppDbContext.cs` ngắn gọn (~69 dòng).
* **[x] 0.4:** Viết lại `Program.cs` tối giản (~42 dòng: MVC, `AppDbContext`, Cookie Auth cơ bản, `/Home/Error`).
* **[x] 0.5:** Tạo `HomeController` và khung View HTML thuần 100% không CSS (`_Layout.cshtml`, `_Alert.cshtml`, `_ValidationScriptsPartial.cshtml`, `Error.cshtml`, `Home/Index.cshtml`).
* **[x] 0.6:** Đồng bộ tài liệu `Implementation_Roadmap.md`.

---

## Giai đoạn 1: Đăng nhập, Nhân sự, Phân quyền & Ca làm *(Phân hệ 6 — Đã hoàn thành 100%)*

* **[x] 1.1 — Đăng nhập, Đăng xuất & Từ chối truy cập (`AccountController` + Views):**
  * Đăng nhập bằng Cookie cơ bản, hỗ trợ cả tài khoản mẫu trong SQL (mật khẩu mặc định `123456`) và mật khẩu băm `SHA256` đơn giản.
  * Lưu `EmployeeId`, `FullName`, `Role` và danh sách mã quyền (`PermissionCode` từ bảng `RolePermissions`) vào Cookie Claims.
  * Trang `Login.cshtml` và `AccessDenied.cshtml` HTML thuần.
* **[x] 1.2 — Quản lý Nhân viên (`EmployeesController` + Views):**
  * Thêm, sửa, xem chi tiết, đổi trạng thái làm việc (`Active` / `OnLeave` / `Resigned`) cho nhân viên (chỉ dành cho `Manager`).
  * Bảng HTML ≥ 6 cột + Tìm kiếm (Mã/Tên/SĐT) + Lọc (Vai trò, Trạng thái) + Sắp xếp + Phân trang cơ bản (`Skip`/`Take`).
  * Kiểm tra trùng `EmployeeCode`, `Phone`, `Username` bằng `if` đơn giản trong Controller.
* **[x] 1.3 — Phân quyền thao tác (`RolePermissionsController` + View):**
  * Hiển thị bảng checkbox **4 Vai trò × 7 Quyền thao tác** (`CANCEL_BILL`, `EDIT_TIME`, `APPLY_DISCOUNT`, `VIEW_REPORT`, `MANAGE_USERS`, `MANAGE_TABLES`, `MANAGE_MENU`).
  * Lưu cập nhật trong 1 `BeginTransactionAsync()`.
* **[x] 1.4 — Ca trực & Bàn giao ca (`WorkShiftsController` + Views):**
  * Phân ca mới (kiểm tra không trùng nhân viên + ngày + ca), Nhận ca (`OpeningCash`), Chốt & bàn giao ca (`ClosingCash`, `HandoverToEmployeeId`, `HandoverNote`).
  * Lọc ca trực theo ngày và nhân viên bằng LINQ `.Include(...)`.

---

## Giai đoạn 2: Quản lý Bàn chơi, Bảng giá, Thực đơn & Khách hàng *(Phân hệ 1, 3, 5 — Đã hoàn thành 100%)*

* **[x] 2.1 — Bàn chơi & Khu vực (`BilliardTablesController` + Views):**
  * CRUD bàn chơi, bảng HTML ≥ 5 cột, tìm kiếm theo Mã/Tên + lọc theo Khu vực, Loại bàn, Trạng thái + sắp xếp + phân trang.
* **[x] 2.2 — Bảng giá & Gói combo (`PriceListsController` + Views):**
  * CRUD bảng giá theo Khu vực, Loại bàn, Ngày thường/Cuối tuần, Khung giờ (`EndTime > StartTime`) và Gói combo (`IsCombo`, `ComboHours`, `ComboPrice`).
* **[x] 2.3 — Thực đơn & Phụ kiện (`MenuItemsController` + Views):**
  * CRUD món ăn, đồ uống, phụ kiện; lọc theo Danh mục & tình trạng Còn/Hết; sắp xếp theo giá bán; nút đổi nhanh trạng thái Còn/Hết.
* **[x] 2.4 — Khách hàng & Thành viên (`CustomersController` + Views):**
  * CRUD khách hàng, tìm kiếm theo Tên/SĐT, lọc theo Hạng thành viên (`Standard`/`Silver`/`Gold`/`VIP`).
  * **Quan hệ Cha – Con (1-N):** Trang Chi tiết khách hàng hiển thị bảng lịch sử `CustomerTransactions`.
  * **Nghiệp vụ Nạp số dư trả trước (`TopUp`):** Cập nhật `PrepaidBalance` + ghi `CustomerTransactions` bằng `BeginTransactionAsync()`.

---

## Giai đoạn 3: Đặt bàn, Phiên chơi, Gọi món & Thanh toán *(Phân hệ 2 & 4 — Đã hoàn thành 100%)*

* **[x] 3.1 — Quản lý Đặt bàn (`BookingsController` + Views):**
  * Tạo lịch đặt (khách thành viên hoặc nhập Tên + SĐT khách vãng lai), Hủy đặt / Đánh dấu Trễ hẹn có `confirm(...)`.
  * **Nhận bàn (`CheckIn` — Transaction):** Đổi `Bookings.Status = "CheckedIn"` → `BilliardTables.Status = "Playing"` → Tạo `PlaySessions` → Tạo `Invoices` (`Unpaid`).
* **[x] 3.2 — Phiên chơi & Gọi món (`Services/BillingService.cs` + `PlaySessionsController` + Views):**
  * Trang theo dõi bàn đang trống / đang chơi / đặt trước / bảo trì.
  * Mở bàn trực tiếp, sửa giờ bắt đầu/kết thúc (kiểm tra quyền `EDIT_TIME`).
  * **Quan hệ N-N (`InvoiceDetails`):** Thêm món, sửa số lượng, xóa món gọi thêm trên hóa đơn đang mở và tự tính lại `MenuAmount`.
* **[x] 3.3 — Hóa đơn, Thanh toán & In hóa đơn (`InvoicesController` + Views):**
  * Chốt bàn & tính tiền giờ (theo khung giờ hoặc gói Combo), áp giảm giá (kiểm tra quyền `APPLY_DISCOUNT`), chọn phương thức thanh toán (`Cash`, `BankTransfer`, `EWallet`, `Card`, `PrepaidBalance`) hoặc Ghi nợ (`Debt`).
  * **Transaction tổng hợp:** Đóng phiên chơi → Trả bàn về `Available` → Lưu `Invoices` → Trừ ví trả trước / Cộng điểm tích lũy & nâng hạng thẻ cho khách thành viên.
  * Hủy hóa đơn (kiểm tra quyền `CANCEL_BILL`), tạo hóa đơn mua lẻ không chơi bàn, thu nợ hóa đơn cũ và trang In hóa đơn (`window.print()`).

---

## Giai đoạn 4: Quản lý Bảo trì & Sự cố *(Phân hệ 7 — Đã hoàn thành 100%)*

* **[x] 4.1 — Lịch sử Bảo trì & Sự cố (`MaintenanceLogsController` + Views):**
  * CRUD phiếu bảo trì bàn hoặc dụng cụ (Cơ, Bi, Đèn, Điều hòa, Khác); lọc theo loại thiết bị, trạng thái, khoảng ngày.
  * Dùng Transaction tự động chuyển bàn sang `Maintenance` khi báo hỏng bàn và trả về `Available` khi sửa xong (`Resolved`).

---

## Giai đoạn 5: Thống kê, Báo cáo Chart.js & Xuất Excel *(Đã hoàn thành 100%)*

* **[x] 5.1 — Thống kê doanh thu & Xuất báo cáo (`Services/ReportService.cs` + `ReportsController` + View):**
  * Kiểm tra quyền `VIEW_REPORT`.
  * Dùng đủ **LINQ `Where`, `OrderBy`, `Include`, `GroupBy`, `Count`, `Sum`, `Average` và `Select` sang ViewModel** (`Views/ViewModels/RevenueReportViewModel.cs`).
  * Hiển thị bảng thống kê doanh thu Tiền giờ / Tiền món theo ngày, theo khu vực/loại bàn, Top món bán chạy, chi phí bảo trì + 1 biểu đồ `Chart.js` cơ bản + nút Xuất file Excel (`.xlsx`) bằng `ClosedXML`.

---

## Giai đoạn 6: Rà soát tổng thể theo Yêu cầu sản phẩm *(Đã hoàn thành 100%)*

* **[x] 6.1 — Kiểm thử toàn diện & Đối chiếu tiêu chí chấm điểm:**
  * Kiểm tra đủ 5 nhóm chức năng, 5 tình huống LINQ thực tế, Validation cả Client & Server, `try-catch` xử lý ngoại lệ, phân quyền theo vai trò và dữ liệu mẫu 13 bảng (xem chi tiết tại `Grading_Checklist.md`).
