using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Models.Dtos;

/// <summary>
/// API contract for exposing order data.
/// </summary>
public sealed class OrderDto
{
    public required string OrderId { get; init; }
    public required string CustomerName { get; init; }
    public required string Product { get; init; }
    public required OrderStatus Status { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }
}

public static class OrderMappingExtensions
{
    public static OrderDto ToDto(this Order order) => new()
    {
        OrderId = order.OrderId,
        CustomerName = order.CustomerName,
        Product = order.Product,
        Status = order.Status,
        CreatedAt = order.CreatedAt,
        UpdatedAt = order.UpdatedAt
    };
}
