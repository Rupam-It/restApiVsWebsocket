using Microsoft.AspNetCore.Mvc;
using TempMonitor.Api.Models;
using TempMonitor.Api.Services;

namespace TempMonitor.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TemperatureController : ControllerBase
    {
        private readonly TemperatureService _temperatureService;
        private readonly ILogger<TemperatureController> _logger;

        public TemperatureController(
            TemperatureService temperatureService,
            ILogger<TemperatureController> logger)
        {
            _temperatureService = temperatureService;
            _logger = logger;
        }

        /// <summary>
        /// Get the latest temperature reading
        /// </summary>
        [HttpGet("latest")]
        public ActionResult<TemperatureReading> GetLatest()
        {
            var reading = _temperatureService.GetLatestReading();
            if (reading == null)
            {
                return NotFound(new { message = "No temperature readings available" });
            }

            _logger.LogInformation($"Latest temperature requested: {reading.Temperature}°C");
            return Ok(reading);
        }

        /// <summary>
        /// Get recent temperature readings
        /// </summary>
        [HttpGet("recent")]
        public ActionResult<IEnumerable<TemperatureReading>> GetRecent([FromQuery] int count = 50)
        {
            if (count <= 0 || count > 100)
            {
                return BadRequest(new { message = "Count must be between 1 and 100" });
            }

            var readings = _temperatureService.GetRecentReadings(count);
            _logger.LogInformation($"Recent temperature readings requested: {readings.Count()} items");
            
            return Ok(readings);
        }

        /// <summary>
        /// Get temperature statistics
        /// </summary>
        [HttpGet("stats")]
        public ActionResult<TemperatureStats> GetStatistics()
        {
            var stats = _temperatureService.GetStatistics();
            _logger.LogInformation("Temperature statistics requested");
            
            return Ok(stats);
        }

        /// <summary>
        /// Get system health information
        /// </summary>
        [HttpGet("health")]
        public ActionResult GetHealth()
        {
            var connectedClients = _temperatureService.GetConnectedClientsCount();
            var latestReading = _temperatureService.GetLatestReading();
            
            var health = new
            {
                Status = "Healthy",
                Timestamp = DateTime.UtcNow,
                ConnectedWebSocketClients = connectedClients,
                LastReadingAge = latestReading != null 
                    ? DateTime.UtcNow - latestReading.Timestamp 
                    : TimeSpan.Zero,
                IsReceivingData = latestReading != null && 
                    (DateTime.UtcNow - latestReading.Timestamp) < TimeSpan.FromMinutes(1)
            };

            return Ok(health);
        }

        /// <summary>
        /// Add a manual temperature reading (for testing)
        /// </summary>
        [HttpPost("reading")]
        public ActionResult<TemperatureReading> AddReading([FromBody] TemperatureReading reading)
        {
            if (reading == null)
            {
                return BadRequest(new { message = "Invalid temperature reading" });
            }

            // Set timestamp to current time
            reading.Timestamp = DateTime.UtcNow;
            
            _temperatureService.AddReading(reading);
            _logger.LogInformation($"Manual temperature reading added: {reading.Temperature}°C");

            return CreatedAtAction(nameof(GetLatest), reading);
        }
    }
}