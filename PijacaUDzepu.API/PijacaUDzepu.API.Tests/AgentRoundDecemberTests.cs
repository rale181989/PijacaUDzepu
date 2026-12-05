using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Models;
using PijacaUDzepu.API.Models.Enums;

namespace PijacaUDzepu.API.Tests;

// Nalazi agenata 4. 12. 2026. (docs/testiranje/2026-12-04-agenti.md) koji su menjali server
[Collection("api")]
public class AgentRoundDecemberTests
{
    private readonly ApiFactory _factory;

    public AgentRoundDecemberTests(ApiFactory factory) => _factory = factory;

    private record Paged<T>(List<T> Items, int TotalCount);
    private record Item(string ProductName);
    private record OrderRow(int Id, string Status, DateTime CreatedAt, List<Item> Items);

    // Kurirska porudžbina potvrđena i ponuđena kuririma pre `offeredHoursAgo` sati (direktno u bazi)
    private async Task<int> OfferedCourierOrder(double offeredHoursAgo, string vendorUser = "bojan")
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var vendorId = await db.VendorUsers.Where(v => v.User.UserName == vendorUser).Select(v => v.VendorId).FirstAsync();
        var when = DateTime.UtcNow.AddHours(-offeredHoursAgo);
        var order = new Order
        {
            VendorId = vendorId, Status = OrderStatus.Confirmed, Fulfillment = FulfillmentType.Courier,
            CreatedAt = when, UpdatedAt = when, RespondedAt = when, CourierOfferedAt = when,
            GuestName = "DR test", ContactPhone = "0641112233", DeliveryAddress = "Dunavska 1", TotalAmount = 100, DeliveryFee = 300,
            CheckoutId = Guid.NewGuid(),
            Items = { new OrderItem { ProductName = "DR roba", Quantity = 1, Unit = ProductUnit.Kg, UnitPrice = 100, TotalPrice = 100 } }
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    private static async Task<List<int>> AvailableIds(Api courier, bool declined = false) =>
        (await courier.Get<List<JsonElement>>("/api/couriers/available-orders" + (declined ? "?declined=true" : "")))
            .Select(o => o.GetProperty("id").GetInt32()).ToList();

    [Fact]
    public async Task Courier_offer_older_than_a_day_is_no_longer_offered() // DR1
    {
        var stale = await OfferedCourierOrder(30);
        var fresh = await OfferedCourierOrder(0.1);
        var courier = await _factory.As("kurir1", "kurir1234");

        var ids = await AvailableIds(courier);
        Assert.DoesNotContain(stale, ids);
        Assert.Contains(fresh, ids);
        Assert.NotEqual(HttpStatusCode.OK, (await courier.Send(HttpMethod.Post, $"/api/couriers/orders/{stale}/accept")).StatusCode);
    }

    [Fact]
    public async Task Declined_orders_are_listed_and_can_be_restored_later() // DR15
    {
        var id = await OfferedCourierOrder(0.1);
        var courier = await _factory.As("kurir1", "kurir1234");

        Assert.True((await courier.Send(HttpMethod.Post, $"/api/couriers/orders/{id}/decline")).IsSuccessStatusCode);
        Assert.DoesNotContain(id, await AvailableIds(courier));
        Assert.Contains(id, await AvailableIds(courier, declined: true));

        Assert.True((await courier.Send(HttpMethod.Delete, $"/api/couriers/orders/{id}/decline")).IsSuccessStatusCode);
        Assert.Contains(id, await AvailableIds(courier));
        Assert.DoesNotContain(id, await AvailableIds(courier, declined: true));
    }

    [Fact]
    public async Task Stock_in_pieces_or_bunches_must_be_a_whole_number() // DP13
    {
        int productId; decimal? oldStock; string userName;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataContext>();
            var p = await db.Products.Where(p => p.Unit == ProductUnit.Veza || p.Unit == ProductUnit.Komad)
                .Select(p => new { p.Id, p.StockQuantity, User = db.VendorUsers.Where(v => v.VendorId == p.VendorId).Select(v => v.User.UserName).First() })
                .FirstAsync();
            (productId, oldStock, userName) = (p.Id, p.StockQuantity, p.User!);
        }
        var vendor = await _factory.As(userName, "vendor1234");

        var half = await vendor.Send(HttpMethod.Patch, $"/api/products/{productId}/quick", new { stockQuantity = 2.5 });
        Assert.Equal(HttpStatusCode.BadRequest, half.StatusCode);
        Assert.Contains("ceo broj", await Api.Message(half));
        Assert.True((await vendor.Send(HttpMethod.Patch, $"/api/products/{productId}/quick", new { stockQuantity = 3 })).IsSuccessStatusCode);

        // Vraćanje stanja kakvo je bilo
        await vendor.Send(HttpMethod.Patch, $"/api/products/{productId}/quick",
            oldStock == null ? new { clearStock = true } : (object)new { stockQuantity = oldStock });
    }

    [Fact]
    public async Task Vendor_sees_pending_orders_first_oldest_first_and_items_in_cart_order() // DP4, DP5
    {
        var customer = await _factory.As("kupac", "kupac1234");
        var vendorApi = await _factory.As("jelena", "vendor1234");
        var vendorId = (await vendorApi.Get<JsonElement>("/api/vendors/my-vendor")).GetProperty("id").GetInt32();
        await vendorApi.Send(HttpMethod.Put, "/api/vendors/my-vendor/availability", new { ordersPaused = false, openingHours = Array.Empty<object>(), closedDates = Array.Empty<string>() });
        var products = (await customer.Get<Paged<JsonElement>>($"/api/products?vendorId={vendorId}&take=50")).Items
            .Where(p => p.GetProperty("isAvailable").GetBoolean() && p.GetProperty("unit").GetString() == "Kg").Take(2).ToList();
        Assert.Equal(2, products.Count);

        // Stavke u obrnutom abecednom redu: prodavac ih vidi kako su dodate, ne po nazivu ili slučajno
        var ordered = products.OrderByDescending(p => p.GetProperty("name").GetString()).ToList();
        var created = await customer.Send(HttpMethod.Post, "/api/orders", new
        {
            items = ordered.Select(p => new { productId = p.GetProperty("id").GetInt32(), quantity = 1 }),
            fulfillment = "Pickup", contactPhone = "0641234567"
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var newId = (await Api.Read<List<JsonElement>>(created))[0].GetProperty("id").GetInt32();

        var list = await vendorApi.Get<Paged<OrderRow>>("/api/orders/vendor-orders?finished=false&take=100");
        var mine = list.Items.Single(o => o.Id == newId);
        Assert.Equal(ordered.Select(p => p.GetProperty("name").GetString()), mine.Items.Select(i => i.ProductName));
        // Sveže porudžbine na čekanju su na vrhu, najstarija prva; nova je među njima
        var fresh = list.Items.TakeWhile(o => o.Status == "Pending" && o.CreatedAt > DateTime.UtcNow.AddHours(-2)).ToList();
        Assert.Contains(fresh, o => o.Id == newId);
        Assert.Equal(fresh.OrderBy(o => o.CreatedAt).Select(o => o.Id), fresh.Select(o => o.Id));

        await vendorApi.Send(HttpMethod.Put, $"/api/orders/{newId}/status", new { status = "Rejected", message = "test" });
    }

    [Fact]
    public async Task Validation_errors_per_field_follow_the_language() // DQ15
    {
        var customer = await _factory.As("kupac", "kupac1234");
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/orders")
        {
            Content = JsonContent.Create(new { items = Array.Empty<object>(), fulfillment = "Pickup", contactPhone = "0641234567" }, options: ApiFactory.Json)
        };
        req.Headers.Add("X-Forwarded-For", "10.201.0.1");
        req.Headers.AcceptLanguage.ParseAdd("en");
        var res = await customer.Http.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("The cart is empty.", body);
        Assert.DoesNotContain("must be a string or array type", body);
    }

    [Fact]
    public async Task Customer_orders_are_split_into_in_progress_and_history()
    {
        var customer = await _factory.As("kupac", "kupac1234");
        var active = await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?finished=false&take=100");
        var history = await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?finished=true&take=100");
        var all = await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?take=1");

        var open = new[] { "Pending", "Confirmed", "ReadyForPickup", "InDelivery" };
        Assert.All(active.Items, o => Assert.Contains(o.Status, open));
        Assert.Equal(all.TotalCount, active.TotalCount + history.TotalCount);
        // Broj na ikonici je isto što i tab "U toku"
        Assert.Equal(active.TotalCount, (await customer.Get<JsonElement>("/api/orders/my-active-count")).GetProperty("count").GetInt32());

        // Otvorena porudžbina od juče ide u istoriju
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var customerId = await db.Users.Where(u => u.UserName == "kupac").Select(u => u.Id).SingleAsync();
        var vendorId = await db.Vendors.OrderBy(v => v.Id).Select(v => v.Id).FirstAsync();
        var old = new Order
        {
            CustomerId = customerId, VendorId = vendorId, Status = OrderStatus.Confirmed, Fulfillment = FulfillmentType.Pickup,
            CreatedAt = DateTime.UtcNow.AddDays(-2), UpdatedAt = DateTime.UtcNow.AddDays(-2), ContactPhone = "0641112233", TotalAmount = 50,
            Items = { new OrderItem { ProductName = "Juče", Quantity = 1, Unit = ProductUnit.Kg, UnitPrice = 50, TotalPrice = 50 } }
        };
        db.Orders.Add(old);
        await db.SaveChangesAsync();
        Assert.DoesNotContain((await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?finished=false&take=100")).Items, o => o.Id == old.Id);
        // U istoriji su nezavršene (stare) prve, pa završene
        var hist = (await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?finished=true&take=100")).Items;
        Assert.Contains(hist, o => o.Id == old.Id);
        var openPart = hist.TakeWhile(o => open.Contains(o.Status)).Count();
        Assert.All(hist.Skip(openPart), o => Assert.DoesNotContain(o.Status, open));
    }

    [Fact]
    public async Task Customer_can_delete_finished_orders_from_history_but_vendor_keeps_them()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var customerId = await db.Users.Where(u => u.UserName == "kupac").Select(u => u.Id).SingleAsync();
        var vendorId = await db.VendorUsers.Where(v => v.User.UserName == "ivana").Select(v => v.VendorId).FirstAsync();
        Order Make(OrderStatus status) => new()
        {
            CustomerId = customerId, VendorId = vendorId, Status = status, Fulfillment = FulfillmentType.Pickup,
            ContactPhone = "0641112233", TotalAmount = 10,
            Items = { new OrderItem { ProductName = "Brisanje", Quantity = 1, Unit = ProductUnit.Kg, UnitPrice = 10, TotalPrice = 10 } }
        };
        var done = Make(OrderStatus.Completed); var rejected = Make(OrderStatus.Rejected); var open = Make(OrderStatus.Confirmed);
        db.Orders.AddRange(done, rejected, open);
        await db.SaveChangesAsync();
        var customer = await _factory.As("kupac", "kupac1234");

        Assert.Equal(HttpStatusCode.BadRequest, (await customer.Send(HttpMethod.Post, $"/api/orders/{open.Id}/hide")).StatusCode);
        Assert.True((await customer.Send(HttpMethod.Post, $"/api/orders/{done.Id}/hide")).IsSuccessStatusCode);
        var ids = (await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?take=100")).Items.Select(o => o.Id).ToList();
        Assert.DoesNotContain(done.Id, ids);
        Assert.Contains(rejected.Id, ids);

        Assert.True((await customer.Send(HttpMethod.Post, "/api/orders/hide-finished")).IsSuccessStatusCode);
        ids = (await customer.Get<Paged<OrderRow>>("/api/orders/my-orders?take=100")).Items.Select(o => o.Id).ToList();
        Assert.DoesNotContain(rejected.Id, ids);
        Assert.Contains(open.Id, ids); // nezavršena ostaje

        // Drugi kupac ne može tuđu, a prodavac i dalje vidi obrisanu
        var vendor = await _factory.As("ivana", "vendor1234");
        var vendorIds = (await vendor.Get<Paged<OrderRow>>("/api/orders/vendor-orders?finished=true&take=100")).Items.Select(o => o.Id);
        Assert.Contains(done.Id, vendorIds);
        Assert.Equal(HttpStatusCode.Forbidden, (await vendor.Send(HttpMethod.Post, $"/api/orders/{open.Id}/hide")).StatusCode);
    }
}
