using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using PijacaUDzepu.API.Middleware;

namespace PijacaUDzepu.API.Tests;

// Privremena lozinka za web stranicu (SiteLock__User / SiteLock__Password). Prava lozinka je samo na Render-u;
// ovde su izmišljene vrednosti.
public class SiteLockTests
{
    private const string User = "test-user";
    private const string Password = "test-only-password";

    private static (SiteLockMiddleware lockMw, Func<bool> passed) Create(string? user, string? password)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SiteLock:User"] = user,
            ["SiteLock:Password"] = password
        }).Build();
        var called = false;
        var mw = new SiteLockMiddleware(_ => { called = true; return Task.CompletedTask; }, config);
        return (mw, () => called);
    }

    private static DefaultHttpContext Request(string path, string? user = null, string? password = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        if (user != null)
            ctx.Request.Headers.Authorization = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
        return ctx;
    }

    [Fact]
    public async Task Without_settings_the_site_is_open()
    {
        var (mw, passed) = Create(null, null);
        Assert.False(mw.Enabled);
        await mw.InvokeAsync(Request("/home"));
        Assert.True(passed());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(User, "wrong")]
    [InlineData("someone", Password)]
    public async Task Web_page_asks_for_the_password(string? user, string? password)
    {
        var (mw, passed) = Create(User, Password);
        var ctx = Request("/home", user, password);
        await mw.InvokeAsync(ctx);
        Assert.False(passed());
        Assert.Equal(401, ctx.Response.StatusCode);
        Assert.StartsWith("Basic", ctx.Response.Headers.WWWAuthenticate.ToString());
    }

    [Fact]
    public async Task Right_password_opens_the_site()
    {
        var (mw, passed) = Create(User, Password);
        await mw.InvokeAsync(Request("/home", User, Password));
        Assert.True(passed());
    }

    // Android aplikacija ne zna za ovu lozinku: API, SignalR i slike ostaju otvoreni
    [Theory]
    [InlineData("/api/products")]
    [InlineData("/hubs/orders")]
    [InlineData("/Resources/Images/a.jpg")]
    public async Task Api_hubs_and_images_stay_open(string path)
    {
        var (mw, passed) = Create(User, Password);
        await mw.InvokeAsync(Request(path));
        Assert.True(passed());
    }
}
