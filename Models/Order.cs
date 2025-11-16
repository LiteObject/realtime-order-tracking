namespace RealtimeOrderTracking.Models;

/// <summary>
/// Represents a customer order that moves through a simulated fulfillment lifecycle.
/// </summary>
public sealed class Order
{
    /// <summary>
    /// Unique identifier for the order.
    /// </summary>
    public required string OrderId { get; init; }

    /// <summary>
    /// Name of the customer placing the order.
    /// </summary>
    public required string CustomerName { get; set; }

    /// <summary>
    /// Product being purchased.
    /// </summary>
    public required string Product { get; set; }

    /// <summary>
    /// Current processing status.
    /// </summary>
    public OrderStatus Status { get; set; }

    /// <summary>
    /// Creation timestamp (UTC).
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Last update timestamp (UTC).
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Create a copy of the order to avoid leaking mutable references to clients.
    /// </summary>
    public Order Clone() => new()
    {
        OrderId = OrderId,
        CustomerName = CustomerName,
        Product = Product,
        Status = Status,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };
}

/// <summary>
/// Valid states for an order within the demo.
/// </summary>
public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    Shipped = 2,
    Delivered = 3
}
