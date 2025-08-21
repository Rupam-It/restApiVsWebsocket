using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TempMonitor.Api.Models;

namespace TempMonitor.Api.Services
{
    public class TemperatureService
    {
        private readonly ConcurrentQueue<TemperatureReading> _readings = new();
        private readonly List<WebSocket> _connectedClients = new();
        private readonly object _lockObject = new();
        private TemperatureReading? _latestReading;
        private const int MaxReadings = 100;

        public event Action<TemperatureReading>? NewReadingReceived;

        public void AddReading(TemperatureReading reading)
        {
            lock (_lockObject)
            {
                _readings.Enqueue(reading);
                _latestReading = reading;

                // Keep only recent readings
                while (_readings.Count > MaxReadings)
                {
                    _readings.TryDequeue(out _);
                }
            }

            // Notify subscribers
            NewReadingReceived?.Invoke(reading);

            // Notify WebSocket clients
            _ = Task.Run(() => NotifyWebSocketClients(reading));
        }

        public TemperatureReading? GetLatestReading()
        {
            return _latestReading;
        }

        public IEnumerable<TemperatureReading> GetRecentReadings(int count = 50)
        {
            return _readings.TakeLast(count).ToArray();
        }

        public TemperatureStats GetStatistics()
        {
            var readings = _readings.ToArray();
            if (!readings.Any())
            {
                return new TemperatureStats();
            }

            var temperatures = readings.Select(r => r.Temperature).ToArray();
            
            return new TemperatureStats
            {
                AverageTemperature = Math.Round(temperatures.Average(), 2),
                MinTemperature = temperatures.Min(),
                MaxTemperature = temperatures.Max(),
                ReadingCount = readings.Length,
                LastUpdated = readings.Last().Timestamp
            };
        }

        public void AddWebSocketClient(WebSocket socket)
        {
            lock (_lockObject)
            {
                _connectedClients.Add(socket);
            }
        }

        public void RemoveWebSocketClient(WebSocket socket)
        {
            lock (_lockObject)
            {
                _connectedClients.Remove(socket);
            }
        }

        public int GetConnectedClientsCount()
        {
            lock (_lockObject)
            {
                return _connectedClients.Count(ws => ws.State == WebSocketState.Open);
            }
        }

        private async Task NotifyWebSocketClients(TemperatureReading reading)
        {
            var message = JsonSerializer.Serialize(reading, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            var buffer = Encoding.UTF8.GetBytes(message);

            List<WebSocket> clientsToRemove = new();

            lock (_lockObject)
            {
                foreach (var client in _connectedClients.ToList())
                {
                    try
                    {
                        if (client.State == WebSocketState.Open)
                        {
                            _ = client.SendAsync(
                                new ArraySegment<byte>(buffer),
                                WebSocketMessageType.Text,
                                true,
                                CancellationToken.None);
                        }
                        else
                        {
                            clientsToRemove.Add(client);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error sending to WebSocket client: {ex.Message}");
                        clientsToRemove.Add(client);
                    }
                }

                // Clean up disconnected clients
                foreach (var client in clientsToRemove)
                {
                    _connectedClients.Remove(client);
                }
            }
        }
    }
}