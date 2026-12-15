using System.Net;
using System.Net.Http.Json;
using CarryBridge.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CarryBridge.Tests;

public sealed class Factory : WebApplicationFactory<Program>
{
    // Minimal hosting reads startup settings before ConfigureAppConfiguration runs.
    // These variables exist only in this isolated test process; never configure a real SQL connection.
    private readonly Dictionary<string, string?> previous = new();
    public Factory()
    {
        foreach (var entry in new Dictionary<string, string>
        {
            ["ConnectionStrings__Default"] = "Server=test-only;Database=test",
            ["Authentication__Google__ClientId"] = " ",
            ["Authentication__Google__ClientSecret"] = " "
        })
        {
            previous[entry.Key] = Environment.GetEnvironmentVariable(entry.Key);
            Environment.SetEnvironmentVariable(entry.Key, entry.Value);
        }
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var entry in previous) Environment.SetEnvironmentVariable(entry.Key, entry.Value);
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseContentRoot(Path.GetFullPath("../../../../../backend/CarryBridge.Api", AppContext.BaseDirectory));
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Server=test-only;Database=test",
            ["Authentication:Google:ClientId"] = "",
            ["Authentication:Google:ClientSecret"] = ""
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDb>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDb>>();
            services.RemoveAll<AppDb>();
            services.AddDbContext<AppDb>(o => o.UseInMemoryDatabase("tests-" + Guid.NewGuid()));
        });
    }
}

public sealed class ApiTests : IClassFixture<Factory>
{
    private readonly HttpClient client;
    public ApiTests(Factory factory) => client = factory.CreateClient(new WebApplicationFactoryClientOptions
    { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true });

    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/me/export")]
    [InlineData("/api/v1/bookings")]
    [InlineData("/api/v1/bookings/11111111-1111-4111-8111-111111111111/messages")]
    public async Task PrivateEndpointsRejectAnonymous(string path)
        => Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task LoginRequiresCsrf()
        => Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/auth/google", null)).StatusCode);

    [Fact]
    public async Task AnonymousCannotDelete()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/v1/me")).StatusCode);

    [Fact]
    public async Task UnknownApiIsNotSpaHtml()
        => Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/unknown")).StatusCode);

    [Fact]
    public async Task CsrfCookieIsSecureAndPrivate()
    {
        var response = await client.GetAsync("/api/v1/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie =>
            cookie.Contains("__Host-carrybridge-csrf") && cookie.Contains("secure") && cookie.Contains("httponly"));
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        Assert.NotEmpty((await response.Content.ReadFromJsonAsync<Token>())!.token);
    }

    [Fact]
    public async Task ValidCsrfReachesUnconfiguredGoogleHandler()
    {
        var token = await client.GetFromJsonAsync<Token>("/api/v1/auth/csrf");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/google");
        request.Headers.Add("X-CSRF-TOKEN", token!.token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.SendAsync(request)).StatusCode);
    }
    public sealed record Token(string token);

    [Fact]
    public void DevelopmentDatabaseUsesLocalWindowsAuthentication()
    {
        var path = Path.GetFullPath("../../../../../backend/CarryBridge.Api/appsettings.Development.json", AppContext.BaseDirectory);
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        var value = json.RootElement.GetProperty("ConnectionStrings").GetProperty("Default").GetString();
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(value);
        Assert.Equal(@".\SQLEXPRESS", sql.DataSource);
        Assert.Equal("CarryBridge", sql.InitialCatalog);
        Assert.True(sql.IntegratedSecurity);
        Assert.Empty(sql.UserID);
        Assert.Empty(sql.Password);
    }
}
