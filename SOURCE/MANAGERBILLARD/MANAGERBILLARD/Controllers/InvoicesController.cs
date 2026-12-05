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
    /// Quản lý Hóa đơn, Chốt bàn thanh toán, Mua lẻ, Thu nợ, Hủy bill và In hóa đơn (bảng Invoices).
    /// </summary>
    [Authorize]
    public class InvoicesController : Controller
    {
        private readonly AppDbContext _context;
        private readonly BillingService _billingService;

        public InvoicesController(AppDbContext context, BillingService billingService)
        {
            _context = context;
            _billingService = billingService;
        }

        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        private bool CanApplyDiscount()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "APPLY_DISCOUNT");
        }

        private bool CanCancelBill()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "CANCEL_BILL");
        }

        // GET: /Invoices
        public async Task<IActionResult> Index(
            string? search,
            string? paymentStatus,
            string? paymentMethod,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1)
        {
            IQueryable<Invoice> query = _context.Invoices
                .Include(i => i.PlaySession)
                    .ThenInclude(s => s!.BilliardTable)
                .Include(i => i.Customer)
                .Include(i => i.CollectedByEmployee)
                .AsQueryable();

            // 1. Tìm kiếm theo Số hóa đơn hoặc Tên/SĐT khách hàng
            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();
                query = query.Where(i =>
                    i.InvoiceCode.Contains(keyword) ||
                    (i.Customer != null && (i.Customer.FullName.Contains(keyword) || i.Customer.Phone.Contains(keyword))));
            }

            // 2. Lọc theo Trạng thái thanh toán & Phương thức
            if (!string.IsNullOrWhiteSpace(paymentStatus))
            {
                query = query.Where(i => i.PaymentStatus == paymentStatus);
            }
            if (!string.IsNullOrWhiteSpace(paymentMethod))
            {
                query = query.Where(i => i.PaymentMethod == paymentMethod);
            }

            // 3. Lọc theo ngày lập hóa đơn
            if (fromDate.HasValue)
            {
                DateTime start = fromDate.Value.Date;
                query = query.Where(i => i.CreatedAt >= start);
            }
            if (toDate.HasValue)
            {
                DateTime end = toDate.Value.Date.AddDays(1);
                query = query.Where(i => i.CreatedAt < end);
            }

            // 4. Sắp xếp mới nhất lên đầu
            query = query.OrderByDescending(i => i.CreatedAt);

            // 5. Phân trang cơ bản (5 dòng / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<Invoice> invoices = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.Search = search;
            ViewBag.PaymentStatus = paymentStatus;
            ViewBag.PaymentMethod = paymentMethod;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.CanCancelBill = CanCancelBill();

            return View(invoices);
        }

        // GET: /Invoices/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            Invoice? invoice = await _context.Invoices
                .Include(i => i.PlaySession)
                    .ThenInclude(s => s!.BilliardTable)
                .Include(i => i.Customer)
                .Include(i => i.CollectedByEmployee)
                .Include(i => i.InvoiceDetails)
                    .ThenInclude(d => d.MenuItem)
                .FirstOrDefaultAsync(i => i.InvoiceId == id);

            if (invoice == null)
            {
                TempData["Error"] = "Không tìm thấy hóa đơn.";
                return RedirectToAction(nameof(Index));
            }

            // Nếu là hóa đơn mua lẻ đang mở -> nạp thực đơn và danh sách khách để gọi món & thanh toán
            if (invoice.SessionId == null && invoice.PaymentStatus == "Unpaid")
            {
                ViewBag.MenuItems = await _context.MenuItems
                    .Where(m => m.IsActive && m.IsAvailable)
                    .OrderBy(m => m.Category)
                    .ThenBy(m => m.ItemName)
                    .ToListAsync();

                ViewBag.Customers = await _context.Customers
                    .OrderBy(c => c.FullName)
                    .ToListAsync();
            }

            ViewBag.CanCancelBill = CanCancelBill();
            ViewBag.CanApplyDiscount = CanApplyDiscount();

            return View(invoice);
        }

        // GET: /Invoices/Checkout/5 (id là SessionId của phiên đang chơi)
        [HttpGet]
        public async Task<IActionResult> Checkout(int id)
        {
            PlaySession? session = await _context.PlaySessions
                .Include(s => s.BilliardTable)
                .Include(s => s.PriceList)
                .Include(s => s.Customer)
                .Include(s => s.Booking)
                .Include(s => s.Invoice)
                    .ThenInclude(i => i!.InvoiceDetails)
                        .ThenInclude(d => d.MenuItem)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null)
            {
                TempData["Error"] = "Không tìm thấy phiên chơi.";
                return RedirectToAction("Index", "PlaySessions");
            }

            if (session.Status != "Playing")
            {
                if (session.Invoice != null)
                {
                    return RedirectToAction(nameof(Details), new { id = session.Invoice.InvoiceId });
                }
                return RedirectToAction("Index", "PlaySessions");
            }

            DateTime endTime = DateTime.Now;
            decimal tableAmount = _billingService.CalculateTableAmount(
                session,
                session.PriceList,
                endTime,
                out int totalMinutes);

            ViewBag.EndTime = endTime;
            ViewBag.TotalMinutes = totalMinutes;
            ViewBag.CalculatedTableAmount = tableAmount;
            ViewBag.CanApplyDiscount = CanApplyDiscount();

            ViewBag.Customers = await _context.Customers
                .OrderBy(c => c.FullName)
                .ToListAsync();

            return View(session);
        }

        // POST: /Invoices/Checkout/5 (Transaction tổng hợp: Đóng phiên -> Trả bàn -> Lưu Invoice -> Trừ ví / Tích điểm)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(
            int id,
            int? customerId,
            decimal discountAmount,
            string? discountNote,
            string paymentAction,
            string? paymentMethod)
        {
            PlaySession? session = await _context.PlaySessions
                .Include(s => s.BilliardTable)
                .Include(s => s.PriceList)
                .Include(s => s.Invoice)
                    .ThenInclude(i => i!.InvoiceDetails)
                .FirstOrDefaultAsync(s => s.SessionId == id);

            if (session == null || session.Status != "Playing" || session.Invoice == null || session.BilliardTable == null)
            {
                TempData["Error"] = "Phiên chơi không hợp lệ hoặc đã được chốt trước đó.";
                return RedirectToAction("Index", "PlaySessions");
            }

            if (discountAmount < 0)
            {
                TempData["Error"] = "Số tiền giảm giá không được âm.";
                return RedirectToAction(nameof(Checkout), new { id });
            }

            // Nếu thay đổi mức giảm giá so với tiền cọc ban đầu -> kiểm tra quyền APPLY_DISCOUNT
            if (discountAmount != session.Invoice.DiscountAmount && !CanApplyDiscount())
            {
                TempData["Error"] = "Tài khoản của bạn không có quyền áp dụng giảm giá (APPLY_DISCOUNT).";
                return RedirectToAction(nameof(Checkout), new { id });
            }

            Customer? customer = null;
            if (customerId.HasValue && customerId.Value > 0)
            {
                customer = await _context.Customers.FindAsync(customerId.Value);
            }

            bool isDebt = (paymentAction == "Debt");
            if (isDebt && customer == null)
            {
                TempData["Error"] = "Ghi nợ hóa đơn bắt buộc phải chọn Khách hàng thành viên.";
                return RedirectToAction(nameof(Checkout), new { id });
            }

            DateTime endTime = DateTime.Now;
            if (endTime < session.StartTime)
            {
                endTime = session.StartTime;
            }

            decimal tableAmount = _billingService.CalculateTableAmount(
                session,
                session.PriceList,
                endTime,
                out int totalMinutes);

            decimal menuAmount = session.Invoice.InvoiceDetails.Sum(d => d.Quantity * d.UnitPrice);
            decimal finalTotal = Math.Max(0, tableAmount + menuAmount - discountAmount);

            if (!isDebt)
            {
                if (string.IsNullOrWhiteSpace(paymentMethod))
                {
                    TempData["Error"] = "Vui lòng chọn phương thức thanh toán.";
                    return RedirectToAction(nameof(Checkout), new { id });
                }

                if (paymentMethod == "PrepaidBalance")
                {
                    if (customer == null)
                    {
                        TempData["Error"] = "Thanh toán bằng Số dư trả trước bắt buộc chọn Khách thành viên.";
                        return RedirectToAction(nameof(Checkout), new { id });
                    }
                    if (customer.PrepaidBalance < finalTotal)
                    {
                        TempData["Error"] = $"Số dư ví trả trước của khách ({customer.PrepaidBalance:N0} VNĐ) không đủ thanh toán {finalTotal:N0} VNĐ.";
                        return RedirectToAction(nameof(Checkout), new { id });
                    }
                }
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int empId = GetCurrentEmployeeId();

                // 1. Đóng phiên chơi
                session.CustomerId = customer?.CustomerId;
                session.EndTime = endTime;
                session.TotalMinutes = totalMinutes;
                session.ClosedByEmployeeId = empId;
                session.Status = "Completed";

                // 2. Trả trạng thái bàn (nếu còn phiếu đặt chờ nhận thì về Reserved, ngược lại về Available)
                bool hasPendingBooking = await _context.Bookings.AnyAsync(b =>
                    b.TableId == session.TableId && b.Status == "Pending");
                session.BilliardTable.Status = hasPendingBooking ? "Reserved" : "Available";

                // 3. Cập nhật Hóa đơn
                Invoice invoice = session.Invoice;
                invoice.CustomerId = customer?.CustomerId;
                invoice.TableAmount = tableAmount;
                invoice.MenuAmount = menuAmount;
                invoice.DiscountAmount = discountAmount;
                invoice.DiscountNote = string.IsNullOrWhiteSpace(discountNote) ? null : discountNote.Trim();

                if (isDebt)
                {
                    invoice.PaymentStatus = "Debt";
                    invoice.PaymentMethod = null;
                    invoice.PaidAt = null;
                    invoice.CollectedByEmployeeId = null;
                }
                else
                {
                    invoice.PaymentStatus = "Paid";
                    invoice.PaymentMethod = paymentMethod;
                    invoice.PaidAt = endTime;
                    invoice.CollectedByEmployeeId = empId;
                }

                await _context.SaveChangesAsync();

                // 4. Trừ ví trả trước và Cộng điểm thưởng cho khách thành viên (khi đã thanh toán)
                if (!isDebt && customer != null)
                {
                    await ProcessCustomerRewardsAndWalletAsync(customer, invoice, paymentMethod!, finalTotal, empId);
                }

                await transaction.CommitAsync();

                TempData["Success"] = isDebt
                    ? $"Đã chốt bàn và ghi nợ hóa đơn {invoice.InvoiceCode}."
                    : $"Thanh toán hoàn tất hóa đơn {invoice.InvoiceCode} ({finalTotal:N0} VNĐ).";

                return RedirectToAction(nameof(Details), new { id = invoice.InvoiceId });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi chốt thanh toán: " + ex.Message;
                return RedirectToAction(nameof(Checkout), new { id });
            }
        }

        // POST: /Invoices/CreateRetail (Tạo hóa đơn mua lẻ không mở bàn chơi)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateRetail()
        {
            try
            {
                var invoice = new Invoice
                {
                    InvoiceCode = _billingService.GenerateCode("HD"),
                    SessionId = null,
                    TableAmount = 0,
                    MenuAmount = 0,
                    DiscountAmount = 0,
                    PaymentStatus = "Unpaid",
                    CreatedAt = DateTime.Now
                };

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();

                TempData["Success"] = $"Đã tạo hóa đơn mua lẻ {invoice.InvoiceCode}. Hãy chọn món và thanh toán.";
                return RedirectToAction(nameof(Details), new { id = invoice.InvoiceId });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi tạo hóa đơn mua lẻ: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        // POST: /Invoices/AddRetailItem (Thêm món cho hóa đơn mua lẻ)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRetailItem(int invoiceId, int menuItemId, int quantity, string? note)
        {
            Invoice? invoice = await _context.Invoices
                .Include(i => i.InvoiceDetails)
                .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId);

            if (invoice == null || invoice.SessionId != null || invoice.PaymentStatus != "Unpaid")
            {
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            MenuItem? item = await _context.MenuItems.FindAsync(menuItemId);
            if (item == null || !item.IsActive || !item.IsAvailable || quantity <= 0)
            {
                TempData["Error"] = "Món hoặc số lượng không hợp lệ.";
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.InvoiceDetails.Add(new InvoiceDetail
                {
                    InvoiceId = invoice.InvoiceId,
                    MenuItemId = item.MenuItemId,
                    Quantity = quantity,
                    UnitPrice = item.SalePrice,
                    Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
                });
                await _context.SaveChangesAsync();

                invoice.MenuAmount = await _context.InvoiceDetails
                    .Where(d => d.InvoiceId == invoice.InvoiceId)
                    .SumAsync(d => (decimal?)(d.Quantity * d.UnitPrice)) ?? 0m;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Đã thêm {quantity} {item.Unit} '{item.ItemName}'.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi thêm món: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = invoiceId });
        }

        // POST: /Invoices/RemoveRetailItem
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveRetailItem(int invoiceId, int invoiceDetailId)
        {
            InvoiceDetail? detail = await _context.InvoiceDetails
                .Include(d => d.Invoice)
                .FirstOrDefaultAsync(d => d.InvoiceDetailId == invoiceDetailId);

            if (detail == null || detail.Invoice == null || detail.Invoice.SessionId != null || detail.Invoice.PaymentStatus != "Unpaid")
            {
                return RedirectToAction(nameof(Details), new { id = invoiceId });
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
                TempData["Success"] = "Đã xóa món.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi xóa món: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = invoiceId });
        }

        // POST: /Invoices/PayRetail (Thanh toán hóa đơn mua lẻ)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PayRetail(
            int invoiceId,
            int? customerId,
            decimal discountAmount,
            string? discountNote,
            string paymentMethod)
        {
            Invoice? invoice = await _context.Invoices
                .Include(i => i.InvoiceDetails)
                .FirstOrDefaultAsync(i => i.InvoiceId == invoiceId);

            if (invoice == null || invoice.SessionId != null || invoice.PaymentStatus != "Unpaid")
            {
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            if (invoice.InvoiceDetails.Count == 0)
            {
                TempData["Error"] = "Hóa đơn mua lẻ cần có ít nhất 1 món trước khi thanh toán.";
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            if (discountAmount > 0 && !CanApplyDiscount())
            {
                TempData["Error"] = "Tài khoản không có quyền giảm giá (APPLY_DISCOUNT).";
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            Customer? customer = (customerId.HasValue && customerId.Value > 0)
                ? await _context.Customers.FindAsync(customerId.Value)
                : null;

            decimal menuAmount = invoice.InvoiceDetails.Sum(d => d.Quantity * d.UnitPrice);
            decimal finalTotal = Math.Max(0, menuAmount - Math.Max(0, discountAmount));

            if (paymentMethod == "PrepaidBalance" && (customer == null || customer.PrepaidBalance < finalTotal))
            {
                TempData["Error"] = "Khách hàng không hợp lệ hoặc số dư ví không đủ.";
                return RedirectToAction(nameof(Details), new { id = invoiceId });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int empId = GetCurrentEmployeeId();

                invoice.CustomerId = customer?.CustomerId;
                invoice.MenuAmount = menuAmount;
                invoice.DiscountAmount = Math.Max(0, discountAmount);
                invoice.DiscountNote = string.IsNullOrWhiteSpace(discountNote) ? null : discountNote.Trim();
                invoice.PaymentStatus = "Paid";
                invoice.PaymentMethod = paymentMethod;
                invoice.PaidAt = DateTime.Now;
                invoice.CollectedByEmployeeId = empId;

                await _context.SaveChangesAsync();

                if (customer != null)
                {
                    await ProcessCustomerRewardsAndWalletAsync(customer, invoice, paymentMethod, finalTotal, empId);
                }

                await transaction.CommitAsync();
                TempData["Success"] = $"Đã thanh toán hóa đơn mua lẻ {invoice.InvoiceCode}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi thanh toán mua lẻ: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id = invoiceId });
        }

        // POST: /Invoices/PayDebt/5 (Thu tiền cho hóa đơn đang ghi nợ)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PayDebt(int id, string paymentMethod)
        {
            Invoice? invoice = await _context.Invoices
                .Include(i => i.Customer)
                .FirstOrDefaultAsync(i => i.InvoiceId == id);

            if (invoice == null || invoice.PaymentStatus != "Debt")
            {
                TempData["Error"] = "Hóa đơn không ở trạng thái ghi nợ.";
                return RedirectToAction(nameof(Details), new { id });
            }

            decimal finalTotal = invoice.TotalAmount;
            if (paymentMethod == "PrepaidBalance")
            {
                if (invoice.Customer == null || invoice.Customer.PrepaidBalance < finalTotal)
                {
                    TempData["Error"] = "Số dư trả trước của khách không đủ để tất toán khoản nợ.";
                    return RedirectToAction(nameof(Details), new { id });
                }
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                int empId = GetCurrentEmployeeId();

                invoice.PaymentStatus = "Paid";
                invoice.PaymentMethod = paymentMethod;
                invoice.PaidAt = DateTime.Now;
                invoice.CollectedByEmployeeId = empId;

                await _context.SaveChangesAsync();

                if (invoice.Customer != null)
                {
                    await ProcessCustomerRewardsAndWalletAsync(invoice.Customer, invoice, paymentMethod, finalTotal, empId);
                }

                await transaction.CommitAsync();
                TempData["Success"] = $"Đã thu nợ thành công cho hóa đơn {invoice.InvoiceCode}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi thu nợ: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: /Invoices/Cancel/5 (Hủy hóa đơn - Yêu cầu quyền CANCEL_BILL)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            if (!CanCancelBill())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            Invoice? invoice = await _context.Invoices
                .Include(i => i.PlaySession)
                    .ThenInclude(s => s!.BilliardTable)
                .FirstOrDefaultAsync(i => i.InvoiceId == id);

            if (invoice == null)
            {
                TempData["Error"] = "Không tìm thấy hóa đơn.";
                return RedirectToAction(nameof(Index));
            }

            if (invoice.PaymentStatus == "Paid" || invoice.PaymentStatus == "Cancelled")
            {
                TempData["Error"] = "Chỉ được phép hủy hóa đơn chưa thanh toán hoặc đang ghi nợ.";
                return RedirectToAction(nameof(Details), new { id });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                invoice.PaymentStatus = "Cancelled";
                invoice.PaymentMethod = null;
                invoice.PaidAt = null;
                invoice.CollectedByEmployeeId = null;

                // Nếu hóa đơn đang gắn với phiên chơi chưa đóng -> hủy luôn phiên và trả bàn về Trống
                if (invoice.PlaySession != null && invoice.PlaySession.Status == "Playing")
                {
                    invoice.PlaySession.Status = "Cancelled";
                    invoice.PlaySession.EndTime = DateTime.Now;
                    invoice.PlaySession.ClosedByEmployeeId = GetCurrentEmployeeId();

                    if (invoice.PlaySession.BilliardTable != null)
                    {
                        invoice.PlaySession.BilliardTable.Status = "Available";
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] = $"Đã hủy hóa đơn {invoice.InvoiceCode}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                TempData["Error"] = "Lỗi khi hủy hóa đơn: " + ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // GET: /Invoices/Print/5 (Trang in hóa đơn HTML thuần gọn gàng)
        [HttpGet]
        public async Task<IActionResult> Print(int id)
        {
            Invoice? invoice = await _context.Invoices
                .Include(i => i.PlaySession)
                    .ThenInclude(s => s!.BilliardTable)
                .Include(i => i.Customer)
                .Include(i => i.CollectedByEmployee)
                .Include(i => i.InvoiceDetails)
                    .ThenInclude(d => d.MenuItem)
                .FirstOrDefaultAsync(i => i.InvoiceId == id);

            if (invoice == null)
            {
                return RedirectToAction(nameof(Index));
            }

            return View(invoice);
        }

        // Hàm dùng chung xử lý trừ ví trả trước và cộng điểm thưởng thành viên
        private async Task ProcessCustomerRewardsAndWalletAsync(
            Customer customer,
            Invoice invoice,
            string paymentMethod,
            decimal finalTotal,
            int empId)
        {
            if (paymentMethod == "PrepaidBalance" && finalTotal > 0)
            {
                customer.PrepaidBalance -= finalTotal;
                _context.CustomerTransactions.Add(new CustomerTransaction
                {
                    CustomerId = customer.CustomerId,
                    InvoiceId = invoice.InvoiceId,
                    TransactionType = "SpendPrepaid",
                    PointsDelta = 0,
                    BalanceDelta = -finalTotal,
                    EmployeeId = empId,
                    CreatedAt = DateTime.Now,
                    Note = $"Thanh toán hóa đơn {invoice.InvoiceCode} bằng ví trả trước"
                });
            }

            // Quy đổi 10.000 VNĐ = 1 điểm thưởng
            int earnedPoints = (int)(finalTotal / 10000m);
            if (earnedPoints > 0)
            {
                customer.RewardPoints += earnedPoints;
                _billingService.UpdateMemberTier(customer);

                _context.CustomerTransactions.Add(new CustomerTransaction
                {
                    CustomerId = customer.CustomerId,
                    InvoiceId = invoice.InvoiceId,
                    TransactionType = "EarnPoint",
                    PointsDelta = earnedPoints,
                    BalanceDelta = 0,
                    EmployeeId = empId,
                    CreatedAt = DateTime.Now,
                    Note = $"Tích điểm hóa đơn {invoice.InvoiceCode}"
                });
            }

            await _context.SaveChangesAsync();
        }
    }
}
