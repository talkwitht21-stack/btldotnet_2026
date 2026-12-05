using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Lịch sử nạp/tiêu điểm và số dư trả trước của khách hàng (bảng CustomerTransactions).
    /// </summary>
    [Table("CustomerTransactions")]
    public class CustomerTransaction
    {
        [Key]
        public int TransactionId { get; set; }

        [Required]
        [Display(Name = "Khách hàng")]
        public int CustomerId { get; set; }

        [Display(Name = "Hóa đơn")]
        public int? InvoiceId { get; set; }

        // Giá trị: EarnPoint, RedeemPoint, TopUp, SpendPrepaid
        [Required]
        [StringLength(20)]
        [Display(Name = "Loại giao dịch")]
        public string TransactionType { get; set; } = "";

        [Display(Name = "Biến động điểm")]
        public int PointsDelta { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Biến động số dư (VNĐ)")]
        public decimal BalanceDelta { get; set; }

        [Display(Name = "Nhân viên thực hiện")]
        public int EmployeeId { get; set; }

        [Display(Name = "Thời điểm")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [StringLength(300)]
        [Display(Name = "Ghi chú")]
        public string? Note { get; set; }

        // Đối tượng liên kết
        public Customer? Customer { get; set; }
        public Invoice? Invoice { get; set; }
        public Employee? Employee { get; set; }
    }
}
