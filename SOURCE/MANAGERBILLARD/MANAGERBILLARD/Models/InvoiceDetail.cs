using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Chi tiết món gọi thêm (bảng trung gian N-N giữa Invoices và MenuItems).
    /// </summary>
    [Table("InvoiceDetails")]
    public class InvoiceDetail
    {
        [Key]
        public int InvoiceDetailId { get; set; }

        [Required]
        [Display(Name = "Hóa đơn")]
        public int InvoiceId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn món.")]
        [Display(Name = "Món")]
        public int MenuItemId { get; set; }

        [Range(1, 1000, ErrorMessage = "Số lượng phải từ 1 đến 1000.")]
        [Display(Name = "Số lượng")]
        public int Quantity { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Đơn giá (VNĐ)")]
        public decimal UnitPrice { get; set; }

        // Cột do SQL Server tự động tính: Quantity * UnitPrice
        [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Thành tiền (VNĐ)")]
        public decimal LineTotal { get; set; }

        [StringLength(250)]
        [Display(Name = "Ghi chú")]
        public string? Note { get; set; }

        // Đối tượng liên kết
        public Invoice? Invoice { get; set; }
        public MenuItem? MenuItem { get; set; }
    }
}
