using costmaster.ViewModels.Home;

namespace costmaster.Services.Interfaces;

public interface IDashboardService
{
    Task<DashboardViewModel> GetAsync();
}
