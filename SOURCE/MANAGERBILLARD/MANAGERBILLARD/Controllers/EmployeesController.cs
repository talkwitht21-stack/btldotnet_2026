using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý nhân viên (chỉ tài khoản Admin duy nhất có vai trò Manager được truy cập).
    /// </summary>
    [Authorize(Roles = "Manager")]
    public class EmployeesController : Controller
    {
        private readonly AppDbContext _context;

        public EmployeesController(AppDbContext context)
        {
            _context = context;
        }

        // GET: /Employees
        // Tìm kiếm + Lọc + Sắp xếp + Phân trang cơ bản bằng LINQ
        public async Task<IActionResult> Index(
            string? search,
            string? role,
            string? status,
            string sort = "code",
            int page = 1)
        {
            IQueryable<Employee> query = _context.Employees.AsQueryable();

            // 1. Tìm kiếm theo Mã NV, Họ tên hoặc SĐT
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(e =>
                    e.EmployeeCode.Contains(keyword) ||
                    e.FullName.Contains(keyword) ||
                    e.Phone.Contains(keyword));
            }

            // 2. Lọc theo Vai trò
            if (!string.IsNullOrWhiteSpace(role))
            {
                query = query.Where(e => e.Role == role);
            }

            // 3. Lọc theo Trạng thái làm việc
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(e => e.EmploymentStatus == status);
            }

            // 4. Sắp xếp
            switch (sort)
            {
                case "name":
                    query = query.OrderBy(e => e.FullName);
                    break;
                case "name_desc":
                    query = query.OrderByDescending(e => e.FullName);
                    break;
                case "date_desc":
                    query = query.OrderByDescending(e => e.HireDate).ThenBy(e => e.EmployeeCode);
                    break;
                default:
                    query = query.OrderBy(e => e.EmployeeCode);
                    break;
            }

            // 5. Phân trang cơ bản (5 dòng / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<Employee> employees = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Role = role;
            ViewBag.Status = status;
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(employees);
        }

        // GET: /Employees/Details/5
        public async Task<IActionResult> Details(int id)
        {
            Employee? employee = await _context.Employees
                .Include(e => e.WorkShifts)
                .FirstOrDefaultAsync(e => e.EmployeeId == id);

            if (employee == null)
            {
                TempData["Error"] = "Không tìm thấy nhân viên.";
                return RedirectToAction(nameof(Index));
            }

            return View(employee);
        }

        // GET: /Employees/Create
        [HttpGet]
        public IActionResult Create()
        {
            var model = new Employee
            {
                Role = "Cashier",
                EmploymentStatus = "Active",
                HireDate = DateTime.Today
            };
            return View(model);
        }

        // POST: /Employees/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Employee model, string? password)
        {
            // Bỏ qua kiểm tra PasswordHash tự động vì mật khẩu nhập từ ô password riêng
            ModelState.Remove("PasswordHash");

            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            {
                ModelState.AddModelError("", "Mật khẩu phải có ít nhất 6 ký tự.");
            }

            // Không cho tạo thêm tài khoản Admin thứ 2
            if (model.Role == "Manager")
            {
                ModelState.AddModelError("Role", "Hệ thống chỉ có 1 tài khoản Admin duy nhất.");
            }

            model.EmployeeCode = (model.EmployeeCode ?? "").Trim();
            model.Phone = (model.Phone ?? "").Trim();
            model.Username = (model.Username ?? "").Trim();

            // Kiểm tra trùng lặp dữ liệu
            if (await _context.Employees.AnyAsync(e => e.EmployeeCode == model.EmployeeCode))
            {
                ModelState.AddModelError("EmployeeCode", "Mã nhân viên này đã tồn tại.");
            }
            if (await _context.Employees.AnyAsync(e => e.Phone == model.Phone))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng.");
            }
            if (await _context.Employees.AnyAsync(e => e.Username == model.Username))
            {
                ModelState.AddModelError("Username", "Tên đăng nhập này đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                model.PasswordHash = AccountController.HashSha256(password!);
                _context.Employees.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm nhân viên mới thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu nhân viên: " + ex.Message);
                return View(model);
            }
        }

        // GET: /Employees/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            Employee? employee = await _context.Employees.FindAsync(id);
            if (employee == null)
            {
                TempData["Error"] = "Không tìm thấy nhân viên.";
                return RedirectToAction(nameof(Index));
            }

            return View(employee);
        }

        // POST: /Employees/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Employee model, string? newPassword)
        {
            if (id != model.EmployeeId)
            {
                return RedirectToAction(nameof(Index));
            }

            Employee? existing = await _context.Employees.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy nhân viên.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.Remove("PasswordHash");

            bool isMainAdmin = existing.Username == "admin" || existing.Role == "Manager";

            // Nếu người dùng có nhập mật khẩu mới thì kiểm tra độ dài
            if (!string.IsNullOrWhiteSpace(newPassword) && newPassword.Length < 6)
            {
                ModelState.AddModelError("", "Mật khẩu mới phải có ít nhất 6 ký tự.");
            }

            // Không cho nâng tài khoản thường lên thành Admin thứ 2
            if (!isMainAdmin && model.Role == "Manager")
            {
                ModelState.AddModelError("Role", "Hệ thống chỉ có 1 tài khoản Admin duy nhất.");
            }

            model.EmployeeCode = (model.EmployeeCode ?? "").Trim();
            model.Phone = (model.Phone ?? "").Trim();
            model.Username = (model.Username ?? "").Trim();

            // Kiểm tra trùng với nhân viên khác
            if (await _context.Employees.AnyAsync(e => e.EmployeeId != id && e.EmployeeCode == model.EmployeeCode))
            {
                ModelState.AddModelError("EmployeeCode", "Mã nhân viên này đã tồn tại.");
            }
            if (await _context.Employees.AnyAsync(e => e.EmployeeId != id && e.Phone == model.Phone))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được sử dụng.");
            }
            if (!isMainAdmin && await _context.Employees.AnyAsync(e => e.EmployeeId != id && e.Username == model.Username))
            {
                ModelState.AddModelError("Username", "Tên đăng nhập này đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                existing.EmployeeCode = model.EmployeeCode;
                existing.FullName = model.FullName;
                existing.Phone = model.Phone;
                existing.HireDate = model.HireDate;

                // Giữ cố định tên đăng nhập, vai trò và trạng thái hoạt động của Admin gốc
                if (!isMainAdmin)
                {
                    existing.Username = model.Username;
                    existing.Role = model.Role;
                    existing.EmploymentStatus = model.EmploymentStatus;
                }

                if (!string.IsNullOrWhiteSpace(newPassword))
                {
                    existing.PasswordHash = AccountController.HashSha256(newPassword);
                }

                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thông tin nhân viên thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi cập nhật: " + ex.Message);
                return View(model);
            }
        }

        // POST: /Employees/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            Employee? emp = await _context.Employees.FindAsync(id);
            if (emp == null)
            {
                TempData["Error"] = "Không tìm thấy nhân viên.";
                return RedirectToAction(nameof(Index));
            }

            if (emp.Username == "admin" || emp.Role == "Manager")
            {
                TempData["Error"] = "Không thể xóa tài khoản Admin duy nhất của hệ thống.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                // Kiểm tra nhân viên đã phát sinh dữ liệu nghiệp vụ chưa
                bool hasHistory =
                    await _context.WorkShifts.AnyAsync(w => w.EmployeeId == id || w.HandoverToEmployeeId == id) ||
                    await _context.Bookings.AnyAsync(b => b.CreatedByEmployeeId == id) ||
                    await _context.PlaySessions.AnyAsync(s => s.OpenedByEmployeeId == id || s.ClosedByEmployeeId == id) ||
                    await _context.Invoices.AnyAsync(i => i.CollectedByEmployeeId == id) ||
                    await _context.CustomerTransactions.AnyAsync(c => c.EmployeeId == id) ||
                    await _context.MaintenanceLogs.AnyAsync(m => m.HandledByEmployeeId == id);

                if (hasHistory)
                {
                    // Đã có lịch sử hóa đơn/ca trực -> chuyển sang Đã nghỉ việc để giữ toàn vẹn CSDL
                    emp.EmploymentStatus = "Resigned";
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Nhân viên đã có lịch sử giao dịch nên được chuyển sang trạng thái 'Đã nghỉ việc'.";
                }
                else
                {
                    _context.Employees.Remove(emp);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã xóa nhân viên khỏi hệ thống.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Không thể xóa nhân viên: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
