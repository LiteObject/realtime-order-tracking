using System.ComponentModel.DataAnnotations;

namespace RealtimeOrderTracking.Models.Requests;

/// <summary>
/// Request body for creating a new order.
/// </summary>
public sealed class CreateOrderRequest
{
    [Required]
    [StringLength(100)]
    public string CustomerName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Product { get; set; } = string.Empty;
}
