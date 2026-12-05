namespace MANAGERBILLARD.Views.ViewModels
{
    /// <summary>
    /// Một dòng thống kê doanh thu theo ngày (tách riêng tiền giờ và tiền món).
    /// </summary>
    public class DailyRevenueItem
    {
        public DateTime Date { get; set; }

        /// <summary>Tổng tiền giờ chơi trong ngày.</summary>
        public decimal TableAmount { get; set; }

        /// <summary>Tổng tiền món / phụ kiện gọi thêm trong ngày.</summary>
        public decimal MenuAmount { get; set; }

        /// <summary>Tổng doanh thu thực thu trong ngày (đã trừ giảm giá).</summary>
        public decimal TotalAmount { get; set; }

        /// <summary>Số hóa đơn đã thanh toán trong ngày.</summary>
        public int InvoiceCount { get; set; }
    }
}
