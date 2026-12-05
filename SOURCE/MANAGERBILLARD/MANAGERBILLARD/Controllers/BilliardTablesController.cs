using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý danh sách bàn chơi Bi-A và khu vực (bảng BilliardTables).
    /// Cho phép Admin hoặc nhân viên được cấp quyền MANAGE_TABLES truy cập.
    /// </summary>
    [Authorize]
    public class BilliardTablesController : Controller
    {
        private readonly AppDbContext _context;

        public BilliardTablesController(AppDbContext context)
        {
            _context = context;
        }

        // Kiểm tra quyền quản lý bàn chơi
        private bool HasTablePermission()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "MANAGE_TABLES");
        }

        // GET: /BilliardTables
        public async Task<IActionResult> Index(
            string? search,
            string? area,
            string? tableType,
            string? status,
            string sort = "code",
            int page = 1)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            IQueryable<BilliardTable> query = _context.BilliardTables.AsQueryable();

            // 1. Tìm kiếm theo Mã bàn hoặc Tên bàn
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(t =>
                    t.TableCode.Contains(keyword) ||
                    t.TableName.Contains(keyword));
            }

            // 2. Lọc theo Khu vực (Standard, VIP, PrivateRoom)
            if (!string.IsNullOrWhiteSpace(area))
            {
                query = query.Where(t => t.Area == area);
            }

            // 3. Lọc theo Loại bàn (Pool, Carom, Snooker)
            if (!string.IsNullOrWhiteSpace(tableType))
            {
                query = query.Where(t => t.TableType == tableType);
            }

            // 4. Lọc theo Trạng thái (Available, Playing, Reserved, Maintenance)
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(t => t.Status == status);
            }

            // 5. Sắp xếp
            switch (sort)
            {
                case "code_desc":
                    query = query.OrderByDescending(t => t.TableCode);
                    break;
                case "name":
                    query = query.OrderBy(t => t.TableName);
                    break;
                case "area":
                    query = query.OrderBy(t => t.Area).ThenBy(t => t.TableCode);
                    break;
                default:
                    query = query.OrderBy(t => t.TableCode);
                    break;
            }

            // 6. Phân trang cơ bản (5 bàn / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<BilliardTable> tables = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Area = area;
            ViewBag.TableType = tableType;
            ViewBag.Status = status;
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(tables);
        }

        // GET: /BilliardTables/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            BilliardTable? table = await _context.BilliardTables
                .Include(t => t.PlaySessions)
                .Include(t => t.MaintenanceLogs)
                .FirstOrDefaultAsync(t => t.TableId == id);

            if (table == null)
            {
                TempData["Error"] = "Không tìm thấy bàn chơi.";
                return RedirectToAction(nameof(Index));
            }

            return View(table);
        }

        // GET: /BilliardTables/Create
        [HttpGet]
        public IActionResult Create()
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            var model = new BilliardTable
            {
                Area = "Standard",
                TableType = "Pool",
                Status = "Available",
                IsActive = true
            };

            return View(model);
        }

        // POST: /BilliardTables/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BilliardTable model)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            model.TableCode = (model.TableCode ?? "").Trim().ToUpper();
            model.TableName = (model.TableName ?? "").Trim();

            if (await _context.BilliardTables.AnyAsync(t => t.TableCode == model.TableCode))
            {
                ModelState.AddModelError("TableCode", "Mã bàn này đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                _context.BilliardTables.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm bàn chơi mới thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu bàn chơi: " + ex.Message);
                return View(model);
            }
        }

        // GET: /BilliardTables/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            BilliardTable? table = await _context.BilliardTables.FindAsync(id);
            if (table == null)
            {
                TempData["Error"] = "Không tìm thấy bàn chơi.";
                return RedirectToAction(nameof(Index));
            }

            return View(table);
        }

        // POST: /BilliardTables/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, BilliardTable model)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            if (id != model.TableId)
            {
                return RedirectToAction(nameof(Index));
            }

            BilliardTable? existing = await _context.BilliardTables.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy bàn chơi.";
                return RedirectToAction(nameof(Index));
            }

            model.TableCode = (model.TableCode ?? "").Trim().ToUpper();
            model.TableName = (model.TableName ?? "").Trim();

            if (await _context.BilliardTables.AnyAsync(t => t.TableId != id && t.TableCode == model.TableCode))
            {
                ModelState.AddModelError("TableCode", "Mã bàn này đã tồn tại ở bàn khác.");
            }

            if (existing.Status == "Playing" && !model.IsActive)
            {
                ModelState.AddModelError("IsActive", "Không thể ngừng sử dụng bàn đang có khách chơi.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                existing.TableCode = model.TableCode;
                existing.TableName = model.TableName;
                existing.Area = model.Area;
                existing.TableType = model.TableType;
                existing.Status = model.Status;
                existing.IsActive = model.IsActive;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thông tin bàn chơi thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi cập nhật bàn chơi: " + ex.Message);
                return View(model);
            }
        }

        // POST: /BilliardTables/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            BilliardTable? table = await _context.BilliardTables.FindAsync(id);
            if (table == null)
            {
                TempData["Error"] = "Không tìm thấy bàn chơi.";
                return RedirectToAction(nameof(Index));
            }

            if (table.Status == "Playing")
            {
                TempData["Error"] = "Không thể xóa bàn đang có khách chơi.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                bool hasHistory =
                    await _context.Bookings.AnyAsync(b => b.TableId == id) ||
                    await _context.PlaySessions.AnyAsync(s => s.TableId == id) ||
                    await _context.MaintenanceLogs.AnyAsync(m => m.TableId == id);

                if (hasHistory)
                {
                    table.IsActive = false;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Bàn đã có lịch sử giao dịch nên được chuyển sang 'Ngừng sử dụng'.";
                }
                else
                {
                    _context.BilliardTables.Remove(table);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã xóa bàn chơi khỏi hệ thống.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa bàn chơi: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
