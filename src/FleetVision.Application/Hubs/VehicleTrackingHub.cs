using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using FleetVision.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace FleetVision.Application.Hubs;

[Authorize]
public class VehicleTrackingHub : Hub
{
    private readonly ILogger<VehicleTrackingHub> _logger;
    private readonly IApplicationDbContext _context;

    public VehicleTrackingHub(ILogger<VehicleTrackingHub> logger, IApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Admin") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
        }
        else
        {
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(userId))
            {
                var vehicleIds = await _context.Drivers
                    .Where(driver => driver.UserId == userId && driver.AssignedVehicleId.HasValue)
                    .Select(driver => driver.AssignedVehicleId!.Value)
                    .ToListAsync();

                foreach (var vehicleId in vehicleIds)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, $"Vehicle_{vehicleId}");
                }
            }
        }

        _logger.LogInformation("SignalR Client connected: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation("SignalR Client disconnected: {ConnectionId}", Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinVehicleGroup(string vehicleId)
    {
        if (!int.TryParse(vehicleId, out var parsedVehicleId))
        {
            throw new HubException("Invalid vehicle id.");
        }

        if (Context.User?.IsInRole("Admin") != true)
        {
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            var assigned = await _context.Drivers.AnyAsync(driver =>
                driver.UserId == userId && driver.AssignedVehicleId == parsedVehicleId);
            if (!assigned)
            {
                throw new HubException("You are not assigned to this vehicle.");
            }
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"Vehicle_{vehicleId}");
    }

    public async Task LeaveVehicleGroup(string vehicleId)
    {
        if (!int.TryParse(vehicleId, out var parsedVehicleId))
        {
            throw new HubException("Invalid vehicle id.");
        }

        if (Context.User?.IsInRole("Admin") != true)
        {
            var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
            var assigned = await _context.Drivers.AnyAsync(driver =>
                driver.UserId == userId && driver.AssignedVehicleId == parsedVehicleId);
            if (!assigned)
            {
                throw new HubException("You are not assigned to this vehicle.");
            }
        }

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Vehicle_{vehicleId}");
    }
}
