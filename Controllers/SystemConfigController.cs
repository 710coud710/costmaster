using costmaster.Services.Interfaces;
using costmaster.ViewModels.SystemConfig;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Trang Cấu hình: giá nhân công, tỉ giá USD, % cộng thêm khi quy đổi USD (bảng system_config).</summary>
public class SystemConfigController(ISystemConfigService configs) : AppController
{
    // GET /SystemConfig
    public async Task<IActionResult> Index()
    {
        var current = (await configs.LoadAsync()).Current;
        return View(new SystemConfigIndexViewModel
        {
            Form = SystemConfigFormViewModel.From(current),
            Changes = await configs.GetChangesAsync(),
        });
    }

    // POST /SystemConfig — chỉ thêm dòng cho giá trị có thay đổi; áp dụng cho các lần Tính sau.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(SystemConfigIndexViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.Changes = await configs.GetChangesAsync();
            return View(vm);
        }

        var changed = await configs.UpdateAsync(vm.Form.ToConfig());
        if (changed > 0) Success($"Đã cập nhật {changed} giá trị, áp dụng cho các lần Tính từ bây giờ.");
        else Info("Không có thay đổi.");
        // Post / Redirect / Get: F5 không gửi lại form.
        return RedirectToAction(nameof(Index));
    }
}
