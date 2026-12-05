using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PijacaUDzepu.API.Models;

namespace PijacaUDzepu.API.DataAccess;

public class DataContext : IdentityDbContext<User, Role, int,
    IdentityUserClaim<int>, UserRole, IdentityUserLogin<int>,
    IdentityRoleClaim<int>, IdentityUserToken<int>>
{
    public DataContext(DbContextOptions<DataContext> options) : base(options) { }

    public DbSet<Market> Markets => Set<Market>();
    public DbSet<Stall> Stalls => Set<Stall>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorUser> VendorUsers => Set<VendorUser>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<VendorInvitation> VendorInvitations => Set<VendorInvitation>();
    public DbSet<CourierProfile> CourierProfiles => Set<CourierProfile>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<CourierDecline> CourierDeclines => Set<CourierDecline>();
    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<StockAlert> StockAlerts => Set<StockAlert>();
    public DbSet<OrderRating> OrderRatings => Set<OrderRating>();
    public DbSet<MaintenanceRun> MaintenanceRuns => Set<MaintenanceRun>();
    public DbSet<OrderArchive> OrderArchives => Set<OrderArchive>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasPostgresExtension("unaccent");

        builder.Entity<UserRole>(entity =>
        {
            entity.HasOne(ur => ur.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(ur => ur.UserId)
                .IsRequired();

            entity.HasOne(ur => ur.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(ur => ur.RoleId)
                .IsRequired();
        });

        builder.Entity<VendorUser>(entity =>
        {
            entity.HasIndex(vu => new { vu.VendorId, vu.UserId }).IsUnique();

            entity.HasOne(vu => vu.Vendor)
                .WithMany(v => v.VendorUsers)
                .HasForeignKey(vu => vu.VendorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(vu => vu.User)
                .WithMany(u => u.VendorUsers)
                .HasForeignKey(vu => vu.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Product>(entity =>
        {
            entity.HasIndex(p => p.Name);
            entity.Property(p => p.Price).HasPrecision(10, 2);

            entity.HasOne(p => p.Vendor)
                .WithMany(v => v.Products)
                .HasForeignKey(p => p.VendorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SupportRequest>(entity =>
        {
            entity.HasIndex(r => new { r.IsResolved, r.CreatedAt });

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);
        });

        builder.Entity<CourierDecline>(entity =>
        {
            entity.HasIndex(d => new { d.OrderId, d.CourierId }).IsUnique();

            entity.HasOne(d => d.Order)
                .WithMany()
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.Courier)
                .WithMany()
                .HasForeignKey(d => d.CourierId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Favorite>(entity =>
        {
            entity.HasIndex(f => new { f.UserId, f.ProductId }).IsUnique().HasFilter("\"ProductId\" IS NOT NULL");
            entity.HasIndex(f => new { f.UserId, f.VendorId }).IsUnique().HasFilter("\"VendorId\" IS NOT NULL");
            entity.HasOne(f => f.User).WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(f => f.Product).WithMany().HasForeignKey(f => f.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(f => f.Vendor).WithMany().HasForeignKey(f => f.VendorId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StockAlert>(entity =>
        {
            entity.HasIndex(a => new { a.UserId, a.ProductId }).IsUnique();
            entity.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(a => a.Product).WithMany().HasForeignKey(a => a.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrderRating>(entity =>
        {
            entity.HasIndex(r => r.OrderId).IsUnique();
            entity.HasOne(r => r.Order).WithOne(o => o.Rating).HasForeignKey<OrderRating>(r => r.OrderId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(r => r.VendorId);
        });

        builder.Entity<PasswordReset>(entity =>
        {
            entity.HasIndex(r => r.TokenHash).IsUnique();

            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DeviceToken>(entity =>
        {
            entity.HasIndex(d => d.Token).IsUnique();

            entity.HasOne(d => d.User)
                .WithMany(u => u.DeviceTokens)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CourierProfile>(entity =>
        {
            entity.HasIndex(c => c.UserId).IsUnique();

            entity.HasOne(c => c.User)
                .WithOne(u => u.CourierProfile)
                .HasForeignKey<CourierProfile>(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(entity =>
        {
            entity.HasIndex(o => o.CheckoutId);
            // Čišćenje, arhiva i izveštaji traže po datumu
            entity.HasIndex(o => o.CreatedAt);
            entity.Property(o => o.TotalAmount).HasPrecision(10, 2);
            entity.Property(o => o.DeliveryFee).HasPrecision(10, 2);
            entity.Ignore(o => o.IsGuestOrder);

            entity.HasOne(o => o.Customer)
                .WithMany(u => u.Orders)
                .HasForeignKey(o => o.CustomerId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);

            entity.HasOne(o => o.Courier)
                .WithMany()
                .HasForeignKey(o => o.CourierId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            entity.HasOne(o => o.ClosedByAdmin)
                .WithMany()
                .HasForeignKey(o => o.ClosedByAdminId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            entity.HasIndex(o => o.CourierId);
            entity.HasIndex(o => o.TrackingCode);

            entity.HasOne(o => o.Vendor)
                .WithMany(v => v.Orders)
                .HasForeignKey(o => o.VendorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderItem>(entity =>
        {
            entity.Property(oi => oi.UnitPrice).HasPrecision(10, 2);
            entity.Property(oi => oi.TotalPrice).HasPrecision(10, 2);
            entity.Property(oi => oi.Quantity).HasPrecision(10, 3);

            entity.HasOne(oi => oi.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(oi => oi.Product)
                .WithMany()
                .HasForeignKey(oi => oi.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Market>(entity =>
        {
            entity.HasIndex(m => m.Name);
        });

        builder.Entity<Stall>(entity =>
        {
            entity.HasIndex(s => new { s.MarketId, s.Label }).IsUnique();

            entity.HasOne(s => s.Market)
                .WithMany(m => m.Stalls)
                .HasForeignKey(s => s.MarketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VendorInvitation>(entity =>
        {
            entity.HasIndex(vi => vi.Token).IsUnique();

            entity.HasOne(vi => vi.Vendor)
                .WithMany()
                .HasForeignKey(vi => vi.VendorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Vendor>(entity =>
        {
            entity.HasIndex(v => v.Name);

            entity.Property(v => v.DeliverySchedule)
                .HasColumnType("jsonb");
            entity.Property(v => v.OpeningHours)
                .HasColumnType("jsonb");
            entity.Property(v => v.ClosedDates)
                .HasColumnType("jsonb");

            entity.HasOne(v => v.Market)
                .WithMany(m => m.Vendors)
                .HasForeignKey(v => v.MarketId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(v => v.Stall)
                .WithMany(s => s.Vendors)
                .HasForeignKey(v => v.StallId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Održavanje baze (DataRetentionService)
        builder.Entity<MaintenanceRun>(entity =>
        {
            entity.HasIndex(r => r.StartedAt);
            entity.Property(r => r.Summary).HasMaxLength(2000);
            entity.Property(r => r.Error).HasMaxLength(2000);
        });
        builder.Entity<OrderArchive>(entity =>
        {
            entity.HasIndex(a => a.Month);
            entity.Property(a => a.GoodsTotal).HasColumnType("numeric(14,2)");
            entity.Property(a => a.DeliveryFees).HasColumnType("numeric(14,2)");
            entity.Property(a => a.Vendors).HasColumnType("jsonb");
            entity.Property(a => a.FileKey).HasMaxLength(300);
        });
    }
}
