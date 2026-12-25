using QES.Helpers;
using QES.Models;
using QES.Services;
using Microsoft.AspNetCore.Mvc;

namespace QES.Controllers;

/// Màn hình Products: item + công đoạn (wo_config) + vật tư (material_item) của item.
public class ItemsController(ItemService items) : AppController
{
    // ---------- Danh sách ----------

    public async Task<IActionResult> Index([FromQuery] QueryParams q)
    {
        var result = await items.GetListAsync(q);

        // Trang vượt quá số trang (vd. sau khi xóa dòng cuối) → về trang cuối.
        if (result.Items.Count == 0 && result.TotalCount > 0 && q.Page > result.TotalPages)
        {
            q.Page = result.TotalPages;
            result = await items.GetListAsync(q);
        }

        return View(new ItemIndexViewModel { Items = result.Items, State = ListState.From(q, result), Query = q });
    }

    // ---------- Chi tiết ----------

    public async Task<IActionResult> Details(int id)
    {
        try
        {
            return View(new ItemDetailsViewModel
            {
                Item = await items.GetByIdAsync(id),
                WoConfigs = await items.GetWoConfigsAsync(id),
                AvailableStations = await items.GetAvailableStationsAsync(id),
                Materials = await items.GetMaterialsAsync(id),
                NewWo = new() { ItemId = id },
                EditWo = new() { ItemId = id },
                NewMaterial = new() { ItemId = id },
                EditMaterial = new() { ItemId = id },
            });
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    // ---------- Sửa / Xóa item ----------

    public async Task<IActionResult> Edit(int id)
    {
        try
        {
            var item = await items.GetByIdAsync(id);
            return item.Calculated ? Locked(item) : View(ItemFormModel.From(item));
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ItemFormModel form)
    {
        form.Id = id;
        try
        {
            var item = await items.GetByIdAsync(id);
            if (item.Calculated) return Locked(item);
            form.Revision = item.Revision;
            if (!ModelState.IsValid) return View(form);

            var updated = await items.UpdateAsync(id, form);
            Success(L["Product.Updated", Fmt.ItemNo(updated.ItemNo, updated.Revision)]);
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (NotFoundException)
        {
            return NotFound();
        }
        catch (ConflictException ex)
        {
            ModelState.AddModelError(nameof(ItemFormModel.ItemNo), ex.Message);
            return View(form);
        }
    }

    /// <param name="returnUrl">Trang gửi yêu cầu (danh sách hoặc chi tiết), để quay lại.</param>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnUrl)
    {
        var itemGone = true; // đã xóa xong hoặc item không tồn tại
        try
        {
            var item = await items.GetByIdAsync(id);
            await items.DeleteAsync(id);
            Success(L["Product.Deleted", Fmt.ItemNo(item.ItemNo, item.Revision)]);
        }
        catch (NotFoundException ex)
        {
            Error(ex.Message);
        }
        catch (Exception ex) when (ex is ConflictException or BadRequestException)
        {
            Error(ex.Message);
            itemGone = false;
        }

        // Item không còn thì trang chi tiết của nó là 404 → về danh sách.
        var toDetails = returnUrl?.StartsWith(Url.Action(nameof(Details)) ?? "", StringComparison.OrdinalIgnoreCase) == true;
        return Url.IsLocalUrl(returnUrl) && !(itemGone && toDetails)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index));
    }

    // ---------- Công đoạn (wo_config) ----------

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddWoConfig([Bind(Prefix = nameof(ItemDetailsViewModel.NewWo))] WoConfigAddModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            var created = await items.CreateWoConfigAsync(form);
            return L["WoConfig.Created", created.StationCode ?? ""].Value;
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EditWoConfig([Bind(Prefix = nameof(ItemDetailsViewModel.EditWo))] WoConfigEditModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            // Chỉ sửa time; item và trạm giữ nguyên.
            var current = await items.GetWoConfigAsync(form.Id);
            EnsureBelongs(current.ItemId, form.ItemId);
            await items.UpdateWoConfigTimeAsync(form.Id, form.Time);
            return L["WoConfig.TimeUpdated", current.StationCode ?? ""].Value;
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteWoConfig(int id, int itemId)
        => RunAndBack(itemId, async () =>
        {
            var current = await items.GetWoConfigAsync(id);
            EnsureBelongs(current.ItemId, itemId);
            await items.DeleteWoConfigAsync(id);
            return L["WoConfig.Deleted", current.StationCode ?? ""].Value;
        });

    // ---------- Vật tư (material_item) ----------

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddMaterial([Bind(Prefix = nameof(ItemDetailsViewModel.NewMaterial))] MaterialFormModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            var created = await items.CreateMaterialAsync(form);
            return L["Material.Created", created.MaterialNo].Value;
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EditMaterial([Bind(Prefix = nameof(ItemDetailsViewModel.EditMaterial))] MaterialFormModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            var current = await items.GetMaterialAsync(form.Id);
            EnsureBelongs(current.ItemId, form.ItemId);
            var updated = await items.UpdateMaterialAsync(form);
            return L["Material.Updated", updated.MaterialNo].Value;
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteMaterial(int id, int itemId)
        => RunAndBack(itemId, async () =>
        {
            var current = await items.GetMaterialAsync(id);
            EnsureBelongs(current.ItemId, itemId);
            await items.DeleteMaterialAsync(id);
            return L["Material.Deleted", current.MaterialNo].Value;
        });

    // ---------- Helpers ----------

    /// 
    /// Thao tác nhanh trên trang chi tiết: kiểm tra ModelState, chạy action, báo Success / Error,
    /// rồi quay về đầu trang Details/{itemId} (không kèm #anchor để thấy được thông báo ở đầu trang).
    /// 
    private async Task<IActionResult> RunAndBack(int itemId, Func<Task<string>> action)
    {
        // Item đã bị xóa (vd. ở tab khác): về danh sách. Quay về Details sẽ thành trang 404
        // và thông báo TempData bị hiện lại ở trang kế tiếp.
        try
        {
            await items.GetByIdAsync(itemId);
        }
        catch (NotFoundException ex)
        {
            Error(ex.Message);
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            var messages = ModelState.Values.SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? L["Product.InvalidInput"].Value : e.ErrorMessage)
                .Distinct();
            Error(string.Join(" ", messages));
        }
        else
        {
            try
            {
                Success(await action());
            }
            catch (Exception ex) when (ex is NotFoundException or ConflictException or BadRequestException)
            {
                Error(ex.Message);
            }
        }
        return RedirectToAction(nameof(Details), new { id = itemId });
    }

    /// Item đã tính không sửa được → về trang chi tiết kèm thông báo.
    private IActionResult Locked(ItemDto item)
    {
        Error(L["Product.Locked", Fmt.ItemNo(item.ItemNo, item.Revision)]);
        return RedirectToAction(nameof(Details), new { id = item.Id });
    }

    /// Bản ghi con phải thuộc đúng item đang xem.
    private void EnsureBelongs(int actualItemId, int itemId)
    {
        if (actualItemId != itemId)
            throw new NotFoundException(L["Product.RecordNotOwned"]);
    }
}
