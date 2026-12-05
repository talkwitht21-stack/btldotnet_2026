namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Một dòng thống kê chi phí bảo trì theo loại thiết bị.
    /// </summary>
    public class MaintenanceCostItem
    {
        /// <summary>Tên loại thiết bị hiển thị, ví dụ: "Bàn Bi-A", "Điều hòa".</summary>
        public string AssetTypeLabel { get; set; } = "";

        /// <summary>Số phiếu bảo trì của loại thiết bị.</summary>
        public int LogCount { get; set; }

        /// <summary>Tổng chi phí sửa chữa.</summary>
        public decimal TotalCost { get; set; }
    }
}
