using System.Security.Claims;
using System.Threading.RateLimiting;
using CarryBridge.Api;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
var local = builder.Environment.IsDevelopment();
var azureHost = Environment.GetEnvironmentVariable("WEBSITE_HOSTNAME");
if (!local)
{
    if (!builder.Environment.IsProduction() || string.IsNullOrEmpty(azureHost) ||
        !azureHost.EndsWith(".azurewebsites.net", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Expected Azure App Service with its default hostname.");
    builder.Configuration["AllowedHosts"] = azureHost;
}
var connection = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Set ConnectionStrings:Default using dotnet user-secrets. See README.md.");
var google = builder.Configuration.GetSection("Authentication:Google");
var configured = !string.IsNullOrWhiteSpace(google["ClientId"]) && !string.IsNullOrWhiteSpace(google["ClientSecret"]);
if (!local && (!configured || new SqlConnectionStringBuilder(connection).Authentication != SqlAuthenticationMethod.ActiveDirectoryManagedIdentity))
    throw new InvalidOperationException("Configure Google credentials and SQL Managed Identity in App Service.");
builder.Services.AddDbContext<AppDb>(o => o.UseSqlServer(connection, sql => sql.CommandTimeout(90)));
builder.Services.AddOpenApi();
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-CSRF-TOKEN";
    o.Cookie.Name = "__Host-carrybridge-csrf";
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var auth = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "__Host-carrybridge-session";
        o.Cookie.HttpOnly = true;
        o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromHours(1);
        o.SlidingExpiration = false;
        o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        o.Events.OnValidatePrincipal = async c =>
        {
            var db = c.HttpContext.RequestServices.GetRequiredService<AppDb>();
            if (!Guid.TryParse(c.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
                !await db.Accounts.AnyAsync(x => x.Id == id, c.HttpContext.RequestAborted))
            {
                c.RejectPrincipal();
                await c.HttpContext.SignOutAsync();
            }
        };
    });
if (configured)
    auth.AddOpenIdConnect("Google", o =>
    {
        o.Authority = "https://accounts.google.com";
        o.ClientId = google["ClientId"]!;
        o.ClientSecret = google["ClientSecret"]!;
        o.ResponseType = "code";
        o.ResponseMode = "query";
        o.UsePkce = true;
        o.MapInboundClaims = false;
        o.SaveTokens = false;
        o.GetClaimsFromUserInfoEndpoint = false;
        o.CallbackPath = "/signin-oidc";
        o.Scope.Clear();
        o.Scope.Add("openid"); o.Scope.Add("email"); o.Scope.Add("profile");
        o.Events.OnTicketReceived = async c =>
        {
            // Issuer, signature, audience, lifetime, state/nonce and PKCE handled by OIDC middleware.
            var sub = c.Principal?.FindFirstValue("sub");
            var email = c.Principal?.FindFirstValue("email");
            var name = c.Principal?.FindFirstValue("name") ?? "";
            var verified = c.Principal?.FindFirstValue("email_verified");
            if (string.IsNullOrWhiteSpace(sub) || sub.Length > 255 || string.IsNullOrWhiteSpace(email) ||
                email.Length > 320 || name.Length > 200 || !string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase))
            { c.Fail("Required verified account claims missing."); return; }
            var db = c.HttpContext.RequestServices.GetRequiredService<AppDb>();
            var account = await db.Accounts.SingleOrDefaultAsync(x => x.GoogleSubject == sub);
            if (account is null)
            {
                account = new Account { GoogleSubject = sub, CreatedAt = DateTimeOffset.UtcNow };
                db.Accounts.Add(account);
            }
            account.Name = name; account.Email = email; account.LastLoginAt = DateTimeOffset.UtcNow;
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException e) when (e.InnerException is SqlException sql && sql.Number is 2601 or 2627)
            {
                // Two first sign-ins can race. Resolve using Google's stable subject, never email.
                db.ChangeTracker.Clear();
                account = await db.Accounts.SingleAsync(x => x.GoogleSubject == sub);
                account.Name = name; account.Email = email; account.LastLoginAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync();
            }
            // Cookie contains internal ID only, not the Google claims or tokens.
            c.Principal = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, account.Id.ToString())], "Cookies"));
        };
        o.Events.OnRemoteFailure = c =>
        { c.HandleResponse(); c.Response.Redirect("/?authError=1"); return Task.CompletedTask; };
    });

var app = builder.Build();
var revisionPath = Path.Combine(app.Environment.ContentRootPath, "revision.txt");
var revision = File.Exists(revisionPath) ? File.ReadAllText(revisionPath).Trim() : "local";
if (!local)
{
    // The existing App Service enforces HTTPS at its TLS termination boundary.
    app.Use(async (context, next) =>
    {
        if (!string.Equals(context.Request.Host.Host, azureHost, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = 400;
            return;
        }
        context.Request.Scheme = "https";
        context.Request.Host = new HostString(azureHost!);
        await next();
    });
}
app.UseExceptionHandler(error => error.Run(async c =>
{
    c.Response.StatusCode = 500;
    await c.Response.WriteAsJsonAsync(new { error = "Request failed. Check local configuration and database availability." });
}));
app.Use(async (c, next) =>
{
    c.Response.Headers["X-Content-Type-Options"] = "nosniff";
    c.Response.Headers["Referrer-Policy"] = "no-referrer";
    c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self' https://accounts.google.com";
    c.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (c.Request.Path.StartsWithSegments("/api") || c.Request.Path.StartsWithSegments("/signin-oidc"))
        c.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
// Every unsafe API request, including login/logout, must present a session-bound CSRF token.
app.Use(async (c, next) =>
{
    if (c.Request.Path.StartsWithSegments("/api") &&
        !HttpMethods.IsGet(c.Request.Method) && !HttpMethods.IsHead(c.Request.Method) && !HttpMethods.IsOptions(c.Request.Method))
    {
        try { await c.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(c); }
        catch (AntiforgeryValidationException) { c.Response.StatusCode = 400; await c.Response.WriteAsJsonAsync(new { error = "Invalid CSRF token. Reload the page." }); return; }
    }
    await next();
});
if (local) app.MapOpenApi();
app.MapTrips();
app.MapBookings();
app.MapGet("/api/v1/status", () => new { googleConfigured = configured, environment = local ? "local-development" : "azure", revision });
app.MapGet("/api/v1/auth/csrf", (HttpContext c, IAntiforgery csrf) =>
    Results.Ok(new { token = csrf.GetAndStoreTokens(c).RequestToken }));
app.MapPost("/api/v1/auth/google", () => configured
    ? (IResult)Results.Challenge(new AuthenticationProperties { RedirectUri = "/" }, ["Google"])
    : Results.Problem("Google sign-in is not configured. See README.md.", statusCode: 503))
    .RequireRateLimiting("login");
app.MapPost("/api/v1/auth/logout", async (HttpContext c) =>
{ await c.SignOutAsync(); return Results.NoContent(); }).RequireAuthorization();
app.MapGet("/api/v1/me", async (ClaimsPrincipal principal, AppDb db) =>
{
    var a = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!));
    return Results.Ok(new { a.Id, a.Name, a.Email, a.CreatedAt, a.LastLoginAt });
}).RequireAuthorization();
app.MapGet("/api/v1/me/export", async (ClaimsPrincipal principal, AppDb db) =>
{
    var a = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!));
    var trips = await db.Trips.AsNoTracking().Where(t=>t.AccountId==a.Id).Select(t=>new {t.Id,t.OriginCity,t.OriginCountry,t.DestinationCity,t.DestinationCountry,t.TravelDate,t.Kg,t.Rate,t.Currency}).ToListAsync();
    var bookings=await db.Bookings.Where(b=>b.RequesterId==a.Id || b.Trip.AccountId==a.Id)
        .Select(b=>new {b.Id,b.TripId,b.Kg,b.Items,b.Status,b.Reason}).ToListAsync();
    var messages=await db.Set<BookingMessage>().Where(m=>m.FromOwner ? m.Booking.Trip.AccountId==a.Id : m.Booking.RequesterId==a.Id)
        .Select(m=>new {m.BookingId,m.Body,m.SentAt}).ToListAsync();
    return Results.File(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {account=a,trips,bookings,messages}), "application/json", "carrybridge-account.json");
}).RequireAuthorization();
app.MapDelete("/api/v1/me", async (HttpContext c, AppDb db) =>
{
    var id = Guid.Parse(c.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    using var tx=await db.Database.BeginTransactionAsync();
    await db.Bookings.Where(b=>b.RequesterId==id).ExecuteDeleteAsync();
    await db.Accounts.Where(x => x.Id == id).ExecuteDeleteAsync();
    await tx.CommitAsync();
    await c.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();
app.MapMethods("/api/{**path}", ["GET", "POST", "PUT", "PATCH", "DELETE"], () => Results.NotFound());
app.MapFallbackToFile("index.html");
// Azure schema is installed separately by the database administrator.
if (local)
using (var scope = app.Services.CreateScope())
{
    var db=scope.ServiceProvider.GetRequiredService<AppDb>();
    await db.Database.EnsureCreatedAsync();
    if(db.Database.IsSqlServer()) await db.Database.ExecuteSqlRawAsync(TripApi.UpgradeSql);
    if(db.Database.IsSqlServer()) await db.Database.ExecuteSqlRawAsync(BookingApi.UpgradeSql);
}
app.Run();

public partial class Program { }
