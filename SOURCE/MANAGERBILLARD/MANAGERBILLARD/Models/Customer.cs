using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Khách hàng và thành viên (bảng Customers).
    /// </summary>
    [Table("Customers")]
    public class Customer
    {
        [Key]
        public int CustomerId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên khách hàng.")]
        [StringLength(100)]
        [Display(Name = "Họ và tên")]
        public string FullName { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
        [StringLength(15)]
        [Display(Name = "Số điện thoại")]
        public string Phone { get; set; } = "";

        [Column(TypeName = "date")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày sinh")]
        public DateTime? DateOfBirth { get; set; }

        [StringLength(500)]
        [Display(Name = "Ghi chú sở thích")]
        public string? PreferencesNote { get; set; }

        // Giá trị: Standard, Silver, Gold, VIP
        [Required]
        [StringLength(20)]
        [Display(Name = "Hạng thành viên")]
        public string MemberTier { get; set; } = "Standard";

        [Range(0, int.MaxValue, ErrorMessage = "Điểm tích lũy không được âm.")]
        [Display(Name = "Điểm tích lũy")]
        public int RewardPoints { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Số dư không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Số dư trả trước (VNĐ)")]
        public decimal PrepaidBalance { get; set; }

        [Display(Name = "Ngày đăng ký")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Danh sách liên kết (1 - N)
        public List<Booking> Bookings { get; set; } = new List<Booking>();
        public List<PlaySession> PlaySessions { get; set; } = new List<PlaySession>();
        public List<Invoice> Invoices { get; set; } = new List<Invoice>();
        public List<CustomerTransaction> CustomerTransactions { get; set; } = new List<CustomerTransaction>();
    }
}
