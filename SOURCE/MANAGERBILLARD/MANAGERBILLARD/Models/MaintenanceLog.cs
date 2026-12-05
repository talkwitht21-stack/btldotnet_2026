using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Lịch sử bảo trì và sửa chữa bàn/dụng cụ (bảng MaintenanceLogs).
    /// </summary>
    [Table("MaintenanceLogs")]
    public class MaintenanceLog
    {
        [Key]
        public int MaintenanceId { get; set; }

        [Display(Name = "Bàn")]
        public int? TableId { get; set; }

        // Giá trị: Table, Cue, Ball, Light, AirConditioner, Other
        [Required(ErrorMessage = "Vui lòng chọn loại thiết bị.")]
        [StringLength(20)]
        [Display(Name = "Loại thiết bị")]
        public string AssetType { get; set; } = "Table";

        [Required(ErrorMessage = "Vui lòng nhập tên thiết bị.")]
        [StringLength(120)]
        [Display(Name = "Tên thiết bị")]
        public string AssetName { get; set; } = "";

        [Display(Name = "Ngày thực hiện")]
        public DateTime MaintenanceDate { get; set; } = DateTime.Now;

        [Required(ErrorMessage = "Vui lòng nhập mô tả sự cố.")]
        [StringLength(500)]
        [Display(Name = "Mô tả sự cố")]
        public string IssueDescription { get; set; } = "";

        [StringLength(500)]
        [Display(Name = "Cách xử lý")]
        public string? ActionTaken { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Chi phí không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Chi phí (VNĐ)")]
        public decimal Cost { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn người xử lý.")]
        [Display(Name = "Người xử lý")]
        public int HandledByEmployeeId { get; set; }

        // Giá trị: Reported, InProgress, Resolved
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái")]
        public string Status { get; set; } = "Reported";

        // Đối tượng liên kết
        public BilliardTable? BilliardTable { get; set; }
        public Employee? HandledByEmployee { get; set; }
    }
}
