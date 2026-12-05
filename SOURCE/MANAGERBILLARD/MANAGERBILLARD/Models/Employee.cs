using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Nhân viên quán Bi-A (bảng Employees).
    /// </summary>
    [Table("Employees")]
    public class Employee
    {
        [Key]
        public int EmployeeId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã nhân viên.")]
        [StringLength(20)]
        [Display(Name = "Mã nhân viên")]
        public string EmployeeCode { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
        [StringLength(100)]
        [Display(Name = "Họ và tên")]
        public string FullName { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
        [StringLength(15)]
        [Display(Name = "Số điện thoại")]
        public string Phone { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
        [StringLength(50)]
        [Display(Name = "Tên đăng nhập")]
        public string Username { get; set; } = "";

        [Required]
        [StringLength(255)]
        [Display(Name = "Mật khẩu")]
        public string PasswordHash { get; set; } = "";

        // Giá trị: Manager, Cashier, Staff, Technician
        [Required(ErrorMessage = "Vui lòng chọn vai trò.")]
        [StringLength(20)]
        [Display(Name = "Vai trò")]
        public string Role { get; set; } = "Staff";

        // Giá trị: Active, OnLeave, Resigned
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái làm việc")]
        public string EmploymentStatus { get; set; } = "Active";

        [Column(TypeName = "date")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày vào làm")]
        public DateTime HireDate { get; set; } = DateTime.Today;

        // Danh sách liên kết (1 - N)
        public List<WorkShift> WorkShifts { get; set; } = new List<WorkShift>();
        public List<WorkShift> HandoverShifts { get; set; } = new List<WorkShift>();
        public List<Booking> CreatedBookings { get; set; } = new List<Booking>();
        public List<PlaySession> OpenedSessions { get; set; } = new List<PlaySession>();
        public List<PlaySession> ClosedSessions { get; set; } = new List<PlaySession>();
        public List<Invoice> CollectedInvoices { get; set; } = new List<Invoice>();
        public List<CustomerTransaction> CustomerTransactions { get; set; } = new List<CustomerTransaction>();
        public List<MaintenanceLog> HandledMaintenances { get; set; } = new List<MaintenanceLog>();
    }
}
