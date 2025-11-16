using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using RealtimeOrderTracking.Middleware;
using RealtimeOrderTracking.Repositories;
using RealtimeOrderTracking.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

builder.Services.AddSingleton<IOrderRepository, InMemoryOrderRepository>();
builder.Services.AddSingleton<IOrderService, OrderService>();
builder.Services.AddHostedService<OrderSeederService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseGlobalProblemHandler();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("Frontend");
app.MapControllers();

// SSE endpoint streams order updates to connected browsers without polling.
app.MapGet("/api/orders/stream", async (
    HttpContext context,
    IOrderService orderService,
    ILoggerFactory loggerFactory) =>
{
    var logger = loggerFactory.CreateLogger("OrderStream");
    context.Response.Headers.CacheControl = "no-cache";
    context.Response.Headers.Connection = "keep-alive";
    context.Response.Headers.ContentType = "text/event-stream";
    context.Response.Headers["X-Accel-Buffering"] = "no";

    await context.Response.Body.FlushAsync(context.RequestAborted);

    var serializerOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };
    serializerOptions.Converters.Add(new JsonStringEnumConverter());

    async Task SendHeartbeatAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(15), cancellationToken);
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                await context.Response.WriteAsync(":heartbeat\n\n", cancellationToken);
                await context.Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the client disconnects.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Heartbeat task failed.");
        }
    }

    var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
    var heartbeatTask = SendHeartbeatAsync(heartbeatCts.Token);

    try
    {
        // Prime the connection with the most recent snapshot so clients render immediately.
        var initialOrders = await orderService.GetOrdersAsync(context.RequestAborted);
        foreach (var order in initialOrders)
        {
            var json = JsonSerializer.Serialize(order, serializerOptions);
            await context.Response.WriteAsync($"data: {json}\n\n", context.RequestAborted);
        }

        await context.Response.Body.FlushAsync(context.RequestAborted);

        // Stream incremental updates as they happen. A flush after every event minimizes latency.
        await foreach (var update in orderService.SubscribeAsync(context.RequestAborted))
        {
            var json = JsonSerializer.Serialize(update, serializerOptions);
            await context.Response.WriteAsync($"data: {json}\n\n", context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
        }
    }
    catch (OperationCanceledException)
    {
        logger.LogInformation("SSE client disconnected.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error streaming order updates.");
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    }
    finally
    {
        heartbeatCts.Cancel();
        try
        {
            await heartbeatTask;
        }
        catch (OperationCanceledException)
        {
            // Connection closed, heartbeat loop already stopped.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Heartbeat loop terminated unexpectedly.");
        }
    }
});

app.MapFallbackToFile("index.html");

app.Run();
