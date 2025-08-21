namespace TempMonitor.Api.Models
{
    public class TemperatureReading
    {
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public double Temperature { get; set; }
        public string SensorId { get; set; } = "SENSOR_001";
        public string Unit { get; set; } = "Celsius";
        public double Humidity { get; set; } = 45.0; // Optional additional sensor data
        public string Location { get; set; } = "Server Room";
    }

    public class TemperatureStats
    {
        public double AverageTemperature { get; set; }
        public double MinTemperature { get; set; }
        public double MaxTemperature { get; set; }
        public int ReadingCount { get; set; }
        public DateTime LastUpdated { get; set; }
    }
}