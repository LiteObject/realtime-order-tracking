using Microsoft.AspNetCore.Mvc;
using RealtimeOrderTracking.Models;
using RealtimeOrderTracking.Models.Dtos;
using RealtimeOrderTracking.Models.Requests;
using RealtimeOrderTracking.Services;

namespace RealtimeOrderTracking.Controllers;

/// <summary>
/// Provides CRUD-style operations for managing demo orders.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly ILogger<OrdersController> _logger;

    public OrdersController(IOrderService orderService, ILogger<OrdersController> logger)
    {
        _orderService = orderService;
        _logger = logger;
    }

    /// <summary>
    /// Returns all active orders with their most recent status.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<OrderDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<OrderDto>>> GetOrdersAsync(CancellationToken cancellationToken)
    {
        var orders = await _orderService.GetOrdersAsync(cancellationToken);
        return Ok(orders.Select(o => o.ToDto()));
    }

    /// <summary>
    /// Creates a new order and triggers the processing workflow.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> CreateOrderAsync([FromBody] CreateOrderRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var order = await _orderService.CreateOrderAsync(request.CustomerName, request.Product, cancellationToken);
        return Created($"/api/orders/{order.OrderId}", order.ToDto());
    }

    /// <summary>
    /// Updates the status of an existing order, overriding automatic progression.
    /// </summary>
    [HttpPatch("{orderId}/status")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> UpdateOrderStatusAsync(string orderId, [FromBody] UpdateOrderStatusRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var updatedOrder = await _orderService.UpdateOrderStatusAsync(orderId, request.Status, cancellationToken);
        if (updatedOrder is null)
        {
            _logger.LogWarning("Attempted to update missing order {OrderId}.", orderId);
            return NotFound();
        }

        return Ok(updatedOrder.ToDto());
    }
}
