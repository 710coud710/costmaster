using System.Globalization;
using costmaster.Data;
using costmaster.Services;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IMaterialItemService, MaterialItemService>();
builder.Services.AddScoped<IStationService, StationService>();
builder.Services.AddScoped<IWoConfigService, WoConfigService>();
builder.Services.AddScoped<ICapacityImportService, CapacityImportService>();
builder.Services.AddScoped<IBomImportService, BomImportService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IBomService, BomService>();
builder.Services.AddScoped<IPriceProductService, PriceProductService>();
builder.Services.AddScoped<IHistoryService, HistoryService>();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ISystemConfigService, SystemConfigService>();

builder.Services.AddControllersWithViews(o =>
{
    // Thông báo lỗi kiểu số / binding bằng tiếng Việt (mặc định tiếng Anh):
    // dùng cho data-val-number phía client và lỗi binding phía server.
    var msg = o.ModelBindingMessageProvider;
    msg.SetValueMustBeANumberAccessor(field => $"{field} phải là số.");
    msg.SetAttemptedValueIsInvalidAccessor((value, field) => $"Giá trị '{value}' không hợp lệ cho {field}.");
    msg.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"Giá trị '{value}' không hợp lệ.");
    msg.SetValueMustNotBeNullAccessor(value => $"Giá trị '{value}' không hợp lệ.");
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");

// Số thập phân dùng dấu chấm (0.5, 17.2) cho cả binding form lẫn hiển thị.
var culture = new CultureInfo("en-US");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = [culture],
    SupportedUICultures = [culture],
    RequestCultureProviders = [],
});

app.UseStaticFiles();
app.UseRouting();

// Trang mặc định "/" = BOM. Dashboard (Home/Index) tạm ẩn, vẫn giữ code; mở trực tiếp /Home nếu cần.
app.MapControllerRoute(name: "default", pattern: "{controller=Bom}/{action=Index}/{id?}");

app.Run();
