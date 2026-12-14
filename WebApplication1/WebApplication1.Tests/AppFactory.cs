using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Data;

namespace WebApplication1.Tests;

/// <summary>Boots the real app against a throw-away LocalDB database (migrated, imported and demo-seeded).</summary>
public class AppFactory : WebApplicationFactory<Program>
{
    public const string Password = "Test-Passw0rd!";
    public string DbName { get; } = "AndtrTest_" + Guid.NewGuid().ToString("N");
    public Dictionary<string, string?> Extra { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, c) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Server=(localdb)\\MSSQLLocalDB;Database={DbName};Trusted_Connection=True;TrustServerCertificate=True",
                ["Seed:Demo"] = "true",
                ["Seed:DemoPassword"] = Password,
                ["Import:OnStartup"] = "true",
            };
            foreach (var kv in Extra) settings[kv.Key] = kv.Value;
            c.AddInMemoryCollection(settings);
        });
    }

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public async Task<T> WithDb<T>(Func<ApplicationDbContext, Task<T>> f)
    {
        using var scope = Services.CreateScope();
        return await f(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try { using var scope = Services.CreateScope(); scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureDeleted(); } catch { }
        }
        base.Dispose(disposing);
    }
}

public static class Http
{
    public static async Task<string> Token(HttpClient c, string url)
    {
        var html = await c.GetStringAsync(url);
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        if (!m.Success) m = Regex.Match(html, "value=\"([^\"]+)\" name=\"__RequestVerificationToken\"");
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : throw new InvalidOperationException("No antiforgery token on " + url);
    }

    public static async Task<HttpClient> LoginAsync(AppFactory f, string email, string password = AppFactory.Password)
    {
        var c = f.NewClient();
        var token = await Token(c, "/Account/Login");
        var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Email"] = email, ["Password"] = password, ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        return c;
    }

    public static async Task<HttpResponseMessage> PostAsync(HttpClient c, string tokenPage, string url, Dictionary<string, string> form)
    {
        form["__RequestVerificationToken"] = await Token(c, tokenPage);
        return await c.PostAsync(url, new FormUrlEncodedContent(form));
    }
}
