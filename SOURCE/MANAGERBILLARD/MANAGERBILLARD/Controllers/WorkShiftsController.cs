using System.Security.Claims;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Quản lý lịch ca trực, nhận ca và bàn giao ca.
    /// </summary>
    [Authorize]
    public class WorkShiftsController : Controller
    {
        private readonly AppDbContext _context;

        public WorkShiftsController(AppDbContext context)
        {
            _context = context;
        }

        // Lấy EmployeeId của tài khoản đang đăng nhập
        private int GetCurrentEmployeeId()
        {
            string? val = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(val, out int id) ? id : 0;
        }

        // GET: /WorkShifts
        public async Task<IActionResult> Index(
            DateTime? fromDate,
            DateTime? toDate,
            int? employeeId,
            string? shiftName,
            int page = 1)
        {
            IQueryable<WorkShift> query = _context.WorkShifts
                .Include(w => w.Employee)
                .Include(w => w.HandoverToEmployee)
                .AsQueryable();

            // 1. Lọc theo từ ngày - đến ngày
            if (fromDate.HasValue)
            {
                DateTime start = fromDate.Value.Date;
                query = query.Where(w => w.ShiftDate >= start);
            }
            if (toDate.HasValue)
            {
                DateTime end = toDate.Value.Date;
                query = query.Where(w => w.ShiftDate <= end);
            }

            // 2. Lọc theo nhân viên trực
            if (employeeId.HasValue && employeeId.Value > 0)
            {
                query = query.Where(w => w.EmployeeId == employeeId.Value);
            }

            // 3. Lọc theo tên ca (Morning, Afternoon, Evening)
            if (!string.IsNullOrWhiteSpace(shiftName))
            {
                query = query.Where(w => w.ShiftName == shiftName);
            }

            // 4. Sắp xếp ngày gần nhất lên đầu
            query = query.OrderByDescending(w => w.ShiftDate).ThenByDescending(w => w.ShiftId);

            // 5. Phân trang cơ bản (5 dòng / trang)
            int pageSize = 5;
            int totalItems = await query.CountAsync();
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            if (totalPages < 1) totalPages = 1;
            if (page < 1) page = 1;
            if (page > totalPages) page = totalPages;

            List<WorkShift> shifts = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // Danh sách nhân viên cho ô lọc
            ViewBag.Employees = await _context.Employees
                .OrderBy(e => e.FullName)
                .ToListAsync();

            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.EmployeeId = employeeId;
            ViewBag.ShiftName = shiftName;
            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.CurrentEmpId = GetCurrentEmployeeId();

            return View(shifts);
        }

        // GET: /WorkShifts/Create (Chỉ Admin phân ca mới)
        [HttpGet]
        [Authorize(Roles = "Manager")]
        public async Task<IActionResult> Create()
        {
            ViewBag.Employees = await _context.Employees
                .Where(e => e.EmploymentStatus == "Active")
                .OrderBy(e => e.FullName)
                .ToListAsync();

            var model = new WorkShift
            {
                ShiftDate = DateTime.Today,
                ShiftName = "Morning",
                OpeningCash = 0
            };

            return View(model);
        }

        // POST: /WorkShifts/Create
        [HttpPost]
        [Authorize(Roles = "Manager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(WorkShift model)
        {
            model.ShiftDate = model.ShiftDate.Date;

            // Kiểm tra không phân trùng ca cho cùng 1 nhân viên trong cùng 1 ngày
            bool isDuplicate = await _context.WorkShifts.AnyAsync(w =>
                w.EmployeeId == model.EmployeeId &&
                w.ShiftDate == model.ShiftDate &&
                w.ShiftName == model.ShiftName);

            if (isDuplicate)
            {
                ModelState.AddModelError("", "Nhân viên này đã được phân ca trực này trong ngày đã chọn.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Employees = await _context.Employees
                    .Where(e => e.EmploymentStatus == "Active")
                    .OrderBy(e => e.FullName)
                    .ToListAsync();
                return View(model);
            }

            try
            {
                _context.WorkShifts.Add(model);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Đã thêm lịch phân ca thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi khi lưu lịch ca: " + ex.Message);
                ViewBag.Employees = await _context.Employees
                    .Where(e => e.EmploymentStatus == "Active")
                    .OrderBy(e => e.FullName)
                    .ToListAsync();
                return View(model);
            }
        }

        // GET: /WorkShifts/CheckIn/5 (Nhận ca)
        [HttpGet]
        public async Task<IActionResult> CheckIn(int id)
        {
            WorkShift? shift = await _context.WorkShifts
                .Include(w => w.Employee)
                .FirstOrDefaultAsync(w => w.ShiftId == id);

            if (shift == null)
            {
                TempData["Error"] = "Không tìm thấy ca trực.";
                return RedirectToAction(nameof(Index));
            }

            bool isAdmin = User.IsInRole("Manager");
            if (!isAdmin && shift.EmployeeId != GetCurrentEmployeeId())
            {
                TempData["Error"] = "Bạn chỉ được nhận ca được phân cho chính mình.";
                return RedirectToAction(nameof(Index));
            }

            if (shift.CheckInTime != null)
            {
                TempData["Error"] = "Ca trực này đã được nhận trước đó.";
                return RedirectToAction(nameof(Index));
            }

            return View(shift);
        }

        // POST: /WorkShifts/CheckIn/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int id, decimal openingCash)
        {
            WorkShift? shift = await _context.WorkShifts
                .Include(w => w.Employee)
                .FirstOrDefaultAsync(w => w.ShiftId == id);

            if (shift == null)
            {
                TempData["Error"] = "Không tìm thấy ca trực.";
                return RedirectToAction(nameof(Index));
            }

            bool isAdmin = User.IsInRole("Manager");
            if (!isAdmin && shift.EmployeeId != GetCurrentEmployeeId())
            {
                TempData["Error"] = "Bạn không có quyền nhận ca của người khác.";
                return RedirectToAction(nameof(Index));
            }

            if (openingCash < 0)
            {
                ViewBag.Error = "Tiền mặt đầu ca không được âm.";
                return View(shift);
            }

            try
            {
                shift.CheckInTime = DateTime.Now;
                shift.OpeningCash = openingCash;
                await _context.SaveChangesAsync();

                TempData["Success"] = "Nhận ca thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi nhận ca: " + ex.Message;
                return View(shift);
            }
        }

        // GET: /WorkShifts/Handover/5 (Chốt ca & Bàn giao)
        [HttpGet]
        public async Task<IActionResult> Handover(int id)
        {
            WorkShift? shift = await _context.WorkShifts
                .Include(w => w.Employee)
                .FirstOrDefaultAsync(w => w.ShiftId == id);

            if (shift == null)
            {
                TempData["Error"] = "Không tìm thấy ca trực.";
                return RedirectToAction(nameof(Index));
            }

            bool isAdmin = User.IsInRole("Manager");
            if (!isAdmin && shift.EmployeeId != GetCurrentEmployeeId())
            {
                TempData["Error"] = "Bạn chỉ được chốt ca của chính mình.";
                return RedirectToAction(nameof(Index));
            }

            if (shift.CheckInTime == null)
            {
                TempData["Error"] = "Cần nhận ca trước khi chốt và bàn giao.";
                return RedirectToAction(nameof(Index));
            }

            if (shift.CheckOutTime != null)
            {
                TempData["Error"] = "Ca trực này đã được chốt trước đó.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.OtherEmployees = await _context.Employees
                .Where(e => e.EmploymentStatus == "Active" && e.EmployeeId != shift.EmployeeId)
                .OrderBy(e => e.FullName)
                .ToListAsync();

            return View(shift);
        }

        // POST: /WorkShifts/Handover/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Handover(
            int id,
            decimal closingCash,
            int? handoverToEmployeeId,
            string? handoverNote)
        {
            WorkShift? shift = await _context.WorkShifts
                .Include(w => w.Employee)
                .FirstOrDefaultAsync(w => w.ShiftId == id);

            if (shift == null)
            {
                TempData["Error"] = "Không tìm thấy ca trực.";
                return RedirectToAction(nameof(Index));
            }

            bool isAdmin = User.IsInRole("Manager");
            if (!isAdmin && shift.EmployeeId != GetCurrentEmployeeId())
            {
                TempData["Error"] = "Bạn không có quyền chốt ca của người khác.";
                return RedirectToAction(nameof(Index));
            }

            if (closingCash < 0)
            {
                ViewBag.Error = "Tiền mặt cuối ca không được âm.";
                ViewBag.OtherEmployees = await _context.Employees
                    .Where(e => e.EmploymentStatus == "Active" && e.EmployeeId != shift.EmployeeId)
                    .OrderBy(e => e.FullName)
                    .ToListAsync();
                return View(shift);
            }

            try
            {
                DateTime now = DateTime.Now;
                // Đảm bảo CheckOutTime >= CheckInTime theo ràng buộc SQL
                if (shift.CheckInTime.HasValue && now < shift.CheckInTime.Value)
                {
                    now = shift.CheckInTime.Value;
                }

                shift.CheckOutTime = now;
                shift.ClosingCash = closingCash;
                shift.HandoverToEmployeeId = (handoverToEmployeeId > 0) ? handoverToEmployeeId : null;
                shift.HandoverNote = handoverNote;

                await _context.SaveChangesAsync();

                TempData["Success"] = "Đã chốt ca và lưu thông tin bàn giao thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi chốt ca: " + ex.Message;
                ViewBag.OtherEmployees = await _context.Employees
                    .Where(e => e.EmploymentStatus == "Active" && e.EmployeeId != shift.EmployeeId)
                    .OrderBy(e => e.FullName)
                    .ToListAsync();
                return View(shift);
            }
        }

        // POST: /WorkShifts/Delete/5 (Chỉ Admin xóa ca chưa nhận)
        [HttpPost]
        [Authorize(Roles = "Manager")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            WorkShift? shift = await _context.WorkShifts.FindAsync(id);
            if (shift == null)
            {
                TempData["Error"] = "Không tìm thấy ca trực.";
                return RedirectToAction(nameof(Index));
            }

            if (shift.CheckInTime != null)
            {
                TempData["Error"] = "Không thể xóa ca trực đã nhận hoặc đã hoàn thành.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.WorkShifts.Remove(shift);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã xóa lịch ca trực.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa ca trực: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
