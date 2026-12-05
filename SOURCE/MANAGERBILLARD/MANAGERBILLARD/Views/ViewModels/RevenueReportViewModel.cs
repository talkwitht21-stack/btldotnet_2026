namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Dữ liệu tổng hợp của toàn trang báo cáo: bộ lọc, các chỉ số tổng và các bảng thống kê.
    /// </summary>
    public class RevenueReportViewModel
    {
        // Khoảng ngày đang thống kê
        public ReportFilterViewModel Filter { get; set; } = new ReportFilterViewModel();

        // ===== Các chỉ số tổng =====

        /// <summary>Tổng doanh thu của các hóa đơn đã thanh toán.</summary>
        public decimal TotalRevenue { get; set; }

        /// <summary>Tổng tiền giờ chơi.</summary>
        public decimal TotalTableAmount { get; set; }

        /// <summary>Tổng tiền món gọi thêm.</summary>
        public decimal TotalMenuAmount { get; set; }

        /// <summary>Số hóa đơn đã thanh toán.</summary>
        public int InvoiceCount { get; set; }

        /// <summary>Doanh thu trung bình trên mỗi hóa đơn.</summary>
        public decimal AverageInvoiceAmount { get; set; }

        /// <summary>Tổng tiền các hóa đơn đang ghi nợ chưa thu.</summary>
        public decimal TotalDebt { get; set; }

        /// <summary>Tổng chi phí bảo trì trong khoảng ngày.</summary>
        public decimal TotalMaintenanceCost { get; set; }

        // ===== Các bảng thống kê =====

        public List<DailyRevenueItem> DailyRevenue { get; set; } = new List<DailyRevenueItem>();

        public List<GroupRevenueItem> RevenueByArea { get; set; } = new List<GroupRevenueItem>();

        public List<GroupRevenueItem> RevenueByTableType { get; set; } = new List<GroupRevenueItem>();

        public List<TopMenuItem> TopMenuItems { get; set; } = new List<TopMenuItem>();

        public List<MaintenanceCostItem> MaintenanceCosts { get; set; } = new List<MaintenanceCostItem>();

        /// <summary>true khi không có hóa đơn nào trong khoảng ngày (View dùng để hiện thông báo thay cho biểu đồ).</summary>
        public bool HasData => InvoiceCount > 0;
    }
}
