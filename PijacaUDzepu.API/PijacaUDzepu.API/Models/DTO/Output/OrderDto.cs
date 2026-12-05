using PijacaUDzepu.API.Models.Enums;

namespace PijacaUDzepu.API.Models.DTO.Output;

public class OrderDto
{
    public int Id { get; set; }
    public int? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public decimal TotalAmount { get; set; }
    public FulfillmentType Fulfillment { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal AmountToPay { get; set; }
    public string? VendorMessage { get; set; }
    public DateTime? VendorMessageAt { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsGuestOrder { get; set; }
    public string? TrackingCode { get; set; }
    public string? ContactPhone { get; set; }
    public string? DeliveryAddress { get; set; }

    // Mesto preuzimanja robe za kurira
    public string? MarketName { get; set; }
    public string? MarketAddress { get; set; }
    // Mapa (Features.StallLocation): tačka tezge ako ju je prodavac postavio i centar pijace
    public double? StallLatitude { get; set; }
    public double? StallLongitude { get; set; }
    public double? MarketLatitude { get; set; }
    public double? MarketLongitude { get; set; }
    public Guid? CheckoutId { get; set; }
    public string? StallLabel { get; set; }
    public List<string> VendorPhones { get; set; } = new();

    public int? CourierId { get; set; }
    public string? CourierName { get; set; }
    public string? CourierPhone { get; set; }
    public DateTime? CourierAssignedAt { get; set; }
    public string? NotDeliveredReason { get; set; }
    public DateTime? NotDeliveredAt { get; set; }
    public string? ClosedByAdminName { get; set; }
    public DateTime? ClosedByAdminAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    // Kuriri su dobili porudžbinu (null: čeka se da odgovore ostali prodavci iz korpe)
    public DateTime? CourierOfferedAt { get; set; }
    // Do kada prodavac mora da odgovori na porudžbinu na čekanju, posle toga se sama odbija
    public DateTime? RespondBy { get; set; }
    // Server ju je sam odbio jer prodavac nije odgovorio na vreme (klijent prikazuje prevedeni tekst, a ne razlog)
    public bool AutoRejected { get; set; }
    public DateTime? PickedUpAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? ReadyAt { get; set; }

    public List<OrderItemDto> Items { get; set; } = new();
    // Ocena kupca posle preuzimanja (null dok nije ocenjena)
    public OrderRatingDto? Rating { get; set; }
}

public class OrderItemDto
{
    public int Id { get; set; }
    public int? ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}
