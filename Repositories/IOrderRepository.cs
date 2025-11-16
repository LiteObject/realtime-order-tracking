using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Repositories;

/// <summary>
/// Abstraction for accessing and mutating orders.
/// </summary>
public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(string orderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Order>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Order> CreateAsync(Order order, CancellationToken cancellationToken = default);
    Task<Order?> UpdateAsync(Order order, CancellationToken cancellationToken = default);
    Task RemoveAsync(string orderId, CancellationToken cancellationToken = default);
}
