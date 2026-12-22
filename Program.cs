using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using costmaster.Data;
using costmaster.Helpers;
using costmaster.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Mỗi màn hình một service (class cụ thể, không interface); hàm dùng chung thì service gọi sang service khác.
builder.Services.AddScoped<BomService>();
builder.Services.AddScoped<HistoryService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<ItemService>();
builder.Services.AddScoped<PriceProductService>();
builder.Services.AddScoped<StationService>();
builder.Services.AddScoped<SystemConfigService>();

// Đa ngôn ngữ (vi / ja): bản dịch trong Resources/Lang/{vi,ja}.json, key tiếng Anh (Helpers/Localization.cs).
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
// UICulture (ngôn ngữ giao diện) = vi / ja theo cookie do HomeController.SetLanguage ghi; chưa chọn → vi.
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

// Trang mặc định "/" = BOM.
app.MapControllerRoute(name: "default", pattern: "{controller=Bom}/{action=Index}/{id?}");

app.Run();
