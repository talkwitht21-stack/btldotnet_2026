using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MANAGERBILLARD.Models
{
    /// <summary>
    /// Phân quyền thao tác theo vai trò (bảng RolePermissions).
    /// Khóa chính ghép gồm Role và PermissionCode.
    /// </summary>
    [Table("RolePermissions")]
    public class RolePermission
    {
        // Giá trị: Manager, Cashier, Staff, Technician
        [Required]
        [StringLength(20)]
        [Display(Name = "Vai trò")]
        public string Role { get; set; } = "";

        // Giá trị: CANCEL_BILL, EDIT_TIME, APPLY_DISCOUNT, VIEW_REPORT, MANAGE_USERS, MANAGE_TABLES, MANAGE_MENU
        [Required]
        [StringLength(50)]
        [Display(Name = "Mã quyền")]
        public string PermissionCode { get; set; } = "";
    }
}
