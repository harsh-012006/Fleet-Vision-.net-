using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FleetVision.Core.DTOs;
using FleetVision.Infrastructure.Data;

namespace FleetVision.Web.Controllers.Api;

[ApiController]
[Authorize(Policy = "DriverOrAdmin")]
[Route("api/tracking")]
public class TrackingApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public TrackingApiController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("live")]
    public async Task<ActionResult<IEnumerable<VehicleTelemetryDto>>> GetLiveVehicles()
    {
        var vehicleQuery = _context.Vehicles
            .AsNoTracking()
            .Include(v => v.AssignedDrivers).ThenInclude(d => d.User)
            .Where(v => !v.IsDeleted);

        if (!User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            vehicleQuery = vehicleQuery.Where(v => v.AssignedDrivers.Any(d => d.UserId == userId));
        }

        var vehicles = await vehicleQuery.ToListAsync();
        var list = vehicles.Select(v => new VehicleTelemetryDto
        {
            VehicleId = v.Id,
            VehicleNumber = v.VehicleNumber,
            VehicleName = v.VehicleName,
            VehicleType = v.VehicleType,
            Latitude = v.LastLatitude ?? 30.9010m,
            Longitude = v.LastLongitude ?? 75.8573m,
            Speed = v.LastKnownSpeed ?? 0m,
            Heading = v.LastHeading ?? 0m,
            Altitude = 245m,
            Accuracy = 4.5m,
            IgnitionOn = v.Status != Core.Enums.VehicleStatus.Offline,
            Status = v.Status,
            CurrentFuelLevel = v.CurrentFuelLevel,
            FuelCapacity = v.FuelCapacity,
            DriverName = v.AssignedDrivers.FirstOrDefault()?.User?.FullName ?? "Unassigned",
            Timestamp = v.LastTelemetryAt ?? DateTime.UtcNow
        }).ToList();

        return Ok(list);
    }

    [HttpGet("vehicle/{id}")]
    public async Task<ActionResult<VehicleTelemetryDto>> GetVehicleLive(int id)
    {
        var vehicleQuery = _context.Vehicles
            .AsNoTracking()
            .Include(v => v.AssignedDrivers).ThenInclude(d => d.User)
            .Where(v => v.Id == id && !v.IsDeleted);

        if (!User.IsInRole("Admin"))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            vehicleQuery = vehicleQuery.Where(v => v.AssignedDrivers.Any(d => d.UserId == userId));
        }

        var v = await vehicleQuery.FirstOrDefaultAsync();

        if (v == null) return NotFound();

        return Ok(new VehicleTelemetryDto
        {
            VehicleId = v.Id,
            VehicleNumber = v.VehicleNumber,
            VehicleName = v.VehicleName,
            VehicleType = v.VehicleType,
            Latitude = v.LastLatitude ?? 30.9010m,
            Longitude = v.LastLongitude ?? 75.8573m,
            Speed = v.LastKnownSpeed ?? 0m,
            Heading = v.LastHeading ?? 0m,
            Altitude = 245m,
            Accuracy = 4.5m,
            IgnitionOn = v.Status != Core.Enums.VehicleStatus.Offline,
            Status = v.Status,
            CurrentFuelLevel = v.CurrentFuelLevel,
            FuelCapacity = v.FuelCapacity,
            DriverName = v.AssignedDrivers.FirstOrDefault()?.User?.FullName ?? "Unassigned",
            Timestamp = v.LastTelemetryAt ?? DateTime.UtcNow
        });
    }

    [HttpGet("history/{id}")]
    public async Task<ActionResult<IEnumerable<object>>> GetVehicleHistory(int id, [FromQuery] int limit = 100)
    {
        if (!await CanAccessVehicleAsync(id)) return NotFound();

        limit = Math.Clamp(limit, 1, 500);
        var history = await _context.VehicleLocations
            .AsNoTracking()
            .Where(l => l.VehicleId == id)
            .OrderByDescending(l => l.RecordedAt)
            .Take(limit)
            .OrderBy(l => l.RecordedAt)
            .Select(l => new
            {
                latitude = l.Latitude,
                longitude = l.Longitude,
                speed = l.Speed,
                heading = l.Heading,
                recordedAt = l.RecordedAt
            })
            .ToListAsync();

        return Ok(history);
    }

    private Task<bool> CanAccessVehicleAsync(int vehicleId)
    {
        if (User.IsInRole("Admin")) return Task.FromResult(true);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return _context.Drivers.AnyAsync(d => d.UserId == userId && d.AssignedVehicleId == vehicleId);
    }
}
