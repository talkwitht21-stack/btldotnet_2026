using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý bảng phân quyền thao tác theo vai trò (chỉ Admin được truy cập).
    /// </summary>
    [Authorize(Roles = "Manager")]
    public class RolePermissionsController : Controller
    {
        private readonly AppDbContext _context;

        // Danh sách 4 vai trò và 7 mã quyền khớp với ràng buộc CHECK trong SQL Server
        private static readonly List<string> ValidRoles = new List<string>
        {
            "Manager", "Cashier", "Staff", "Technician"
        };

        private static readonly List<string> ValidPermissions = new List<string>
        {
            "CANCEL_BILL",
            "EDIT_TIME",
            "APPLY_DISCOUNT",
            "VIEW_REPORT",
            "MANAGE_USERS",
            "MANAGE_TABLES",
            "MANAGE_MENU"
        };

        public RolePermissionsController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /RolePermissions
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            List<RolePermission> currentPermissions = await _context.RolePermissions.ToListAsync();
            return View(currentPermissions);
        }

        // POST: /RolePermissions/Save
        // Mỗi ô checkbox được tích sẽ gửi chuỗi dạng "Role|PermissionCode" vào danh sách selectedItems
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(List<string>? selectedItems)
        {
            selectedItems ??= new List<string>();

            // Luôn giữ quyền quản lý nhân sự cho Admin để tránh tự khóa tài khoản
            if (!selectedItems.Contains("Manager|MANAGE_USERS"))
            {
                selectedItems.Add("Manager|MANAGE_USERS");
            }

            // Dùng Transaction đảm bảo xóa cũ + thêm mới thành công trọn vẹn hoặc hoàn tác nếu lỗi
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Xóa toàn bộ danh sách phân quyền cũ
                List<RolePermission> oldList = await _context.RolePermissions.ToListAsync();
                _context.RolePermissions.RemoveRange(oldList);
                await _context.SaveChangesAsync();

                // 2. Thêm lại các dòng phân quyền mới được tích chọn
                foreach (string item in selectedItems.Distinct())
                {
                    string[] parts = item.Split('|');
                    if (parts.Length == 2)
                    {
                        string role = parts[0];
                        string code = parts[1];

                        if (ValidRoles.Contains(role) && ValidPermissions.Contains(code))
                        {
                            _context.RolePermissions.Add(new RolePermission
                            {
                                Role = role,
                                PermissionCode = code
                            });
                        }
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Cập nhật phân quyền thành công. Nhân viên cần đăng nhập lại để nhận quyền mới.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi lưu phân quyền: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
