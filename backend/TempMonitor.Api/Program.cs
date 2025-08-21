using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TempMonitor.Api.Models;
using TempMonitor.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS configuration
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:3000", "http://localhost:8080", "http://127.0.0.1:5500")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Register custom services
builder.Services.AddSingleton<TemperatureService>();
builder.Services.AddHostedService<TemperatureSimulator>();

// Logging configuration
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseWebSockets();
app.UseRouting();
app.MapControllers();

// WebSocket endpoint
app.Map("/ws", async (HttpContext context, TemperatureService tempService, ILogger<Program> logger) =>
{
    if (context.WebSockets.IsWebSocketRequest)
    {
        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        logger.LogInformation("New WebSocket connection established");
        await HandleWebSocketConnection(webSocket, tempService, logger);
    }
    else
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("WebSocket connections only");
    }
});

// Health check endpoint
app.MapGet("/health", (TemperatureService tempService) =>
{
    return Results.Ok(new
    {
        Status = "Healthy",
        Timestamp = DateTime.UtcNow,
        ConnectedClients = tempService.GetConnectedClientsCount()
    });
});

// Start the application
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("Temperature Monitoring API starting...");

app.Run();

// WebSocket connection handler
static async Task HandleWebSocketConnection(
    WebSocket webSocket, 
    TemperatureService tempService, 
    ILogger logger)
{
    tempService.AddWebSocketClient(webSocket);
    var clientId = Guid.NewGuid().ToString()[..8];
    logger.LogInformation($"WebSocket client {clientId} connected");

    try
    {
        // Send initial data
        var recentReadings = tempService.GetRecentReadings(10);
        if (recentReadings.Any())
        {
            var initialData = JsonSerializer.Serialize(recentReadings, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            var initialBuffer = Encoding.UTF8.GetBytes(initialData);
            
            await webSocket.SendAsync(
                new ArraySegment<byte>(initialBuffer),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);
        }

        var buffer = new byte[1024 * 4];
        
        while (webSocket.State == WebSocketState.Open)
        {
            var result = await webSocket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                logger.LogInformation($"WebSocket client {clientId} requested close");
                break;
            }

            // Handle ping/pong for connection keep-alive
            if (result.MessageType == WebSocketMessageType.Text)
            {
                var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                if (message == "ping")
                {
                    var pongBuffer = Encoding.UTF8.GetBytes("pong");
                    await webSocket.SendAsync(
                        new ArraySegment<byte>(pongBuffer),
                        WebSocketMessageType.Text,
                        true,
                        CancellationToken.None);
                }
            }
        }
    }
    catch (WebSocketException ex)
    {
        logger.LogWarning($"WebSocket client {clientId} disconnected: {ex.Message}");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, $"Error handling WebSocket client {clientId}");
    }
    finally
    {
        tempService.RemoveWebSocketClient(webSocket);
        logger.LogInformation($"WebSocket client {clientId} disconnected");
    }
}