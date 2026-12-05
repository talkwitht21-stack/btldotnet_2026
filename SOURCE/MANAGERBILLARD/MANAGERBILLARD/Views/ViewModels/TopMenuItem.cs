namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Một dòng trong bảng "Top món bán chạy".
    /// </summary>
    public class TopMenuItem
    {
        public string ItemName { get; set; } = "";

        /// <summary>Danh mục món (Đồ uống, Đồ ăn, Phụ kiện).</summary>
        public string Category { get; set; } = "";

        /// <summary>Tổng số lượng đã bán trong khoảng ngày.</summary>
        public int QuantitySold { get; set; }

        /// <summary>Tổng tiền thu được từ món này.</summary>
        public decimal Revenue { get; set; }
    }
}
