using System.Collections.Concurrent;
using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Repositories;

/// <summary>
/// Thread-safe in-memory repository appropriate for demos/tests.
/// </summary>
public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<string, Order> _orders = new(StringComparer.OrdinalIgnoreCase);

    public Task<Order?> GetByIdAsync(string orderId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _orders.TryGetValue(orderId, out var order);
        return Task.FromResult(order?.Clone());
    }

    public Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = _orders.Values
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => o.Clone())
            .ToArray();
        return Task.FromResult<IReadOnlyCollection<Order>>(snapshot);
    }

    public Task<Order> CreateAsync(Order order, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _orders[order.OrderId] = order.Clone();
        return Task.FromResult(order.Clone());
    }

    public Task<Order?> UpdateAsync(Order order, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_orders.ContainsKey(order.OrderId))
        {
            return Task.FromResult<Order?>(null);
        }

        _orders[order.OrderId] = order.Clone();
        return Task.FromResult<Order?>(order.Clone());
    }

    public Task RemoveAsync(string orderId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _orders.TryRemove(orderId, out _);
        return Task.CompletedTask;
    }
}
