using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PijacaUDzepu.API.Controllers.Base;
using PijacaUDzepu.API.Extensions;
using PijacaUDzepu.API.Models.DTO.Input;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Controllers;

[Authorize(Policy = "RequireCourier")]
public class CouriersController : BaseApiController
{
    private readonly ICourierService _courierService;
    private readonly IOrderService _orderService;

    public CouriersController(ICourierService courierService, IOrderService orderService)
    {
        _courierService = courierService;
        _orderService = orderService;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetProfile()
    {
        var profile = await _courierService.GetProfile(User.GetUserId());
        return Ok(profile);
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile(CourierProfileInputDto dto)
    {
        var profile = await _courierService.UpdateProfile(User.GetUserId(), dto);
        return Ok(profile);
    }

    [HttpPut("me/shift")]
    public async Task<IActionResult> SetShift(CourierShiftDto dto)
    {
        var profile = await _courierService.SetShift(User.GetUserId(), dto.IsOnShift);
        return Ok(profile);
    }

    [HttpGet("available-orders")]
    public async Task<IActionResult> GetAvailableOrders([FromQuery] bool declined = false)
    {
        var orders = await _orderService.GetAvailableCourierOrders(User.GetUserId(), declined);
        return Ok(orders);
    }

    [HttpGet("my-orders")]
    public async Task<IActionResult> GetMyOrders([FromQuery] bool finished = false, [FromQuery] int skip = 0, [FromQuery] int take = 20)
    {
        var orders = await _orderService.GetCourierOrders(User.GetUserId(), finished, skip, take);
        return Ok(orders);
    }

    [HttpPost("orders/{id}/accept")]
    public async Task<IActionResult> AcceptOrder(int id)
    {
        try
        {
            var order = await _orderService.AcceptCourierOrder(id, User.GetUserId());
            return Ok(order);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("checkouts/{checkoutId}/accept")]
    public async Task<IActionResult> AcceptCheckout(Guid checkoutId)
    {
        try
        {
            return Ok(await _orderService.AcceptCourierCheckout(checkoutId, User.GetUserId()));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // Obračun za dan (?date=2026-11-02); podrazumevano danas
    [HttpGet("settlement")]
    public async Task<IActionResult> GetSettlement([FromQuery] DateOnly? date) =>
        Ok(await _orderService.GetCourierSettlement(User.GetUserId(), date ?? Helpers.LocalTime.Today));

    [HttpDelete("orders/{id}/decline")]
    public async Task<IActionResult> UndoDecline(int id)
    {
        await _orderService.UndoDeclineCourierOrder(id, User.GetUserId());
        return NoContent();
    }

    [HttpPost("orders/{id}/decline")]
    public async Task<IActionResult> DeclineOrder(int id)
    {
        try
        {
            await _orderService.DeclineCourierOrder(id, User.GetUserId());
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpPost("orders/{id}/picked-up")]
    public Task<IActionResult> MarkPickedUp(int id) =>
        DeliveryStep(() => _orderService.MarkPickedUp(id, User.GetUserId()));

    [HttpPost("orders/{id}/delivered")]
    public Task<IActionResult> MarkDelivered(int id) =>
        DeliveryStep(() => _orderService.MarkDelivered(id, User.GetUserId()));

    [HttpPost("orders/{id}/not-delivered")]
    public Task<IActionResult> MarkNotDelivered(int id, NotDeliveredDto dto) =>
        DeliveryStep(() => _orderService.MarkNotDelivered(id, User.GetUserId(), dto.Reason));

    private async Task<IActionResult> DeliveryStep(Func<Task<Models.DTO.Output.OrderDto>> step)
    {
        try
        {
            return Ok(await step());
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
