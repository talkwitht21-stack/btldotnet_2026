using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Phiên chơi thực tế trên bàn (bảng PlaySessions).
    /// </summary>
    [Table("PlaySessions")]
    public class PlaySession
    {
        [Key]
        public int SessionId { get; set; }

        [Required]
        [StringLength(20)]
        [Display(Name = "Mã phiên")]
        public string SessionCode { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng chọn bàn.")]
        [Display(Name = "Bàn")]
        public int TableId { get; set; }

        [Display(Name = "Lịch đặt")]
        public int? BookingId { get; set; }

        [Display(Name = "Khách hàng")]
        public int? CustomerId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn bảng giá.")]
        [Display(Name = "Bảng giá")]
        public int PriceListId { get; set; }

        [Display(Name = "Giờ bắt đầu")]
        public DateTime StartTime { get; set; } = DateTime.Now;

        [Display(Name = "Giờ kết thúc")]
        public DateTime? EndTime { get; set; }

        [Range(0, int.MaxValue)]
        [Display(Name = "Tổng số phút")]
        public int TotalMinutes { get; set; }

        [Range(0, 100000000)]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Đơn giá áp dụng (VNĐ/giờ)")]
        public decimal AppliedHourlyRate { get; set; }

        [Display(Name = "Nhân viên mở bàn")]
        public int OpenedByEmployeeId { get; set; }

        [Display(Name = "Nhân viên chốt bàn")]
        public int? ClosedByEmployeeId { get; set; }

        // Giá trị: Playing, Completed, Cancelled
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái")]
        public string Status { get; set; } = "Playing";

        // Đối tượng liên kết
        public BilliardTable? BilliardTable { get; set; }
        public Booking? Booking { get; set; }
        public Customer? Customer { get; set; }
        public PriceList? PriceList { get; set; }
        public Employee? OpenedByEmployee { get; set; }
        public Employee? ClosedByEmployee { get; set; }
        public Invoice? Invoice { get; set; }
    }
}
