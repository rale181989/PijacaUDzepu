using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Models;
using PijacaUDzepu.API.Models.Enums;
using PijacaUDzepu.API.Services;
using PijacaUDzepu.API.Services.Interfaces;

namespace PijacaUDzepu.API.Tests;

// Održavanje baze: brisanje smeća, anonimizacija starih porudžbina, arhiva po mesecima i admin strana "Podaci"
[Collection("api")]
public class RetentionTests
{
    private readonly ApiFactory _factory;

    public RetentionTests(ApiFactory factory) => _factory = factory;

    private class FakeArchive : IArchiveStorage
    {
        public readonly Dictionary<string, byte[]> Files = new();
        public Task<string> Save(byte[] content, string key, string contentType) { Files[key] = content; return Task.FromResult(key); }
    }

    private static async Task<(int customerId, int vendorId)> Ids(DataContext db) =>
        (await db.Users.Where(u => u.UserName == "kupac").Select(u => u.Id).SingleAsync(),
         await db.Vendors.OrderBy(v => v.Id).Select(v => v.Id).FirstAsync());

    // Porudžbina gosta "unazad" (CreatedAt u prošlosti), sa jednom stavkom
    private static async Task<Order> OldGuestOrder(DataContext db, int vendorId, DateTime createdAt, OrderStatus status,
        Guid? checkoutId = null, string? vendorMessage = null, string guestName = "Gost Retention", string phone = "0641112233")
    {
        var order = new Order
        {
            CheckoutId = checkoutId, VendorMessage = vendorMessage,
            VendorId = vendorId, Status = status, CreatedAt = createdAt, UpdatedAt = createdAt,
            GuestName = guestName, GuestEmail = "gost@example.com", ContactPhone = phone,
            DeliveryAddress = "Dunavska 1", Note = "zvono 3", TrackingCode = Guid.NewGuid().ToString("N"),
            Fulfillment = FulfillmentType.Pickup, TotalAmount = 300,
            Items = { new OrderItem { ProductName = "Arhiv paradajz", Quantity = 2, Unit = ProductUnit.Kg, UnitPrice = 150, TotalPrice = 300 } }
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    [Fact]
    public async Task Cleanup_removes_only_expired_rows()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (customerId, vendorId) = await Ids(db);
        var productId = await db.Products.Where(p => p.VendorId == vendorId).Select(p => p.Id).FirstAsync();
        var now = DateTime.UtcNow;

        db.PasswordResets.AddRange(
            new PasswordReset { UserId = customerId, TokenHash = "old", ExpiresAt = now.AddDays(-3) },
            new PasswordReset { UserId = customerId, TokenHash = "fresh", ExpiresAt = now.AddHours(1) });
        db.StockAlerts.Add(new StockAlert { UserId = customerId, ProductId = productId, CreatedAt = now.AddDays(-200) });
        db.DeviceTokens.AddRange(
            new DeviceToken { UserId = customerId, Token = "retention-old", LastSeenAt = now.AddDays(-150) },
            new DeviceToken { UserId = customerId, Token = "retention-fresh", LastSeenAt = now });
        db.SupportRequests.AddRange(
            new SupportRequest { Name = "a", Email = "a@example.com", Category = "x", Message = "old", IsResolved = true, ResolvedAt = now.AddDays(-400) },
            new SupportRequest { Name = "b", Email = "b@example.com", Category = "x", Message = "open-old", CreatedAt = now.AddDays(-400) });
        await db.SaveChangesAsync();

        var run = await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().Run(manual: true);

        Assert.NotNull(run);
        Assert.Null(run!.Error);
        Assert.False(await db.PasswordResets.AnyAsync(r => r.TokenHash == "old"));
        Assert.True(await db.PasswordResets.AnyAsync(r => r.TokenHash == "fresh"));
        Assert.False(await db.DeviceTokens.AnyAsync(d => d.Token == "retention-old"));
        Assert.True(await db.DeviceTokens.AnyAsync(d => d.Token == "retention-fresh"));
        Assert.False(await db.SupportRequests.AnyAsync(r => r.Message == "old"));
        Assert.True(await db.SupportRequests.AnyAsync(r => r.Message == "open-old")); // nerešen zahtev ostaje
        Assert.Contains("Istekli linkovi za lozinku", run.Summary);
        Assert.True(await db.MaintenanceRuns.AnyAsync(r => r.Manual && r.FinishedAt != null));
    }

    [Fact]
    public async Task Old_finished_orders_lose_personal_data_but_keep_amounts()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (_, vendorId) = await Ids(db);
        var now = DateTime.UtcNow;
        var oldDone = await OldGuestOrder(db, vendorId, now.AddMonths(-13), OrderStatus.Completed);
        var oldOpen = await OldGuestOrder(db, vendorId, now.AddMonths(-13), OrderStatus.Confirmed);
        var recent = await OldGuestOrder(db, vendorId, now.AddMonths(-2), OrderStatus.Completed);

        await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().Run(manual: true);

        db.ChangeTracker.Clear();
        var done = await db.Orders.Include(o => o.Items).SingleAsync(o => o.Id == oldDone.Id);
        Assert.Equal(DataRetentionService.AnonymizedName, done.GuestName);
        Assert.Null(done.ContactPhone);
        Assert.Null(done.DeliveryAddress);
        Assert.Null(done.GuestEmail);
        Assert.Null(done.Note);
        Assert.Null(done.TrackingCode);
        Assert.Equal(300, done.TotalAmount);
        Assert.Single(done.Items);
        // Otvorena (zaboravljena) i skorašnja porudžbina ostaju netaknute
        Assert.Equal("0641112233", (await db.Orders.SingleAsync(o => o.Id == oldOpen.Id)).ContactPhone);
        Assert.Equal("Gost Retention", (await db.Orders.SingleAsync(o => o.Id == recent.Id)).GuestName);
    }

    [Fact]
    public async Task Archive_moves_old_months_to_storage_and_keeps_a_summary()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (_, vendorId) = await Ids(db);
        var now = DateTime.UtcNow;
        // Sredina meseca pre 30 meseci: sigurno ceo mesec stariji od 24 meseca
        var month = new DateTime(now.Year, now.Month, 15, 12, 0, 0, DateTimeKind.Utc).AddMonths(-30);
        var a = await OldGuestOrder(db, vendorId, month, OrderStatus.Completed);
        var b = await OldGuestOrder(db, vendorId, month.AddDays(1), OrderStatus.Rejected);
        var keep = await OldGuestOrder(db, vendorId, month, OrderStatus.Pending); // otvorena ne ide u arhivu

        var storage = new FakeArchive();
        var config = new ConfigurationBuilder().Build();
        var service = new DataRetentionService(db, config, NullLogger<DataRetentionService>.Instance, storage);
        Assert.True(service.ArchiveEnabled);
        var run = await service.Run(manual: true);
        Assert.Null(run!.Error);

        var file = Assert.Single(storage.Files);
        Assert.StartsWith($"orders/{month:yyyy-MM}/", file.Key);
        using var gz = new GZipStream(new MemoryStream(file.Value), CompressionMode.Decompress);
        var json = await new StreamReader(gz, Encoding.UTF8).ReadToEndAsync();
        Assert.Contains($"\"id\":{a.Id}", json);
        Assert.Contains($"\"id\":{b.Id}", json);
        Assert.Contains("\"Completed\"", json);
        Assert.Contains("Arhiv paradajz", json);
        Assert.DoesNotContain("0641112233", json); // bez telefona i adrese
        Assert.DoesNotContain("Dunavska", json);

        db.ChangeTracker.Clear();
        Assert.False(await db.Orders.AnyAsync(o => o.Id == a.Id || o.Id == b.Id));
        Assert.False(await db.OrderItems.AnyAsync(i => i.OrderId == a.Id));
        Assert.True(await db.Orders.AnyAsync(o => o.Id == keep.Id));
        var summary = await db.OrderArchives.SingleAsync(x => x.FileKey == file.Key);
        Assert.Equal(2, summary.OrderCount);
        Assert.Equal(1, summary.CompletedCount);
        Assert.Equal(300, summary.GoodsTotal);
        Assert.Equal(vendorId, Assert.Single(summary.Vendors).VendorId);
    }

    [Fact]
    public async Task Anonymizing_also_clears_free_text_and_rating_comments() // DQ7
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (_, vendorId) = await Ids(db);
        var order = await OldGuestOrder(db, vendorId, DateTime.UtcNow.AddMonths(-14), OrderStatus.Completed, vendorMessage: "Zovite Peru na 0641112233");
        db.OrderRatings.Add(new OrderRating { OrderId = order.Id, VendorId = vendorId, VendorScore = 5, Comment = "Pera iz Dunavske 1" });
        await db.SaveChangesAsync();

        await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().Run(manual: true);

        db.ChangeTracker.Clear();
        Assert.Null((await db.Orders.SingleAsync(o => o.Id == order.Id)).VendorMessage);
        var rating = await db.OrderRatings.SingleAsync(r => r.OrderId == order.Id);
        Assert.Null(rating.Comment);
        Assert.Equal(5, rating.VendorScore); // zvezdice ostaju za prosek prodavca
    }

    [Fact]
    public async Task Report_keeps_anonymized_guests_apart() // DQ1
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (_, vendorId) = await Ids(db);
        var when = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 10, 12, 0, 0, DateTimeKind.Utc).AddMonths(-15);
        await OldGuestOrder(db, vendorId, when, OrderStatus.Completed, Guid.NewGuid(), guestName: "Prvi gost DQ", phone: "0641000001");
        await OldGuestOrder(db, vendorId, when.AddHours(1), OrderStatus.Completed, Guid.NewGuid(), guestName: "Drugi gost DQ", phone: "0641000002");
        await scope.ServiceProvider.GetRequiredService<IDataRetentionService>().Run(manual: true);

        var admin = await _factory.As("admin", "admin1234");
        var day = DateOnly.FromDateTime(when).ToString("yyyy-MM-dd");
        var rows = await admin.Get<List<JsonElement>>($"/api/reports/customers?from={day}&to={day}");
        Assert.Equal(2, rows.Count(r => r.GetProperty("name").GetString() == DataRetentionService.AnonymizedName));
    }

    [Fact]
    public async Task Archive_waits_for_the_whole_cart_and_keeps_ratings() // DQ5, DQ4
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var (_, vendorId) = await Ids(db);
        var now = DateTime.UtcNow;
        var month = new DateTime(now.Year, now.Month, 12, 12, 0, 0, DateTimeKind.Utc).AddMonths(-32);
        // Korpa sa dve tezge: jedna završena, druga još otvorena – nijedna ne ide u arhivu
        var cart = Guid.NewGuid();
        var done = await OldGuestOrder(db, vendorId, month, OrderStatus.Completed, cart);
        var open = await OldGuestOrder(db, vendorId, month, OrderStatus.Confirmed, cart);
        // Samostalna završena porudžbina sa ocenom ide u arhivu, a ocena ostaje
        var rated = await OldGuestOrder(db, vendorId, month, OrderStatus.Completed);
        db.OrderRatings.Add(new OrderRating { OrderId = rated.Id, VendorId = vendorId, VendorScore = 4 });
        await db.SaveChangesAsync();

        var service = new DataRetentionService(db, new ConfigurationBuilder().Build(), NullLogger<DataRetentionService>.Instance, new FakeArchive());
        Assert.Null((await service.Run(manual: true))!.Error);

        db.ChangeTracker.Clear();
        Assert.True(await db.Orders.AnyAsync(o => o.Id == done.Id));
        Assert.True(await db.Orders.AnyAsync(o => o.Id == open.Id));
        Assert.False(await db.Orders.AnyAsync(o => o.Id == rated.Id));
        var rating = await db.OrderRatings.SingleAsync(r => r.VendorId == vendorId && r.VendorScore == 4 && r.OrderId == null);
        Assert.Equal(vendorId, rating.VendorId);
    }

    [Fact]
    public async Task Super_admin_sees_storage_overview_and_can_run_cleanup()
    {
        var admin = await _factory.As("admin", "admin1234");
        var overview = await admin.Get<JsonElement>("/api/maintenance/overview");
        Assert.True(overview.GetProperty("databaseBytes").GetInt64() > 0);
        Assert.Contains(overview.GetProperty("tables").EnumerateArray(), t => t.GetProperty("name").GetString() == "Orders");
        Assert.Equal(12, overview.GetProperty("ordersByMonth").GetArrayLength());
        Assert.False(overview.GetProperty("archiveEnabled").GetBoolean()); // bez R2__ArchiveBucket

        var run = await admin.Send(HttpMethod.Post, "/api/maintenance/run");
        Assert.Equal(HttpStatusCode.OK, run.StatusCode);
        Assert.False(string.IsNullOrEmpty((await Api.Read<JsonElement>(run)).GetProperty("summary").GetString()));

        var customer = await _factory.As("kupac", "kupac1234");
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.Send(HttpMethod.Get, "/api/maintenance/overview")).StatusCode);
    }
}
