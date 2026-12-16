using costmaster.DTOs.Common;
using costmaster.DTOs.WoConfigs;
using costmaster.Exceptions;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Items;
using costmaster.ViewModels.Shared;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

/// <summary>Products (item) + công đoạn (wo_config) + vật tư (material_item) của item.</summary>
public class ItemsController(
    IItemService items,
    IWoConfigService woConfigs,
    IMaterialItemService materials) : AppController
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
                WoConfigs = await woConfigs.GetByItemAsync(id),
                AvailableStations = await woConfigs.GetAvailableStationsAsync(id),
                Materials = await materials.GetByItemAsync(id),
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

    // ---------- Thêm / Sửa / Xóa item ----------

    public IActionResult Create() => View(new ItemFormModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ItemFormModel form)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            var created = await items.CreateAsync(form.ToRequest());
            Success($"Đã thêm product '{created.ItemNo}'.");
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }
        catch (ConflictException ex)
        {
            ModelState.AddModelError(nameof(ItemFormModel.ItemNo), ex.Message);
            return View(form);
        }
    }

    public async Task<IActionResult> Edit(int id)
    {
        try
        {
            return View(ItemFormModel.From(await items.GetByIdAsync(id)));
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
        if (!ModelState.IsValid) return View(form);
        try
        {
            var updated = await items.UpdateAsync(id, form.ToRequest());
            Success($"Đã cập nhật product '{updated.ItemNo}'.");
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
            Success($"Đã xóa product '{item.ItemNo}'.");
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
            var created = await woConfigs.CreateAsync(new WoConfigRequest
            {
                ItemId = form.ItemId, StationId = form.StationId, Time = form.Time,
            });
            return $"Đã thêm công đoạn tại trạm '{created.StationCode}'.";
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EditWoConfig([Bind(Prefix = nameof(ItemDetailsViewModel.EditWo))] WoConfigEditModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            // Chỉ sửa time; item và trạm lấy từ bản ghi hiện có.
            var current = await woConfigs.GetByIdAsync(form.Id);
            EnsureBelongs(current.ItemId, form.ItemId);
            await woConfigs.UpdateAsync(form.Id, new WoConfigRequest
            {
                ItemId = current.ItemId, StationId = current.StationId, Time = form.Time,
            });
            return $"Đã cập nhật thời gian tại trạm '{current.StationCode}'.";
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteWoConfig(int id, int itemId)
        => RunAndBack(itemId, async () =>
        {
            var current = await woConfigs.GetByIdAsync(id);
            EnsureBelongs(current.ItemId, itemId);
            await woConfigs.DeleteAsync(id);
            return $"Đã xóa công đoạn tại trạm '{current.StationCode}'.";
        });

    // ---------- Vật tư (material_item) ----------

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddMaterial([Bind(Prefix = nameof(ItemDetailsViewModel.NewMaterial))] MaterialFormModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            var created = await materials.CreateAsync(form.ToRequest(form.ItemId));
            return $"Đã thêm vật tư '{created.MaterialNo}'.";
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> EditMaterial([Bind(Prefix = nameof(ItemDetailsViewModel.EditMaterial))] MaterialFormModel form)
        => RunAndBack(form.ItemId, async () =>
        {
            var current = await materials.GetByIdAsync(form.Id);
            EnsureBelongs(current.ItemId, form.ItemId);
            var updated = await materials.UpdateAsync(form.Id, form.ToRequest(current.ItemId));
            return $"Đã cập nhật vật tư '{updated.MaterialNo}'.";
        });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> DeleteMaterial(int id, int itemId)
        => RunAndBack(itemId, async () =>
        {
            var current = await materials.GetByIdAsync(id);
            EnsureBelongs(current.ItemId, itemId);
            await materials.DeleteAsync(id);
            return $"Đã xóa vật tư '{current.MaterialNo}'.";
        });

    // ---------- Helpers ----------

    /// <summary>
    /// Thao tác nhanh trên trang chi tiết: kiểm tra ModelState, chạy action, báo Success / Error,
    /// rồi quay về đầu trang Details/{itemId} (không kèm #anchor để thấy được thông báo ở đầu trang).
    /// </summary>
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
                .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Dữ liệu nhập không hợp lệ." : e.ErrorMessage)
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

    /// <summary>Bản ghi con phải thuộc đúng item đang xem.</summary>
    private static void EnsureBelongs(int actualItemId, int itemId)
    {
        if (actualItemId != itemId)
            throw new NotFoundException("Bản ghi không thuộc product này.");
    }
}
