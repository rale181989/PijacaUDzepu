using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Hubs;
using PijacaUDzepu.API.Models.Enums;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Services;

// Svakog minuta: porudžbine na koje prodavac nije odgovorio za Orders:AutoRejectMinutes (podrazumevano 15)
// odbija sam (OrderService.RejectUnansweredOrders), a traži i one koje predugo čekaju: prodavca (na čekanju duže
// od Alerts:PendingMinutes, podrazumevano 10 - opomena pre automatskog odbijanja) ili kurira (ponuđena kuririma,
// a bez kurira duže od Alerts:CourierMinutes, podrazumevano 20). Admin dobija obaveštenje (SignalR "OrderWaiting"
// + push), a prodavcu ponovo zazvoni. Kupac (prijavljen: SignalR + push, gost: stranica za praćenje) dobija poruku
// da prodavac još nije potvrdio, šta će biti ako se ne javi i broj prodavca da ga sam pozove. Za svaku porudžbinu samo jednom (Order.WaitAlertSentAt).
public class OrderWatchdog : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderWatchdog> _logger;
    private readonly TimeSpan _pendingLimit;
    private readonly TimeSpan _courierLimit;

    public OrderWatchdog(IServiceScopeFactory scopeFactory, ILogger<OrderWatchdog> logger, IConfiguration config)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _pendingLimit = TimeSpan.FromMinutes(config.GetValue("Alerts:PendingMinutes", 10));
        _courierLimit = TimeSpan.FromMinutes(config.GetValue("Alerts:CourierMinutes", 20));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await Check(); }
            catch (Exception ex) { _logger.LogError(ex, "Provera porudžbina koje čekaju nije uspela."); }
        }
    }

    // Jedan krug provere (javno zbog testova)
    public async Task Check()
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        var push = scope.ServiceProvider.GetRequiredService<IPushService>();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<OrderHub>>();
        var trackingHub = scope.ServiceProvider.GetRequiredService<IHubContext<TrackingHub>>();
        await scope.ServiceProvider.GetRequiredService<IOrderService>().RejectUnansweredOrders();

        var now = DateTime.UtcNow;
        var pendingBefore = now - _pendingLimit;
        var courierBefore = now - _courierLimit;
        var waiting = await context.Orders
            .Where(o => o.WaitAlertSentAt == null && (
                (o.Status == OrderStatus.Pending && o.CreatedAt < pendingBefore) ||
                // Kurira porudžbina čeka od trenutka kada je ponuđena kuririma (svi prodavci iz korpe odgovorili)
                (o.Fulfillment == FulfillmentType.Courier && o.CourierId == null && o.CourierOfferedAt != null && o.CourierOfferedAt < courierBefore
                    && (o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.ReadyForPickup))))
            .Select(o => new
            {
                o.Id, o.VendorId, VendorName = o.Vendor.Name, o.Status, o.CustomerId, o.TrackingCode, o.Fulfillment,
                // Kontakt telefon prodavca: kupac ga u opomeni dobija da sam pozove prodavca koji ćuti
                VendorPhone = o.Vendor.Phones.FirstOrDefault(),
                Since = o.Status == OrderStatus.Pending ? o.CreatedAt : o.CourierOfferedAt ?? o.CreatedAt,
                // Ima li u korpi još tezgi (tada ostala roba kreće bez ove)
                Others = o.CheckoutId != null && context.Orders.Any(x => x.CheckoutId == o.CheckoutId && x.Id != o.Id)
            })
            // Najviše 100 po krugu (najstarije prve): masovni spam ne sme da zaglavi krug, pa ni automatsko odbijanje (SO2)
            .OrderBy(o => o.Since)
            .Take(100)
            .ToListAsync();
        if (waiting.Count == 0) return;

        var adminIds = await context.Users
            .Where(u => u.IsActive && u.UserRoles.Any(ur => ur.Role.Name == "SuperAdmin"))
            .Select(u => u.Id).ToListAsync();

        foreach (var o in waiting)
        {
            var minutes = (int)(now - o.Since).TotalMinutes;
            var reason = o.Status == OrderStatus.Pending ? "čeka prodavca" : "čeka kurira";
            await hub.Clients.Group(SupportService.AdminsGroup).SendAsync("OrderWaiting",
                new { orderId = o.Id, vendorName = o.VendorName, reason, minutes });

            // Prodavcu ponovo zazvoni (porudžbina na čekanju)
            if (o.Status == OrderStatus.Pending)
            {
                var vendorUsers = await context.VendorUsers.Where(vu => vu.VendorId == o.VendorId).Select(vu => vu.UserId).ToListAsync();
                var left = Math.Max(1, OrderService.AutoRejectMinutes - minutes);
                await push.SendAlarm(vendorUsers, $"order_{o.Id}", $"Porudžbina #{o.Id} čeka odgovor",
                    $"Još {left} min, pa se porudžbina sama otkazuje.", "/vendor-orders");

                // Kupac zna da se čeka prodavac i šta sledi ako se ne javi (tekst prevodi klijent)
                // rest: kurirska korpa sa više tezgi - ostala roba kreće bez ove; pickup: otkazuje se rezervacija
                var rest = o.Others && o.Fulfillment == FulfillmentType.Courier;
                var pickup = o.Fulfillment == FulfillmentType.Pickup;
                var payload = new { orderId = o.Id, vendorName = o.VendorName, vendorPhone = o.VendorPhone, minutesLeft = left, rest, pickup };
                if (o.TrackingCode != null)
                    await trackingHub.Clients.Group(TrackingHub.GroupName(o.TrackingCode)).SendAsync("VendorLate", payload);
                if (o.CustomerId.HasValue)
                {
                    await hub.Clients.Group($"user_{o.CustomerId.Value}").SendAsync("VendorLate", payload);
                    var what = rest ? "ostala roba iz korpe kreće bez njegove"
                        : pickup ? "rezervacija se sama otkazuje" : "porudžbina se sama otkazuje";
                    await push.SendToUsers(new[] { o.CustomerId.Value }, $"Porudžbina #{o.Id} – {o.VendorName}",
                        $"Prodavac još nije potvrdio. Čekamo još {left} min, pa {what}."
                        + (string.IsNullOrWhiteSpace(o.VendorPhone) ? "" : $" Pozovite prodavca: {o.VendorPhone}"), $"/order-detail/{o.Id}");
                }
            }
        }

        // Adminu jedno zbirno obaveštenje po krugu, ne po porudžbini (stotine push poruka kod spama, SO2)
        var first = waiting[0];
        await push.SendToUsers(adminIds,
            waiting.Count == 1 ? $"Porudžbina #{first.Id} predugo čeka" : $"{waiting.Count} porudžbina predugo čeka",
            waiting.Count == 1 ? $"{first.VendorName}" : string.Join(", ", waiting.Take(5).Select(o => "#" + o.Id)) + (waiting.Count > 5 ? "…" : ""),
            "/admin-reports");

        var ids = waiting.Select(o => o.Id).ToList();
        await context.Orders.Where(o => ids.Contains(o.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.WaitAlertSentAt, now));
        _logger.LogWarning("Porudžbine koje predugo čekaju: {Ids}", string.Join(", ", ids));
    }
}
