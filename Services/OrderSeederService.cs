using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Services;

/// <summary>
/// Background worker that periodically creates random demo orders to showcase SSE updates.
/// </summary>
public sealed class OrderSeederService : BackgroundService
{
    private static readonly string[] Customers =
    {
        "Aria Summers",
        "Benjamin Lee",
        "Carmen Diaz",
        "Dev Patel",
        "Emilia Rossi",
        "Felix Nguyen",
        "Grace Kim"
    };

    private static readonly string[] Products =
    {
        "Wireless Headphones",
        "Smart Thermostat",
        "Gaming Keyboard",
        "Electric Scooter",
        "Fitness Tracker",
        "Coffee Grinder",
        "Portable Projector"
    };

    private readonly IOrderService _orderService;
    private readonly ILogger<OrderSeederService> _logger;

    public OrderSeederService(IOrderService orderService, ILogger<OrderSeederService> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Order seeder started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var delaySeconds = Random.Shared.Next(20, 31);
                _logger.LogDebug("Seeder sleeping for {DelaySeconds}s before creating demo orders.", delaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);

                var orderCount = Random.Shared.Next(1, 3);
                _logger.LogDebug("Seeder creating {OrderCount} demo orders after delay.", orderCount);
                for (var i = 0; i < orderCount; i++)
                {
                    var customer = Customers[Random.Shared.Next(Customers.Length)];
                    var product = Products[Random.Shared.Next(Products.Length)];
                    _logger.LogDebug("Seeder generating order {Index} of {Total}: {Customer} - {Product}.", i + 1, orderCount, customer, product);
                    await _orderService.CreateOrderAsync(customer, product, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("Order seeder cancellation requested; stopping loop.");
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Order seeder encountered an error.");
            }
        }

        _logger.LogInformation("Order seeder stopped.");
    }
}
