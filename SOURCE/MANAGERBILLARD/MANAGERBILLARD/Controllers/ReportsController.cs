using MANAGERBILLARD.Services;
using MANAGERBILLARD.Views.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MANAGERBILLARD.Controllers
{
    /// <summary>
    /// Controller trang Thống kê doanh thu, Biểu đồ Chart.js và Xuất báo cáo Excel.
    /// Chỉ cho phép Admin hoặc nhân viên được cấp quyền VIEW_REPORT truy cập.
    /// </summary>
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly ReportService _reportService;

        public ReportsController(ReportService reportService)
        {
            _reportService = reportService;
        }

        private bool CanViewReport()
        {
            return User.IsInRole("Manager") || User.HasClaim("Permission", "VIEW_REPORT");
        }

        // GET: /Reports
        [HttpGet]
        public async Task<IActionResult> Index(DateTime? fromDate, DateTime? toDate)
        {
            if (!CanViewReport())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            DateTime start = fromDate ?? DateTime.Today.AddDays(-30);
            DateTime end = toDate ?? DateTime.Today;

            if (start.Date > end.Date)
            {
                TempData["Error"] = "'Từ ngày' không được lớn hơn 'Đến ngày'. Hệ thống tự động đổi lại khoảng ngày.";
                (start, end) = (end, start);
            }

            try
            {
                RevenueReportViewModel model = await _reportService.GetRevenueReportAsync(start, end);
                return View(model);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi tải dữ liệu thống kê: " + ex.Message;
                return View(new RevenueReportViewModel());
            }
        }

        // GET: /Reports/ExportExcel?fromDate=...&toDate=...
        [HttpGet]
        public async Task<IActionResult> ExportExcel(DateTime? fromDate, DateTime? toDate)
        {
            if (!CanViewReport())
            {
                return RedirectToAction("AccessDenied", "Account");
            }

            DateTime start = fromDate ?? DateTime.Today.AddDays(-30);
            DateTime end = toDate ?? DateTime.Today;
            if (start.Date > end.Date)
            {
                (start, end) = (end, start);
            }

            try
            {
                RevenueReportViewModel report = await _reportService.GetRevenueReportAsync(start, end);
                byte[] fileBytes = _reportService.ExportToExcel(report);
                string fileName = $"BaoCaoDoanhThu_{start:yyyyMMdd}_{end:yyyyMMdd}.xlsx";

                return File(
                    fileBytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xuất file Excel: " + ex.Message;
                return RedirectToAction(nameof(Index), new { fromDate = start.ToString("yyyy-MM-dd"), toDate = end.ToString("yyyy-MM-dd") });
            }
        }
    }
}
