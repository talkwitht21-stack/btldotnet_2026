using System.Security.Claims;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý lịch sử bảo trì, sửa chữa bàn và dụng cụ (bảng MaintenanceLogs).
    /// Tự động đồng bộ trạng thái bàn bằng Transaction.
    /// </summary>
    [Authorize]
    public class MaintenanceLogsController : Controller
    {
        private readonly AppDbContext _context;

        public MaintenanceLogsController(AppDbContext context)
        {
            _context = context;
        }

        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        // GET: /MaintenanceLogs
        public async Task<IActionResult> Index(
            string? search,
            string? assetType,
            string? status,
            DateTime? fromDate,
            DateTime? toDate,
            string sort = "date_desc",
            int page = 1)
        {
            IQueryable<MaintenanceLog> query = _context.MaintenanceLogs
                .Include(m => m.BilliardTable)
                .Include(m => m.HandledByEmployee)
                .AsQueryable();

            // 1. Tìm kiếm theo tên thiết bị hoặc mô tả sự cố
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(m =>
                    m.AssetName.Contains(keyword) ||
                    m.IssueDescription.Contains(keyword));
            }

            // 2. Lọc theo loại thiết bị và tiến độ xử lý
            if (!string.IsNullOrWhiteSpace(assetType))
            {
                query = query.Where(m => m.AssetType == assetType);
            }
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(m => m.Status == status);
            }

            // 3. Lọc theo khoảng ngày thực hiện
            if (fromDate.HasValue)
            {
                DateTime start = fromDate.Value.Date;
                query = query.Where(m => m.MaintenanceDate >= start);
            }
            if (toDate.HasValue)
            {
                DateTime end = toDate.Value.Date.AddDays(1);
                query = query.Where(m => m.MaintenanceDate < end);
            }

            // 4. Tính tổng chi phí và số phiếu của các phiếu khớp bộ lọc (trước khi phân trang)
            ViewBag.TotalCost = await query.SumAsync(m => (decimal?)m.Cost) ?? 0m;

            // 5. Sắp xếp
            switch (sort)
            {
                case "cost_desc":
                    query = query.OrderByDescending(m => m.Cost).ThenByDescending(m => m.MaintenanceDate);
                    break;
                case "date_asc":
                    query = query.OrderBy(m => m.MaintenanceDate);
                    break;
                default:
                    query = query.OrderByDescending(m => m.MaintenanceDate);
                    break;
            }

            // 6. Phân trang cơ bản (5 phiếu / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<MaintenanceLog> logs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.AssetType = assetType;
            ViewBag.Status = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Sort = sort;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(logs);
        }

        // GET: /MaintenanceLogs/Details/5
        public async Task<IActionResult> Details(int id)
        {
            MaintenanceLog? log = await _context.MaintenanceLogs
                .Include(m => m.BilliardTable)
                .Include(m => m.HandledByEmployee)
                .FirstOrDefaultAsync(m => m.MaintenanceId == id);

            if (log == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu bảo trì.";
                return RedirectToAction(nameof(Index));
            }

            return View(log);
        }

        // GET: /MaintenanceLogs/Create
        [HttpGet]
        public async Task<IActionResult> Create(int? tableId)
        {
            await LoadDropdownsAsync();

            var model = new MaintenanceLog
            {
                AssetType = "Table",
                TableId = tableId,
                MaintenanceDate = DateTime.Now,
                Status = "Reported",
                Cost = 0,
                HandledByEmployeeId = GetCurrentEmployeeId()
            };

            return View(model);
        }

        // POST: /MaintenanceLogs/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MaintenanceLog model)
        {
            model.AssetName = (model.AssetName ?? "").Trim();
            model.IssueDescription = (model.IssueDescription ?? "").Trim();

            BilliardTable? table = null;

            if (model.AssetType == "Table")
            {
                if (!model.TableId.HasValue || model.TableId.Value <= 0)
                {
                    ModelState.AddModelError("TableId", "Bảo trì bàn bắt buộc phải chọn bàn cụ thể.");
                }
                else
                {
                    table = await _context.BilliardTables.FindAsync(model.TableId.Value);
                    if (table == null)
                    {
                        ModelState.AddModelError("TableId", "Không tìm thấy bàn được chọn.");
                    }
                    else
                    {
                        // Không cho báo hỏng bàn đang có khách chơi (trừ khi phiếu đã xử lý xong)
                        if (table.Status == "Playing" && model.Status != "Resolved")
                        {
                            ModelState.AddModelError("TableId", "Bàn đang có khách chơi, hãy chốt thanh toán trước khi báo bảo trì.");
                        }

                        // Tự điền tên thiết bị nếu để trống
                        if (string.IsNullOrEmpty(model.AssetName))
                        {
                            model.AssetName = table.TableName;
                            ModelState.Remove("AssetName");
                        }
                    }
                }
            }
            else
            {
                // Thiết bị / dụng cụ chung không gắn với bàn cụ thể
                model.TableId = null;
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdownsAsync();
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.MaintenanceLogs.Add(model);

                // Sự cố bàn chưa xong -> chuyển bàn sang Đang bảo trì
                if (table != null && model.Status != "Resolved")
                {
                    table.Status = "Maintenance";
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Đã ghi nhận phiếu bảo trì / sự cố mới.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi lưu phiếu bảo trì: " + ex.Message);
                await LoadDropdownsAsync();
                return View(model);
            }
        }

        // GET: /MaintenanceLogs/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            MaintenanceLog? log = await _context.MaintenanceLogs
                .Include(m => m.BilliardTable)
                .FirstOrDefaultAsync(m => m.MaintenanceId == id);

            if (log == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu bảo trì.";
                return RedirectToAction(nameof(Index));
            }

            await LoadDropdownsAsync();
            return View(log);
        }

        // POST: /MaintenanceLogs/Edit/5 (Transaction: cập nhật phiếu + đồng bộ trạng thái bàn)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MaintenanceLog model)
        {
            if (id != model.MaintenanceId)
            {
                return RedirectToAction(nameof(Index));
            }

            MaintenanceLog? existing = await _context.MaintenanceLogs.FindAsync(id);
            if (existing == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu bảo trì.";
                return RedirectToAction(nameof(Index));
            }

            model.AssetName = (model.AssetName ?? "").Trim();
            model.IssueDescription = (model.IssueDescription ?? "").Trim();
            model.ActionTaken = string.IsNullOrWhiteSpace(model.ActionTaken) ? null : model.ActionTaken.Trim();

            if (model.AssetType == "Table")
            {
                if (!model.TableId.HasValue || model.TableId.Value <= 0)
                {
                    ModelState.AddModelError("TableId", "Bảo trì bàn bắt buộc phải chọn bàn cụ thể.");
                }
            }
            else
            {
                model.TableId = null;
            }

            if (model.Status == "Resolved" && string.IsNullOrWhiteSpace(model.ActionTaken))
            {
                ModelState.AddModelError("ActionTaken", "Vui lòng nhập biện pháp xử lý khi đánh dấu 'Đã hoàn tất'.");
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdownsAsync();
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int? oldTableId = existing.TableId;

                existing.TableId = model.TableId;
                existing.AssetType = model.AssetType;
                existing.AssetName = model.AssetName;
                existing.MaintenanceDate = model.MaintenanceDate;
                existing.IssueDescription = model.IssueDescription;
                existing.ActionTaken = model.ActionTaken;
                existing.Cost = model.Cost;
                existing.HandledByEmployeeId = model.HandledByEmployeeId;
                existing.Status = model.Status;

                await _context.SaveChangesAsync();

                // Đồng bộ trạng thái cho bàn cũ (nếu đổi bàn) và bàn hiện tại
                if (oldTableId.HasValue && oldTableId != existing.TableId)
                {
                    await SyncTableStatusAsync(oldTableId.Value);
                }
                if (existing.TableId.HasValue)
                {
                    await SyncTableStatusAsync(existing.TableId.Value);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Cập nhật phiếu bảo trì thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi cập nhật phiếu bảo trì: " + ex.Message);
                await LoadDropdownsAsync();
                return View(model);
            }
        }

        // POST: /MaintenanceLogs/Delete/5 (Chỉ Admin)
        [HttpPost]
        [Authorize(Roles = "Manager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            MaintenanceLog? log = await _context.MaintenanceLogs.FindAsync(id);
            if (log == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu bảo trì.";
                return RedirectToAction(nameof(Index));
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int? tableId = log.TableId;

                _context.MaintenanceLogs.Remove(log);
                await _context.SaveChangesAsync();

                // Xóa phiếu lỗi xong -> kiểm tra trả bàn về Trống nếu không còn sự cố nào khác
                if (tableId.HasValue)
                {
                    await SyncTableStatusAsync(tableId.Value);
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                TempData["Success"] = "Đã xóa phiếu bảo trì.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi xóa phiếu bảo trì: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Đồng bộ trạng thái bàn theo phiếu bảo trì:
        /// còn phiếu chưa xong -> Maintenance; hết phiếu chưa xong và bàn đang Maintenance -> Available.
        /// </summary>
        private async Task SyncTableStatusAsync(int tableId)
        {
            BilliardTable? table = await _context.BilliardTables.FindAsync(tableId);
            if (table == null) return;

            bool hasOpenLog = await _context.MaintenanceLogs.AnyAsync(m =>
                m.TableId == tableId &&
                m.AssetType == "Table" &&
                m.Status != "Resolved");

            if (hasOpenLog)
            {
                // Bàn đang có khách chơi thì giữ nguyên, tránh phá phiên chơi
                if (table.Status != "Playing")
                {
                    table.Status = "Maintenance";
                }
            }
            else if (table.Status == "Maintenance")
            {
                bool hasPendingBooking = await _context.Bookings.AnyAsync(b =>
                    b.TableId == tableId && b.Status == "Pending");
                table.Status = hasPendingBooking ? "Reserved" : "Available";
            }
        }

        private async Task LoadDropdownsAsync()
        {
            ViewBag.Tables = await _context.BilliardTables
                .Where(t => t.IsActive)
                .OrderBy(t => t.TableCode)
                .ToListAsync();

            ViewBag.Employees = await _context.Employees
                .Where(e => e.EmploymentStatus == "Active")
                .OrderBy(e => e.FullName)
                .ToListAsync();
        }
    }
}
