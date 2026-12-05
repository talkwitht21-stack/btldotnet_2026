using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Đặt bàn trước (bảng Bookings).
    /// </summary>
    [Table("Bookings")]
    public class Booking
    {
        [Key]
        public int BookingId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã đặt bàn.")]
        [StringLength(20)]
        [Display(Name = "Mã đặt bàn")]
        public string BookingCode { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng chọn bàn.")]
        [Display(Name = "Bàn")]
        public int TableId { get; set; }

        [Display(Name = "Khách thành viên")]
        public int? CustomerId { get; set; }

        [StringLength(100)]
        [Display(Name = "Tên khách vãng lai")]
        public string? GuestName { get; set; }

        [StringLength(15)]
        [Display(Name = "SĐT khách vãng lai")]
        public string? GuestPhone { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn thời gian đặt.")]
        [Display(Name = "Thời gian đặt")]
        public DateTime BookingTime { get; set; } = DateTime.Now;

        [Range(0, 100000000, ErrorMessage = "Tiền cọc không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền cọc (VNĐ)")]
        public decimal DepositAmount { get; set; }

        // Giá trị: Pending, CheckedIn, Cancelled, NoShow
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái")]
        public string Status { get; set; } = "Pending";

        [Display(Name = "Nhân viên tạo")]
        public int CreatedByEmployeeId { get; set; }

        [StringLength(500)]
        [Display(Name = "Ghi chú")]
        public string? Note { get; set; }

        [Display(Name = "Ngày tạo")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Đối tượng liên kết
        public BilliardTable? BilliardTable { get; set; }
        public Customer? Customer { get; set; }
        public Employee? CreatedByEmployee { get; set; }
        public PlaySession? PlaySession { get; set; }
    }
}
