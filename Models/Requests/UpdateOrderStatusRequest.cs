using System.ComponentModel.DataAnnotations;
using RealtimeOrderTracking.Models;

namespace RealtimeOrderTracking.Models.Requests;

/// <summary>
/// Request body for changing the status of an order.
/// </summary>
public sealed class UpdateOrderStatusRequest
{
    [Required]
    [EnumDataType(typeof(OrderStatus))]
    public OrderStatus Status { get; set; }
}
