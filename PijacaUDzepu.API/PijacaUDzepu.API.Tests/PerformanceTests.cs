using PijacaUDzepu.API.Helpers;

namespace PijacaUDzepu.API.Tests;

// Brzina na telefonu: kompresija odgovora i keširanje fajlova klijenta
[Collection("api")]
public class PerformanceTests
{
    private readonly ApiFactory _factory;

    public PerformanceTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Api_responses_are_compressed(string encoding)
    {
        var api = await _factory.As();
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/products?take=50");
        req.Headers.Add("X-Forwarded-For", "10.200.0.1");
        req.Headers.AcceptEncoding.ParseAdd(encoding);
        var res = await api.Http.SendAsync(req);

        res.EnsureSuccessStatusCode();
        Assert.Contains(encoding, res.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Without_accept_encoding_the_response_is_plain()
    {
        var api = await _factory.As();
        var res = await api.Send(HttpMethod.Get, "/api/products?take=5");
        Assert.Empty(res.Content.Headers.ContentEncoding);
    }

    [Theory]
    [InlineData("/main-FJMPKS4H.js", StaticCache.Immutable)]
    [InlineData("/chunk-26VE5LOM.js", StaticCache.Immutable)]
    [InlineData("/styles-O5QMKA3D.css", StaticCache.Immutable)]
    [InlineData("/media/inter-latin-wght-normal-NRMW37G5.woff2", StaticCache.Immutable)]
    [InlineData("/ionic/p-0517aec4.entry.js", StaticCache.Immutable)]
    [InlineData("/Resources/Images/product_5_3f2a.jpg", StaticCache.Immutable)]
    [InlineData("/svg/cart-outline.svg", StaticCache.OneDay)]
    [InlineData("/assets/logo.png", StaticCache.OneDay)]
    [InlineData("/index.html", StaticCache.Revalidate)]
    [InlineData("/", StaticCache.Revalidate)]
    [InlineData("/home", StaticCache.Revalidate)]
    [InlineData("/manifest.json", StaticCache.Revalidate)]
    [InlineData("/ionic/ionic.esm.js", StaticCache.Revalidate)]
    public void Client_files_get_the_right_cache_header(string path, string expected) =>
        Assert.Equal(expected, StaticCache.For(path));
}
