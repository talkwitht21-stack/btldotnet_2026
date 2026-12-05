using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Món ăn, đồ uống và phụ kiện (bảng MenuItems).
    /// </summary>
    [Table("MenuItems")]
    public class MenuItem
    {
        [Key]
        public int MenuItemId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã món.")]
        [StringLength(20)]
        [Display(Name = "Mã món")]
        public string ItemCode { get; set; } = "";

        [Required(ErrorMessage = "Vui lòng nhập tên món.")]
        [StringLength(120)]
        [Display(Name = "Tên món")]
        public string ItemName { get; set; } = "";

        // Giá trị: Drink, Food, Accessory
        [Required(ErrorMessage = "Vui lòng chọn danh mục.")]
        [StringLength(20)]
        [Display(Name = "Danh mục")]
        public string Category { get; set; } = "Drink";

        [Range(0, 100000000, ErrorMessage = "Giá bán không được âm.")]
        [Column(TypeName = "decimal(18,2)")]
        [Display(Name = "Giá bán (VNĐ)")]
        public decimal SalePrice { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập đơn vị tính.")]
        [StringLength(30)]
        [Display(Name = "Đơn vị tính")]
        public string Unit { get; set; } = "";

        [Display(Name = "Còn hàng")]
        public bool IsAvailable { get; set; } = true;

        [Display(Name = "Đang kinh doanh")]
        public bool IsActive { get; set; } = true;

        // Danh sách liên kết (quan hệ N-N với Invoices qua InvoiceDetails)
        public List<InvoiceDetail> InvoiceDetails { get; set; } = new List<InvoiceDetail>();
    }
}
