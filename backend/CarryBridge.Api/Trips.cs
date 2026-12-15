using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace CarryBridge.Api;

[Table("Trips")]
public class Trip {
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    [MaxLength(100)] public string OriginCity {get;set;}="";
    [MaxLength(100)] public string OriginCountry {get;set;}="";
    [MaxLength(100)] public string DestinationCity {get;set;}="";
    [MaxLength(100)] public string DestinationCountry {get;set;}="";
    public DateOnly TravelDate {get;set;}
    [Precision(8,2)] public decimal Kg {get;set;}
    [Precision(12,2)] public decimal Rate {get;set;}
    [MaxLength(3)] public string Currency {get;set;}="";
}
public record TripInput(string OriginCity,string OriginCountry,string DestinationCity,string DestinationCountry,DateOnly TravelDate,decimal Kg,decimal Rate,string Currency);
public static class TripApi {
    public static void MapTrips(this WebApplication app) {
        var api=app.MapGroup("/api/v1/trips").RequireAuthorization();
        api.MapGet("",async (AppDb db, ClaimsPrincipal user,string? originCity,string? originCountry,string? destinationCity,string? destinationCountry,string? traveller,DateOnly? date,decimal? minKg,decimal? maxRate,string? currency,int? page)=>{
            var today=DateOnly.FromDateTime(DateTime.UtcNow);
            var q=db.Trips.AsNoTracking().Where(t=>t.TravelDate>=today);
            if(originCity!=null) q=q.Where(t=>t.OriginCity.Contains(originCity));
            if(originCountry!=null) q=q.Where(t=>t.OriginCountry.Contains(originCountry));
            if(destinationCity!=null) q=q.Where(t=>t.DestinationCity.Contains(destinationCity));
            if(destinationCountry!=null) q=q.Where(t=>t.DestinationCountry.Contains(destinationCountry));
            if(traveller!=null) q=q.Where(t=>t.Account.Name.Contains(traveller));
            if(date!=null) q=q.Where(t=>t.TravelDate==date);
            
            if(maxRate!=null && string.IsNullOrEmpty(currency))return Results.BadRequest();
            if(currency!=null)q=q.Where(t=>t.Currency==currency);
            if(maxRate!=null)q=q.Where(t=>t.Rate<=maxRate);
            var id=Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var available=q
                .Select(t=>new {t.Id,t.OriginCity,t.OriginCountry,t.DestinationCity,t.DestinationCountry,traveller=t.Account.Name,t.TravelDate,kg=t.Kg-(db.Bookings.Where(b=>b.TripId==t.Id && (b.Status=="Accepted" || b.Status=="Confirmed")).Sum(b=>(decimal?)b.Kg)??0),t.Rate,t.Currency,mine=t.AccountId==id,
                    myRequestStatus=db.Bookings.Where(b=>b.TripId==t.Id && b.RequesterId==id && (b.Status=="Pending" || b.Status=="Accepted")).Select(b=>b.Status).FirstOrDefault() ?? "None"});
            var rows=await available.Where(t=>t.kg>0 && t.kg>=(minKg??0)).OrderBy(t=>t.TravelDate).ThenBy(t=>t.Id).Skip(20*Math.Clamp(page??0,0,100000)).Take(21).ToListAsync();
            return Results.Ok(new {items=rows.Take(20),more=rows.Count>20});
        });
        api.MapPost("",async (TripInput x,AppDb db,ClaimsPrincipal user)=>{
            if(new[]{x.OriginCity,x.OriginCountry,x.DestinationCity,x.DestinationCountry}.Any(s=>string.IsNullOrWhiteSpace(s)||s.Trim().Length>100) ||
                x.TravelDate<DateOnly.FromDateTime(DateTime.UtcNow)||x.Kg<=0||x.Kg>100||x.Rate<0||x.Rate>1000000||
                decimal.Round(x.Kg,2)!=x.Kg||decimal.Round(x.Rate,2)!=x.Rate||x.Currency is not ("PLN" or "EUR" or "INR" or "USD" or "GBP"))
                return Results.BadRequest(new {error="Check the route, travel date, weight and quote."});
            var id=Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if(!await db.Accounts.AnyAsync(a=>a.Id==id && a.Name!=""))return Results.BadRequest(new {error="Your Google account needs a display name to publish."});
            var trip=new Trip{AccountId=id, OriginCity=x.OriginCity.Trim(),OriginCountry=x.OriginCountry.Trim(),DestinationCity=x.DestinationCity.Trim(),DestinationCountry=x.DestinationCountry.Trim(),TravelDate=x.TravelDate,Kg=x.Kg,Rate=x.Rate,Currency=x.Currency};
            db.Trips.Add(trip);await db.SaveChangesAsync();return Results.Ok(new {trip.Id});
        });
        api.MapDelete("/{id:guid}",async(Guid id,AppDb db,ClaimsPrincipal user)=>{
            var owner=Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var owned=db.Trips.Where(t=>t.Id==id && t.AccountId==owner);
            var n=await owned.Where(t=>!db.Bookings.Any(b=>b.TripId==t.Id)).ExecuteDeleteAsync();
            if(n==0 && await owned.AnyAsync()) return Results.Conflict(new {error="Listings with booking records cannot be removed."});
            return n==1?Results.NoContent():Results.NotFound();
        });
    }
    // Additive bootstrap for users of the original EnsureCreated account-only database.
    public const string UpgradeSql = """
        IF OBJECT_ID(N'dbo.Trips', N'U') IS NULL
        CREATE TABLE dbo.Trips (
          Id uniqueidentifier PRIMARY KEY, AccountId uniqueidentifier NOT NULL REFERENCES dbo.Accounts(Id) ON DELETE CASCADE,
          OriginCity nvarchar(100) NOT NULL, OriginCountry nvarchar(100) NOT NULL, DestinationCity nvarchar(100) NOT NULL, DestinationCountry nvarchar(100) NOT NULL,
          TravelDate date NOT NULL, Kg decimal(8,2) NOT NULL, Rate decimal(12,2) NOT NULL, Currency nvarchar(3) NOT NULL);
        """;
}
