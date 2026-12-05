using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý thực đơn: đồ uống, đồ ăn và phụ kiện (bảng MenuItems).
    /// Cho phép Admin hoặc nhân viên có quyền MANAGE_MENU truy cập.
    /// </summary>
    [Authorize]
    public class MenuItemsController : Controller
    {
        private readonly AppDbContext _context;

        public MenuItemsController(AppDbContext context)
        {
            _context = context;
        }

        private bool HasMenuPermission()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "MANAGE_MENU");
        }

        // GET: /MenuItems
        public async Task<IActionResult> Index(
            string? search,
            string? category,
            string? availableFilter,
            string sort = "code",
            int page = 1)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            IQueryable<MenuItem> query = _context.MenuItems.AsQueryable();

            // 1. Tìm kiếm theo Mã món hoặc Tên món
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(m =>
                    m.ItemCode.Contains(keyword) ||
                    m.ItemName.Contains(keyword));
            }

            // 2. Lọc theo Danh mục (Drink, Food, Accessory)
            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(m => m.Category == category);
            }

            // 3. Lọc theo tình trạng Còn hàng / Tạm hết
            if (availableFilter == "available")
            {
                query = query.Where(m => m.IsAvailable);
            }
            else if (availableFilter == "out")
            {
                query = query.Where(m => !m.IsAvailable);
            }

            // 4. Sắp xếp
            switch (sort)
            {
                case "name":
                    query = query.OrderBy(m => m.ItemName);
                    break;
                case "price_asc":
                    query = query.OrderBy(m => m.SalePrice);
                    break;
                case "price_desc":
                    query = query.OrderByDescending(m => m.SalePrice);
                    break;
                default:
                    query = query.OrderBy(m => m.ItemCode);
                    break;
            }

            // 5. Phân trang cơ bản (5 món / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<MenuItem> items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Category = category;
            ViewBag.AvailableFilter = availableFilter;
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(items);
        }

        // GET: /MenuItems/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            MenuItem? item = await _context.MenuItems
                .Include(m => m.InvoiceDetails)
                    .ThenInclude(d => d.Invoice)
                .FirstOrDefaultAsync(m => m.MenuItemId == id);

            if (item == null)
            {
                TempData["Error"] = "Không tìm thấy món trong thực đơn.";
                return RedirectToAction(nameof(Index));
            }

            return View(item);
        }

        // GET: /MenuItems/Create
        [HttpGet]
        public IActionResult Create()
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            var model = new MenuItem
            {
                Category = "Drink",
                Unit = "Lon",
                SalePrice = 20000,
                IsAvailable = true,
                IsActive = true
            };

            return View(model);
        }

        // POST: /MenuItems/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MenuItem model)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            model.ItemCode = (model.ItemCode ?? "").Trim().ToUpper();
            model.ItemName = (model.ItemName ?? "").Trim();
            model.Unit = (model.Unit ?? "").Trim();

            if (await _context.MenuItems.AnyAsync(m => m.ItemCode == model.ItemCode))
            {
                ModelState.AddModelError("ItemCode", "Mã món này đã tồn tại.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                _context.MenuItems.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm món mới vào thực đơn thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu món: " + ex.Message);
                return View(model);
            }
        }

        // GET: /MenuItems/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            MenuItem? item = await _context.MenuItems.FindAsync(id);
            if (item == null)
            {
                TempData["Error"] = "Không tìm thấy món trong thực đơn.";
                return RedirectToAction(nameof(Index));
            }

            return View(item);
        }

        // POST: /MenuItems/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MenuItem model)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            if (id != model.MenuItemId)
            {
                return RedirectToAction(nameof(Index));
            }

            MenuItem? existing = await _context.MenuItems.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy món trong thực đơn.";
                return RedirectToAction(nameof(Index));
            }

            model.ItemCode = (model.ItemCode ?? "").Trim().ToUpper();
            model.ItemName = (model.ItemName ?? "").Trim();
            model.Unit = (model.Unit ?? "").Trim();

            if (await _context.MenuItems.AnyAsync(m => m.MenuItemId != id && m.ItemCode == model.ItemCode))
            {
                ModelState.AddModelError("ItemCode", "Mã món này đã tồn tại ở món khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                existing.ItemCode = model.ItemCode;
                existing.ItemName = model.ItemName;
                existing.Category = model.Category;
                existing.SalePrice = model.SalePrice;
                existing.Unit = model.Unit;
                existing.IsAvailable = model.IsAvailable;
                existing.IsActive = model.IsActive;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật thông tin món thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi cập nhật món: " + ex.Message);
                return View(model);
            }
        }

        // POST: /MenuItems/ToggleAvailable/5 (Đổi nhanh trạng thái Còn hàng / Tạm hết)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAvailable(int id)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            MenuItem? item = await _context.MenuItems.FindAsync(id);
            if (item == null)
            {
                TempData["Error"] = "Không tìm thấy món.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                item.IsAvailable = !item.IsAvailable;
                await _context.SaveChangesAsync();

                string stateLabel = item.IsAvailable ? "Còn hàng" : "Tạm hết";
                TempData["Success"] = $"Đã chuyển '{item.ItemName}' sang trạng thái: {stateLabel}.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi đổi trạng thái: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /MenuItems/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!HasMenuPermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            MenuItem? item = await _context.MenuItems.FindAsync(id);
            if (item == null)
            {
                TempData["Error"] = "Không tìm thấy món.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                bool hasOrderHistory = await _context.InvoiceDetails.AnyAsync(d => d.MenuItemId == id);
                if (hasOrderHistory)
                {
                    item.IsActive = false;
                    item.IsAvailable = false;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Món đã có lịch sử hóa đơn nên được chuyển sang 'Ngừng kinh doanh'.";
                }
                else
                {
                    _context.MenuItems.Remove(item);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã xóa món khỏi thực đơn.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa món: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
