using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace CarryBridge.Api;

[Table("Bookings")]
public class Booking {
    public Guid Id {get;set;} = Guid.NewGuid();
    public Guid TripId {get;set;}
    public Trip Trip {get;set;} = null!;
    public Guid RequesterId {get;set;}
    public Account Requester {get;set;} = null!;
    [Precision(8,2)] public decimal Kg {get;set;}
    [MaxLength(10)] public string Status {get;set;} = "Pending";
    [MaxLength(1000)] public string? Items {get;set;}
    [MaxLength(500)] public string? Reason {get;set;}
}
[Table("BookingMessages")]
public class BookingMessage {
    public long Id {get;set;}
    public Guid BookingId {get;set;}
    public Booking Booking {get;set;} = null!;
    public bool FromOwner {get;set;}
    [MaxLength(2000)] public string Body {get;set;} = "";
    public DateTimeOffset SentAt {get;set;} = DateTimeOffset.UtcNow;
}
public record RequestWeight(decimal Kg,string? Items);
public record Decision(bool Accept,string? Reason,bool Final=false);
public record MessageBody(string Body);

public static class BookingApi {
    public static string? NextStatus(string current,bool accept,bool final) => (current,accept,final) switch {
        ("Pending",true,false) => "Accepted",
        ("Accepted",true,true) => "Confirmed",
        ("Pending" or "Accepted",false,false) => "Rejected",
        _ => null
    };
    static Guid Me(ClaimsPrincipal u) => Guid.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
    static IQueryable<Booking> Visible(AppDb db,Guid me) =>
        db.Bookings.Where(b=>b.RequesterId==me || b.Trip.AccountId==me);

    public static void MapBookings(this WebApplication app) {
        var api=app.MapGroup("/api/v1/bookings").RequireAuthorization();
        api.MapGet("",async(AppDb db,ClaimsPrincipal u)=>{
            var me=Me(u); var today=DateOnly.FromDateTime(DateTime.UtcNow);
            return await Visible(db,me).OrderBy(b=>b.Trip.TravelDate).ThenBy(b=>b.Id)
                .Select(b=>new {b.Id,b.Kg,b.Items,status=b.Trip.TravelDate<today && b.Status!="Rejected"?"Unknown":b.Status,b.Reason,b.Trip.TravelDate,b.Trip.OriginCity,b.Trip.DestinationCity,
                    owner=b.Trip.AccountId==me,other=b.RequesterId==me?b.Trip.Account.Name:b.Requester.Name}).ToListAsync();
        });
        api.MapPost("/trip/{tripId:guid}",async(Guid tripId,RequestWeight x,AppDb db,ClaimsPrincipal u)=>{
            var items=x.Items?.Trim(); if(string.IsNullOrEmpty(items)||items.Length>1000) return Results.BadRequest(new {error="Describe the items in 1–1000 characters."});
            if(x.Kg<=0 || x.Kg>100 || decimal.Round(x.Kg,2)!=x.Kg) return Results.BadRequest(new {error="Enter a positive weight with at most two decimal places."});
            var me=Me(u); var today=DateOnly.FromDateTime(DateTime.UtcNow);
            using var tx=await db.Database.BeginTransactionAsync();
            // Lock this trip until commit so requests and decisions use the same capacity snapshot.
            if(await db.Trips.Where(t=>t.Id==tripId && t.AccountId!=me && t.TravelDate>=today)
                .ExecuteUpdateAsync(s=>s.SetProperty(t=>t.Kg,t=>t.Kg))==0) return Results.BadRequest(new {error="Choose another member’s upcoming trip."});
            if(await db.Bookings.AnyAsync(b=>b.TripId==tripId && b.RequesterId==me && (b.Status=="Pending" || b.Status=="Accepted")))
                return Results.Conflict(new {error="You already have a pending request for this trip."});
            if(await Remaining(db,tripId)<x.Kg) return Results.Conflict(new {error="Not enough weight remains."});
            var b=new Booking{TripId=tripId,RequesterId=me,Kg=x.Kg,Items=items};
            db.Bookings.Add(b); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Ok(new {b.Id});
        });
        api.MapPost("/{id:guid}/decision",async(Guid id,Decision x,AppDb db,ClaimsPrincipal u)=>{
            var me=Me(u); var reason=x.Reason?.Trim();
            if(!x.Accept && (string.IsNullOrEmpty(reason)||reason.Length>500)) return Results.BadRequest(new {error="Give a rejection reason (1–500 characters)."});
            var mine=db.Bookings.Where(b=>b.Id==id && b.Trip.AccountId==me);
            var row=await mine.Select(b=>new {b.TripId,b.Kg}).SingleOrDefaultAsync();
            if(row==null) return Results.NotFound();
            using var tx=await db.Database.BeginTransactionAsync();
            var today=DateOnly.FromDateTime(DateTime.UtcNow);
            if(await db.Trips.Where(t=>t.Id==row.TripId && t.TravelDate>=today).ExecuteUpdateAsync(s=>s.SetProperty(t=>t.Kg,t=>t.Kg))==0)
                return Results.Conflict(new {error="This trip is no longer available."});
            var current=await mine.Select(b=>b.Status).SingleOrDefaultAsync();
            var next=NextStatus(current??"",x.Accept,x.Final);
            if(next==null) return Results.Conflict(new {error="The request is not at this stage. Refresh and try again."});
            if(x.Final && (!await db.Set<BookingMessage>().AnyAsync(m=>m.BookingId==id && m.FromOwner) || !await db.Set<BookingMessage>().AnyAsync(m=>m.BookingId==id && !m.FromOwner))) return Results.Conflict(new {error="Exchange a message with each other before final confirmation."});
            if(!x.Final && x.Accept && await Remaining(db,row.TripId)<row.Kg) return Results.Conflict(new {error="Not enough weight remains. Reject the request with a reason."});
            if(await mine.Where(b=>b.Status==current).ExecuteUpdateAsync(s=>s.SetProperty(b=>b.Status,next).SetProperty(b=>b.Reason,x.Accept?null:reason))==0)
                return Results.Conflict(new {error="This request was already decided."});
            await tx.CommitAsync(); return Results.NoContent();
        });
        api.MapGet("/{id:guid}/messages",async(Guid id,AppDb db,ClaimsPrincipal u)=>{
            var me=Me(u); var chat=Visible(db,me).Where(b=>b.Id==id && b.Status!="Rejected" && b.Trip.TravelDate>=DateOnly.FromDateTime(DateTime.UtcNow));
            if(!await chat.AnyAsync()) return Results.NotFound();
            return Results.Ok(await db.Set<BookingMessage>().Where(m=>chat.Any(b=>b.Id==m.BookingId)).OrderBy(m=>m.Id)
                .Select(m=>new {m.Id,m.Body,m.SentAt,mine=m.FromOwner==(m.Booking.Trip.AccountId==me)}).ToListAsync());
        });
        api.MapPost("/{id:guid}/messages",async(Guid id,MessageBody x,AppDb db,ClaimsPrincipal u)=>{
            var body=x.Body?.Trim(); if(string.IsNullOrEmpty(body)||body.Length>2000) return Results.BadRequest(new {error="Enter 1–2000 characters."});
            var me=Me(u); var b=await Visible(db,me).Where(b=>b.Id==id && b.Status!="Rejected" && b.Trip.TravelDate>=DateOnly.FromDateTime(DateTime.UtcNow)).Select(b=>new {owner=b.Trip.AccountId==me}).SingleOrDefaultAsync();
            if(b==null) return Results.NotFound();
            db.Add(new BookingMessage{BookingId=id,FromOwner=b.owner,Body=body});await db.SaveChangesAsync();return Results.NoContent();
        });
    }
    static Task<decimal> Remaining(AppDb db,Guid id)=>db.Trips.Where(t=>t.Id==id)
        .Select(t=>t.Kg-(db.Bookings.Where(b=>b.TripId==t.Id && (b.Status=="Accepted" || b.Status=="Confirmed")).Sum(b=>(decimal?)b.Kg)??0)).SingleAsync();
    public const string UpgradeSql="""
        IF OBJECT_ID(N'dbo.Bookings',N'U') IS NULL BEGIN
          CREATE TABLE dbo.Bookings(Id uniqueidentifier PRIMARY KEY,TripId uniqueidentifier NOT NULL REFERENCES dbo.Trips(Id) ON DELETE CASCADE,
            RequesterId uniqueidentifier NOT NULL REFERENCES dbo.Accounts(Id),Kg decimal(8,2) NOT NULL,Status nvarchar(10) NOT NULL,Reason nvarchar(500));
          CREATE INDEX IX_Bookings_TripId ON dbo.Bookings(TripId);
          CREATE INDEX IX_Bookings_RequesterId ON dbo.Bookings(RequesterId);
        END;
        IF COL_LENGTH('dbo.Bookings','Items') IS NULL ALTER TABLE dbo.Bookings ADD Items nvarchar(1000) NULL;
        IF OBJECT_ID(N'dbo.BookingMessages',N'U') IS NULL BEGIN
          CREATE TABLE dbo.BookingMessages(Id bigint IDENTITY PRIMARY KEY,BookingId uniqueidentifier NOT NULL REFERENCES dbo.Bookings(Id) ON DELETE CASCADE,
            FromOwner bit NOT NULL, Body nvarchar(2000) NOT NULL,SentAt datetimeoffset NOT NULL);
          CREATE INDEX IX_Messages_Booking ON dbo.BookingMessages(BookingId);
        END;
        """;
}
