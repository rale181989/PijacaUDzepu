using System.ComponentModel.DataAnnotations;
using PijacaUDzepu.API.Helpers;

namespace PijacaUDzepu.API.Models.DTO.Input;

public class FavoritesSyncDto
{
    [MaxLength(ApiLimits.MaxIdsInList, ErrorMessage = "Proverite unete podatke.")]
    public List<int> ProductIds { get; set; } = new();
    [MaxLength(ApiLimits.MaxIdsInList, ErrorMessage = "Proverite unete podatke.")]
    public List<int> VendorIds { get; set; } = new();
}

public class OrderRatingInputDto
{
    [Range(1, 5)]
    public int VendorScore { get; set; }

    [Range(1, 5)]
    public int? CourierScore { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }
}
