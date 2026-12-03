using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using FleetVision.Application.Hubs;
using FleetVision.Application.Interfaces;
using FleetVision.Core.DTOs;

namespace FleetVision.Web.Controllers.Api;

[ApiController]
[Authorize(Policy = "AdminOnly")]
[Route("api/simulator")]
public class SimulatorApiController : ControllerBase
{
    private readonly IGpsSimulationManager _simulationManager;
    private readonly IHubContext<VehicleTrackingHub> _hubContext;
    private readonly ITelemetryProcessingService _telemetryService;

    public SimulatorApiController(
        IGpsSimulationManager simulationManager,
        IHubContext<VehicleTrackingHub> hubContext,
        ITelemetryProcessingService telemetryService)
    {
        _simulationManager = simulationManager;
        _hubContext = hubContext;
        _telemetryService = telemetryService;
    }

    [HttpGet("status")]
    public async Task<ActionResult<SimulatorStatusDto>> GetStatus()
    {
        var status = await _simulationManager.GetStatusAsync();
        return Ok(status);
    }

    [HttpPost("start/{vehicleId}")]
    public async Task<IActionResult> StartVehicle(int vehicleId)
    {
        var success = await _simulationManager.StartVehicleSimulationAsync(vehicleId);
        if (!success) return NotFound(new { message = $"Vehicle {vehicleId} simulator configuration not found." });

        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { vehicleId, isRunning = true });
        return Ok(new { success = true, message = $"Vehicle {vehicleId} simulation started." });
    }

    [HttpPost("pause/{vehicleId}")]
    public async Task<IActionResult> PauseVehicle(int vehicleId)
    {
        var success = await _simulationManager.PauseVehicleSimulationAsync(vehicleId);
        if (!success) return NotFound();

        var state = (await _simulationManager.GetStatusAsync()).Vehicles.First(v => v.VehicleId == vehicleId);
        await PublishStationaryTelemetryAsync(state);
        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { vehicleId, isRunning = false });
        return Ok(new { success = true, message = $"Vehicle {vehicleId} simulation paused." });
    }

    [HttpPost("resume/{vehicleId}")]
    public async Task<IActionResult> ResumeVehicle(int vehicleId)
    {
        var success = await _simulationManager.ResumeVehicleSimulationAsync(vehicleId);
        if (!success) return NotFound();

        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { vehicleId, isRunning = true });
        return Ok(new { success = true, message = $"Vehicle {vehicleId} simulation resumed." });
    }

    [HttpPost("stop/{vehicleId}")]
    public async Task<IActionResult> StopVehicle(int vehicleId)
    {
        var success = await _simulationManager.StopVehicleSimulationAsync(vehicleId);
        if (!success) return NotFound();

        var state = (await _simulationManager.GetStatusAsync()).Vehicles.First(v => v.VehicleId == vehicleId);
        await PublishStationaryTelemetryAsync(state);
        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { vehicleId, isRunning = false, stopped = true });
        return Ok(new { success = true, message = $"Vehicle {vehicleId} simulation stopped." });
    }

    [HttpPost("start-all")]
    public async Task<IActionResult> StartAll()
    {
        await _simulationManager.StartAllAsync();
        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { allRunning = true });
        return Ok(new { success = true, message = "All vehicle simulations started." });
    }

    [HttpPost("stop-all")]
    public async Task<IActionResult> StopAll()
    {
        await _simulationManager.StopAllAsync();
        var status = await _simulationManager.GetStatusAsync();
        foreach (var vehicle in status.Vehicles)
        {
            await PublishStationaryTelemetryAsync(vehicle);
        }
        await _hubContext.Clients.Group("Admins").SendAsync("SimulatorStatusChanged", new { allRunning = false });
        return Ok(new { success = true, message = "All vehicle simulations stopped." });
    }

    [HttpPut("configure")]
    public async Task<IActionResult> Configure([FromBody] SimulatorControlDto control)
    {
        if (control.SpeedMultiplier.HasValue)
        {
            await _simulationManager.SetSpeedMultiplierAsync(control.VehicleId, control.SpeedMultiplier.Value);
        }

        return Ok(new { success = true, message = "Simulation configured." });
    }

    private async Task PublishStationaryTelemetryAsync(VehicleSimulatorStateDto vehicle)
    {
        var result = await _telemetryService.ProcessTelemetryAsync(new IngestTelemetryDto
        {
            VehicleNumber = vehicle.VehicleNumber,
            Latitude = vehicle.Latitude,
            Longitude = vehicle.Longitude,
            Speed = 0m,
            IgnitionOn = true,
            Timestamp = DateTime.UtcNow
        });

        if (result == null)
        {
            throw new InvalidOperationException($"Could not update live tracking status for vehicle {vehicle.VehicleId}.");
        }
    }
}
