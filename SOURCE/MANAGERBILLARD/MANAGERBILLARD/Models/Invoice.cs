using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Hóa đơn và thanh toán (bảng Invoices).
    /// </summary>
    [Table("Invoices")]
    public class Invoice
    {
        [Key]
        public int InvoiceId { get; set; }

        [Required]
        [StringLength(25)]
        [Display(Name = "Số hóa đơn")]
        public string InvoiceCode { get; set; } = "";

        [Display(Name = "Phiên chơi")]
        public int? SessionId { get; set; }

        [Display(Name = "Khách hàng")]
        public int? CustomerId { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền giờ (VNĐ)")]
        public decimal TableAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tiền món (VNĐ)")]
        public decimal MenuAmount { get; set; }

        [Range(0, 1000000000, ErrorMessage = "Giảm giá không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Giảm giá (VNĐ)")]
        public decimal DiscountAmount { get; set; }

        [StringLength(250)]
        [Display(Name = "Lý do giảm giá")]
        public string? DiscountNote { get; set; }

        // Cột do SQL Server tự động tính: TableAmount + MenuAmount - DiscountAmount
        [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Tổng tiền (VNĐ)")]
        public decimal TotalAmount { get; set; }

        // Giá trị: Cash, BankTransfer, EWallet, Card, PrepaidBalance
        [StringLength(20)]
        [Display(Name = "Phương thức thanh toán")]
        public string? PaymentMethod { get; set; }

        // Giá trị: Unpaid, Paid, Debt, Cancelled
        [Required]
        [StringLength(20)]
        [Display(Name = "Trạng thái thanh toán")]
        public string PaymentStatus { get; set; } = "Unpaid";

        [Display(Name = "Thời điểm thanh toán")]
        public DateTime? PaidAt { get; set; }

        [Display(Name = "Nhân viên thu tiền")]
        public int? CollectedByEmployeeId { get; set; }

        [Display(Name = "Ngày lập")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // Đối tượng & Danh sách liên kết
        public PlaySession? PlaySession { get; set; }
        public Customer? Customer { get; set; }
        public Employee? CollectedByEmployee { get; set; }
        public List<InvoiceDetail> InvoiceDetails { get; set; } = new List<InvoiceDetail>();
        public List<CustomerTransaction> CustomerTransactions { get; set; } = new List<CustomerTransaction>();
    }
}
