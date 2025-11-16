using System.Diagnostics.CodeAnalysis;
using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Services;

/// <summary>
/// Event payload published whenever an order changes.
/// </summary>
public sealed class OrderEventArgs : EventArgs
{
    public OrderEventArgs(Order order, bool isNew)
    {
        Order = order;
        IsNewOrder = isNew;
    }

    /// <summary>
    /// Snapshot of the order after the change occurred.
    /// </summary>
    public Order Order { get; }

    /// <summary>
    /// Indicates whether this update represents a newly created order.
    /// </summary>
    public bool IsNewOrder { get; }

    /// <summary>
    /// Attempts to get the order id associated with the event.
    /// </summary>
    public bool TryGetOrderId([NotNullWhen(true)] out string? orderId)
    {
        orderId = Order?.OrderId;
        return orderId is not null;
    }
}
