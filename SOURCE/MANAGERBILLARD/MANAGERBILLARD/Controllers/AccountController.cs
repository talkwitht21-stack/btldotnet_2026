using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Controller xử lý Đăng nhập, Đăng xuất và Từ chối truy cập.
    /// </summary>
    public class AccountController : Controller
    {
        private readonly AppDbContext _context;

        public AccountController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string username, string password, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.Username = username;

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                ViewBag.Error = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.";
                return View();
            }

            try
            {
                string cleanUsername = username.Trim();
                Employee? emp = await _context.Employees
                    .FirstOrDefaultAsync(e => e.Username == cleanUsername);

                if (emp == null)
                {
                    ViewBag.Error = "Tên đăng nhập hoặc mật khẩu không đúng.";
                    return View();
                }

                if (emp.EmploymentStatus != "Active")
                {
                    ViewBag.Error = "Tài khoản này đã ngừng hoạt động hoặc đang tạm nghỉ.";
                    return View();
                }

                string hashedInput = HashSha256(password);

                // Hỗ trợ cả mật khẩu đã băm SHA256 và mật khẩu mặc định "123456" của dữ liệu mẫu
                bool isDemoHash = emp.PasswordHash.StartsWith("HASH_DEMO_") || emp.PasswordHash.StartsWith("AQAAAA");
                bool isPasswordValid = (emp.PasswordHash == hashedInput)
                                    || (emp.PasswordHash == password)
                                    || (isDemoHash && password == "123456");

                if (!isPasswordValid)
                {
                    ViewBag.Error = "Tên đăng nhập hoặc mật khẩu không đúng.";
                    return View();
                }

                // Chuyển mật khẩu mẫu về dạng băm SHA256 thống nhất
                if (emp.PasswordHash != hashedInput)
                {
                    emp.PasswordHash = hashedInput;
                    await _context.SaveChangesAsync();
                }

                // Lấy danh sách quyền thao tác của vai trò hiện tại
                List<string> permissions = await _context.RolePermissions
                    .Where(r => r.Role == emp.Role)
                    .Select(r => r.PermissionCode)
                    .ToListAsync();

                // Lưu thông tin tài khoản vào Cookie Claims
                List<Claim> claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, emp.EmployeeId.ToString()),
                    new Claim(ClaimTypes.Name, emp.Username),
                    new Claim("FullName", emp.FullName),
                    new Claim(ClaimTypes.Role, emp.Role)
                };

                foreach (string code in permissions)
                {
                    claims.Add(new Claim("Permission", code));
                }

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var principal = new ClaimsPrincipal(identity);

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

                TempData["Success"] = "Đăng nhập thành công. Xin chào " + emp.FullName + "!";

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi đăng nhập: " + ex.Message;
                return View();
            }
        }

        // GET: /Account/Logout
        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["Success"] = "Đã đăng xuất khỏi hệ thống.";
            return RedirectToAction("Login");
        }

        // GET: /Account/AccessDenied
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        /// <summary>
        /// Hàm băm mật khẩu SHA256 cơ bản dùng chung cho đăng nhập và quản lý nhân viên.
        /// </summary>
        public static string HashSha256(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes);
        }
    }
}
