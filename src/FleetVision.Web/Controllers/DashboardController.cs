using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FleetVision.Application.Interfaces;
using FleetVision.Core.Entities;
using FleetVision.Infrastructure.Data;

namespace FleetVision.Web.Controllers;

[Authorize(Policy = "DriverOrAdmin")]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly ITelemetryProcessingService _telemetryService;

    public DashboardController(
        ApplicationDbContext context,
        ITelemetryProcessingService telemetryService)
    {
        _context = context;
        _telemetryService = telemetryService;
    }

    public async Task<IActionResult> Index()
    {
        if (!User.IsInRole("Admin"))
        {
            return RedirectToAction("Index", "Tracking");
        }

        ViewData["Title"] = "Fleet Command Dashboard";
        ViewData["Subtitle"] = "Real-time telemetry, vehicle status, and fleet KPIs";

        var stats = await _telemetryService.GetFleetStatsAsync();
        ViewBag.Stats = stats;

        // Recent alerts
        var recentAlerts = await _context.Alerts
            .AsNoTracking()
            .Include(a => a.Vehicle)
            .OrderByDescending(a => a.CreatedAt)
            .Take(5)
            .ToListAsync();
        ViewBag.RecentAlerts = recentAlerts;

        // Recent trips
        var recentTrips = await _context.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)!.ThenInclude(d => d!.User)
            .OrderByDescending(t => t.StartedAt)
            .Take(5)
            .ToListAsync();
        ViewBag.RecentTrips = recentTrips;

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = "AdminOnly")]
    public IActionResult Error()
    {
        return View();
    }
}
