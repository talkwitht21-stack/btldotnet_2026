using ClosedXML.Excel;
using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using MANAGERBILLARD.Views.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Services
{
    /// <summary>
    /// Lớp xử lý thống kê doanh thu bằng LINQ (Where, OrderBy, Include, GroupBy, Count, Sum, Average, Select)
    /// và xuất báo cáo ra file Excel (.xlsx) bằng thư viện ClosedXML.
    /// </summary>
    public class ReportService
    {
        private readonly AppDbContext _context;

        public ReportService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Tổng hợp toàn bộ số liệu thống kê trong khoảng từ fromDate đến toDate.
        /// Chỉ tính doanh thu cho các hóa đơn đã thanh toán (Paid) theo ngày PaidAt.
        /// </summary>
        public async Task<RevenueReportViewModel> GetRevenueReportAsync(DateTime fromDate, DateTime toDate)
        {
            DateTime start = fromDate.Date;
            DateTime end = toDate.Date.AddDays(1); // Lấy trọn đến hết ngày toDate (23:59:59)

            var report = new RevenueReportViewModel
            {
                Filter = new ReportFilterViewModel
                {
                    FromDate = start,
                    ToDate = toDate.Date
                }
            };

            // Truy vấn gốc: các hóa đơn đã thanh toán trong khoảng ngày
            IQueryable<Invoice> paidQuery = _context.Invoices
                .Where(i => i.PaymentStatus == "Paid" && i.PaidAt != null && i.PaidAt >= start && i.PaidAt < end);

            // 1. Tính các chỉ số KPI tổng quan (Count, Sum, Average)
            report.InvoiceCount = await paidQuery.CountAsync();
            if (report.InvoiceCount > 0)
            {
                report.TotalRevenue = await paidQuery.SumAsync(i => i.TotalAmount);
                report.TotalTableAmount = await paidQuery.SumAsync(i => i.TableAmount);
                report.TotalMenuAmount = await paidQuery.SumAsync(i => i.MenuAmount);
                report.AverageInvoiceAmount = Math.Round(await paidQuery.AverageAsync(i => i.TotalAmount), 0);
            }

            // Công nợ hiện tại (tất cả hóa đơn đang ở trạng thái Debt)
            report.TotalDebt = await _context.Invoices
                .Where(i => i.PaymentStatus == "Debt")
                .SumAsync(i => (decimal?)i.TotalAmount) ?? 0m;

            // Tổng chi phí bảo trì trong khoảng ngày
            report.TotalMaintenanceCost = await _context.MaintenanceLogs
                .Where(m => m.MaintenanceDate >= start && m.MaintenanceDate < end)
                .SumAsync(m => (decimal?)m.Cost) ?? 0m;

            // 2. Doanh thu theo từng ngày (GroupBy + OrderBy + Select sang ViewModel)
            report.DailyRevenue = await paidQuery
                .GroupBy(i => i.PaidAt!.Value.Date)
                .OrderBy(g => g.Key)
                .Select(g => new DailyRevenueItem
                {
                    Date = g.Key,
                    TableAmount = g.Sum(x => x.TableAmount),
                    MenuAmount = g.Sum(x => x.MenuAmount),
                    TotalAmount = g.Sum(x => x.TotalAmount),
                    InvoiceCount = g.Count()
                })
                .ToListAsync();

            // 3. Doanh thu theo Khu vực & Loại bàn (Include qua PlaySession -> BilliardTable + GroupBy)
            IQueryable<Invoice> sessionPaidQuery = paidQuery
                .Include(i => i.PlaySession)
                    .ThenInclude(s => s!.BilliardTable)
                .Where(i => i.PlaySession != null && i.PlaySession.BilliardTable != null);

            report.RevenueByArea = await sessionPaidQuery
                .GroupBy(i => i.PlaySession!.BilliardTable!.Area)
                .Select(g => new GroupRevenueItem
                {
                    Label = g.Key,
                    SessionCount = g.Count(),
                    TotalAmount = g.Sum(x => x.TotalAmount)
                })
                .OrderByDescending(x => x.TotalAmount)
                .ToListAsync();

            foreach (GroupRevenueItem item in report.RevenueByArea)
            {
                item.Label = ToAreaLabel(item.Label);
            }

            report.RevenueByTableType = await sessionPaidQuery
                .GroupBy(i => i.PlaySession!.BilliardTable!.TableType)
                .Select(g => new GroupRevenueItem
                {
                    Label = g.Key,
                    SessionCount = g.Count(),
                    TotalAmount = g.Sum(x => x.TotalAmount)
                })
                .OrderByDescending(x => x.TotalAmount)
                .ToListAsync();

            foreach (GroupRevenueItem item in report.RevenueByTableType)
            {
                if (item.Label == "Carom") item.Label = "Carom / 3 băng";
            }

            // 4. Top 5 món bán chạy nhất (GroupBy trên bảng trung gian InvoiceDetails)
            report.TopMenuItems = await _context.InvoiceDetails
                .Where(d => d.Invoice != null
                         && d.Invoice.PaymentStatus == "Paid"
                         && d.Invoice.PaidAt != null
                         && d.Invoice.PaidAt >= start
                         && d.Invoice.PaidAt < end
                         && d.MenuItem != null)
                .GroupBy(d => new { d.MenuItemId, d.MenuItem!.ItemName, d.MenuItem.Category })
                .Select(g => new TopMenuItem
                {
                    ItemName = g.Key.ItemName,
                    Category = g.Key.Category,
                    QuantitySold = g.Sum(x => x.Quantity),
                    Revenue = g.Sum(x => x.LineTotal)
                })
                .OrderByDescending(x => x.QuantitySold)
                .ThenByDescending(x => x.Revenue)
                .Take(5)
                .ToListAsync();

            foreach (TopMenuItem item in report.TopMenuItems)
            {
                item.Category = ToCategoryLabel(item.Category);
            }

            // 5. Chi phí bảo trì theo loại thiết bị (GroupBy AssetType)
            report.MaintenanceCosts = await _context.MaintenanceLogs
                .Where(m => m.MaintenanceDate >= start && m.MaintenanceDate < end)
                .GroupBy(m => m.AssetType)
                .Select(g => new MaintenanceCostItem
                {
                    AssetTypeLabel = g.Key,
                    LogCount = g.Count(),
                    TotalCost = g.Sum(x => x.Cost)
                })
                .OrderByDescending(x => x.TotalCost)
                .ToListAsync();

            foreach (MaintenanceCostItem item in report.MaintenanceCosts)
            {
                item.AssetTypeLabel = ToAssetLabel(item.AssetTypeLabel);
            }

            return report;
        }

        /// <summary>
        /// Tạo nội dung tệp Excel (.xlsx) gồm 4 trang tính (Sheet) từ kết quả thống kê.
        /// </summary>
        public byte[] ExportToExcel(RevenueReportViewModel report)
        {
            using var workbook = new XLWorkbook();

            // Sheet 1: Tổng quan & Doanh thu theo ngày
            IXLWorksheet wsDaily = workbook.Worksheets.Add("DoanhThuTheoNgay");
            wsDaily.Cell(1, 1).Value = "BÁO CÁO DOANH THU QUÁN BI-A";
            wsDaily.Cell(1, 1).Style.Font.Bold = true;
            wsDaily.Cell(2, 1).Value = $"Khoảng thời gian: {report.Filter.FromDate:dd/MM/yyyy} - {report.Filter.ToDate:dd/MM/yyyy}";

            wsDaily.Cell(4, 1).Value = "Tổng doanh thu (VNĐ):";
            wsDaily.Cell(4, 2).Value = report.TotalRevenue;
            wsDaily.Cell(5, 1).Value = "Số hóa đơn đã thu:";
            wsDaily.Cell(5, 2).Value = report.InvoiceCount;
            wsDaily.Cell(6, 1).Value = "Trung bình / hóa đơn (VNĐ):";
            wsDaily.Cell(6, 2).Value = report.AverageInvoiceAmount;
            wsDaily.Cell(7, 1).Value = "Tổng công nợ hiện tại (VNĐ):";
            wsDaily.Cell(7, 2).Value = report.TotalDebt;
            wsDaily.Cell(8, 1).Value = "Tổng chi phí bảo trì trong kỳ (VNĐ):";
            wsDaily.Cell(8, 2).Value = report.TotalMaintenanceCost;

            wsDaily.Cell(10, 1).Value = "Ngày";
            wsDaily.Cell(10, 2).Value = "Số hóa đơn";
            wsDaily.Cell(10, 3).Value = "Tiền giờ (VNĐ)";
            wsDaily.Cell(10, 4).Value = "Tiền món (VNĐ)";
            wsDaily.Cell(10, 5).Value = "Thực thu (VNĐ)";
            wsDaily.Range(10, 1, 10, 5).Style.Font.Bold = true;

            int row = 11;
            foreach (DailyRevenueItem d in report.DailyRevenue)
            {
                wsDaily.Cell(row, 1).Value = d.Date.ToString("dd/MM/yyyy");
                wsDaily.Cell(row, 2).Value = d.InvoiceCount;
                wsDaily.Cell(row, 3).Value = d.TableAmount;
                wsDaily.Cell(row, 4).Value = d.MenuAmount;
                wsDaily.Cell(row, 5).Value = d.TotalAmount;
                row++;
            }
            wsDaily.Columns().AdjustToContents();

            // Sheet 2: Theo Khu vực & Loại bàn
            IXLWorksheet wsGroup = workbook.Worksheets.Add("KhuVuc_LoaiBan");
            wsGroup.Cell(1, 1).Value = "Khu vực";
            wsGroup.Cell(1, 2).Value = "Số phiên chơi";
            wsGroup.Cell(1, 3).Value = "Doanh thu (VNĐ)";
            wsGroup.Range(1, 1, 1, 3).Style.Font.Bold = true;

            row = 2;
            foreach (GroupRevenueItem g in report.RevenueByArea)
            {
                wsGroup.Cell(row, 1).Value = g.Label;
                wsGroup.Cell(row, 2).Value = g.SessionCount;
                wsGroup.Cell(row, 3).Value = g.TotalAmount;
                row++;
            }

            row += 2;
            wsGroup.Cell(row, 1).Value = "Loại bàn";
            wsGroup.Cell(row, 2).Value = "Số phiên chơi";
            wsGroup.Cell(row, 3).Value = "Doanh thu (VNĐ)";
            wsGroup.Range(row, 1, row, 3).Style.Font.Bold = true;
            row++;

            foreach (GroupRevenueItem g in report.RevenueByTableType)
            {
                wsGroup.Cell(row, 1).Value = g.Label;
                wsGroup.Cell(row, 2).Value = g.SessionCount;
                wsGroup.Cell(row, 3).Value = g.TotalAmount;
                row++;
            }
            wsGroup.Columns().AdjustToContents();

            // Sheet 3: Top món bán chạy
            IXLWorksheet wsMenu = workbook.Worksheets.Add("TopMonBanChay");
            wsMenu.Cell(1, 1).Value = "Tên món";
            wsMenu.Cell(1, 2).Value = "Danh mục";
            wsMenu.Cell(1, 3).Value = "Số lượng đã bán";
            wsMenu.Cell(1, 4).Value = "Doanh thu (VNĐ)";
            wsMenu.Range(1, 1, 1, 4).Style.Font.Bold = true;

            row = 2;
            foreach (TopMenuItem m in report.TopMenuItems)
            {
                wsMenu.Cell(row, 1).Value = m.ItemName;
                wsMenu.Cell(row, 2).Value = m.Category;
                wsMenu.Cell(row, 3).Value = m.QuantitySold;
                wsMenu.Cell(row, 4).Value = m.Revenue;
                row++;
            }
            wsMenu.Columns().AdjustToContents();

            // Sheet 4: Chi phí bảo trì
            IXLWorksheet wsMaint = workbook.Worksheets.Add("ChiPhiBaoTri");
            wsMaint.Cell(1, 1).Value = "Loại thiết bị";
            wsMaint.Cell(1, 2).Value = "Số phiếu";
            wsMaint.Cell(1, 3).Value = "Tổng chi phí (VNĐ)";
            wsMaint.Range(1, 1, 1, 3).Style.Font.Bold = true;

            row = 2;
            foreach (MaintenanceCostItem m in report.MaintenanceCosts)
            {
                wsMaint.Cell(row, 1).Value = m.AssetTypeLabel;
                wsMaint.Cell(row, 2).Value = m.LogCount;
                wsMaint.Cell(row, 3).Value = m.TotalCost;
                row++;
            }
            wsMaint.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private static string ToAreaLabel(string area) => area switch
        {
            "Standard" => "Khu thường",
            "VIP" => "Khu VIP",
            "PrivateRoom" => "Phòng riêng",
            _ => area
        };

        private static string ToCategoryLabel(string category) => category switch
        {
            "Drink" => "Đồ uống",
            "Food" => "Đồ ăn",
            "Accessory" => "Phụ kiện",
            _ => category
        };

        private static string ToAssetLabel(string asset) => asset switch
        {
            "Table" => "Bàn Bi-A",
            "Cue" => "Cơ Bi-A",
            "Ball" => "Bộ bi",
            "Light" => "Đèn",
            "AirConditioner" => "Điều hòa",
            _ => "Khác"
        };
    }
}
