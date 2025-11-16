using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Services;

/// <summary>
/// Contract for manipulating and observing orders.
/// </summary>
public interface IOrderService
{
    /// <summary>
    /// Raised whenever an order is created or updated.
    /// </summary>
    event EventHandler<OrderEventArgs>? OrderStatusChanged;

    /// <summary>
    /// Retrieves all currently known orders.
    /// </summary>
    Task<IReadOnlyCollection<Order>> GetOrdersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new order and schedules automatic status progression.
    /// </summary>
    Task<Order> CreateOrderAsync(string customerName, string product, CancellationToken cancellationToken = default);

    /// <summary>
    /// Manually updates an order's status.
    /// </summary>
    Task<Order?> UpdateOrderStatusAsync(string orderId, OrderStatus nextStatus, CancellationToken cancellationToken = default);

    /// <summary>
    /// Provides a stream of order updates suitable for SSE.
    /// </summary>
    IAsyncEnumerable<Order> SubscribeAsync(CancellationToken cancellationToken);
}
