using MANAGERBILLARD.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Controller trang chủ và trang báo lỗi chung.
    /// </summary>
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;

        public HomeController(AppDbContext context)
        {
            _context = context;
        }

        // Trang chủ: chỉ tải đúng dữ liệu theo mức quyền của người truy cập
        public async Task<IActionResult> Index()
        {
            try
            {
                bool connected = await _context.Database.CanConnectAsync();
                ViewBag.Connected = connected;

                if (connected)
                {
                    // Thông tin công khai: số bàn hiện đang trống cho khách xem
                    ViewBag.AvailableTables = await _context.BilliardTables
                        .CountAsync(t => t.IsActive && t.Status == "Available");

                    // Nếu đã đăng nhập (Nhân viên hoặc Admin) -> tải thêm số liệu vận hành
                    if (User.Identity?.IsAuthenticated == true)
                    {
                        ViewBag.TotalTables = await _context.BilliardTables.CountAsync(t => t.IsActive);
                        ViewBag.PlayingTables = await _context.BilliardTables.CountAsync(t => t.IsActive && t.Status == "Playing");
                        ViewBag.MaintenanceTables = await _context.BilliardTables.CountAsync(t => t.IsActive && t.Status == "Maintenance");
                        ViewBag.TotalCustomers = await _context.Customers.CountAsync();
                        ViewBag.TotalMenuItems = await _context.MenuItems.CountAsync(m => m.IsActive);

                        // Nếu là Admin duy nhất (vai trò Manager) -> tải thêm nhân sự & doanh thu hôm nay
                        if (User.IsInRole("Manager"))
                        {
                            ViewBag.ActiveEmployees = await _context.Employees
                                .CountAsync(e => e.EmploymentStatus == "Active");

                            DateTime today = DateTime.Today;
                            DateTime tomorrow = today.AddDays(1);
                            ViewBag.TodayRevenue = await _context.Invoices
                                .Where(i => i.PaymentStatus == "Paid" && i.PaidAt >= today && i.PaidAt < tomorrow)
                                .SumAsync(i => (decimal?)i.TotalAmount) ?? 0m;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ViewBag.Connected = false;
                ViewBag.ErrorMessage = ex.Message;
            }

            return View();
        }

        // Trang báo lỗi thân thiện khi gõ sai đường dẫn hoặc có lỗi hệ thống
        public IActionResult Error()
        {
            ViewBag.StatusCode = Response.StatusCode;
            return View();
        }
    }
}
