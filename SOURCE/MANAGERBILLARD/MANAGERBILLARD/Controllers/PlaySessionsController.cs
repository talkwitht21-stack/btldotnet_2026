using System.Security.Claims;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using MANAGERBILLARD.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý sơ đồ bàn trực tiếp, mở phiên chơi, sửa giờ chơi và gọi thêm món (bảng PlaySessions & InvoiceDetails).
    /// </summary>
    [Authorize]
    public class PlaySessionsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly BillingService _billingService;

        public PlaySessionsController(AppDbContext context, BillingService billingService)
        {
            _context = context;
            _billingService = billingService;
        }

        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        private bool CanEditTime()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "EDIT_TIME");
        }

        // GET: /PlaySessions
        public async Task<IActionResult> Index(
            int? tableId,
            string? status,
            DateTime? sessionDate,
            int page = 1)
        {
            // 1. Tải sơ đồ tất cả bàn đang sử dụng + các phiên đang mở + lịch đặt chờ nhận
            List<BilliardTable> activeTables = await _context.BilliardTables
                .Where(t => t.IsActive)
                .OrderBy(t => t.Area)
                .ThenBy(t => t.TableCode)
                .ToListAsync();

            List<PlaySession> playingSessions = await _context.PlaySessions
                .Include(s => s.Customer)
                .Include(s => s.PriceList)
                .Include(s => s.Invoice)
                .Where(s => s.Status == "Playing")
                .ToListAsync();

            List<Booking> pendingBookings = await _context.Bookings
                .Include(b => b.Customer)
                .Where(b => b.Status == "Pending")
                .OrderBy(b => b.BookingTime)
                .ToListAsync();

            ViewBag.ActiveTables = activeTables;
            ViewBag.PlayingSessions = playingSessions;
            ViewBag.PendingBookings = pendingBookings;

            // 2. Truy vấn lịch sử phiên chơi bên dưới có lọc & phân trang
            IQueryable<PlaySession> query = _context.PlaySessions
                .Include(s => s.BilliardTable)
                .Include(s => s.Customer)
                .Include(s => s.PriceList)
                .Include(s => s.OpenedByEmployee)
                .Include(s => s.Invoice)
                .AsQueryable();

            if (tableId.HasValue && tableId.Value > 0)
            {
                query = query.Where(s => s.TableId == tableId.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(s => s.Status == status);
            }

            if (sessionDate.HasValue)
            {
                DateTime start = sessionDate.Value.Date;
                DateTime end = start.AddDays(1);
                query = query.Where(s => s.StartTime >= start && s.StartTime < end);
            }

            query = query
                .OrderByDescending(s => s.Status == "Playing")
                .ThenByDescending(s => s.StartTime);

            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<PlaySession> sessions = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.TableId = tableId;
            ViewBag.Status = status;
            ViewBag.SessionDate = sessionDate?.ToString("yyyy-MM-dd");
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(sessions);
        }

        // GET: /PlaySessions/Open?tableId=2 (Mở bàn trực tiếp)
        [HttpGet]
        public async Task<IActionResult> Open(int tableId)
        {
            BilliardTable? table = await _context.BilliardTables.FindAsync(tableId);
            if (table == null || !table.IsActive)
            {
                TempData["Error"] = "Không tìm thấy bàn chơi.";
                return RedirectToAction(nameof(Index));
            }

            if (table.Status == "Playing" || table.Status == "Maintenance")
            {
                TempData["Error"] = "Bàn hiện đang có khách chơi hoặc đang bảo trì, không thể mở mới.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Customers = await _context.Customers
                .OrderBy(c => c.FullName)
                .ToListAsync();

            ViewBag.PriceLists = await _context.PriceLists
                .Where(p => p.IsActive)
                .OrderBy(p => p.Area)
                .ThenBy(p => p.PriceName)
                .ToListAsync();

            PriceList? suggested = await _billingService.FindSuggestedPriceListAsync(table, DateTime.Now);
            ViewBag.SuggestedPriceListId = suggested?.PriceListId;

            return View(table);
        }

        // POST: /PlaySessions/Open (Transaction: Playing -> PlaySession -> Invoice nháp)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Open(int tableId, int? customerId, int priceListId)
        {
            BilliardTable? table = await _context.BilliardTables.FindAsync(tableId);
            if (table == null || !table.IsActive || table.Status == "Playing" || table.Status == "Maintenance")
            {
                TempData["Error"] = "Bàn không khả dụng để mở phiên chơi.";
                return RedirectToAction(nameof(Index));
            }

            PriceList? priceList = await _context.PriceLists.FindAsync(priceListId);
            if (priceList == null || !priceList.IsActive)
            {
                TempData["Error"] = "Vui lòng chọn bảng giá hợp lệ.";
                return RedirectToAction(nameof(Open), new { tableId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int empId = GetCurrentEmployeeId();

                // 1. Đổi trạng thái bàn sang Đang chơi
                table.Status = "Playing";

                // 2. Tạo phiên chơi mới
                var session = new PlaySession
                {
                    SessionCode = _billingService.GenerateCode("SS"),
                    TableId = table.TableId,
                    BookingId = null,
                    CustomerId = (customerId.HasValue && customerId.Value > 0) ? customerId.Value : null,
                    PriceListId = priceList.PriceListId,
                    StartTime = DateTime.Now,
                    TotalMinutes = 0,
                    AppliedHourlyRate = priceList.HourlyRate,
                    OpenedByEmployeeId = empId,
                    Status = "Playing"
                };

                _context.PlaySessions.Add(session);
                await _context.SaveChangesAsync();

                // 3. Tạo hóa đơn nháp gắn với phiên chơi
                var invoice = new Invoice
                {
                    InvoiceCode = _billingService.GenerateCode("HD"),
                    SessionId = session.SessionId,
                    CustomerId = session.CustomerId,
                    TableAmount = 0,
                    MenuAmount = 0,
                    DiscountAmount = 0,
                    PaymentStatus = "Unpaid",
                    CreatedAt = DateTime.Now
                };

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                TempData["Success"] = $"Đã mở bàn {table.TableName} (Mã phiên: {session.SessionCode}).";
                return RedirectToAction(nameof(Details), new { id = session.SessionId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi mở bàn: " + ex.Message;
                return RedirectToAction(nameof(Open), new { tableId });
            }
        }

        // GET: /PlaySessions/Details/5 (Theo dõi giờ chơi + Gọi món N-N + Sửa giờ)
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            PlaySession? session = await _context.PlaySessions
                .Include(s => s.BilliardTable)
                .Include(s => s.Customer)
                .Include(s => s.PriceList)
                .Include(s => s.OpenedByEmployee)
                .Include(s => s.ClosedByEmployee)
                .Include(s => s.Invoice)
                    .ThenInclude(i => i!.InvoiceDetails)
                        .ThenInclude(d => d.MenuItem)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
            {
                TempData["Error"] = "Không tìm thấy phiên chơi.";
                return RedirectToAction(nameof(Index));
            }

            // Tính tiền giờ tạm tính đến thời điểm hiện tại (hoặc giờ chốt nếu đã đóng)
            DateTime calcEnd = session.EndTime ?? DateTime.Now;
            decimal estimatedTableAmount = _billingService.CalculateTableAmount(
                session,
                session.PriceList,
                calcEnd,
                out int currentMinutes);

            ViewBag.CurrentMinutes = session.Status == "Playing" ? currentMinutes : session.TotalMinutes;
            ViewBag.EstimatedTableAmount = session.Status == "Playing"
                ? estimatedTableAmount
                : (session.Invoice?.TableAmount ?? estimatedTableAmount);

            ViewBag.MenuItems = await _context.MenuItems
                .Where(m => m.IsActive && m.IsAvailable)
                .OrderBy(m => m.Category)
                .ThenBy(m => m.ItemName)
                .ToListAsync();

            ViewBag.CanEditTime = CanEditTime();

            return View(session);
        }

        // POST: /PlaySessions/AddItem (Thêm món gọi thêm vào InvoiceDetails - Quan hệ N-N)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddItem(int sessionId, int menuItemId, int quantity, string? note)
        {
            if (quantity <= 0)
            {
                TempData["Error"] = "Số lượng gọi phải lớn hơn 0.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            PlaySession? session = await _context.PlaySessions
                .Include(s => s.Invoice)
                    .ThenInclude(i => i!.InvoiceDetails)
                .FirstOrDefaultAsync(s => s.SessionId == sessionId);

            if (session == null || session.Status != "Playing" || session.Invoice == null || session.Invoice.PaymentStatus != "Unpaid")
            {
                TempData["Error"] = "Chỉ có thể gọi thêm món khi phiên chơi đang mở và hóa đơn chưa thanh toán.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            MenuItem? menuItem = await _context.MenuItems.FindAsync(menuItemId);
            if (menuItem == null || !menuItem.IsActive || !menuItem.IsAvailable)
            {
                TempData["Error"] = "Món được chọn hiện không khả dụng.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string? cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();

                // Nếu đã gọi cùng món, cùng đơn giá và cùng ghi chú -> cộng dồn số lượng
                InvoiceDetail? existingDetail = session.Invoice.InvoiceDetails.FirstOrDefault(d =>
                    d.MenuItemId == menuItem.MenuItemId &&
                    d.UnitPrice == menuItem.SalePrice &&
                    d.Note == cleanNote);

                if (existingDetail != null)
                {
                    existingDetail.Quantity += quantity;
                }
                else
                {
                    _context.InvoiceDetails.Add(new InvoiceDetail
                    {
                        InvoiceId = session.Invoice.InvoiceId,
                        MenuItemId = menuItem.MenuItemId,
                        Quantity = quantity,
                        UnitPrice = menuItem.SalePrice,
                        Note = cleanNote
                    });
                }

                await _context.SaveChangesAsync();

                // Tính lại tổng tiền món trên hóa đơn
                session.Invoice.MenuAmount = await _context.InvoiceDetails
                    .Where(d => d.InvoiceId == session.Invoice.InvoiceId)
                    .SumAsync(d => (decimal?)(d.Quantity * d.UnitPrice)) ?? 0m;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Đã thêm {quantity} {menuItem.Unit} '{menuItem.ItemName}' vào hóa đơn.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi thêm món: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = sessionId });
        }

        // POST: /PlaySessions/UpdateItemQuantity (Cập nhật số lượng món đã gọi)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateItemQuantity(int sessionId, int invoiceDetailId, int quantity)
        {
            if (quantity <= 0)
            {
                TempData["Error"] = "Số lượng phải lớn hơn 0.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            InvoiceDetail? detail = await _context.InvoiceDetails
                .Include(d => d.Invoice)
                .FirstOrDefaultAsync(d => d.InvoiceDetailId == invoiceDetailId);

            if (detail == null || detail.Invoice == null || detail.Invoice.PaymentStatus != "Unpaid")
            {
                TempData["Error"] = "Không thể sửa món trên hóa đơn đã chốt.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                detail.Quantity = quantity;
                await _context.SaveChangesAsync();

                detail.Invoice.MenuAmount = await _context.InvoiceDetails
                    .Where(d => d.InvoiceId == detail.InvoiceId)
                    .SumAsync(d => (decimal?)(d.Quantity * d.UnitPrice)) ?? 0m;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Đã cập nhật số lượng món.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi cập nhật số lượng: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = sessionId });
        }

        // POST: /PlaySessions/RemoveItem (Xóa món khỏi hóa đơn đang mở)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(int sessionId, int invoiceDetailId)
        {
            InvoiceDetail? detail = await _context.InvoiceDetails
                .Include(d => d.Invoice)
                .FirstOrDefaultAsync(d => d.InvoiceDetailId == invoiceDetailId);

            if (detail == null || detail.Invoice == null || detail.Invoice.PaymentStatus != "Unpaid")
            {
                TempData["Error"] = "Không thể xóa món trên hóa đơn đã chốt.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                Invoice invoice = detail.Invoice;
                _context.InvoiceDetails.Remove(detail);
                await _context.SaveChangesAsync();

                invoice.MenuAmount = await _context.InvoiceDetails
                    .Where(d => d.InvoiceId == invoice.InvoiceId)
                    .SumAsync(d => (decimal?)(d.Quantity * d.UnitPrice)) ?? 0m;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = "Đã xóa món khỏi hóa đơn.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi xóa món: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = sessionId });
        }

        // POST: /PlaySessions/EditStartTime (Sửa giờ mở bàn - Yêu cầu quyền EDIT_TIME)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStartTime(int sessionId, DateTime newStartTime)
        {
            if (!CanEditTime())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            PlaySession? session = await _context.PlaySessions.FindAsync(sessionId);
            if (session == null || session.Status != "Playing")
            {
                TempData["Error"] = "Chỉ có thể sửa giờ bắt đầu đối với phiên đang chơi.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            if (newStartTime > DateTime.Now)
            {
                TempData["Error"] = "Giờ bắt đầu không được lớn hơn thời điểm hiện tại.";
                return RedirectToAction(nameof(Details), new { id = sessionId });
            }

            try
            {
                session.StartTime = newStartTime;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã điều chỉnh giờ bắt đầu phiên chơi.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi sửa giờ: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = sessionId });
        }
    }
}
