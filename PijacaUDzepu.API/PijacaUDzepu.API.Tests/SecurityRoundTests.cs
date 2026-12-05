using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PijacaUDzepu.API.DataAccess;
using PijacaUDzepu.API.Services;

namespace PijacaUDzepu.API.Tests;

// Bezbednosni krug (white hat SW* i otpornost na zloupotrebu SO*, docs/testiranje/2026-12-05-bezbednost.md)
[Collection("api")]
public class SecurityRoundTests
{
    private readonly ApiFactory _factory;

    public SecurityRoundTests(ApiFactory factory) => _factory = factory;

    private record Paged<T>(List<T> Items, int TotalCount);

    private async Task<(Api api, string userName)> NewCustomer(string password = "zelenaPijaca7", string phone = "0601234567")
    {
        var api = await _factory.As();
        var userName = "sec" + Guid.NewGuid().ToString("N")[..10];
        var res = await api.Send(HttpMethod.Post, "/api/auth/register", new
        {
            userName, password, firstName = "Sigurnost", lastName = "Test", phoneNumber = phone, address = "Dunavska 5"
        });
        res.EnsureSuccessStatusCode();
        var token = (await Api.Read<JsonElement>(res)).GetProperty("token").GetString();
        api.Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (api, userName);
    }

    private static Api WithToken(HttpClient http, string token)
    {
        var api = new Api(http);
        api.Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return api;
    }

    [Fact]
    public async Task Changing_the_password_revokes_old_tokens_but_returns_a_new_one() // SW1
    {
        var (api, _) = await NewCustomer();
        var oldToken = api.Http.DefaultRequestHeaders.Authorization!.Parameter!;

        var res = await api.Send(HttpMethod.Put, "/api/auth/change-password", new { currentPassword = "zelenaPijaca7", newPassword = "novaZelena8" });
        res.EnsureSuccessStatusCode();
        var newToken = (await Api.Read<JsonElement>(res)).GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.Unauthorized, (await WithToken(_factory.CreateClient(), oldToken).Send(HttpMethod.Get, "/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await WithToken(_factory.CreateClient(), newToken).Send(HttpMethod.Get, "/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Deactivated_or_deleted_account_loses_its_token() // SW1, SW16
    {
        var (deactivated, name) = await NewCustomer();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataContext>();
            var id = await db.Users.Where(u => u.UserName == name).Select(u => u.Id).SingleAsync();
            var admin = await _factory.As("admin", "admin1234");
            Assert.Equal(HttpStatusCode.NoContent, (await admin.Send(HttpMethod.Put, $"/api/users/{id}/toggle-active")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await deactivated.Send(HttpMethod.Get, "/api/orders/my-orders")).StatusCode);

        var (deleted, _) = await NewCustomer();
        var token = deleted.Http.DefaultRequestHeaders.Authorization!.Parameter!;
        Assert.Equal(HttpStatusCode.OK, (await deleted.Send(HttpMethod.Post, "/api/auth/delete-account", new { password = "zelenaPijaca7" })).StatusCode);
        // Ranije 500 (KeyNotFoundException), sada token više ne važi
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithToken(_factory.CreateClient(), token).Send(HttpMethod.Get, "/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Common_passwords_are_refused() // SW8
    {
        var api = await _factory.As();
        var res = await api.Send(HttpMethod.Post, "/api/auth/register", new
        {
            userName = "sec" + Guid.NewGuid().ToString("N")[..10], password = "lozinka123", firstName = "A", lastName = "B",
            phoneNumber = "0601234567", address = "Dunavska 5"
        });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("česta", await Api.Message(res));
    }

    [Fact]
    public async Task Guest_orders_are_rate_limited_per_address() // SO1, SW5
    {
        var http = _factory.CreateClient();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/orders/guest") { Content = JsonContent.Create(new { items = Array.Empty<object>() }) };
            req.Headers.Add("X-Forwarded-For", "10.250.250.250");
            codes.Add((await http.SendAsync(req)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[^1]);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codes.Take(10));
    }

    [Fact]
    public async Task Open_orders_per_phone_are_limited() // SO1
    {
        var previous = OrderService.MaxPendingPerPhone;
        OrderService.MaxPendingPerPhone = 2;
        try
        {
            var guest = await _factory.As();
            var product = (await guest.Get<Paged<JsonElement>>("/api/products?take=100")).Items
                .First(p => p.GetProperty("isAvailable").GetBoolean() && p.GetProperty("vendorOpen").GetBoolean() && p.GetProperty("unit").GetString() == "Kg"
                    && (p.GetProperty("stockQuantity").ValueKind == JsonValueKind.Null || p.GetProperty("stockQuantity").GetDecimal() >= 5));
            var phone = "06" + Random.Shared.Next(10000000, 99999999);
            object Order() => new
            {
                items = new[] { new { productId = product.GetProperty("id").GetInt32(), quantity = 1 } },
                fulfillment = "Pickup", guestName = "Spam test", guestPhone = phone
            };
            Assert.True((await guest.Send(HttpMethod.Post, "/api/orders/guest", Order())).IsSuccessStatusCode);
            Assert.True((await guest.Send(HttpMethod.Post, "/api/orders/guest", Order())).IsSuccessStatusCode);
            var third = await guest.Send(HttpMethod.Post, "/api/orders/guest", Order());
            Assert.Equal(HttpStatusCode.BadRequest, third.StatusCode);
            Assert.Contains("čekaju", await Api.Message(third));
        }
        finally
        {
            OrderService.MaxPendingPerPhone = previous;
        }
    }

    [Fact]
    public async Task Too_large_request_body_is_413_not_500() // SO3, SO6
    {
        var api = await _factory.As();
        var big = new StringContent("{\"items\":[" + string.Join(",", Enumerable.Repeat("{\"productId\":1,\"quantity\":1}", 60_000)) + "]}", Encoding.UTF8, "application/json");
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/orders/guest") { Content = big };
        req.Headers.Add("X-Forwarded-For", "10.251.0.1");
        var res = await api.Http.SendAsync(req);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
    }

    [Fact]
    public async Task Huge_image_dimensions_are_refused_before_decoding() // SW3
    {
        var vendor = await _factory.As("jelena", "vendor1234");
        var productId = (await vendor.Get<List<JsonElement>>("/api/products/my-products"))[0].GetProperty("id").GetInt32();
        var png = TinyPngWithHugeDimensions(20000, 20000);
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "bomba.png");
        var req = new HttpRequestMessage(HttpMethod.Post, $"/api/products/{productId}/image") { Content = form };
        req.Headers.Add("X-Forwarded-For", "10.252.0.1");
        var res = await vendor.Http.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("prevelika", await Api.Message(res));
    }

    [Fact]
    public async Task Search_wildcards_are_plain_characters() // SO11
    {
        var api = await _factory.As();
        Assert.Equal(0, (await api.Get<Paged<JsonElement>>("/api/products?search=%25&take=100")).TotalCount);
        Assert.Equal(0, (await api.Get<Paged<JsonElement>>("/api/products?search=___&take=100")).TotalCount);
    }

    [Fact]
    public async Task Claiming_a_guest_order_needs_the_same_phone() // SW14
    {
        var guest = await _factory.As();
        var product = (await guest.Get<Paged<JsonElement>>("/api/products?take=100")).Items
            .First(p => p.GetProperty("isAvailable").GetBoolean() && p.GetProperty("vendorOpen").GetBoolean() && p.GetProperty("unit").GetString() == "Kg");
        var created = await guest.Send(HttpMethod.Post, "/api/orders/guest", new
        {
            items = new[] { new { productId = product.GetProperty("id").GetInt32(), quantity = 1 } },
            fulfillment = "Pickup", guestName = "Prosleđen link", guestPhone = "0651112222"
        });
        created.EnsureSuccessStatusCode();
        var code = (await Api.Read<List<JsonElement>>(created))[0].GetProperty("trackingCode").GetString();

        var (stranger, _) = await NewCustomer(phone: "0609998888");
        var claimed = await Api.Read<JsonElement>(await stranger.Send(HttpMethod.Post, "/api/orders/claim", new { trackingCodes = new[] { code } }));
        Assert.Equal(0, claimed.GetProperty("claimed").GetInt32());

        var (owner, _) = await NewCustomer(phone: "065 111 2222");
        claimed = await Api.Read<JsonElement>(await owner.Send(HttpMethod.Post, "/api/orders/claim", new { trackingCodes = new[] { code } }));
        Assert.Equal(1, claimed.GetProperty("claimed").GetInt32());
    }

    [Fact]
    public async Task Responses_carry_security_headers() // SW10
    {
        var api = await _factory.As();
        var res = await api.Send(HttpMethod.Get, "/api/markets");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("script-src 'self'", res.Headers.GetValues("Content-Security-Policy").Single());
        // Nepostojeće /hubs i /Resources putanje ne vraćaju stranicu aplikacije (SW12)
        Assert.Equal(HttpStatusCode.NotFound, (await api.Send(HttpMethod.Get, "/hubs/nepostoji")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Send(HttpMethod.Get, "/Resources/nema.txt")).StatusCode);
    }

    // PNG sa ogromnim dimenzijama u zaglavlju, a sa samo nekoliko bajtova podataka
    private static byte[] TinyPngWithHugeDimensions(int width, int height)
    {
        var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        WriteBigEndian(ihdr, 0, width);
        WriteBigEndian(ihdr, 4, height);
        ihdr[8] = 8; ihdr[9] = 2; // 8 bita, RGB
        WriteChunk(ms, "IHDR", ihdr);
        WriteChunk(ms, "IDAT", new byte[] { 0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01 });
        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        WriteBigEndian(len, 0, data.Length);
        s.Write(len);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        var crc = new byte[4];
        WriteBigEndian(crc, 0, (int)Crc32(typeBytes.Concat(data).ToArray()));
        s.Write(crc);
    }

    private static void WriteBigEndian(byte[] b, int o, int v)
    {
        b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }
}
