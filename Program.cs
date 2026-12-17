using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using costmaster.Data;
using costmaster.Localization;
using costmaster.Services;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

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

// Đa ngôn ngữ (vi / ja): bản dịch trong Resources/Lang/{vi,ja}.json, key tiếng Anh (Localization/JsonStringLocalizer).
// Đăng ký factory trước AddLocalization để thay bộ đọc .resx mặc định.
builder.Services.AddSingleton<IStringLocalizerFactory, JsonStringLocalizerFactory>();
builder.Services.AddLocalization();
// Razor mặc định đổi chữ ngoài Latin cơ bản (tiếng Việt có dấu, tiếng Nhật) thành &#x...;. Cho ra chữ thật,
// vẫn mã hóa < > & " ' như cũ.
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));

builder.Services.AddControllersWithViews()
    // [Display(Name = "Field.X")], ErrorMessage = "Validation.X" là key bản dịch.
    .AddDataAnnotationsLocalization(o => o.DataAnnotationLocalizerProvider = (_, f) => f.Create(typeof(SharedResource)));

// Thông báo lỗi kiểu số / binding theo ngôn ngữ đang chọn (mặc định tiếng Anh):
// dùng cho data-val-number phía client và lỗi binding phía server. Accessor chạy theo từng request.
builder.Services.AddOptions<MvcOptions>().Configure<IStringLocalizerFactory>((o, f) =>
{
    var L = f.Create(typeof(SharedResource));
    var msg = o.ModelBindingMessageProvider;
    msg.SetValueMustBeANumberAccessor(field => L["Validation.MustBeNumber", field]);
    msg.SetAttemptedValueIsInvalidAccessor((value, field) => L["Validation.InvalidValueFor", value, field]);
    msg.SetNonPropertyAttemptedValueIsInvalidAccessor(value => L["Validation.InvalidValue", value]);
    msg.SetValueMustNotBeNullAccessor(value => L["Validation.InvalidValue", value]);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");

// Culture (số, ngày) luôn en-US: số thập phân dùng dấu chấm (0.5, 17.2) cho cả binding form lẫn hiển thị.
// UICulture (ngôn ngữ giao diện) = vi / ja theo cookie do LanguageController ghi; chưa chọn → vi.
var culture = new CultureInfo("en-US");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture, new CultureInfo(AppLanguages.Default)),
    SupportedCultures = [culture],
    SupportedUICultures = AppLanguages.All.Select(l => new CultureInfo(l.Code)).ToList(),
    RequestCultureProviders = [new CookieRequestCultureProvider()],
});

app.UseStaticFiles();
app.UseRouting();

// Trang mặc định "/" = BOM. Dashboard (Home/Index) tạm ẩn, vẫn giữ code; mở trực tiếp /Home nếu cần.
app.MapControllerRoute(name: "default", pattern: "{controller=Bom}/{action=Index}/{id?}");

app.Run();
