using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Bàn chơi Bi-A (bảng BilliardTables).
    /// </summary>
    [Table("BilliardTables")]
    public class BilliardTable
    {
        [Key]
        public int TableId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã bàn.")]
        [StringLength(20)]
        [Display(Name = "Mã bàn")]
        public string TableCode { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập tên bàn.")]
        [StringLength(100)]
        [Display(Name = "Tên bàn")]
        public string TableName { get; set; } = "";

        // Giá trị: Standard, VIP, PrivateRoom
        [Required(ErrorMessage = "Vui lòng chọn khu vực.")]
        [StringLength(30)]
        [Display(Name = "Khu vực")]
        public string Area { get; set; } = "Standard";

        // Giá trị: Pool, Carom, Snooker
        [Required(ErrorMessage = "Vui lòng chọn loại bàn.")]
        [StringLength(30)]
        [Display(Name = "Loại bàn")]
        public string TableType { get; set; } = "Pool";

        // Giá trị: Available, Playing, Reserved, Maintenance
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái")]
        public string Status { get; set; } = "Available";

        [Display(Name = "Đang sử dụng")]
        public bool IsActive { get; set; } = true;

        // Danh sách liên kết (1 - N)
        public List<Booking> Bookings { get; set; } = new List<Booking>();
        public List<PlaySession> PlaySessions { get; set; } = new List<PlaySession>();
        public List<MaintenanceLog> MaintenanceLogs { get; set; } = new List<MaintenanceLog>();
    }
}
