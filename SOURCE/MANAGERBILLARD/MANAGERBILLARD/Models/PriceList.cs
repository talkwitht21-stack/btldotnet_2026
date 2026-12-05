using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Bảng giá giờ chơi và gói combo (bảng PriceLists).
    /// </summary>
    [Table("PriceLists")]
    public class PriceList
    {
        [Key]
        public int PriceListId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên bảng giá.")]
        [StringLength(150)]
        [Display(Name = "Tên bảng giá")]
        public string PriceName { get; set; } = "";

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

        // Giá trị: Weekday, Weekend, All
        [Required(ErrorMessage = "Vui lòng chọn loại ngày.")]
        [StringLength(20)]
        [Display(Name = "Loại ngày")]
        public string DayType { get; set; } = "All";

        [Display(Name = "Giờ bắt đầu")]
        public TimeSpan StartTime { get; set; }

        [Display(Name = "Giờ kết thúc")]
        public TimeSpan EndTime { get; set; }

        [Range(0, 100000000, ErrorMessage = "Giá giờ không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Giá theo giờ (VNĐ)")]
        public decimal HourlyRate { get; set; }

        [Display(Name = "Là gói combo")]
        public bool IsCombo { get; set; }

        [Range(0.5, 24, ErrorMessage = "Số giờ combo từ 0.5 đến 24.")]
        [Column(TypeName = "decimal(5,2)")]
        [Display(Name = "Số giờ combo")]
        public decimal? ComboHours { get; set; }

        [Range(0, 100000000, ErrorMessage = "Giá combo không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Giá combo (VNĐ)")]
        public decimal? ComboPrice { get; set; }

        [Display(Name = "Đang áp dụng")]
        public bool IsActive { get; set; } = true;

        // Danh sách liên kết (1 - N)
        public List<PlaySession> PlaySessions { get; set; } = new List<PlaySession>();
    }
}
