using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý bảng giá giờ chơi và gói combo (bảng PriceLists).
    /// Cho phép Admin hoặc nhân viên có quyền MANAGE_TABLES truy cập.
    /// </summary>
    [Authorize]
    public class PriceListsController : Controller
    {
        private readonly AppDbContext _context;

        public PriceListsController(AppDbContext context)
        {
            _context = context;
        }

        private bool HasTablePermission()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "MANAGE_TABLES");
        }

        // GET: /PriceLists
        public async Task<IActionResult> Index(
            string? search,
            string? area,
            string? tableType,
            string? dayType,
            string? comboFilter,
            string sort = "name",
            int page = 1)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            IQueryable<PriceList> query = _context.PriceLists.AsQueryable();

            // 1. Tìm kiếm theo tên bảng giá
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(p => p.PriceName.Contains(keyword));
            }

            // 2. Lọc theo Khu vực, Loại bàn, Loại ngày
            if (!string.IsNullOrWhiteSpace(area))
            {
                query = query.Where(p => p.Area == area);
            }
            if (!string.IsNullOrWhiteSpace(tableType))
            {
                query = query.Where(p => p.TableType == tableType);
            }
            if (!string.IsNullOrWhiteSpace(dayType))
            {
                query = query.Where(p => p.DayType == dayType);
            }

            // 3. Lọc theo hình thức tính tiền (Combo hay Tính giờ thường)
            if (comboFilter == "combo")
            {
                query = query.Where(p => p.IsCombo);
            }
            else if (comboFilter == "hourly")
            {
                query = query.Where(p => !p.IsCombo);
            }

            // 4. Sắp xếp
            switch (sort)
            {
                case "rate_asc":
                    query = query.OrderBy(p => p.HourlyRate);
                    break;
                case "rate_desc":
                    query = query.OrderByDescending(p => p.HourlyRate);
                    break;
                case "area":
                    query = query.OrderBy(p => p.Area).ThenBy(p => p.TableType).ThenBy(p => p.StartTime);
                    break;
                default:
                    query = query.OrderBy(p => p.PriceName);
                    break;
            }

            // 5. Phân trang cơ bản (5 dòng / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<PriceList> list = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Area = area;
            ViewBag.TableType = tableType;
            ViewBag.DayType = dayType;
            ViewBag.ComboFilter = comboFilter;
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(list);
        }

        // GET: /PriceLists/Details/5
        public async Task<IActionResult> Details(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            PriceList? priceList = await _context.PriceLists
                .Include(p => p.PlaySessions)
                    .ThenInclude(s => s.BilliardTable)
                .FirstOrDefaultAsync(p => p.PriceListId == id);

            if (priceList == null)
            {
                TempData["Error"] = "Không tìm thấy bảng giá.";
                return RedirectToAction(nameof(Index));
            }

            return View(priceList);
        }

        // GET: /PriceLists/Create
        [HttpGet]
        public IActionResult Create()
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            var model = new PriceList
            {
                Area = "Standard",
                TableType = "Pool",
                DayType = "All",
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(23, 59, 0),
                HourlyRate = 60000,
                IsCombo = false,
                IsActive = true
            };

            return View(model);
        }

        // POST: /PriceLists/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PriceList model)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            ValidatePriceListLogic(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                _context.PriceLists.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Thêm bảng giá mới thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu bảng giá: " + ex.Message);
                return View(model);
            }
        }

        // GET: /PriceLists/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            PriceList? priceList = await _context.PriceLists.FindAsync(id);
            if (priceList == null)
            {
                TempData["Error"] = "Không tìm thấy bảng giá.";
                return RedirectToAction(nameof(Index));
            }

            return View(priceList);
        }

        // POST: /PriceLists/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, PriceList model)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            if (id != model.PriceListId)
            {
                return RedirectToAction(nameof(Index));
            }

            PriceList? existing = await _context.PriceLists.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy bảng giá.";
                return RedirectToAction(nameof(Index));
            }

            ValidatePriceListLogic(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                existing.PriceName = model.PriceName;
                existing.Area = model.Area;
                existing.TableType = model.TableType;
                existing.DayType = model.DayType;
                existing.StartTime = model.StartTime;
                existing.EndTime = model.EndTime;
                existing.HourlyRate = model.HourlyRate;
                existing.IsCombo = model.IsCombo;
                existing.ComboHours = model.ComboHours;
                existing.ComboPrice = model.ComboPrice;
                existing.IsActive = model.IsActive;

                await _context.SaveChangesAsync();
                TempData["Success"] = "Cập nhật bảng giá thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi cập nhật bảng giá: " + ex.Message);
                return View(model);
            }
        }

        // POST: /PriceLists/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            if (!HasTablePermission())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            PriceList? priceList = await _context.PriceLists.FindAsync(id);
            if (priceList == null)
            {
                TempData["Error"] = "Không tìm thấy bảng giá.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                bool hasSessions = await _context.PlaySessions.AnyAsync(s => s.PriceListId == id);
                if (hasSessions)
                {
                    priceList.IsActive = false;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Bảng giá đã được dùng cho phiên chơi nên chuyển sang 'Ngừng áp dụng'.";
                }
                else
                {
                    _context.PriceLists.Remove(priceList);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã xóa bảng giá khỏi hệ thống.";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa bảng giá: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // Kiểm tra quy tắc khung giờ và gói combo khớp với ràng buộc SQL Server
        private void ValidatePriceListLogic(PriceList model)
        {
            model.PriceName = (model.PriceName ?? "").Trim();

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError("EndTime", "Giờ kết thúc phải lớn hơn giờ bắt đầu.");
            }

            if (model.IsCombo)
            {
                if (model.ComboHours == null || model.ComboHours <= 0)
                {
                    ModelState.AddModelError("ComboHours", "Vui lòng nhập số giờ combo lớn hơn 0.");
                }
                if (model.ComboPrice == null || model.ComboPrice < 0)
                {
                    ModelState.AddModelError("ComboPrice", "Vui lòng nhập giá trọn gói combo hợp lệ.");
                }
            }
            else
            {
                // Nếu không phải gói combo thì xóa trống 2 trường combo
                model.ComboHours = null;
                model.ComboPrice = null;
            }
        }
    }
}
