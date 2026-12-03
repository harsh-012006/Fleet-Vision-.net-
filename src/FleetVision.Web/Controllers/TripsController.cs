using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FleetVision.Infrastructure.Data;

namespace FleetVision.Web.Controllers;

[Authorize(Policy = "DriverOrAdmin")]
public class TripsController : Controller
{
    private readonly ApplicationDbContext _context;

    public TripsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(int? vehicleId, int page = 1)
    {
        ViewData["Title"] = "Trip History & Diagnostics";
        ViewData["Subtitle"] = "Review completed journeys, mileage, speed, and fuel consumption";

        var query = _context.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)!.ThenInclude(d => d!.User)
            .AsQueryable();

        if (!User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            query = query.Where(t => t.Driver != null && t.Driver.UserId == userId);
        }

        if (vehicleId.HasValue)
        {
            query = query.Where(t => t.VehicleId == vehicleId.Value);
            ViewBag.CurrentVehicleId = vehicleId;
        }

        int pageSize = 15;
        var total = await query.CountAsync();
        var trips = await query
            .OrderByDescending(t => t.StartedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        var vehicles = _context.Vehicles.Where(v => !v.IsDeleted);
        if (!User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            vehicles = vehicles.Where(v => v.AssignedDrivers.Any(d => d.UserId == userId));
        }
        ViewBag.Vehicles = await vehicles.ToListAsync();

        return View(trips);
    }

    public async Task<IActionResult> Playback(long id)
    {
        var isAdmin = User.IsInRole("Admin");
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var tripQuery = _context.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
            .Include(t => t.Driver)!.ThenInclude(d => d!.User)
            .Where(t => t.Id == id);
        if (!isAdmin)
        {
            tripQuery = tripQuery.Where(t => t.Driver != null && t.Driver.UserId == userId);
        }
        var trip = await tripQuery.FirstOrDefaultAsync();

        if (trip == null) return NotFound();

        ViewData["Title"] = $"Trip Replay #{trip.Id} – {trip.Vehicle?.VehicleNumber}";
        ViewData["Subtitle"] = $"Interactive historical journey playback and speed diagnostics";

        // Fetch location breadcrumb trail for this trip's duration
        var endTime = trip.EndedAt ?? DateTime.UtcNow;
        var locations = await _context.VehicleLocations
            .AsNoTracking()
            .Where(l => l.VehicleId == trip.VehicleId &&
                        l.RecordedAt >= trip.StartedAt &&
                        l.RecordedAt <= endTime)
            .OrderBy(l => l.RecordedAt)
            .ToListAsync();

        // If no telemetry records in range, fallback to vehicle's latest records
        if (!locations.Any())
        {
            locations = await _context.VehicleLocations
                .AsNoTracking()
                .Where(l => l.VehicleId == trip.VehicleId)
                .OrderBy(l => l.RecordedAt)
                .Take(50)
                .ToListAsync();
        }

        ViewBag.Trip = trip;
        return View(locations);
    }
}
