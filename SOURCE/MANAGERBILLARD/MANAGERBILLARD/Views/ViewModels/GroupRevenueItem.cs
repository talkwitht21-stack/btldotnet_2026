namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Một dòng thống kê doanh thu theo nhóm (dùng chung cho Khu vực và Loại bàn).
    /// </summary>
    public class GroupRevenueItem
    {
        /// <summary>Tên nhóm hiển thị, ví dụ: "Khu VIP" hoặc "Snooker".</summary>
        public string Label { get; set; } = "";

        /// <summary>Số phiên chơi thuộc nhóm.</summary>
        public int SessionCount { get; set; }

        /// <summary>Tổng doanh thu của nhóm.</summary>
        public decimal TotalAmount { get; set; }
    }
}
