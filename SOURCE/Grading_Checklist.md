# BẢNG ĐỐI CHIẾU YÊU CẦU SẢN PHẨM & HƯỚNG DẪN BẢO VỆ ĐỒ ÁN

* **Dự án:** `MANAGERBILLARD` — Hệ thống Quản lý Quán Bi-A (ASP.NET Core MVC + EF Core + SQL Server)
* **Cơ sở dữ liệu:** `(localdb)\MSSQLLocalDB` — `BilliardManagerDb` (13 bảng chuẩn 3NF, 65 bản ghi mẫu)
* **Tài khoản đăng nhập thử nghiệm (Mật khẩu chung: `123456`):**
  * **Admin duy nhất:** `admin` *(toàn quyền quản trị)*
  * **Nhân viên thu ngân:** `thungan01` *(có quyền `APPLY_DISCOUNT`)*
  * **Nhân viên phục vụ:** `phucvu01`

---

## 1. Yêu cầu chức năng (Đủ 5/5 nhóm bắt buộc)

| Nhóm yêu cầu | Vị trí minh chứng trong mã nguồn |
| :--- | :--- |
| **1. Quản lý dữ liệu chính** *(Thêm, sửa, xóa, xem chi tiết, bảng HTML ≥ 4 cột)* | `BilliardTablesController`, `PriceListsController`, `MenuItemsController`, `CustomersController`, `EmployeesController`, `MaintenanceLogsController` *(mỗi bảng đều hiển thị từ 7 đến 10 cột)*. |
| **2. Quản lý dữ liệu liên quan** *(Cha–Con 1-N & N-N)* | • **Quan hệ N–N:** Gọi thêm/sửa/xóa món trên hóa đơn tại `PlaySessionsController` (`AddItem`, `UpdateItemQuantity`, `RemoveItem` trên bảng trung gian `InvoiceDetails`).<br>• **Quan hệ 1–N:** Hồ sơ khách hàng kèm lịch sử điểm/ví (`Customers/Details`), Bàn chơi kèm phiên chơi & bảo trì (`BilliardTables/Details`), Nhân viên kèm ca trực (`Employees/Details`). |
| **3. Tìm kiếm, lọc và sắp xếp** *(≥ 2 tiêu chí qua query string/form + LINQ)* | Tất cả các trang danh sách (`Employees`, `BilliardTables`, `PriceLists`, `MenuItems`, `Customers`, `Bookings`, `PlaySessions`, `Invoices`, `WorkShifts`, `MaintenanceLogs`) đều dùng `<form method="get">` kết hợp tìm kiếm từ khóa + 2–3 bộ lọc dropdown + sắp xếp + phân trang. |
| **4. Quản lý nghiệp vụ / giao dịch** *(Có `BeginTransactionAsync` đảm bảo nhất quán)* | • **Mở bàn / Nhận bàn đặt trước:** `BookingsController.CheckIn`, `PlaySessionsController.Open`.<br>• **Chốt bàn & Thanh toán + Trừ ví + Tích điểm:** `InvoicesController.Checkout`.<br>• **Nạp ví trả trước:** `CustomersController.TopUp`.<br>• **Đồng bộ bảo trì bàn:** `MaintenanceLogsController.Create / Edit`.<br>• **Lưu ma trận phân quyền:** `RolePermissionsController.Save`. |
| **5. Thống kê, báo cáo** *(LINQ tổng hợp + bảng + biểu đồ Chart.js)* | `Services/ReportService.cs`, `Controllers/ReportsController.cs`, `Views/Reports/Index.cshtml` *(bảng thống kê theo ngày, khu vực, loại bàn, top món bán chạy, chi phí bảo trì + Biểu đồ cột & Biểu đồ tròn Chart.js)*. |

---

## 2. Yêu cầu sử dụng LINQ (Đủ 5/5 tình huống bắt buộc)

| Tình huống LINQ | Vị trí minh chứng cụ thể khi vấn đáp |
| :--- | :--- |
| **1. Lọc dữ liệu (`Where`)** | `EmployeesController.Index`, `BilliardTablesController.Index`, `InvoicesController.Index`, `ReportService.GetRevenueReportAsync`... |
| **2. Sắp xếp (`OrderBy` / `OrderByDescending` / `ThenBy`)** | `BilliardTablesController.Index` (`OrderBy(t => t.Area).ThenBy(t => t.TableCode)`), `PlaySessionsController.Index`, `ReportService.GetRevenueReportAsync` (`OrderByDescending(...).ThenByDescending(...)`). |
| **3. Chuyển đổi sang ViewModel (`Select`)** | `Services/ReportService.cs` — chiếu trực tiếp kết quả truy vấn sang `DailyRevenueItem`, `GroupRevenueItem`, `TopMenuItem`, `MaintenanceCostItem` trong `Views/ViewModels/`. |
| **4. Truy vấn ≥ 2 bảng (`Include` / `ThenInclude`)** | `PlaySessionsController.Details` (`Include(s => s.Invoice).ThenInclude(i => i.InvoiceDetails).ThenInclude(d => d.MenuItem)`), `CustomersController.Details`, `InvoicesController.Checkout`. |
| **5. Nhóm & Tổng hợp (`GroupBy`, `Count`, `Sum`, `Average`)** | `Services/ReportService.cs` — dùng đủ cả 4 toán tử `CountAsync()`, `SumAsync()`, `AverageAsync()`, và `GroupBy(...)` theo Ngày, Khu vực, Loại bàn, Món ăn, Thiết bị bảo trì. |

---

## 3. Yêu cầu Giao diện, CSDL, Kỹ thuật & Mở rộng

* **Giao diện MVC:**
  * Dùng chung `_Layout.cshtml`, Partial View `_Alert.cshtml` (hiện `TempData["Success"]` / `TempData["Error"]`) và `_ValidationScriptsPartial.cshtml`.
  * **100% HTML thuần không CSS** (không `class`, không `style`, dễ dàng tự gắn giao diện riêng về sau).
  * Có hộp thoại xác nhận `onclick="return confirm('...');"` trước mọi thao tác xóa, hủy bill, chốt bàn, chốt ca, nạp ví.
* **Cơ sở dữ liệu SQL Server:**
  * 13 bảng chuẩn **3NF** trong `BilliardManager_Database.sql` kèm `PK`, `FK`, `NOT NULL`, `UNIQUE`, `CHECK`, `Computed Column` (`TotalAmount`, `LineTotal`), `Filtered Unique Index` và **5 bản ghi mẫu / bảng**.
* **Kỹ thuật & Kiến trúc:**
  * Thư mục `Models/` chỉ chứa đúng 13 lớp Model dùng `List<T>`.
  * Kiểm tra dữ liệu cả Client (`jQuery Validation`) và Server (`Data Annotations` + `ModelState.IsValid` + kiểm tra trùng lặp / ràng buộc nghiệp vụ).
  * Mọi thao tác cập nhật CSDL đều bọc `try-catch` kèm Middleware bắt lỗi toàn cục `/Home/Error`.
  * Tách lớp nghiệp vụ OOP rõ ràng tại `Services/BillingService.cs` và `Services/ReportService.cs`.
* **Tính năng mở rộng đã hoàn thiện:**
  1. Đăng nhập Cookie + Phân quyền theo Vai trò (`Manager`) và Quyền thao tác chi tiết (`CANCEL_BILL`, `EDIT_TIME`, `APPLY_DISCOUNT`, `VIEW_REPORT`, `MANAGE_USERS`, `MANAGE_TABLES`, `MANAGE_MENU`).
  2. Phân trang (`Skip` / `Take`) trên toàn bộ danh sách.
  3. Xuất báo cáo doanh thu ra tệp **Excel (`.xlsx`)** 4 Sheet bằng `ClosedXML`.
  4. Trang **In hóa đơn** riêng (`Invoices/Print`) và **In báo cáo** (`window.print()`).
