using System.ComponentModel.DataAnnotations;

namespace PijacaUDzepu.API.Models.DTO.Input;

public class RegisterDeviceDto
{
    [Required]
    // FCM token ima oko 160–200 znakova; više se ne prima (agenti SO10)
    [MaxLength(512)]
    public string Token { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Platform { get; set; }
}

public class CourierShiftDto
{
    public bool IsOnShift { get; set; }
}
