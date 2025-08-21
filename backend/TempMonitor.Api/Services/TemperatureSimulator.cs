using TempMonitor.Api.Models;

namespace TempMonitor.Api.Services
{
    public class TemperatureSimulator : BackgroundService
    {
        private readonly TemperatureService _temperatureService;
        private readonly ILogger<TemperatureSimulator> _logger;
        private readonly Random _random = new();

        public TemperatureSimulator(
            TemperatureService temperatureService, 
            ILogger<TemperatureSimulator> logger)
        {
            _temperatureService = temperatureService;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Temperature Simulator started - Range: 10°C to 90°C");

            double baseTemperature = 50.0; // Center of range (10-90°C)
            double trend = 0.0; // Temperature trend

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Simulate realistic temperature patterns with wider range
                    var timeOfDay = DateTime.Now.Hour;
                    var dailyCycle = Math.Sin((timeOfDay - 6) * Math.PI / 12) * 15; // Daily temperature cycle (±15°C)

                    // Random fluctuations (±10°C)
                    var randomVariation = (_random.NextDouble() - 0.5) * 20;
                    
                    // Slow trend changes (±5°C over time)
                    trend += (_random.NextDouble() - 0.5) * 2;
                    trend = Math.Max(-10, Math.Min(10, trend)); // Limit trend to ±10°C

                    var temperature = baseTemperature + dailyCycle + randomVariation + trend;
                    
                    // Ensure temperature stays within 10-90°C range
                    temperature = Math.Max(10, Math.Min(90, temperature));
                    temperature = Math.Round(temperature, 1);

                    // Generate humidity (inverse relationship with temperature)
                    var humidity = Math.Round(90 - (temperature - 10) * 0.8 + (_random.NextDouble() - 0.5) * 20, 1);
                    humidity = Math.Max(20, Math.Min(80, humidity));

                    var reading = new TemperatureReading
                    {
                        Temperature = temperature,
                        Humidity = humidity,
                        Timestamp = DateTime.UtcNow,
                        SensorId = "THERMAL_SENSOR_01",
                        Location = "Data Center - Rack 7"
                    };

                    _temperatureService.AddReading(reading);

                    _logger.LogDebug($"Generated temperature reading: {temperature}°C, Humidity: {humidity}%");

                    // Generate reading every 2 seconds
                    await Task.Delay(2000, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in temperature simulation");
                    await Task.Delay(5000, stoppingToken); // Wait before retrying
                }
            }

            _logger.LogInformation("Temperature Simulator stopped");
        }
    }
}