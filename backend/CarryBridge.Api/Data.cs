using Microsoft.EntityFrameworkCore;

namespace CarryBridge.Api;

public sealed class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string GoogleSubject { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastLoginAt { get; set; }
}

public sealed class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<Booking> Bookings => Set<Booking>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        var a = model.Entity<Account>();
        model.Entity<BookingMessage>();
        model.Entity<Booking>().HasOne(b=>b.Requester).WithMany().HasForeignKey(b=>b.RequesterId).OnDelete(DeleteBehavior.NoAction);
        a.HasKey(x => x.Id);
        a.Property(x => x.GoogleSubject).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        a.HasIndex(x => x.GoogleSubject).IsUnique();
        a.Property(x => x.Name).HasMaxLength(200);
        a.Property(x => x.Email).HasMaxLength(320);
    }
}
