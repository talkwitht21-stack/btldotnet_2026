using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Ca trực và bàn giao ca (bảng WorkShifts).
    /// </summary>
    [Table("WorkShifts")]
    public class WorkShift
    {
        [Key]
        public int ShiftId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn nhân viên trực.")]
        [Display(Name = "Nhân viên trực")]
        public int EmployeeId { get; set; }

        [Column(TypeName = "date")]
        [DataType(DataType.Date)]
        [Display(Name = "Ngày trực")]
        public DateTime ShiftDate { get; set; } = DateTime.Today;

        // Giá trị: Morning, Afternoon, Evening
        [Required(ErrorMessage = "Vui lòng chọn ca trực.")]
        [StringLength(20)]
        [Display(Name = "Ca trực")]
        public string ShiftName { get; set; } = "Morning";

        [Display(Name = "Giờ nhận ca")]
        public DateTime? CheckInTime { get; set; }

        [Display(Name = "Giờ kết thúc ca")]
        public DateTime? CheckOutTime { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Tiền đầu ca không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền đầu ca (VNĐ)")]
        public decimal OpeningCash { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Tiền cuối ca không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền cuối ca (VNĐ)")]
        public decimal? ClosingCash { get; set; }

        [Display(Name = "Nhân viên nhận bàn giao")]
        public int? HandoverToEmployeeId { get; set; }

        [StringLength(500)]
        [Display(Name = "Ghi chú bàn giao")]
        public string? HandoverNote { get; set; }

        // Đối tượng liên kết
        public Employee? Employee { get; set; }
        public Employee? HandoverToEmployee { get; set; }
    }
}
