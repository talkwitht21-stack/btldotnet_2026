/* ============================================================================
   HỆ THỐNG QUẢN LÝ QUÁN BI-A (ASP.NET Core MVC + SQL Server)
   Chuẩn hóa: 3NF | Tổng số bảng: 13 | Không IoT, Không Kho
   Bao gồm: Tạo CSDL, Tạo 13 bảng + Ràng buộc + Index + 5 bản ghi mẫu / bảng
   ============================================================================ */

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- 1. Tạo Database nếu chưa tồn tại
IF DB_ID(N'BilliardManagerDb') IS NULL
BEGIN
    CREATE DATABASE [BilliardManagerDb];
END
GO

USE [BilliardManagerDb];
GO

-- ============================================================================
-- 2. Xóa bảng cũ theo thứ tự ngược khóa ngoại (nếu chạy lại script)
-- ============================================================================
DROP TABLE IF EXISTS dbo.MaintenanceLogs;
DROP TABLE IF EXISTS dbo.CustomerTransactions;
DROP TABLE IF EXISTS dbo.InvoiceDetails;
DROP TABLE IF EXISTS dbo.Invoices;
DROP TABLE IF EXISTS dbo.MenuItems;
DROP TABLE IF EXISTS dbo.PlaySessions;
DROP TABLE IF EXISTS dbo.Bookings;
DROP TABLE IF EXISTS dbo.Customers;
DROP TABLE IF EXISTS dbo.WorkShifts;
DROP TABLE IF EXISTS dbo.RolePermissions;
DROP TABLE IF EXISTS dbo.Employees;
DROP TABLE IF EXISTS dbo.PriceLists;
DROP TABLE IF EXISTS dbo.BilliardTables;
GO

-- ============================================================================
-- 3. TẠO 13 BẢNG DỮ LIỆU (CHUẨN 3NF)
-- ============================================================================

-- 3.1. Bàn chơi & Khu vực
CREATE TABLE dbo.BilliardTables (
    TableId     INT            IDENTITY(1,1) NOT NULL,
    TableCode   VARCHAR(20)    NOT NULL,
    TableName   NVARCHAR(100)  NOT NULL,
    Area        NVARCHAR(30)   NOT NULL,
    TableType   NVARCHAR(30)   NOT NULL,
    Status      NVARCHAR(20)   NOT NULL CONSTRAINT DF_BilliardTables_Status DEFAULT (N'Available'),
    IsActive    BIT            NOT NULL CONSTRAINT DF_BilliardTables_IsActive DEFAULT (1),

    CONSTRAINT PK_BilliardTables PRIMARY KEY CLUSTERED (TableId),
    CONSTRAINT UQ_BilliardTables_TableCode UNIQUE (TableCode),
    CONSTRAINT CK_BilliardTables_Area CHECK (Area IN (N'Standard', N'VIP', N'PrivateRoom')),
    CONSTRAINT CK_BilliardTables_TableType CHECK (TableType IN (N'Pool', N'Carom', N'Snooker')),
    CONSTRAINT CK_BilliardTables_Status CHECK (Status IN (N'Available', N'Playing', N'Reserved', N'Maintenance'))
);
GO

-- 3.2. Bảng giá & Gói combo
CREATE TABLE dbo.PriceLists (
    PriceListId INT            IDENTITY(1,1) NOT NULL,
    PriceName   NVARCHAR(150)  NOT NULL,
    Area        NVARCHAR(30)   NOT NULL,
    TableType   NVARCHAR(30)   NOT NULL,
    DayType     NVARCHAR(20)   NOT NULL,
    StartTime   TIME(0)        NOT NULL,
    EndTime     TIME(0)        NOT NULL,
    HourlyRate  DECIMAL(18,2)  NOT NULL,
    IsCombo     BIT            NOT NULL CONSTRAINT DF_PriceLists_IsCombo DEFAULT (0),
    ComboHours  DECIMAL(5,2)   NULL,
    ComboPrice  DECIMAL(18,2)  NULL,
    IsActive    BIT            NOT NULL CONSTRAINT DF_PriceLists_IsActive DEFAULT (1),

    CONSTRAINT PK_PriceLists PRIMARY KEY CLUSTERED (PriceListId),
    CONSTRAINT CK_PriceLists_Area CHECK (Area IN (N'Standard', N'VIP', N'PrivateRoom')),
    CONSTRAINT CK_PriceLists_TableType CHECK (TableType IN (N'Pool', N'Carom', N'Snooker')),
    CONSTRAINT CK_PriceLists_DayType CHECK (DayType IN (N'Weekday', N'Weekend', N'All')),
    CONSTRAINT CK_PriceLists_TimeRange CHECK (EndTime > StartTime),
    CONSTRAINT CK_PriceLists_HourlyRate CHECK (HourlyRate >= 0),
    CONSTRAINT CK_PriceLists_ComboHours CHECK (ComboHours IS NULL OR ComboHours > 0),
    CONSTRAINT CK_PriceLists_ComboPrice CHECK (ComboPrice IS NULL OR ComboPrice >= 0),
    CONSTRAINT CK_PriceLists_Combo CHECK (
        IsCombo = 0 OR (IsCombo = 1 AND ComboHours IS NOT NULL AND ComboPrice IS NOT NULL)
    )
);
GO

-- 3.3. Nhân sự
CREATE TABLE dbo.Employees (
    EmployeeId       INT            IDENTITY(1,1) NOT NULL,
    EmployeeCode     VARCHAR(20)    NOT NULL,
    FullName         NVARCHAR(100)  NOT NULL,
    Phone            VARCHAR(15)    NOT NULL,
    Username         VARCHAR(50)    NOT NULL,
    PasswordHash     NVARCHAR(255)  NOT NULL,
    Role             NVARCHAR(20)   NOT NULL,
    EmploymentStatus NVARCHAR(20)   NOT NULL CONSTRAINT DF_Employees_Status DEFAULT (N'Active'),
    HireDate         DATE           NOT NULL CONSTRAINT DF_Employees_HireDate DEFAULT (CAST(GETDATE() AS DATE)),

    CONSTRAINT PK_Employees PRIMARY KEY CLUSTERED (EmployeeId),
    CONSTRAINT UQ_Employees_EmployeeCode UNIQUE (EmployeeCode),
    CONSTRAINT UQ_Employees_Phone UNIQUE (Phone),
    CONSTRAINT UQ_Employees_Username UNIQUE (Username),
    CONSTRAINT CK_Employees_Role CHECK (Role IN (N'Manager', N'Cashier', N'Staff', N'Technician')),
    CONSTRAINT CK_Employees_Status CHECK (EmploymentStatus IN (N'Active', N'OnLeave', N'Resigned'))
);
GO

-- 3.4. Phân quyền thao tác theo vai trò
CREATE TABLE dbo.RolePermissions (
    Role           NVARCHAR(20) NOT NULL,
    PermissionCode VARCHAR(50)  NOT NULL,

    CONSTRAINT PK_RolePermissions PRIMARY KEY CLUSTERED (Role, PermissionCode),
    CONSTRAINT CK_RolePermissions_Role CHECK (Role IN (N'Manager', N'Cashier', N'Staff', N'Technician')),
    CONSTRAINT CK_RolePermissions_Code CHECK (
        PermissionCode IN (
            'CANCEL_BILL', 'EDIT_TIME', 'APPLY_DISCOUNT',
            'VIEW_REPORT', 'MANAGE_USERS', 'MANAGE_TABLES', 'MANAGE_MENU'
        )
    )
);
GO

-- 3.5. Ca trực & Bàn giao ca
CREATE TABLE dbo.WorkShifts (
    ShiftId              INT            IDENTITY(1,1) NOT NULL,
    EmployeeId           INT            NOT NULL,
    ShiftDate            DATE           NOT NULL,
    ShiftName            NVARCHAR(20)   NOT NULL,
    CheckInTime          DATETIME2(0)   NULL,
    CheckOutTime         DATETIME2(0)   NULL,
    OpeningCash          DECIMAL(18,2)  NOT NULL CONSTRAINT DF_WorkShifts_OpeningCash DEFAULT (0),
    ClosingCash          DECIMAL(18,2)  NULL,
    HandoverToEmployeeId INT            NULL,
    HandoverNote         NVARCHAR(500)  NULL,

    CONSTRAINT PK_WorkShifts PRIMARY KEY CLUSTERED (ShiftId),
    CONSTRAINT UQ_WorkShifts_EmpDateShift UNIQUE (EmployeeId, ShiftDate, ShiftName),
    CONSTRAINT FK_WorkShifts_Employee FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT FK_WorkShifts_HandoverTo FOREIGN KEY (HandoverToEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_WorkShifts_ShiftName CHECK (ShiftName IN (N'Morning', N'Afternoon', N'Evening')),
    CONSTRAINT CK_WorkShifts_OpeningCash CHECK (OpeningCash >= 0),
    CONSTRAINT CK_WorkShifts_ClosingCash CHECK (ClosingCash IS NULL OR ClosingCash >= 0),
    CONSTRAINT CK_WorkShifts_Time CHECK (CheckOutTime IS NULL OR CheckInTime IS NULL OR CheckOutTime >= CheckInTime)
);
GO

-- 3.6. Khách hàng & Thành viên
CREATE TABLE dbo.Customers (
    CustomerId      INT            IDENTITY(1,1) NOT NULL,
    FullName        NVARCHAR(100)  NOT NULL,
    Phone           VARCHAR(15)    NOT NULL,
    DateOfBirth     DATE           NULL,
    PreferencesNote NVARCHAR(500)  NULL,
    MemberTier      NVARCHAR(20)   NOT NULL CONSTRAINT DF_Customers_MemberTier DEFAULT (N'Standard'),
    RewardPoints    INT            NOT NULL CONSTRAINT DF_Customers_RewardPoints DEFAULT (0),
    PrepaidBalance  DECIMAL(18,2)  NOT NULL CONSTRAINT DF_Customers_PrepaidBalance DEFAULT (0),
    CreatedAt       DATETIME2(0)   NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Customers PRIMARY KEY CLUSTERED (CustomerId),
    CONSTRAINT UQ_Customers_Phone UNIQUE (Phone),
    CONSTRAINT CK_Customers_MemberTier CHECK (MemberTier IN (N'Standard', N'Silver', N'Gold', N'VIP')),
    CONSTRAINT CK_Customers_RewardPoints CHECK (RewardPoints >= 0),
    CONSTRAINT CK_Customers_PrepaidBalance CHECK (PrepaidBalance >= 0)
);
GO

-- 3.7. Đặt bàn
CREATE TABLE dbo.Bookings (
    BookingId           INT            IDENTITY(1,1) NOT NULL,
    BookingCode         VARCHAR(20)    NOT NULL,
    TableId             INT            NOT NULL,
    CustomerId          INT            NULL,
    GuestName           NVARCHAR(100)  NULL,
    GuestPhone          VARCHAR(15)    NULL,
    BookingTime         DATETIME2(0)   NOT NULL,
    DepositAmount       DECIMAL(18,2)  NOT NULL CONSTRAINT DF_Bookings_DepositAmount DEFAULT (0),
    Status              NVARCHAR(20)   NOT NULL CONSTRAINT DF_Bookings_Status DEFAULT (N'Pending'),
    CreatedByEmployeeId INT            NOT NULL,
    Note                NVARCHAR(500)  NULL,
    CreatedAt           DATETIME2(0)   NOT NULL CONSTRAINT DF_Bookings_CreatedAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Bookings PRIMARY KEY CLUSTERED (BookingId),
    CONSTRAINT UQ_Bookings_BookingCode UNIQUE (BookingCode),
    CONSTRAINT FK_Bookings_Table FOREIGN KEY (TableId) REFERENCES dbo.BilliardTables(TableId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Customer FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Bookings_Employee FOREIGN KEY (CreatedByEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_Bookings_DepositAmount CHECK (DepositAmount >= 0),
    CONSTRAINT CK_Bookings_Status CHECK (Status IN (N'Pending', N'CheckedIn', N'Cancelled', N'NoShow')),
    CONSTRAINT CK_Bookings_CustomerOrGuest CHECK (
        CustomerId IS NOT NULL OR (GuestName IS NOT NULL AND GuestPhone IS NOT NULL)
    )
);
GO

-- 3.8. Phiên chơi
CREATE TABLE dbo.PlaySessions (
    SessionId          INT            IDENTITY(1,1) NOT NULL,
    SessionCode        VARCHAR(20)    NOT NULL,
    TableId            INT            NOT NULL,
    BookingId          INT            NULL,
    CustomerId         INT            NULL,
    PriceListId        INT            NOT NULL,
    StartTime          DATETIME2(0)   NOT NULL CONSTRAINT DF_PlaySessions_StartTime DEFAULT (SYSDATETIME()),
    EndTime            DATETIME2(0)   NULL,
    TotalMinutes       INT            NOT NULL CONSTRAINT DF_PlaySessions_TotalMinutes DEFAULT (0),
    AppliedHourlyRate  DECIMAL(18,2)  NOT NULL,
    OpenedByEmployeeId INT            NOT NULL,
    ClosedByEmployeeId INT            NULL,
    Status             NVARCHAR(20)   NOT NULL CONSTRAINT DF_PlaySessions_Status DEFAULT (N'Playing'),

    CONSTRAINT PK_PlaySessions PRIMARY KEY CLUSTERED (SessionId),
    CONSTRAINT UQ_PlaySessions_SessionCode UNIQUE (SessionCode),
    CONSTRAINT FK_PlaySessions_Table FOREIGN KEY (TableId) REFERENCES dbo.BilliardTables(TableId) ON DELETE NO ACTION,
    CONSTRAINT FK_PlaySessions_Booking FOREIGN KEY (BookingId) REFERENCES dbo.Bookings(BookingId) ON DELETE NO ACTION,
    CONSTRAINT FK_PlaySessions_Customer FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_PlaySessions_PriceList FOREIGN KEY (PriceListId) REFERENCES dbo.PriceLists(PriceListId) ON DELETE NO ACTION,
    CONSTRAINT FK_PlaySessions_OpenedBy FOREIGN KEY (OpenedByEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT FK_PlaySessions_ClosedBy FOREIGN KEY (ClosedByEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_PlaySessions_TotalMinutes CHECK (TotalMinutes >= 0),
    CONSTRAINT CK_PlaySessions_HourlyRate CHECK (AppliedHourlyRate >= 0),
    CONSTRAINT CK_PlaySessions_Status CHECK (Status IN (N'Playing', N'Completed', N'Cancelled')),
    CONSTRAINT CK_PlaySessions_Time CHECK (EndTime IS NULL OR EndTime >= StartTime)
);
GO

-- Mỗi lượt đặt chỉ tạo tối đa 1 phiên chơi
CREATE UNIQUE NONCLUSTERED INDEX UX_PlaySessions_BookingId
    ON dbo.PlaySessions(BookingId)
    WHERE BookingId IS NOT NULL;
GO

-- 3.9. Thực đơn & Phụ kiện
CREATE TABLE dbo.MenuItems (
    MenuItemId  INT            IDENTITY(1,1) NOT NULL,
    ItemCode    VARCHAR(20)    NOT NULL,
    ItemName    NVARCHAR(120)  NOT NULL,
    Category    NVARCHAR(20)   NOT NULL,
    SalePrice   DECIMAL(18,2)  NOT NULL,
    Unit        NVARCHAR(30)   NOT NULL,
    IsAvailable BIT            NOT NULL CONSTRAINT DF_MenuItems_IsAvailable DEFAULT (1),
    IsActive    BIT            NOT NULL CONSTRAINT DF_MenuItems_IsActive DEFAULT (1),

    CONSTRAINT PK_MenuItems PRIMARY KEY CLUSTERED (MenuItemId),
    CONSTRAINT UQ_MenuItems_ItemCode UNIQUE (ItemCode),
    CONSTRAINT CK_MenuItems_Category CHECK (Category IN (N'Drink', N'Food', N'Accessory')),
    CONSTRAINT CK_MenuItems_SalePrice CHECK (SalePrice >= 0)
);
GO

-- 3.10. Hóa đơn & Thanh toán
CREATE TABLE dbo.Invoices (
    InvoiceId             INT            IDENTITY(1,1) NOT NULL,
    InvoiceCode           VARCHAR(25)    NOT NULL,
    SessionId             INT            NULL,
    CustomerId            INT            NULL,
    TableAmount           DECIMAL(18,2)  NOT NULL CONSTRAINT DF_Invoices_TableAmount DEFAULT (0),
    MenuAmount            DECIMAL(18,2)  NOT NULL CONSTRAINT DF_Invoices_MenuAmount DEFAULT (0),
    DiscountAmount        DECIMAL(18,2)  NOT NULL CONSTRAINT DF_Invoices_DiscountAmount DEFAULT (0),
    DiscountNote          NVARCHAR(250)  NULL,
    TotalAmount           AS (
        CASE
            WHEN (TableAmount + MenuAmount - DiscountAmount) < 0 THEN CAST(0 AS DECIMAL(18,2))
            ELSE CAST((TableAmount + MenuAmount - DiscountAmount) AS DECIMAL(18,2))
        END
    ) PERSISTED,
    PaymentMethod         NVARCHAR(20)   NULL,
    PaymentStatus         NVARCHAR(20)   NOT NULL CONSTRAINT DF_Invoices_PaymentStatus DEFAULT (N'Unpaid'),
    PaidAt                DATETIME2(0)   NULL,
    CollectedByEmployeeId INT            NULL,
    CreatedAt             DATETIME2(0)   NOT NULL CONSTRAINT DF_Invoices_CreatedAt DEFAULT (SYSDATETIME()),

    CONSTRAINT PK_Invoices PRIMARY KEY CLUSTERED (InvoiceId),
    CONSTRAINT UQ_Invoices_InvoiceCode UNIQUE (InvoiceCode),
    CONSTRAINT FK_Invoices_Session FOREIGN KEY (SessionId) REFERENCES dbo.PlaySessions(SessionId) ON DELETE NO ACTION,
    CONSTRAINT FK_Invoices_Customer FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_Invoices_CollectedBy FOREIGN KEY (CollectedByEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_Invoices_TableAmount CHECK (TableAmount >= 0),
    CONSTRAINT CK_Invoices_MenuAmount CHECK (MenuAmount >= 0),
    CONSTRAINT CK_Invoices_DiscountAmount CHECK (DiscountAmount >= 0),
    CONSTRAINT CK_Invoices_PaymentMethod CHECK (
        PaymentMethod IS NULL OR PaymentMethod IN (N'Cash', N'BankTransfer', N'EWallet', N'Card', N'PrepaidBalance')
    ),
    CONSTRAINT CK_Invoices_PaymentStatus CHECK (PaymentStatus IN (N'Unpaid', N'Paid', N'Debt', N'Cancelled')),
    CONSTRAINT CK_Invoices_PaidFields CHECK (
        PaymentStatus <> N'Paid'
        OR (PaymentMethod IS NOT NULL AND PaidAt IS NOT NULL AND CollectedByEmployeeId IS NOT NULL)
    )
);
GO

-- Mỗi phiên chơi chỉ phát sinh tối đa 1 hóa đơn
CREATE UNIQUE NONCLUSTERED INDEX UX_Invoices_SessionId
    ON dbo.Invoices(SessionId)
    WHERE SessionId IS NOT NULL;
GO

-- 3.11. Chi tiết món gọi thêm (Bảng trung gian quan hệ N-N giữa Invoices và MenuItems)
CREATE TABLE dbo.InvoiceDetails (
    InvoiceDetailId INT            IDENTITY(1,1) NOT NULL,
    InvoiceId       INT            NOT NULL,
    MenuItemId      INT            NOT NULL,
    Quantity        INT            NOT NULL,
    UnitPrice       DECIMAL(18,2)  NOT NULL,
    LineTotal       AS (CAST(Quantity * UnitPrice AS DECIMAL(18,2))) PERSISTED,
    Note            NVARCHAR(250)  NULL,

    CONSTRAINT PK_InvoiceDetails PRIMARY KEY CLUSTERED (InvoiceDetailId),
    CONSTRAINT FK_InvoiceDetails_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.Invoices(InvoiceId) ON DELETE CASCADE,
    CONSTRAINT FK_InvoiceDetails_MenuItem FOREIGN KEY (MenuItemId) REFERENCES dbo.MenuItems(MenuItemId) ON DELETE NO ACTION,
    CONSTRAINT CK_InvoiceDetails_Quantity CHECK (Quantity > 0),
    CONSTRAINT CK_InvoiceDetails_UnitPrice CHECK (UnitPrice >= 0)
);
GO

-- 3.12. Lịch sử điểm & số dư trả trước của khách hàng
CREATE TABLE dbo.CustomerTransactions (
    TransactionId   INT            IDENTITY(1,1) NOT NULL,
    CustomerId      INT            NOT NULL,
    InvoiceId       INT            NULL,
    TransactionType NVARCHAR(20)   NOT NULL,
    PointsDelta     INT            NOT NULL CONSTRAINT DF_CustomerTransactions_PointsDelta DEFAULT (0),
    BalanceDelta    DECIMAL(18,2)  NOT NULL CONSTRAINT DF_CustomerTransactions_BalanceDelta DEFAULT (0),
    EmployeeId      INT            NOT NULL,
    CreatedAt       DATETIME2(0)   NOT NULL CONSTRAINT DF_CustomerTransactions_CreatedAt DEFAULT (SYSDATETIME()),
    Note            NVARCHAR(300)  NULL,

    CONSTRAINT PK_CustomerTransactions PRIMARY KEY CLUSTERED (TransactionId),
    CONSTRAINT FK_CustomerTransactions_Customer FOREIGN KEY (CustomerId) REFERENCES dbo.Customers(CustomerId) ON DELETE NO ACTION,
    CONSTRAINT FK_CustomerTransactions_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.Invoices(InvoiceId) ON DELETE NO ACTION,
    CONSTRAINT FK_CustomerTransactions_Employee FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_CustomerTransactions_Type CHECK (TransactionType IN (N'EarnPoint', N'RedeemPoint', N'TopUp', N'SpendPrepaid')),
    CONSTRAINT CK_CustomerTransactions_NonZero CHECK (PointsDelta <> 0 OR BalanceDelta <> 0)
);
GO

-- 3.13. Lịch sử bảo trì & sự cố
CREATE TABLE dbo.MaintenanceLogs (
    MaintenanceId       INT            IDENTITY(1,1) NOT NULL,
    TableId             INT            NULL,
    AssetType           NVARCHAR(20)   NOT NULL,
    AssetName           NVARCHAR(120)  NOT NULL,
    MaintenanceDate     DATETIME2(0)   NOT NULL CONSTRAINT DF_MaintenanceLogs_Date DEFAULT (SYSDATETIME()),
    IssueDescription    NVARCHAR(500)  NOT NULL,
    ActionTaken         NVARCHAR(500)  NULL,
    Cost                DECIMAL(18,2)  NOT NULL CONSTRAINT DF_MaintenanceLogs_Cost DEFAULT (0),
    HandledByEmployeeId INT            NOT NULL,
    Status              NVARCHAR(20)   NOT NULL CONSTRAINT DF_MaintenanceLogs_Status DEFAULT (N'Reported'),

    CONSTRAINT PK_MaintenanceLogs PRIMARY KEY CLUSTERED (MaintenanceId),
    CONSTRAINT FK_MaintenanceLogs_Table FOREIGN KEY (TableId) REFERENCES dbo.BilliardTables(TableId) ON DELETE NO ACTION,
    CONSTRAINT FK_MaintenanceLogs_Employee FOREIGN KEY (HandledByEmployeeId) REFERENCES dbo.Employees(EmployeeId) ON DELETE NO ACTION,
    CONSTRAINT CK_MaintenanceLogs_AssetType CHECK (AssetType IN (N'Table', N'Cue', N'Ball', N'Light', N'AirConditioner', N'Other')),
    CONSTRAINT CK_MaintenanceLogs_Cost CHECK (Cost >= 0),
    CONSTRAINT CK_MaintenanceLogs_Status CHECK (Status IN (N'Reported', N'InProgress', N'Resolved')),
    CONSTRAINT CK_MaintenanceLogs_TableRequired CHECK (AssetType <> N'Table' OR TableId IS NOT NULL)
);
GO

-- ============================================================================
-- 4. TẠO CHỈ MỤC (INDEX) PHỤC VỤ TÌM KIẾM, LỌC VÀ THỐNG KÊ LINQ
-- ============================================================================
CREATE NONCLUSTERED INDEX IX_BilliardTables_Area_Type_Status ON dbo.BilliardTables (Area, TableType, Status);
CREATE NONCLUSTERED INDEX IX_Bookings_BookingTime_Status     ON dbo.Bookings (BookingTime, Status);
CREATE NONCLUSTERED INDEX IX_PlaySessions_StartTime_Status   ON dbo.PlaySessions (StartTime, Status);
CREATE NONCLUSTERED INDEX IX_Invoices_CreatedAt_Status       ON dbo.Invoices (CreatedAt, PaymentStatus);
CREATE NONCLUSTERED INDEX IX_InvoiceDetails_MenuItemId       ON dbo.InvoiceDetails (MenuItemId);
CREATE NONCLUSTERED INDEX IX_WorkShifts_ShiftDate            ON dbo.WorkShifts (ShiftDate, EmployeeId);
CREATE NONCLUSTERED INDEX IX_MaintenanceLogs_Status_Date     ON dbo.MaintenanceLogs (Status, MaintenanceDate);
GO

-- ============================================================================
-- 5. DỮ LIỆU MẪU (INSERT ĐÚNG 5 BẢN GHI CHO MỖI BẢNG = 65 BẢN GHI)
-- ============================================================================

-- 5.1. BilliardTables (5 bản ghi: TableId 1..5)
INSERT INTO dbo.BilliardTables (TableCode, TableName, Area, TableType, Status, IsActive) VALUES
('POOL-01', N'Bàn Pool 01',                N'Standard',    N'Pool',    N'Playing',     1),
('POOL-02', N'Bàn Pool 02',                N'Standard',    N'Pool',    N'Available',   1),
('VIP-01',  N'Bàn Pool VIP 01',            N'VIP',         N'Pool',    N'Reserved',    1),
('CRM-01',  N'Bàn Carom 3 Băng 01',        N'VIP',         N'Carom',   N'Maintenance', 1),
('SNK-01',  N'Bàn Snooker Phòng Riêng 01', N'PrivateRoom', N'Snooker', N'Available',   1);
GO

-- 5.2. PriceLists (5 bản ghi: PriceListId 1..5)
INSERT INTO dbo.PriceLists (PriceName, Area, TableType, DayType, StartTime, EndTime, HourlyRate, IsCombo, ComboHours, ComboPrice, IsActive) VALUES
(N'Pool Thường - Ngày thường (Sáng/Chiều)', N'Standard',    N'Pool',    N'Weekday', '08:00:00', '17:00:00',  60000, 0, NULL,   NULL,   1),
(N'Pool Thường - Giờ vàng tối',             N'Standard',    N'Pool',    N'All',     '17:00:00', '23:59:00',  80000, 0, NULL,   NULL,   1),
(N'Pool VIP - Cuối tuần',                   N'VIP',         N'Pool',    N'Weekend', '08:00:00', '23:59:00', 120000, 0, NULL,   NULL,   1),
(N'Carom VIP - Combo 3 giờ',                N'VIP',         N'Carom',   N'All',     '08:00:00', '22:00:00', 110000, 1, 3.00,   290000, 1),
(N'Snooker Phòng riêng - Cả ngày',          N'PrivateRoom', N'Snooker', N'All',     '08:00:00', '23:59:00', 160000, 0, NULL,   NULL,   1);
GO

-- 5.3. Employees (5 bản ghi: EmployeeId 1..5)
INSERT INTO dbo.Employees (EmployeeCode, FullName, Phone, Username, PasswordHash, Role, EmploymentStatus, HireDate) VALUES
('NV001', N'Nguyễn Văn An',   '0901000001', 'admin',     N'HASH_DEMO_ADMIN_123',   N'Manager',    N'Active', '2024-01-10'),
('NV002', N'Trần Thị Bích',   '0901000002', 'thungan01', N'HASH_DEMO_CASHIER_01',  N'Cashier',    N'Active', '2024-03-15'),
('NV003', N'Lê Minh Cường',   '0901000003', 'thungan02', N'HASH_DEMO_CASHIER_02',  N'Cashier',    N'Active', '2024-06-01'),
('NV004', N'Phạm Hoàng Dũng', '0901000004', 'phucvu01',  N'HASH_DEMO_STAFF_01',    N'Staff',      N'Active', '2025-01-20'),
('NV005', N'Võ Thành Đạt',    '0901000005', 'kythuat01', N'HASH_DEMO_TECH_01',     N'Technician', N'Active', '2025-02-10');
GO

-- 5.4. RolePermissions (5 bản ghi)
INSERT INTO dbo.RolePermissions (Role, PermissionCode) VALUES
(N'Manager', 'CANCEL_BILL'),
(N'Manager', 'EDIT_TIME'),
(N'Manager', 'VIEW_REPORT'),
(N'Manager', 'MANAGE_USERS'),
(N'Cashier', 'APPLY_DISCOUNT');
GO

-- 5.5. WorkShifts (5 bản ghi: ShiftId 1..5)
INSERT INTO dbo.WorkShifts (EmployeeId, ShiftDate, ShiftName, CheckInTime, CheckOutTime, OpeningCash, ClosingCash, HandoverToEmployeeId, HandoverNote) VALUES
(2, '2026-12-03', N'Morning',   '2026-12-03 07:55:00', '2026-12-03 14:05:00', 2000000, 4850000, 3,    N'Bàn giao đầy đủ tiền mặt, các bàn ổn định'),
(3, '2026-12-03', N'Afternoon', '2026-12-03 14:00:00', '2026-12-03 22:00:00', 4850000, 8200000, 1,    N'Khách VIP-01 hẹn đặt tối ngày 04/12'),
(4, '2026-12-03', N'Evening',   '2026-12-03 16:00:00', '2026-12-03 23:30:00',       0,       0, NULL, N'Đã vệ sinh bàn và sắp bi đầy đủ'),
(2, '2026-12-04', N'Morning',   '2026-12-04 08:00:00', NULL,                  2000000, NULL,    NULL, N'Đang trực ca sáng'),
(5, '2026-12-04', N'Morning',   '2026-12-04 08:15:00', NULL,                        0, NULL,    NULL, N'Kiểm tra và thay nỉ bàn Carom 01');
GO

-- 5.6. Customers (5 bản ghi: CustomerId 1..5)
INSERT INTO dbo.Customers (FullName, Phone, DateOfBirth, PreferencesNote, MemberTier, RewardPoints, PrepaidBalance, CreatedAt) VALUES
(N'Hoàng Gia Bảo', '0912000001', '1995-05-12', N'Thích bàn Pool VIP, hay uống Sting dâu',   N'VIP',      1250, 1500000, '2025-01-15 10:00:00'),
(N'Đỗ Minh Khoa',  '0912000002', '1998-09-20', N'Chơi Carom 3 băng vào buổi tối',           N'Gold',      680,  500000, '2025-04-10 18:30:00'),
(N'Bùi Thảo Vy',   '0912000003', '2000-11-04', N'Thích phòng riêng yên tĩnh',               N'Silver',    320,  200000, '2025-08-22 14:15:00'),
(N'Phan Quốc Huy', '0912000004', '1993-02-28', N'Hay đi nhóm 4 người cuối tuần',            N'Standard',   90,       0, '2026-01-05 19:00:00'),
(N'Ngô Thanh Tùng','0912000005', '1997-07-19', N'Ưa dùng cơ carbon riêng của quán',         N'Gold',      540,  350000, '2026-03-11 16:45:00');
GO

-- 5.7. Bookings (5 bản ghi: BookingId 1..5)
INSERT INTO dbo.Bookings (BookingCode, TableId, CustomerId, GuestName, GuestPhone, BookingTime, DepositAmount, Status, CreatedByEmployeeId, Note, CreatedAt) VALUES
('BK20261203-01', 2, 1,    NULL,            NULL,         '2026-12-03 18:00:00', 100000, N'CheckedIn', 2, N'Khách đã nhận bàn đúng giờ',      '2026-12-03 14:00:00'),
('BK20261203-02', 5, 3,    NULL,            NULL,         '2026-12-03 19:30:00', 150000, N'CheckedIn', 3, N'Phòng riêng nhóm 3 người',        '2026-12-03 15:20:00'),
('BK20261204-01', 3, 2,    NULL,            NULL,         '2026-12-04 18:30:00', 100000, N'Pending',   2, N'Hẹn tối nay chơi nhóm 4 người',   '2026-12-04 08:20:00'),
('BK20261204-02', 1, NULL, N'Trịnh Anh Tuấn','0988112233','2026-12-04 15:00:00',  50000, N'Cancelled', 2, N'Khách báo bận hủy trước 2 tiếng', '2026-12-04 08:40:00'),
('BK20261204-03', 2, NULL, N'Lý Hải Nam',   '0977445566', '2026-12-04 09:00:00',  50000, N'NoShow',    2, N'Quá 30 phút không thấy khách đến','2026-12-03 20:10:00');
GO

-- 5.8. PlaySessions (5 bản ghi: SessionId 1..5)
INSERT INTO dbo.PlaySessions (SessionCode, TableId, BookingId, CustomerId, PriceListId, StartTime, EndTime, TotalMinutes, AppliedHourlyRate, OpenedByEmployeeId, ClosedByEmployeeId, Status) VALUES
('SS20261203-01', 2, 1,    1, 2, '2026-12-03 18:00:00', '2026-12-03 20:00:00', 120,  80000, 2, 3,    N'Completed'),
('SS20261203-02', 5, 2,    3, 5, '2026-12-03 19:30:00', '2026-12-03 21:00:00',  90, 160000, 3, 3,    N'Completed'),
('SS20261203-03', 3, NULL, 2, 3, '2026-12-03 14:00:00', '2026-12-03 16:00:00', 120, 120000, 2, 3,    N'Completed'),
('SS20261204-01', 2, NULL, 4, 1, '2026-12-04 08:30:00', '2026-12-04 10:00:00',  90,  60000, 2, 2,    N'Completed'),
('SS20261204-02', 1, NULL, 5, 1, '2026-12-04 10:15:00', NULL,                    0,  60000, 2, NULL, N'Playing');
GO

-- 5.9. MenuItems (5 bản ghi: MenuItemId 1..5)
INSERT INTO dbo.MenuItems (ItemCode, ItemName, Category, SalePrice, Unit, IsAvailable, IsActive) VALUES
('DRK-01', N'Sting Dâu lon',             N'Drink',     20000, N'Lon',  1, 1),
('DRK-02', N'Cà phê sữa đá',             N'Drink',     28000, N'Ly',   1, 1),
('DRK-03', N'Bia Tiger bạc',             N'Drink',     30000, N'Lon',  1, 1),
('FOD-01', N'Mì xào bò trứng',           N'Food',      45000, N'Đĩa',  1, 1),
('ACC-01', N'Thuê găng tay & cơ riêng',  N'Accessory', 35000, N'Lượt', 1, 1);
GO

-- 5.10. Invoices (5 bản ghi: InvoiceId 1..5 — TotalAmount tự tính bằng Computed Column)
INSERT INTO dbo.Invoices (InvoiceCode, SessionId, CustomerId, TableAmount, MenuAmount, DiscountAmount, DiscountNote, PaymentMethod, PaymentStatus, PaidAt, CollectedByEmployeeId, CreatedAt) VALUES
('HD20261203-001', 1, 1, 160000, 85000, 24500, N'Giảm 10% hạng VIP',     N'PrepaidBalance', N'Paid',   '2026-12-03 20:05:00', 3,    '2026-12-03 18:00:00'),
('HD20261203-002', 2, 3, 240000, 56000, 15000, N'Đổi 50 điểm thành viên',N'BankTransfer',   N'Paid',   '2026-12-03 21:05:00', 3,    '2026-12-03 19:30:00'),
('HD20261203-003', 3, 2, 240000, 90000,     0, NULL,                     N'Cash',           N'Paid',   '2026-12-03 16:05:00', 3,    '2026-12-03 14:00:00'),
('HD20261204-001', 4, 4,  90000, 35000,     0, NULL,                     NULL,              N'Debt',   NULL,                  NULL, '2026-12-04 08:30:00'),
('HD20261204-002', 5, 5,      0,     0,     0, NULL,                     NULL,              N'Unpaid', NULL,                  NULL, '2026-12-04 10:15:00');
GO

-- 5.11. InvoiceDetails (5 bản ghi: InvoiceDetailId 1..5 — LineTotal tự tính bằng Computed Column)
INSERT INTO dbo.InvoiceDetails (InvoiceId, MenuItemId, Quantity, UnitPrice, Note) VALUES
(1, 1, 2, 20000, N'Ướp lạnh'),
(1, 4, 1, 45000, N'Ít cay'),
(2, 2, 2, 28000, N'Ít đá'),
(3, 3, 3, 30000, N'Kèm xô đá'),
(4, 5, 1, 35000, N'Cơ carbon số 02');
GO

-- 5.12. CustomerTransactions (5 bản ghi: TransactionId 1..5)
INSERT INTO dbo.CustomerTransactions (CustomerId, InvoiceId, TransactionType, PointsDelta, BalanceDelta, EmployeeId, CreatedAt, Note) VALUES
(1, NULL, N'TopUp',        0,  1000000, 2, '2026-12-03 17:50:00', N'Khách nạp thêm tiền vào ví trả trước'),
(1, 1,    N'SpendPrepaid', 0,  -220500, 3, '2026-12-03 20:05:00', N'Thanh toán hóa đơn HD20261203-001 bằng ví'),
(1, 1,    N'EarnPoint',   22,        0, 3, '2026-12-03 20:05:00', N'Tích điểm hóa đơn HD20261203-001'),
(2, 3,    N'EarnPoint',   33,        0, 3, '2026-12-03 16:05:00', N'Tích điểm hóa đơn HD20261203-003'),
(3, 2,    N'RedeemPoint',-50,        0, 3, '2026-12-03 21:05:00', N'Đổi 50 điểm lấy ưu đãi giảm 15.000đ');
GO

-- 5.13. MaintenanceLogs (5 bản ghi: MaintenanceId 1..5)
INSERT INTO dbo.MaintenanceLogs (TableId, AssetType, AssetName, MaintenanceDate, IssueDescription, ActionTaken, Cost, HandledByEmployeeId, Status) VALUES
(4,    N'Table',          N'Bàn Carom 3 Băng 01',          '2026-12-04 08:30:00', N'Mặt nỉ bị xước nhẹ và lệch cân bằng băng', N'Đang thay vải nỉ mới và căn chỉnh mặt đá', 1800000, 5, N'InProgress'),
(1,    N'Table',          N'Bàn Pool 01',                  '2026-11-28 09:00:00', N'Rách lưới lỗ góc phải',                    N'Đã thay mới bộ rọ lỗ bàn',                 350000, 5, N'Resolved'),
(NULL, N'Cue',            N'Bộ 5 cây cơ nhà số 01-05',     '2026-11-30 10:00:00', N'Mòn đầu tẩy',                              N'Đã thay 5 đầu tẩy mới',                    250000, 5, N'Resolved'),
(NULL, N'Light',          N'Đèn LED chiếu sáng khu VIP',   '2026-12-01 11:00:00', N'Nhấp nháy 1 bóng đèn bàn VIP-01',          N'Đã thay nguồn LED mới',                    180000, 5, N'Resolved'),
(NULL, N'AirConditioner', N'Điều hòa phòng riêng Snooker', '2026-12-04 09:45:00', N'Kém lạnh, có tiếng ồn nhẹ',                NULL,                                             0, 5, N'Reported');
GO

-- ============================================================================
-- 6. KIỂM TRA NHANH SỐ LƯỢNG BẢN GHI CẢ 13 BẢNG
-- ============================================================================
SELECT N'BilliardTables'       AS TableName, COUNT(*) AS TotalRows FROM dbo.BilliardTables       UNION ALL
SELECT N'PriceLists',                        COUNT(*)              FROM dbo.PriceLists           UNION ALL
SELECT N'Employees',                         COUNT(*)              FROM dbo.Employees            UNION ALL
SELECT N'RolePermissions',                   COUNT(*)              FROM dbo.RolePermissions      UNION ALL
SELECT N'WorkShifts',                        COUNT(*)              FROM dbo.WorkShifts           UNION ALL
SELECT N'Customers',                         COUNT(*)              FROM dbo.Customers            UNION ALL
SELECT N'Bookings',                          COUNT(*)              FROM dbo.Bookings             UNION ALL
SELECT N'PlaySessions',                      COUNT(*)              FROM dbo.PlaySessions         UNION ALL
SELECT N'MenuItems',                         COUNT(*)              FROM dbo.MenuItems            UNION ALL
SELECT N'Invoices',                          COUNT(*)              FROM dbo.Invoices             UNION ALL
SELECT N'InvoiceDetails',                    COUNT(*)              FROM dbo.InvoiceDetails       UNION ALL
SELECT N'CustomerTransactions',              COUNT(*)              FROM dbo.CustomerTransactions UNION ALL
SELECT N'MaintenanceLogs',                   COUNT(*)              FROM dbo.MaintenanceLogs;
GO
