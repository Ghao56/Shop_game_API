using GameShopApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShopApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Player> Players => Set<Player>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<Purchase> Purchases => Set<Purchase>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCharSet("utf8mb4");
        modelBuilder.UseCollation("utf8mb4_unicode_ci");

        modelBuilder.Entity<Player>(e =>
        {
            e.ToTable("Player");
            e.HasKey(x => x.PlayerId);
            e.Property(x => x.PlayerId).HasColumnType("int");
            e.Property(x => x.Username).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.DisplayName).HasColumnType("varchar(50)").IsRequired();
            e.Property(x => x.PasswordHash).HasColumnType("varchar(255)").IsRequired();
            e.Property(x => x.Gold).HasColumnType("int");
            e.Property(x => x.Role).HasColumnType("varchar(10)").IsRequired();
            e.Property(x => x.IsLocked).HasColumnType("bit(1)");
            e.Property(x => x.TokenVersion).HasColumnType("int").HasDefaultValue(0);
            e.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<Item>(e =>
        {
            e.ToTable("Item");
            e.HasKey(x => x.ItemId);
            e.Property(x => x.ItemId).HasColumnType("int");
            e.Property(x => x.ItemName).HasColumnType("varchar(50)").IsRequired();
            e.Property(x => x.Type).HasColumnType("varchar(10)").IsRequired();
            e.Property(x => x.Price).HasColumnType("int");
            e.Property(x => x.Stock).HasColumnType("int");
            e.Property(x => x.IsActive).HasColumnType("bit(1)");
            e.HasIndex(x => x.ItemName).IsUnique();
        });

        modelBuilder.Entity<Inventory>(e =>
        {
            e.ToTable("Inventory");
            e.HasKey(x => new { x.PlayerId, x.ItemId });
            e.Property(x => x.PlayerId).HasColumnType("int");
            e.Property(x => x.ItemId).HasColumnType("int");
            e.Property(x => x.Quantity).HasColumnType("int");
            e.HasOne(x => x.Player).WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Purchase>(e =>
        {
            e.ToTable("Purchase");
            e.HasKey(x => x.PurchaseId);
            e.Property(x => x.PurchaseId).HasColumnType("int");
            e.Property(x => x.PlayerId).HasColumnType("int");
            e.Property(x => x.ItemId).HasColumnType("int");
            e.Property(x => x.Quantity).HasColumnType("int");
            e.Property(x => x.UnitPrice).HasColumnType("int");
            e.Property(x => x.TotalPrice).HasColumnType("int");
            e.Property(x => x.CreatedAt).HasColumnType("datetime");
            e.HasOne(x => x.Player).WithMany().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
