namespace costmaster.ViewModels.Home;

public class DashboardViewModel
{
    public int ItemCount { get; set; }
    public int StationCount { get; set; }
    public int ActiveStationCount { get; set; }
    public int WoConfigCount { get; set; }
    public int MaterialItemCount { get; set; }
    /// <summary>Số item chưa có công đoạn nào.</summary>
    public int ItemsWithoutWoConfig { get; set; }
    /// <summary>Số item chưa có vật tư nào.</summary>
    public int ItemsWithoutMaterial { get; set; }
}
