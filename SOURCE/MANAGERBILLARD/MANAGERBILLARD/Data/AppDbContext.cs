using MANAGERBILLARD.Models;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Data
{
    /// <summary>
    /// Lớp kết nối cơ sở dữ liệu SQL Server (BilliardManagerDb).
    /// </summary>
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        // Khai báo 13 bảng dữ liệu
        public DbSet<BilliardTable> BilliardTables { get; set; }
        public DbSet<PriceList> PriceLists { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<WorkShift> WorkShifts { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<PlaySession> PlaySessions { get; set; }
        public DbSet<MenuItem> MenuItems { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<InvoiceDetail> InvoiceDetails { get; set; }
        public DbSet<CustomerTransaction> CustomerTransactions { get; set; }
        public DbSet<MaintenanceLog> MaintenanceLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // 1. Khóa chính ghép của bảng phân quyền (Role + PermissionCode)
            modelBuilder.Entity<RolePermission>()
                .HasKey(x => new { x.Role, x.PermissionCode });

            // 2. Quan hệ 1 - 1 (Đặt bàn -> Phiên chơi -> Hóa đơn)
            modelBuilder.Entity<PlaySession>()
                .HasOne(s => s.Booking).WithOne(b => b.PlaySession).HasForeignKey<PlaySession>(s => s.BookingId);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.PlaySession).WithOne(s => s.Invoice).HasForeignKey<Invoice>(i => i.SessionId);

            // 3. Chỉ rõ khóa ngoại cho các bảng nối tới Bàn chơi và Nhân viên
            modelBuilder.Entity<Booking>()
                .HasOne(b => b.BilliardTable).WithMany(t => t.Bookings).HasForeignKey(b => b.TableId);
            modelBuilder.Entity<Booking>()
                .HasOne(b => b.CreatedByEmployee).WithMany(e => e.CreatedBookings).HasForeignKey(b => b.CreatedByEmployeeId);

            modelBuilder.Entity<PlaySession>()
                .HasOne(s => s.BilliardTable).WithMany(t => t.PlaySessions).HasForeignKey(s => s.TableId);
            modelBuilder.Entity<PlaySession>()
                .HasOne(s => s.OpenedByEmployee).WithMany(e => e.OpenedSessions).HasForeignKey(s => s.OpenedByEmployeeId);
            modelBuilder.Entity<PlaySession>()
                .HasOne(s => s.ClosedByEmployee).WithMany(e => e.ClosedSessions).HasForeignKey(s => s.ClosedByEmployeeId);

            modelBuilder.Entity<WorkShift>()
                .HasOne(w => w.Employee).WithMany(e => e.WorkShifts).HasForeignKey(w => w.EmployeeId);
            modelBuilder.Entity<WorkShift>()
                .HasOne(w => w.HandoverToEmployee).WithMany(e => e.HandoverShifts).HasForeignKey(w => w.HandoverToEmployeeId);

            modelBuilder.Entity<Invoice>()
                .HasOne(i => i.CollectedByEmployee).WithMany(e => e.CollectedInvoices).HasForeignKey(i => i.CollectedByEmployeeId);

            modelBuilder.Entity<MaintenanceLog>()
                .HasOne(m => m.BilliardTable).WithMany(t => t.MaintenanceLogs).HasForeignKey(m => m.TableId);
            modelBuilder.Entity<MaintenanceLog>()
                .HasOne(m => m.HandledByEmployee).WithMany(e => e.HandledMaintenances).HasForeignKey(m => m.HandledByEmployeeId);
        }
    }
}
