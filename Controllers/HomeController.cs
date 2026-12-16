using System.Diagnostics;
using costmaster.Models;
using costmaster.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace costmaster.Controllers;

public class HomeController(IDashboardService dashboard) : AppController
{
    public async Task<IActionResult> Index() => View(await dashboard.GetAsync());

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? code)
    {
        if (code.HasValue) Response.StatusCode = code.Value;
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            StatusCode = code,
        });
    }
}
