using MANAGERBILLARD.Data;
using MANAGERBILLARD.Models;
using Microsoft.EntityFrameworkCore;

namespace MANAGERBILLARD.Services
{
    /// <summary>
    /// Lớp xử lý công thức tính tiền giờ/combo, sinh mã tự động và xét hạng thành viên.
    /// Viết dạng class thường dễ đọc để dùng chung cho Đặt bàn, Phiên chơi và Hóa đơn.
    /// </summary>
    public class BillingService
    {
        private readonly AppDbContext _context;

        public BillingService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Sinh mã giao dịch ngắn gọn (16 ký tự, đảm bảo <= 20 ký tự của SQL Server).
        /// Ví dụ: BK26120511530145, SS26120511530145, HD26120511530145
        /// </summary>
        public string GenerateCode(string prefix)
        {
            int rand = Random.Shared.Next(10, 99);
            return $"{prefix}{DateTime.Now:yyMMddHHmmss}{rand}";
        }

        /// <summary>
        /// Tự động tìm bảng giá gợi ý phù hợp với Khu vực, Loại bàn và thời điểm mở bàn.
        /// </summary>
        public async Task<PriceList?> FindSuggestedPriceListAsync(BilliardTable table, DateTime time)
        {
            string dayType = (time.DayOfWeek == DayOfWeek.Saturday || time.DayOfWeek == DayOfWeek.Sunday)
                ? "Weekend"
                : "Weekday";

            TimeSpan timeOfDay = time.TimeOfDay;

            // Ưu tiên 1: Khớp cả Khu vực, Loại bàn, Loại ngày và Khung giờ
            PriceList? match = await _context.PriceLists
                .Where(p => p.IsActive
                         && p.Area == table.Area
                         && p.TableType == table.TableType
                         && (p.DayType == dayType || p.DayType == "All")
                         && p.StartTime <= timeOfDay
                         && p.EndTime >= timeOfDay)
                .OrderBy(p => p.IsCombo)
                .FirstOrDefaultAsync();

            if (match != null) return match;

            // Ưu tiên 2: Khớp Khu vực và Loại bàn
            match = await _context.PriceLists
                .Where(p => p.IsActive && p.Area == table.Area && p.TableType == table.TableType)
                .FirstOrDefaultAsync();

            if (match != null) return match;

            // Dự phòng: Lấy bảng giá đang áp dụng đầu tiên
            return await _context.PriceLists.FirstOrDefaultAsync(p => p.IsActive);
        }

        /// <summary>
        /// Tính tổng số phút chơi và thành tiền giờ (hỗ trợ cả tính theo giờ thường và gói Combo).
        /// </summary>
        public decimal CalculateTableAmount(
            PlaySession session,
            PriceList? priceList,
            DateTime endTime,
            out int totalMinutes)
        {
            double diffMinutes = (endTime - session.StartTime).TotalMinutes;
            totalMinutes = (int)Math.Ceiling(diffMinutes);
            if (totalMinutes < 1)
            {
                totalMinutes = 1;
            }

            // Trường hợp gói Combo
            if (priceList != null && priceList.IsCombo
                && priceList.ComboHours.HasValue && priceList.ComboPrice.HasValue)
            {
                int comboMinutes = (int)Math.Round(priceList.ComboHours.Value * 60m);
                if (totalMinutes <= comboMinutes)
                {
                    return priceList.ComboPrice.Value;
                }

                // Nếu chơi quá số giờ Combo -> cộng thêm tiền giờ vượt
                int extraMinutes = totalMinutes - comboMinutes;
                decimal extraAmount = Math.Round((decimal)extraMinutes / 60m * session.AppliedHourlyRate, 0);
                return priceList.ComboPrice.Value + extraAmount;
            }

            // Trường hợp tính tiền theo giờ thông thường
            return Math.Round((decimal)totalMinutes / 60m * session.AppliedHourlyRate, 0);
        }

        /// <summary>
        /// Tự động cập nhật hạng thẻ khách hàng theo tổng điểm tích lũy hiện có.
        /// </summary>
        public void UpdateMemberTier(Customer customer)
        {
            if (customer.RewardPoints >= 1000)
            {
                customer.MemberTier = "VIP";
            }
            else if (customer.RewardPoints >= 500)
            {
                customer.MemberTier = "Gold";
            }
            else if (customer.RewardPoints >= 200)
            {
                customer.MemberTier = "Silver";
            }
            else
            {
                customer.MemberTier = "Standard";
            }
        }
    }
}
