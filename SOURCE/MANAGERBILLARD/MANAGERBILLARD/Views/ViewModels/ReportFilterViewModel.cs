using System.ComponentModel.DataAnnotations;

namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Điều kiện lọc của trang báo cáo: khoảng ngày cần thống kê.
    /// </summary>
    public class ReportFilterViewModel
    {
        [DataType(DataType.Date)]
        [Display(Name = "Từ ngày")]
        public DateTime FromDate { get; set; } = DateTime.Today.AddDays(-30);

        [DataType(DataType.Date)]
        [Display(Name = "Đến ngày")]
        public DateTime ToDate { get; set; } = DateTime.Today;
    }
}
