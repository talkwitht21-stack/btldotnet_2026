using System.Security.Claims;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý hồ sơ khách hàng, hạng thành viên, điểm tích lũy và ví trả trước (bảng Customers & CustomerTransactions).
    /// </summary>
    [Authorize]
    public class CustomersController : Controller
    {
        private readonly AppDbContext _context;

        public CustomersController(AppDbContext context)
        {
            _context = context;
        }

        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        // GET: /Customers
        public async Task<IActionResult> Index(
            string? search,
            string? tier,
            string sort = "name",
            int page = 1)
        {
            IQueryable<Customer> query = _context.Customers.AsQueryable();

            // 1. Tìm kiếm theo Họ tên hoặc Số điện thoại
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(c =>
                    c.FullName.Contains(keyword) ||
                    c.Phone.Contains(keyword));
            }

            // 2. Lọc theo Hạng thành viên (Standard, Silver, Gold, VIP)
            if (!string.IsNullOrWhiteSpace(tier))
            {
                query = query.Where(c => c.MemberTier == tier);
            }

            // 3. Sắp xếp
            switch (sort)
            {
                case "points_desc":
                    query = query.OrderByDescending(c => c.RewardPoints).ThenBy(c => c.FullName);
                    break;
                case "balance_desc":
                    query = query.OrderByDescending(c => c.PrepaidBalance).ThenBy(c => c.FullName);
                    break;
                case "newest":
                    query = query.OrderByDescending(c => c.CreatedAt);
                    break;
                default:
                    query = query.OrderBy(c => c.FullName);
                    break;
            }

            // 4. Phân trang cơ bản (5 khách / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<Customer> customers = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Tier = tier;
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(customers);
        }

        // GET: /Customers/Details/5
        public async Task<IActionResult> Details(int id)
        {
            Customer? customer = await _context.Customers
                .Include(c => c.CustomerTransactions)
                    .ThenInclude(t => t.Employee)
                .Include(c => c.CustomerTransactions)
                    .ThenInclude(t => t.Invoice)
                .FirstOrDefaultAsync(c => c.CustomerId == id);

            if (customer == null)
            {
                TempData["Error"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Index));
            }

            return View(customer);
        }

        // GET: /Customers/Create
        [HttpGet]
        public IActionResult Create()
        {
            var model = new Customer
            {
                MemberTier = "Standard",
                RewardPoints = 0,
                PrepaidBalance = 0
            };
            return View(model);
        }

        // POST: /Customers/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Customer model)
        {
            model.FullName = (model.FullName ?? "").Trim();
            model.Phone = (model.Phone ?? "").Trim();

            if (await _context.Customers.AnyAsync(c => c.Phone == model.Phone))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được đăng ký cho khách hàng khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                model.RewardPoints = 0;
                model.PrepaidBalance = 0;
                model.CreatedAt = DateTime.Now;

                _context.Customers.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm hồ sơ khách hàng mới thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu khách hàng: " + ex.Message);
                return View(model);
            }
        }

        // GET: /Customers/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            Customer? customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                TempData["Error"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Index));
            }

            return View(customer);
        }

        // POST: /Customers/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Customer model)
        {
            if (id != model.CustomerId)
            {
                return RedirectToAction(nameof(Index));
            }

            Customer? existing = await _context.Customers.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Index));
            }

            model.FullName = (model.FullName ?? "").Trim();
            model.Phone = (model.Phone ?? "").Trim();

            if (await _context.Customers.AnyAsync(c => c.CustomerId != id && c.Phone == model.Phone))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã thuộc về khách hàng khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                existing.FullName = model.FullName;
                existing.Phone = model.Phone;
                existing.DateOfBirth = model.DateOfBirth;
                existing.PreferencesNote = model.PreferencesNote;
                existing.MemberTier = model.MemberTier;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật hồ sơ khách hàng thành công.";
                return RedirectToAction(nameof(Details), new { id = existing.CustomerId });
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi cập nhật khách hàng: " + ex.Message);
                return View(model);
            }
        }

        // POST: /Customers/TopUp/5 (Nạp tiền vào số dư trả trước bằng Transaction)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TopUp(int id, decimal amount, string? note)
        {
            if (amount <= 0)
            {
                TempData["Error"] = "Số tiền nạp phải lớn hơn 0.";
                return RedirectToAction(nameof(Details), new { id });
            }

            Customer? customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                TempData["Error"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Index));
            }

            int empId = GetCurrentEmployeeId();
            if (empId <= 0)
            {
                TempData["Error"] = "Không xác định được nhân viên thực hiện giao dịch.";
                return RedirectToAction(nameof(Details), new { id });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Cộng thêm tiền vào số dư trả trước của khách
                customer.PrepaidBalance += amount;

                // 2. Lưu nhật ký giao dịch vào bảng con CustomerTransactions
                var log = new CustomerTransaction
                {
                    CustomerId = customer.CustomerId,
                    InvoiceId = null,
                    TransactionType = "TopUp",
                    PointsDelta = 0,
                    BalanceDelta = amount,
                    EmployeeId = empId,
                    CreatedAt = DateTime.Now,
                    Note = string.IsNullOrWhiteSpace(note) ? "Khách nạp thêm tiền vào ví trả trước" : note.Trim()
                };

                _context.CustomerTransactions.Add(log);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Đã nạp thành công {amount:N0} VNĐ vào ví của khách {customer.FullName}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi nạp ví trả trước: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: /Customers/Delete/5 (Chỉ Admin được xóa khách hàng chưa có lịch sử giao dịch)
        [HttpPost]
        [Authorize(Roles = "Manager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            Customer? customer = await _context.Customers.FindAsync(id);
            if (customer == null)
            {
                TempData["Error"] = "Không tìm thấy khách hàng.";
                return RedirectToAction(nameof(Index));
            }

            if (customer.PrepaidBalance > 0)
            {
                TempData["Error"] = "Không thể xóa khách hàng đang còn số dư tiền trả trước.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                bool hasHistory =
                    await _context.Bookings.AnyAsync(b => b.CustomerId == id) ||
                    await _context.PlaySessions.AnyAsync(s => s.CustomerId == id) ||
                    await _context.Invoices.AnyAsync(i => i.CustomerId == id) ||
                    await _context.CustomerTransactions.AnyAsync(t => t.CustomerId == id);

                if (hasHistory)
                {
                    TempData["Error"] = "Khách hàng đã có lịch sử đặt bàn / hóa đơn nên không thể xóa khỏi hệ thống.";
                }
                else
                {
                    _context.Customers.Remove(customer);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã xóa hồ sơ khách hàng.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa khách hàng: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
