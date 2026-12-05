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
    /// Quản lý đặt bàn trước và nhận bàn chuyển sang phiên chơi (bảng Bookings).
    /// </summary>
    [Authorize]
    public class BookingsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly BillingService _billingService;

        public BookingsController(AppDbContext context, BillingService billingService)
        {
            _context = context;
            _billingService = billingService;
        }

        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        // GET: /Bookings
        public async Task<IActionResult> Index(
            string? search,
            string? status,
            DateTime? bookingDate,
            int page = 1)
        {
            IQueryable<Booking> query = _context.Bookings
                .Include(b => b.BilliardTable)
                .Include(b => b.Customer)
                .Include(b => b.CreatedByEmployee)
                .Include(b => b.PlaySession)
                .AsQueryable();

            // 1. Tìm kiếm theo Mã đặt bàn, Tên khách hoặc Số điện thoại
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(b =>
                    b.BookingCode.Contains(keyword) ||
                    (b.GuestName != null && b.GuestName.Contains(keyword)) ||
                    (b.GuestPhone != null && b.GuestPhone.Contains(keyword)) ||
                    (b.Customer != null && (b.Customer.FullName.Contains(keyword) || b.Customer.Phone.Contains(keyword))));
            }

            // 2. Lọc theo trạng thái (Pending, CheckedIn, Cancelled, NoShow)
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(b => b.Status == status);
            }

            // 3. Lọc theo ngày hẹn đến chơi
            if (bookingDate.HasValue)
            {
                DateTime start = bookingDate.Value.Date;
                DateTime end = start.AddDays(1);
                query = query.Where(b => b.BookingTime >= start && b.BookingTime < end);
            }

            // 4. Sắp xếp: ưu tiên lịch chờ nhận (Pending) và thời gian mới nhất
            query = query
                .OrderByDescending(b => b.Status == "Pending")
                .ThenByDescending(b => b.BookingTime);

            // 5. Phân trang cơ bản (5 dòng / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<Booking> bookings = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.BookingDate = bookingDate?.ToString("yyyy-MM-dd");
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            return View(bookings);
        }

        // GET: /Bookings/Details/5
        public async Task<IActionResult> Details(int id)
        {
            Booking? booking = await _context.Bookings
                .Include(b => b.BilliardTable)
                .Include(b => b.Customer)
                .Include(b => b.CreatedByEmployee)
                .Include(b => b.PlaySession)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null)
            {
                TempData["Error"] = "Không tìm thấy phiếu đặt bàn.";
                return RedirectToAction(nameof(Index));
            }

            return View(booking);
        }

        // GET: /Bookings/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await LoadDropdownsAsync();

            var model = new Booking
            {
                BookingCode = _billingService.GenerateCode("BK"),
                BookingTime = DateTime.Now.AddHours(1),
                DepositAmount = 0,
                Status = "Pending"
            };

            return View(model);
        }

        // POST: /Bookings/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Booking model)
        {
            model.BookingCode = (model.BookingCode ?? "").Trim();
            if (string.IsNullOrEmpty(model.BookingCode))
            {
                model.BookingCode = _billingService.GenerateCode("BK");
                ModelState.Remove("BookingCode");
            }

            // Kiểm tra chọn Khách thành viên hoặc nhập đủ Tên + SĐT khách vãng lai
            if (model.CustomerId.HasValue && model.CustomerId.Value > 0)
            {
                model.GuestName = null;
                model.GuestPhone = null;
            }
            else
            {
                model.CustomerId = null;
                model.GuestName = (model.GuestName ?? "").Trim();
                model.GuestPhone = (model.GuestPhone ?? "").Trim();

                if (string.IsNullOrEmpty(model.GuestName) || string.IsNullOrEmpty(model.GuestPhone))
                {
                    ModelState.AddModelError("", "Vui lòng chọn Khách thành viên hoặc nhập đủ Họ tên và SĐT khách vãng lai.");
                }
            }

            if (await _context.Bookings.AnyAsync(b => b.BookingCode == model.BookingCode))
            {
                model.BookingCode = _billingService.GenerateCode("BK");
            }

            BilliardTable? table = await _context.BilliardTables.FindAsync(model.TableId);
            if (table == null || !table.IsActive || table.Status == "Maintenance")
            {
                ModelState.AddModelError("TableId", "Bàn được chọn hiện không khả dụng hoặc đang bảo trì.");
            }

            if (!ModelState.IsValid)
            {
                await LoadDropdownsAsync();
                return View(model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                model.Status = "Pending";
                model.CreatedByEmployeeId = GetCurrentEmployeeId();
                model.CreatedAt = DateTime.Now;

                _context.Bookings.Add(model);

                // Nếu bàn đang Trống thì chuyển trạng thái sang Đặt trước
                if (table != null && table.Status == "Available")
                {
                    table.Status = "Reserved";
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Tạo phiếu đặt bàn {model.BookingCode} thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Lỗi khi lưu đặt bàn: " + ex.Message);
                await LoadDropdownsAsync();
                return View(model);
            }
        }

        // POST: /Bookings/ChangeStatus (Hủy đặt hoặc Báo trễ hẹn)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(int id, string newStatus)
        {
            if (newStatus != "Cancelled" && newStatus != "NoShow")
            {
                return RedirectToAction(nameof(Index));
            }

            Booking? booking = await _context.Bookings
                .Include(b => b.BilliardTable)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null || booking.Status != "Pending")
            {
                TempData["Error"] = "Chỉ có thể hủy hoặc báo trễ hẹn đối với phiếu đang 'Chờ nhận'.";
                return RedirectToAction(nameof(Index));
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                booking.Status = newStatus;

                // Nếu bàn đang ở trạng thái Reserved và không còn phiếu Pending nào khác -> trả bàn về Available
                if (booking.BilliardTable != null && booking.BilliardTable.Status == "Reserved")
                {
                    bool hasOtherPending = await _context.Bookings.AnyAsync(b =>
                        b.TableId == booking.TableId &&
                        b.BookingId != booking.BookingId &&
                        b.Status == "Pending");

                    if (!hasOtherPending)
                    {
                        booking.BilliardTable.Status = "Available";
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                string label = newStatus == "Cancelled" ? "Đã hủy" : "Trễ hẹn";
                TempData["Success"] = $"Đã cập nhật trạng thái phiếu {booking.BookingCode} sang '{label}'.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi cập nhật trạng thái: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: /Bookings/CheckIn/5 (Màn hình chọn bảng giá để nhận bàn)
        [HttpGet]
        public async Task<IActionResult> CheckIn(int id)
        {
            Booking? booking = await _context.Bookings
                .Include(b => b.BilliardTable)
                .Include(b => b.Customer)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null || booking.Status != "Pending")
            {
                TempData["Error"] = "Phiếu đặt bàn không tồn tại hoặc không ở trạng thái 'Chờ nhận'.";
                return RedirectToAction(nameof(Index));
            }

            if (booking.BilliardTable == null || booking.BilliardTable.Status == "Playing" || booking.BilliardTable.Status == "Maintenance")
            {
                TempData["Error"] = "Bàn hiện đang có khách chơi hoặc đang bảo trì, chưa thể nhận bàn.";
                return RedirectToAction(nameof(Index));
            }

            List<PriceList> priceLists = await _context.PriceLists
                .Where(p => p.IsActive)
                .OrderBy(p => p.Area)
                .ThenBy(p => p.PriceName)
                .ToListAsync();

            PriceList? suggested = await _billingService.FindSuggestedPriceListAsync(booking.BilliardTable, DateTime.Now);

            ViewBag.PriceLists = priceLists;
            ViewBag.SuggestedPriceListId = suggested?.PriceListId;

            return View(booking);
        }

        // POST: /Bookings/CheckIn/5 (Transaction: CheckedIn -> Playing -> Tạo PlaySession -> Tạo Invoice nháp)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int id, int priceListId)
        {
            Booking? booking = await _context.Bookings
                .Include(b => b.BilliardTable)
                .FirstOrDefaultAsync(b => b.BookingId == id);

            if (booking == null || booking.Status != "Pending" || booking.BilliardTable == null)
            {
                TempData["Error"] = "Phiếu đặt bàn không hợp lệ để nhận bàn.";
                return RedirectToAction(nameof(Index));
            }

            if (booking.BilliardTable.Status == "Playing" || booking.BilliardTable.Status == "Maintenance")
            {
                TempData["Error"] = "Bàn hiện đang có khách chơi hoặc đang bảo trì.";
                return RedirectToAction(nameof(Index));
            }

            PriceList? priceList = await _context.PriceLists.FindAsync(priceListId);
            if (priceList == null || !priceList.IsActive)
            {
                TempData["Error"] = "Vui lòng chọn bảng giá hợp lệ.";
                return RedirectToAction(nameof(CheckIn), new { id });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int empId = GetCurrentEmployeeId();

                // 1. Đổi trạng thái phiếu đặt sang Đã nhận
                booking.Status = "CheckedIn";

                // 2. Đổi trạng thái bàn sang Đang chơi
                booking.BilliardTable.Status = "Playing";

                // 3. Tạo phiên chơi mới
                var session = new PlaySession
                {
                    SessionCode = _billingService.GenerateCode("SS"),
                    TableId = booking.TableId,
                    BookingId = booking.BookingId,
                    CustomerId = booking.CustomerId,
                    PriceListId = priceList.PriceListId,
                    StartTime = DateTime.Now,
                    TotalMinutes = 0,
                    AppliedHourlyRate = priceList.HourlyRate,
                    OpenedByEmployeeId = empId,
                    Status = "Playing"
                };

                _context.PlaySessions.Add(session);
                await _context.SaveChangesAsync();

                // 4. Tạo sẵn hóa đơn nháp gắn với phiên chơi vừa mở
                var invoice = new Invoice
                {
                    InvoiceCode = _billingService.GenerateCode("HD"),
                    SessionId = session.SessionId,
                    CustomerId = booking.CustomerId,
                    TableAmount = 0,
                    MenuAmount = 0,
                    DiscountAmount = booking.DepositAmount,
                    DiscountNote = booking.DepositAmount > 0
                        ? $"Khấu trừ tiền cọc đặt bàn ({booking.BookingCode})"
                        : null,
                    PaymentStatus = "Unpaid",
                    CreatedAt = DateTime.Now
                };

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                TempData["Success"] = $"Đã nhận bàn {booking.BilliardTable.TableName} và mở phiên {session.SessionCode}.";
                return RedirectToAction(nameof(Details), new { id = booking.BookingId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi nhận bàn: " + ex.Message;
                return RedirectToAction(nameof(CheckIn), new { id });
            }
        }

        private async Task LoadDropdownsAsync()
        {
            ViewBag.Tables = await _context.BilliardTables
                .Where(t => t.IsActive && t.Status != "Maintenance")
                .OrderBy(t => t.TableCode)
                .ToListAsync();

            ViewBag.Customers = await _context.Customers
                .OrderBy(c => c.FullName)
                .ToListAsync();
        }
    }
}
