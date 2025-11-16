using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using System.Threading.Tasks;
using RealtimeOrderTracking.Models;
using RealtimeOrderTracking.Repositories;

namespace RealtimeOrderTracking.Services;

/// <summary>
/// In-memory order management service that pushes updates to subscribers and simulates fulfillment progression.
/// </summary>
public sealed class OrderService : IOrderService, IDisposable
{
    private readonly ConcurrentDictionary<Guid, Channel<Order>> _subscriberChannels = new();
    private readonly ILogger<OrderService> _logger;
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly IOrderRepository _orderRepository;

    public OrderService(IOrderRepository orderRepository, ILogger<OrderService> logger)
    {
        _orderRepository = orderRepository;
        _logger = logger;
    }

    public event EventHandler<OrderEventArgs>? OrderStatusChanged;

    public async Task<IReadOnlyCollection<Order>> GetOrdersAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();

        var snapshot = await _orderRepository.GetAllAsync(cancellationToken);

        _logger.LogDebug("Returning {OrderCount} orders to caller.", snapshot.Count);
        return snapshot;
    }

    public async Task<Order> CreateOrderAsync(string customerName, string product, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();

        var now = DateTime.UtcNow;
        var order = new Order
        {
            OrderId = Guid.NewGuid().ToString("N"),
            CustomerName = customerName,
            Product = product,
            Status = OrderStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        var persisted = await _orderRepository.CreateAsync(order, cancellationToken);

        _logger.LogInformation("Order {OrderId} created for {CustomerName} ({Product}).", persisted.OrderId, persisted.CustomerName, persisted.Product);
        PublishUpdate(persisted.Clone(), isNew: true);

        var lifecycleTask = ProgressOrderLifecycleAsync(persisted.OrderId, _shutdownCts.Token);
        _ = lifecycleTask.ContinueWith(t =>
        {
            if (t.IsFaulted && t.Exception is not null)
            {
                _logger.LogError(t.Exception, "Order lifecycle task faulted for {OrderId}.", persisted.OrderId);
            }
            else if (t.IsCanceled)
            {
                _logger.LogDebug("Order lifecycle task was canceled for {OrderId}.", persisted.OrderId);
            }
        }, TaskScheduler.Default);

        return persisted;
    }

    public async Task<Order?> UpdateOrderStatusAsync(string orderId, OrderStatus nextStatus, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
        {
            _logger.LogWarning("Attempted to update missing order {OrderId}.", orderId);
            return null;
        }

        if ((int)nextStatus < (int)order.Status)
        {
            _logger.LogWarning("Attempted to regress order {OrderId} from {CurrentStatus} to {TargetStatus}.", orderId, order.Status, nextStatus);
            return order.Clone();
        }

        bool statusChanged = order.Status != nextStatus;
        if (statusChanged)
        {
            order.Status = nextStatus;
            order.UpdatedAt = DateTime.UtcNow;
            await _orderRepository.UpdateAsync(order, cancellationToken);
            _logger.LogInformation("Order {OrderId} manually moved to {Status}.", order.OrderId, order.Status);
            PublishUpdate(order.Clone(), isNew: false);
        }
        else
        {
            _logger.LogDebug("Order {OrderId} status unchanged at {Status}.", order.OrderId, order.Status);
        }

        return order.Clone();
    }

    public async IAsyncEnumerable<Order> SubscribeAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<Order>(new UnboundedChannelOptions
        {
            AllowSynchronousContinuations = false,
            SingleReader = true,
            SingleWriter = false
        });

        var subscriptionId = Guid.NewGuid();
        _subscriberChannels[subscriptionId] = channel;
        _logger.LogInformation("Subscriber {SubscriptionId} connected to order stream.", subscriptionId);

        try
        {
            while (await channel.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var update))
                {
                    yield return update;
                }
            }
        }
        finally
        {
            _subscriberChannels.TryRemove(subscriptionId, out _);
            channel.Writer.TryComplete();
            _logger.LogInformation("Subscriber {SubscriptionId} disconnected from order stream.", subscriptionId);
        }
    }

    private async Task ProgressOrderLifecycleAsync(string orderId, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Starting lifecycle progression for order {OrderId}.", orderId);

        var stages = new[]
        {
            OrderStatus.Processing,
            OrderStatus.Shipped,
            OrderStatus.Delivered
        };

        foreach (var stage in stages)
        {
            try
            {
                var delaySeconds = Random.Shared.Next(3, 11);
                _logger.LogDebug("Order {OrderId} scheduled to move to {Stage} after {DelaySeconds}s.", orderId, stage, delaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("Lifecycle progression canceled during delay for order {OrderId}.", orderId);
                return;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug("Lifecycle progression aborted via cancellation for order {OrderId}.", orderId);
                return;
            }

            var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
            if (order is null)
            {
                _logger.LogWarning("Lifecycle progression stopped; order {OrderId} not found in repository.", orderId);
                return;
            }

            if ((int)order.Status >= (int)stage)
            {
                _logger.LogDebug("Order {OrderId} already reached stage {Stage}; skipping.", orderId, stage);
                continue;
            }

            order.Status = stage;
            order.UpdatedAt = DateTime.UtcNow;
            await _orderRepository.UpdateAsync(order, cancellationToken);
            _logger.LogInformation("Order {OrderId} automatically progressed to {Status}.", orderId, order.Status);
            PublishUpdate(order.Clone(), isNew: false);
        }

        _logger.LogDebug("Lifecycle progression completed for order {OrderId}.", orderId);
    }

    private void PublishUpdate(Order snapshot, bool isNew)
    {
        var args = new OrderEventArgs(snapshot, isNew);

        _logger.LogDebug(
            "Publishing update for order {OrderId}. NewOrder={IsNew}. Subscribers={SubscriberCount}.",
            snapshot.OrderId,
            isNew,
            _subscriberChannels.Count);

        try
        {
            OrderStatusChanged?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OrderStatusChanged handler threw an exception.");
        }

        foreach (var channel in _subscriberChannels.Values)
        {
            channel.Writer.TryWrite(snapshot.Clone());
        }
    }

    public void Dispose()
    {
        _logger.LogInformation("Disposing OrderService and closing {SubscriberCount} subscriber channels.", _subscriberChannels.Count);
        _shutdownCts.Cancel();
        foreach (var channel in _subscriberChannels.Values)
        {
            channel.Writer.TryComplete();
        }

        _shutdownCts.Dispose();
    }
}
