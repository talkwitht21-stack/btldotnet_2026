# ĐẶC TẢ CƠ SỞ DỮ LIỆU — HỆ THỐNG QUẢN LÝ QUÁN BI-A

* **Hệ quản trị CSDL:** Microsoft SQL Server
* **Công nghệ tích hợp:** ASP.NET Core MVC + Entity Framework Core + LINQ
* **Phạm vi nghiệp vụ:** Bàn chơi & Khu vực, Phiên chơi & Đặt bàn, Thực đơn, Hóa đơn & Thanh toán, Khách hàng & Thành viên, Nhân sự & Phân quyền, Bảo trì & Sự cố *(không bao gồm IoT và quản lý Kho)*.
* **Mức chuẩn hóa:** Đạt chuẩn **3NF (Third Normal Form)** — tổng cộng **13 bảng**.

---

## 1. Tổng quan kiến trúc & Quy ước đặt tên

### 1.1. Quy ước chung
* **Tên bảng:** Danh từ số nhiều dạng `PascalCase` (khớp trực tiếp với `DbSet<T>` trong EF Core).
* **Khóa chính (PK):** Kiểu `INT IDENTITY(1,1)`, đặt tên `<TênThựcThể>Id` (trừ bảng khóa ghép `RolePermissions`).
* **Kiểu dữ liệu chuẩn:**
  * Tiền tệ: `DECIMAL(18, 2)`.
  * Chuỗi tiếng Việt: `NVARCHAR(...)`; mã định danh/SĐT/tài khoản: `VARCHAR(...)`.
  * Thời gian: `DATETIME2(0)`, `DATE`, `TIME(0)`.
  * Giá trị phân loại: Lưu mã tiếng Anh chuẩn Enum C# kèm ràng buộc `CHECK` (hiển thị nhãn tiếng Việt tại tầng View).
* **Chiến lược xóa (`ON DELETE`):**
  * Dùng `ON DELETE NO ACTION` cho các quan hệ nghiệp vụ để bảo toàn lịch sử giao dịch và tránh lỗi *Multiple Cascade Paths* của SQL Server; áp dụng xóa mềm qua cờ `IsActive` / `EmploymentStatus`.
  * Dùng `ON DELETE CASCADE` cho `InvoiceDetails` khi xóa bản ghi `Invoices` nháp.

### 1.2. Sơ đồ quan hệ thực thể (ERD)

```mermaid
erDiagram
    BilliardTables ||--o{ Bookings : "booked"
    BilliardTables ||--o{ PlaySessions : "hosts"
    BilliardTables ||--o{ MaintenanceLogs : "maintained"
    Bookings ||--o| PlaySessions : "converts to"
    PriceLists ||--o{ PlaySessions : "applies"

    Customers ||--o{ Bookings : "books"
    Customers ||--o{ PlaySessions : "plays"
    Customers ||--o{ Invoices : "billed"
    Customers ||--o{ CustomerTransactions : "points/wallet"

    PlaySessions ||--o| Invoices : "generates"
    Invoices ||--o{ InvoiceDetails : "contains (N-N)"
    MenuItems ||--o{ InvoiceDetails : "ordered in (N-N)"
    Invoices ||--o{ CustomerTransactions : "triggers"

    Employees ||--o{ WorkShifts : "works"
    Employees ||--o{ Bookings : "creates"
    Employees ||--o{ PlaySessions : "opens/closes"
    Employees ||--o{ Invoices : "collects"
    Employees ||--o{ CustomerTransactions : "records"
    Employees ||--o{ MaintenanceLogs : "handles"
    RolePermissions }o..o{ Employees : "via Role"
```

---

## 2. Danh mục 13 bảng dữ liệu

| STT | Tên bảng | Phân hệ | Mô tả ngắn |
| :-: | :--- | :--- | :--- |
| 1 | `BilliardTables` | Bàn chơi & Khu vực | Danh sách bàn Bi-A, khu vực, loại bàn và trạng thái |
| 2 | `PriceLists` | Bàn chơi & Khu vực | Bảng giá theo khu vực, loại bàn, khung giờ, ngày và combo |
| 3 | `Employees` | Nhân sự & Phân quyền | Thông tin nhân viên, tài khoản đăng nhập và vai trò |
| 4 | `RolePermissions` | Nhân sự & Phân quyền | Phân quyền thao tác chi tiết theo từng vai trò |
| 5 | `WorkShifts` | Nhân sự & Phân quyền | Lịch trực, chấm công ca và biên bản bàn giao ca |
| 6 | `Customers` | Khách hàng & Thành viên | Hồ sơ khách hàng, hạng thành viên, điểm và ví trả trước |
| 7 | `Bookings` | Phiên chơi & Đặt bàn | Lịch đặt bàn trước và tiền đặt cọc |
| 8 | `PlaySessions` | Phiên chơi & Đặt bàn | Theo dõi phiên chơi thực tế, giờ mở/chốt và đơn giá áp dụng |
| 9 | `MenuItems` | Thực đơn | Danh mục đồ uống, đồ ăn, phụ kiện và tình trạng còn/hết |
| 10 | `Invoices` | Hóa đơn & Thanh toán | Hóa đơn tổng hợp tiền giờ, tiền món, giảm giá và thanh toán |
| 11 | `InvoiceDetails` | Hóa đơn & Thanh toán | Chi tiết món gọi thêm *(bảng trung gian N-N)* |
| 12 | `CustomerTransactions` | Khách hàng & Thành viên | Nhật ký tích/tiêu điểm và nạp/chi số dư trả trước |
| 13 | `MaintenanceLogs` | Bảo trì & Sự cố | Lịch sử báo hỏng, sửa chữa bàn và dụng cụ |

---

## 3. Đặc tả chi tiết từng bảng (Data Dictionary)

### 3.1. Bảng `BilliardTables` (Bàn chơi & Khu vực)
Lưu trữ danh mục bàn Bi-A và trạng thái vận hành hiện tại.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `TableId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã định danh tự tăng của bàn |
| `TableCode` | `VARCHAR(20)` | NO | `UNIQUE` | Mã bàn hiển thị (VD: `POOL-01`, `VIP-02`) |
| `TableName` | `NVARCHAR(100)` | NO | | Tên bàn |
| `Area` | `NVARCHAR(30)` | NO | `CHECK IN ('Standard', 'VIP', 'PrivateRoom')` | Khu vực (Thường, VIP, Phòng riêng) |
| `TableType` | `NVARCHAR(30)` | NO | `CHECK IN ('Pool', 'Carom', 'Snooker')` | Loại bàn (Pool, Carom/3 băng, Snooker) |
| `Status` | `NVARCHAR(20)` | NO | `DEFAULT 'Available'`, `CHECK IN ('Available', 'Playing', 'Reserved', 'Maintenance')` | Trạng thái hiện tại (Trống, Đang chơi, Đặt trước, Bảo trì) |
| `IsActive` | `BIT` | NO | `DEFAULT 1` | Cờ hoạt động (`1`: đang sử dụng, `0`: ngừng sử dụng) |

---

### 3.2. Bảng `PriceLists` (Bảng giá & Gói combo)
Quản lý đơn giá theo khu vực, loại bàn, ngày thường/cuối tuần, khung giờ hoặc gói combo.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `PriceListId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã định danh bảng giá |
| `PriceName` | `NVARCHAR(150)` | NO | | Tên gói giá (VD: *Pool Thường - Giờ vàng tối*) |
| `Area` | `NVARCHAR(30)` | NO | `CHECK IN ('Standard', 'VIP', 'PrivateRoom')` | Khu vực áp dụng |
| `TableType` | `NVARCHAR(30)` | NO | `CHECK IN ('Pool', 'Carom', 'Snooker')` | Loại bàn áp dụng |
| `DayType` | `NVARCHAR(20)` | NO | `CHECK IN ('Weekday', 'Weekend', 'All')` | Ngày thường, cuối tuần hoặc mọi ngày |
| `StartTime` | `TIME(0)` | NO | | Giờ bắt đầu khung giá |
| `EndTime` | `TIME(0)` | NO | | Giờ kết thúc khung giá |
| `HourlyRate` | `DECIMAL(18,2)` | NO | `CHECK >= 0` | Đơn giá theo giờ (VNĐ/giờ) |
| `IsCombo` | `BIT` | NO | `DEFAULT 0` | `1` nếu là gói combo theo lượt giờ, `0` nếu tính giờ thường |
| `ComboHours` | `DECIMAL(5,2)` | YES | `CHECK > 0` | Số giờ trong gói combo |
| `ComboPrice` | `DECIMAL(18,2)` | YES | `CHECK >= 0` | Giá trọn gói combo (VNĐ) |
| `IsActive` | `BIT` | NO | `DEFAULT 1` | Cờ hiệu lực của bảng giá |

* **Ràng buộc mức bảng:**
  * `CK_PriceLists_TimeRange`: `EndTime > StartTime`
  * `CK_PriceLists_Combo`: `IsCombo = 0 OR (IsCombo = 1 AND ComboHours IS NOT NULL AND ComboPrice IS NOT NULL)`

---

### 3.3. Bảng `Employees` (Nhân sự)
Quản lý hồ sơ nhân viên, thông tin đăng nhập và vai trò công việc.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `EmployeeId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã định danh nhân viên |
| `EmployeeCode` | `VARCHAR(20)` | NO | `UNIQUE` | Mã nhân viên (VD: `NV001`) |
| `FullName` | `NVARCHAR(100)` | NO | | Họ và tên |
| `Phone` | `VARCHAR(15)` | NO | `UNIQUE` | Số điện thoại liên hệ |
| `Username` | `VARCHAR(50)` | NO | `UNIQUE` | Tên đăng nhập hệ thống |
| `PasswordHash` | `NVARCHAR(255)` | NO | | Mật khẩu đã mã hóa (băm) |
| `Role` | `NVARCHAR(20)` | NO | `CHECK IN ('Manager', 'Cashier', 'Staff', 'Technician')` | Vai trò (Quản lý, Thu ngân, Phục vụ, Kỹ thuật) |
| `EmploymentStatus` | `NVARCHAR(20)` | NO | `DEFAULT 'Active'`, `CHECK IN ('Active', 'OnLeave', 'Resigned')` | Trạng thái làm việc |
| `HireDate` | `DATE` | NO | `DEFAULT CAST(GETDATE() AS DATE)` | Ngày vào làm |

---

### 3.4. Bảng `RolePermissions` (Phân quyền thao tác)
Định nghĩa tập quyền nghiệp vụ được phép thực hiện cho từng vai trò.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `Role` | `NVARCHAR(20)` | NO | `PK`, `CHECK IN ('Manager', 'Cashier', 'Staff', 'Technician')` | Vai trò nhân viên |
| `PermissionCode` | `VARCHAR(50)` | NO | `PK`, `CHECK IN ('CANCEL_BILL', 'EDIT_TIME', 'APPLY_DISCOUNT', 'VIEW_REPORT', 'MANAGE_USERS', 'MANAGE_TABLES', 'MANAGE_MENU')` | Mã quyền thao tác (Hủy bill, Sửa giờ, Giảm giá, Xem báo cáo...) |

---

### 3.5. Bảng `WorkShifts` (Ca trực & Bàn giao ca)
Theo dõi lịch phân ca, thời gian vào/ra ca và số tiền bàn giao giữa các ca thu ngân.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `ShiftId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã ca làm việc |
| `EmployeeId` | `INT` | NO | `FK → Employees(EmployeeId)` | Nhân viên trực ca |
| `ShiftDate` | `DATE` | NO | | Ngày trực |
| `ShiftName` | `NVARCHAR(20)` | NO | `CHECK IN ('Morning', 'Afternoon', 'Evening')` | Ca trực (Sáng, Chiều, Tối) |
| `CheckInTime` | `DATETIME2(0)` | YES | | Thời điểm nhận ca thực tế |
| `CheckOutTime` | `DATETIME2(0)` | YES | | Thời điểm kết thúc ca |
| `OpeningCash` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Tiền mặt đầu ca trong két |
| `ClosingCash` | `DECIMAL(18,2)` | YES | `CHECK >= 0` | Tiền mặt cuối ca kiểm đếm |
| `HandoverToEmployeeId` | `INT` | YES | `FK → Employees(EmployeeId)` | Nhân viên nhận bàn giao ca sau |
| `HandoverNote` | `NVARCHAR(500)` | YES | | Ghi chú bàn giao ca (tình trạng bàn, nợ, sự cố) |

* **Ràng buộc mức bảng:**
  * `UQ_WorkShifts_EmpDateShift`: `UNIQUE (EmployeeId, ShiftDate, ShiftName)`
  * `CK_WorkShifts_Time`: `CheckOutTime IS NULL OR CheckInTime IS NULL OR CheckOutTime >= CheckInTime`

---

### 3.6. Bảng `Customers` (Khách hàng & Thành viên)
Lưu trữ hồ sơ khách quen, sở thích chơi, hạng thẻ, điểm tích lũy và số dư trả trước.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `CustomerId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã khách hàng |
| `FullName` | `NVARCHAR(100)` | NO | | Họ và tên khách hàng |
| `Phone` | `VARCHAR(15)` | NO | `UNIQUE` | Số điện thoại (dùng tra cứu & tích điểm) |
| `DateOfBirth` | `DATE` | YES | | Ngày sinh (phục vụ ưu đãi sinh nhật) |
| `PreferencesNote` | `NVARCHAR(500)` | YES | | Ghi chú sở thích/thói quen chơi (bàn yêu thích, loại cơ, đồ uống) |
| `MemberTier` | `NVARCHAR(20)` | NO | `DEFAULT 'Standard'`, `CHECK IN ('Standard', 'Silver', 'Gold', 'VIP')` | Hạng thành viên |
| `RewardPoints` | `INT` | NO | `DEFAULT 0`, `CHECK >= 0` | Điểm tích lũy hiện có |
| `PrepaidBalance` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Số dư tài khoản trả trước (VNĐ) |
| `CreatedAt` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Ngày đăng ký thành viên |

---

### 3.7. Bảng `Bookings` (Đặt bàn)
Quản lý yêu cầu đặt bàn trước của khách thành viên hoặc khách vãng lai.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `BookingId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã đặt bàn |
| `BookingCode` | `VARCHAR(20)` | NO | `UNIQUE` | Mã phiếu đặt (VD: `BK20261204-01`) |
| `TableId` | `INT` | NO | `FK → BilliardTables(TableId)` | Bàn được đặt |
| `CustomerId` | `INT` | YES | `FK → Customers(CustomerId)` | Khách thành viên (NULL nếu là khách vãng lai) |
| `GuestName` | `NVARCHAR(100)` | YES | | Tên khách vãng lai (khi `CustomerId IS NULL`) |
| `GuestPhone` | `VARCHAR(15)` | YES | | SĐT khách vãng lai (khi `CustomerId IS NULL`) |
| `BookingTime` | `DATETIME2(0)` | NO | | Thời gian khách hẹn đến chơi |
| `DepositAmount` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Tiền đặt cọc |
| `Status` | `NVARCHAR(20)` | NO | `DEFAULT 'Pending'`, `CHECK IN ('Pending', 'CheckedIn', 'Cancelled', 'NoShow')` | Trạng thái (Chờ nhận, Đã nhận, Hủy, Trễ hẹn) |
| `CreatedByEmployeeId` | `INT` | NO | `FK → Employees(EmployeeId)` | Nhân viên tiếp nhận đặt bàn |
| `Note` | `NVARCHAR(500)` | YES | | Ghi chú yêu cầu riêng |
| `CreatedAt` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Thời điểm tạo lịch đặt |

* **Ràng buộc mức bảng:**
  * `CK_Bookings_CustomerOrGuest`: `CustomerId IS NOT NULL OR (GuestName IS NOT NULL AND GuestPhone IS NOT NULL)`

---

### 3.8. Bảng `PlaySessions` (Phiên chơi)
Ghi nhận thời gian sử dụng bàn thực tế để tính tiền giờ.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `SessionId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã phiên chơi |
| `SessionCode` | `VARCHAR(20)` | NO | `UNIQUE` | Mã phiên hiển thị (VD: `SS20261204-01`) |
| `TableId` | `INT` | NO | `FK → BilliardTables(TableId)` | Bàn đang chơi |
| `BookingId` | `INT` | YES | `FK → Bookings(BookingId)` | Liên kết lịch đặt nếu khách có đặt trước |
| `CustomerId` | `INT` | YES | `FK → Customers(CustomerId)` | Khách thành viên chơi (NULL nếu khách lẻ) |
| `PriceListId` | `INT` | NO | `FK → PriceLists(PriceListId)` | Bảng giá được chọn khi mở bàn |
| `StartTime` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Thời điểm bắt đầu tính giờ |
| `EndTime` | `DATETIME2(0)` | YES | | Thời điểm kết thúc (chốt bàn) |
| `TotalMinutes` | `INT` | NO | `DEFAULT 0`, `CHECK >= 0` | Tổng số phút tính tiền |
| `AppliedHourlyRate` | `DECIMAL(18,2)` | NO | `CHECK >= 0` | Đơn giá giờ lưu chốt tại thời điểm mở bàn (Snapshot) |
| `OpenedByEmployeeId` | `INT` | NO | `FK → Employees(EmployeeId)` | Nhân viên mở bàn |
| `ClosedByEmployeeId` | `INT` | YES | `FK → Employees(EmployeeId)` | Nhân viên chốt bàn |
| `Status` | `NVARCHAR(20)` | NO | `DEFAULT 'Playing'`, `CHECK IN ('Playing', 'Completed', 'Cancelled')` | Trạng thái phiên chơi |

* **Ràng buộc mức bảng & Chỉ mục duy nhất có lọc:**
  * `CK_PlaySessions_Time`: `EndTime IS NULL OR EndTime >= StartTime`
  * `UX_PlaySessions_BookingId`: `UNIQUE INDEX ON PlaySessions(BookingId) WHERE BookingId IS NOT NULL` *(mỗi lượt đặt tạo tối đa 1 phiên chơi)*.

---

### 3.9. Bảng `MenuItems` (Thực đơn & Phụ kiện)
Quản lý đồ uống, đồ ăn và phụ kiện bán/cho thuê tại quán.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `MenuItemId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã món |
| `ItemCode` | `VARCHAR(20)` | NO | `UNIQUE` | Mã hiển thị (VD: `DRK-01`, `ACC-02`) |
| `ItemName` | `NVARCHAR(120)` | NO | | Tên món / đồ uống / phụ kiện |
| `Category` | `NVARCHAR(20)` | NO | `CHECK IN ('Drink', 'Food', 'Accessory')` | Danh mục (Đồ uống, Đồ ăn, Phụ kiện) |
| `SalePrice` | `DECIMAL(18,2)` | NO | `CHECK >= 0` | Giá bán hiện tại (VNĐ) |
| `Unit` | `NVARCHAR(30)` | NO | | Đơn vị tính (Lon, Ly, Đĩa, Lượt, Viên lơ...) |
| `IsAvailable` | `BIT` | NO | `DEFAULT 1` | Trạng thái phục vụ (`1`: Còn hàng, `0`: Tạm hết) |
| `IsActive` | `BIT` | NO | `DEFAULT 1` | Cờ kinh doanh (`1`: Đang bán, `0`: Ngừng bán) |

---

### 3.10. Bảng `Invoices` (Hóa đơn & Thanh toán)
Tổng hợp tiền giờ chơi, tiền món gọi thêm, khuyến mãi và trạng thái thu tiền.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `InvoiceId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã hóa đơn |
| `InvoiceCode` | `VARCHAR(25)` | NO | `UNIQUE` | Số hóa đơn (VD: `HD20261204-001`) |
| `SessionId` | `INT` | YES | `FK → PlaySessions(SessionId)` | Phiên chơi liên kết (NULL nếu chỉ mua lẻ không chơi bàn) |
| `CustomerId` | `INT` | YES | `FK → Customers(CustomerId)` | Khách hàng thanh toán (để tích điểm / ghi nợ) |
| `TableAmount` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Tổng tiền giờ chơi |
| `MenuAmount` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Tổng tiền món/phụ kiện gọi thêm |
| `DiscountAmount` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Số tiền giảm giá/khuyến mãi |
| `DiscountNote` | `NVARCHAR(250)` | YES | | Lý do giảm giá (VD: *Giảm 10% hạng Vàng*) |
| `TotalAmount` | `DECIMAL(18,2)` | NO | `COMPUTED PERSISTED` | `CASE WHEN (TableAmount + MenuAmount - DiscountAmount) < 0 THEN 0 ELSE (TableAmount + MenuAmount - DiscountAmount) END` |
| `PaymentMethod` | `NVARCHAR(20)` | YES | `CHECK IN ('Cash', 'BankTransfer', 'EWallet', 'Card', 'PrepaidBalance')` | Phương thức thanh toán (Tiền mặt, Chuyển khoản, Ví điện tử, Thẻ, Số dư trả trước) |
| `PaymentStatus` | `NVARCHAR(20)` | NO | `DEFAULT 'Unpaid'`, `CHECK IN ('Unpaid', 'Paid', 'Debt', 'Cancelled')` | Trạng thái (Chưa TT, Đã TT, Nợ/Ghi sổ, Đã hủy) |
| `PaidAt` | `DATETIME2(0)` | YES | | Thời điểm hoàn tất thanh toán |
| `CollectedByEmployeeId` | `INT` | YES | `FK → Employees(EmployeeId)` | Nhân viên thu tiền |
| `CreatedAt` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Thời điểm lập hóa đơn |

* **Ràng buộc mức bảng & Chỉ mục duy nhất có lọc:**
  * `CK_Invoices_PaidFields`: `PaymentStatus <> 'Paid' OR (PaymentMethod IS NOT NULL AND PaidAt IS NOT NULL AND CollectedByEmployeeId IS NOT NULL)`
  * `UX_Invoices_SessionId`: `UNIQUE INDEX ON Invoices(SessionId) WHERE SessionId IS NOT NULL` *(mỗi phiên chơi ứng với tối đa 1 hóa đơn)*.

---

### 3.11. Bảng `InvoiceDetails` (Chi tiết món gọi thêm — Quan hệ N-N)
Bảng trung gian thể hiện quan hệ **N-N** giữa `Invoices` và `MenuItems`.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `InvoiceDetailId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã dòng chi tiết |
| `InvoiceId` | `INT` | NO | `FK → Invoices(InvoiceId)` (`ON DELETE CASCADE`) | Hóa đơn chứa món |
| `MenuItemId` | `INT` | NO | `FK → MenuItems(MenuItemId)` | Món ăn / đồ uống / phụ kiện được gọi |
| `Quantity` | `INT` | NO | `CHECK > 0` | Số lượng gọi |
| `UnitPrice` | `DECIMAL(18,2)` | NO | `CHECK >= 0` | Đơn giá bán lưu chốt tại thời điểm gọi (Snapshot) |
| `LineTotal` | `DECIMAL(18,2)` | NO | `COMPUTED PERSISTED` | `CAST(Quantity * UnitPrice AS DECIMAL(18,2))` |
| `Note` | `NVARCHAR(250)` | YES | | Ghi chú món (VD: *Ít đá*, *Không đường*) |

---

### 3.12. Bảng `CustomerTransactions` (Lịch sử nạp/tiêu điểm & ví trả trước)
Lưu vết toàn bộ biến động điểm thưởng và số dư trả trước của khách hàng thành viên.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `TransactionId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã giao dịch |
| `CustomerId` | `INT` | NO | `FK → Customers(CustomerId)` | Khách hàng phát sinh giao dịch |
| `InvoiceId` | `INT` | YES | `FK → Invoices(InvoiceId)` | Hóa đơn liên quan (NULL nếu là giao dịch nạp tiền trực tiếp) |
| `TransactionType` | `NVARCHAR(20)` | NO | `CHECK IN ('EarnPoint', 'RedeemPoint', 'TopUp', 'SpendPrepaid')` | Loại giao dịch (Tích điểm, Đổi điểm, Nạp ví, Chi ví) |
| `PointsDelta` | `INT` | NO | `DEFAULT 0` | Biến động điểm (`+` cộng điểm, `-` trừ điểm) |
| `BalanceDelta` | `DECIMAL(18,2)` | NO | `DEFAULT 0` | Biến động số dư trả trước (`+` nạp, `-` chi) |
| `EmployeeId` | `INT` | NO | `FK → Employees(EmployeeId)` | Nhân viên thực hiện giao dịch |
| `CreatedAt` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Thời điểm ghi nhận |
| `Note` | `NVARCHAR(300)` | YES | | Diễn giải giao dịch |

* **Ràng buộc mức bảng:**
  * `CK_CustomerTransactions_NonZero`: `PointsDelta <> 0 OR BalanceDelta <> 0`

---

### 3.13. Bảng `MaintenanceLogs` (Bảo trì & Sự cố)
Ghi nhận lịch sử báo hỏng, bảo dưỡng định kỳ và chi phí sửa chữa bàn hoặc trang thiết bị.

| Tên cột | Kiểu dữ liệu | Null | Ràng buộc / Mặc định | Mô tả |
| :--- | :--- | :-: | :--- | :--- |
| `MaintenanceId` | `INT` | NO | `PK`, `IDENTITY(1,1)` | Mã phiếu bảo trì |
| `TableId` | `INT` | YES | `FK → BilliardTables(TableId)` | Bàn cần bảo trì (NULL nếu là dụng cụ/thiết bị chung) |
| `AssetType` | `NVARCHAR(20)` | NO | `CHECK IN ('Table', 'Cue', 'Ball', 'Light', 'AirConditioner', 'Other')` | Nhóm thiết bị (Bàn, Cơ, Bi, Đèn, Điều hòa, Khác) |
| `AssetName` | `NVARCHAR(120)` | NO | | Tên đối tượng cụ thể (VD: *Bàn Pool 03 - Nỉ*, *Cơ carbon #05*) |
| `MaintenanceDate` | `DATETIME2(0)` | NO | `DEFAULT SYSDATETIME()` | Ngày thực hiện / ghi nhận sự cố |
| `IssueDescription` | `NVARCHAR(500)` | NO | | Mô tả sự cố hoặc hạng mục bảo dưỡng |
| `ActionTaken` | `NVARCHAR(500)` | YES | | Biện pháp đã xử lý / linh kiện thay thế |
| `Cost` | `DECIMAL(18,2)` | NO | `DEFAULT 0`, `CHECK >= 0` | Chi phí sửa chữa (VNĐ) |
| `HandledByEmployeeId` | `INT` | NO | `FK → Employees(EmployeeId)` | Nhân viên phụ trách xử lý |
| `Status` | `NVARCHAR(20)` | NO | `DEFAULT 'Reported'`, `CHECK IN ('Reported', 'InProgress', 'Resolved')` | Tiến độ (Đã báo lỗi, Đang xử lý, Đã xong) |

* **Ràng buộc mức bảng:**
  * `CK_MaintenanceLogs_TableRequired`: `AssetType <> 'Table' OR TableId IS NOT NULL`

---

## 4. Tổng hợp mối quan hệ & Kiểm chứng chuẩn 3NF

### 4.1. Các loại quan hệ trong CSDL
* **Quan hệ 1 – 0..1:**
  * `Bookings` ↔ `PlaySessions` (thông qua `BookingId` có Filtered Unique Index).
  * `PlaySessions` ↔ `Invoices` (thông qua `SessionId` có Filtered Unique Index).
* **Quan hệ 1 – N:**
  * `BilliardTables` → `Bookings`, `PlaySessions`, `MaintenanceLogs`.
  * `PriceLists` → `PlaySessions`.
  * `Customers` → `Bookings`, `PlaySessions`, `Invoices`, `CustomerTransactions`.
  * `Employees` → `WorkShifts`, `Bookings`, `PlaySessions`, `Invoices`, `CustomerTransactions`, `MaintenanceLogs`.
* **Quan hệ N – N (qua bảng trung gian):**
  * `Invoices` ↔ **`InvoiceDetails`** ↔ `MenuItems` *(một hóa đơn gọi nhiều món, một món xuất hiện trên nhiều hóa đơn)*.

### 4.2. Kiểm chứng chuẩn hóa 3NF
* **Đạt 1NF:** Mọi cột đều chứa giá trị đơn nguyên tử; danh sách món gọi được tách sang `InvoiceDetails`, danh sách quyền thao tác được tách từng dòng trong `RolePermissions`.
* **Đạt 2NF:** Các bảng khóa đơn `IDENTITY` tự nhiên đạt 2NF; bảng khóa ghép `RolePermissions(Role, PermissionCode)` chỉ gồm các thuộc tính khóa.
* **Đạt 3NF:** Không có phụ thuộc hàm bắc cầu giữa các thuộc tính không khóa:
  * Không lưu các thuộc tính suy dẫn từ mã phân loại (ví dụ: không lưu `% giảm giá` phụ thuộc `MemberTier` trong `Customers`).
  * Các cột tổng (`TotalAmount`, `LineTotal`) là Computed Column `PERSISTED` do SQL Server tự động tính, không gây dị thường cập nhật.
  * `AppliedHourlyRate` và `UnitPrice` là dữ liệu lịch sử gắn trực tiếp với từng giao dịch (không phụ thuộc bắc cầu vào bảng giá hiện tại).

---

## 5. Chỉ mục (Index) khuyến nghị cho truy vấn & tìm kiếm

| Tên Index | Bảng (Cột) | Mục đích phục vụ |
| :--- | :--- | :--- |
| `IX_BilliardTables_Area_Type_Status` | `BilliardTables (Area, TableType, Status)` | Lọc nhanh sơ đồ bàn theo khu vực, loại bàn và trạng thái |
| `IX_Bookings_BookingTime_Status` | `Bookings (BookingTime, Status)` | Tra cứu danh sách lịch đặt sắp tới / trễ hẹn |
| `IX_PlaySessions_StartTime_Status` | `PlaySessions (StartTime, Status)` | Lấy danh sách bàn đang chơi và thống kê giờ chơi theo ngày |
| `IX_Invoices_CreatedAt_Status` | `Invoices (CreatedAt, PaymentStatus)` | Thống kê doanh thu theo ngày/tháng và lọc hóa đơn ghi nợ |
| `IX_InvoiceDetails_MenuItemId` | `InvoiceDetails (MenuItemId)` | Thống kê Top món bán chạy bằng `GroupBy` |
| `IX_WorkShifts_ShiftDate` | `WorkShifts (ShiftDate, EmployeeId)` | Xem lịch phân ca theo ngày/tuần |
| `IX_MaintenanceLogs_Status_Date` | `MaintenanceLogs (Status, MaintenanceDate)` | Theo dõi sự cố đang xử lý và tổng hợp chi phí bảo trì |

---

## 6. Giao dịch (Transaction) & Ánh xạ yêu cầu LINQ (ASP.NET Core MVC)

### 6.1. Các luồng nghiệp vụ bắt buộc dùng Transaction (`IDbContextTransaction`)
1. **Nhận bàn từ lịch đặt (`Check-in Booking`):**
   * Cập nhật `Bookings.Status = 'CheckedIn'` → Cập nhật `BilliardTables.Status = 'Playing'` → Thêm bản ghi mới vào `PlaySessions` → Tạo `Invoices` trạng thái `'Unpaid'` gắn `SessionId`.
2. **Chốt bàn & Thanh toán (`Checkout`):**
   * Cập nhật `PlaySessions` (`EndTime`, `TotalMinutes`, `Status = 'Completed'`) → Cập nhật `BilliardTables.Status = 'Available'` → Tính lại `Invoices` (`TableAmount`, `MenuAmount`, `DiscountAmount`, `PaymentMethod`, `PaymentStatus = 'Paid'`, `PaidAt`) → Nếu thanh toán bằng ví trả trước hoặc có khách thành viên: cập nhật `Customers` (`PrepaidBalance`, `RewardPoints`, nâng `MemberTier`) + ghi `CustomerTransactions`.
3. **Báo hỏng bàn (`Report Table Maintenance`):**
   * Tạo bản ghi `MaintenanceLogs` (`AssetType = 'Table'`, `Status = 'Reported'`) → Cập nhật `BilliardTables.Status = 'Maintenance'`.

### 6.2. Ánh xạ 5 tình huống LINQ bắt buộc
* **`Where`:** Lọc bàn theo `Area`/`TableType`/`Status`; tìm kiếm khách hàng theo `FullName`/`Phone`; lọc hóa đơn trong khoảng ngày.
* **`OrderBy` / `OrderByDescending` / `ThenBy`:** Sắp xếp bàn theo `Area` rồi `TableCode`; sắp xếp hóa đơn mới nhất lên đầu (`OrderByDescending(i => i.CreatedAt)`).
* **`Select` (ViewModel/DTO):** Chiếu dữ liệu từ `BilliardTables` + `PlaySessions` đang mở sang `TableBoardViewModel`; chiếu `Invoices` sang `InvoiceReportDto`.
* **`Include` / `ThenInclude` / `Join`:** Truy vấn `Invoices` kèm `PlaySession.Table`, `Customer`, `CollectedByEmployee` và `InvoiceDetails` → `MenuItem`.
* **`GroupBy` / `Count` / `Sum` / `Average`:**
  * Doanh thu theo ngày/tháng tách riêng tiền giờ (`Sum(TableAmount)`) và tiền món (`Sum(MenuAmount)`) hiển thị qua **Chart.js**.
  * Top món bán chạy (`InvoiceDetails.GroupBy(d => d.MenuItem.ItemName)`).
  * Tần suất sử dụng bàn và doanh thu theo khu vực (`Standard`/`VIP`/`PrivateRoom`).
  * Tổng chi phí bảo trì theo từng loại thiết bị (`MaintenanceLogs.GroupBy(m => m.AssetType)`).
