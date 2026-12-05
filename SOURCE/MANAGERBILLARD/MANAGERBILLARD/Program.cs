using MANAGERBILLARD.Data;
using MANAGERBILLARD.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Đăng ký MVC (Controller + View)
builder.Services.AddControllersWithViews();

// 2. Kết nối SQL Server qua AppDbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Đăng ký lớp xử lý nghiệp vụ tính tiền và báo cáo thống kê dùng chung
builder.Services.AddScoped<BillingService>();
builder.Services.AddScoped<ReportService>();

// 3. Cấu hình đăng nhập bằng Cookie cơ bản
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
    });

var app = builder.Build();

// 4. Bắt lỗi toàn cục về trang thông báo thân thiện
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}
app.UseStatusCodePagesWithReExecute("/Home/Error");

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// 5. Đường dẫn mặc định: /Home/Index
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
