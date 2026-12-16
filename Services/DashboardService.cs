using costmaster.Data;
using costmaster.Services.Interfaces;
using costmaster.ViewModels.Home;
using Microsoft.EntityFrameworkCore;

namespace costmaster.Services;

public class DashboardService(AppDbContext db) : IDashboardService
{
    public async Task<DashboardViewModel> GetAsync() => new()
    {
        ItemCount = await db.Items.CountAsync(),
        StationCount = await db.Stations.CountAsync(),
        ActiveStationCount = await db.Stations.CountAsync(s => s.IsActive),
        WoConfigCount = await db.WoConfigs.CountAsync(),
        MaterialItemCount = await db.MaterialItems.CountAsync(),
        ItemsWithoutWoConfig = await db.Items.CountAsync(i => !db.WoConfigs.Any(w => w.ItemId == i.Id)),
        ItemsWithoutMaterial = await db.Items.CountAsync(i => !db.MaterialItems.Any(m => m.ItemId == i.Id)),
    };
}
