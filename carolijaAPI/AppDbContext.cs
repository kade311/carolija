using carolijaAPI.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductImage> ProductImages { get; set; }

        public DbSet<Favorite> Favorites { get; set; }
        public DbSet<Cart> Carts { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Inventory> Inventories { get; set; }
        public DbSet<ProductVariant> ProductVariants { get; set; }
        public DbSet<UserProfile> UserProfiles { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ApplicationUser>(user =>
            {
                user.HasOne(u => u.Profile)
                    .WithOne(p => p.User)
                    .HasForeignKey<UserProfile>(p => p.UserID)
                    .OnDelete(DeleteBehavior.Cascade);
                user.Ignore(u => u.FullName);
            });

            modelBuilder.Entity<Category>(category =>
            {
                category.HasIndex(c => c.IsDeleted);
            });

            modelBuilder.Entity<Product>(product =>
            {
                product.Property(p => p.ProductPrice).HasPrecision(18, 2);
                product.HasIndex(p => new { p.Available, p.CategoryID });
                product.HasIndex(p => p.CreatedAt);
                product.ToTable(t => t.HasCheckConstraint("CK_Products_Price_Positive", "\"ProductPrice\" > 0"));
            });

            modelBuilder.Entity<Inventory>(inventory =>
            {
                // Jedan zapis zalihe po proizvodu.
                inventory.HasIndex(i => i.ProductID).IsUnique();
                inventory.ToTable(t => t.HasCheckConstraint("CK_Inventories_Stock_NonNegative", "\"StockQuantity\" >= 0"));
            });

            modelBuilder.Entity<Favorite>(favorite =>
            {
                favorite.HasIndex(f => new { f.UserID, f.ProductID }).IsUnique();
            });

            modelBuilder.Entity<Cart>(cart =>
            {
                cart.HasIndex(c => c.UserID).IsUnique();
            });

            modelBuilder.Entity<CartItem>(item =>
            {
                // NULLS NOT DISTINCT: proizvod bez veličine se ne smije pojaviti dvaput u istoj košarici.
                item.HasIndex(i => new { i.CartID, i.ProductID, i.VariantID }).IsUnique().AreNullsDistinct(false);
                item.HasOne(i => i.Variant).WithMany().HasForeignKey(i => i.VariantID).OnDelete(DeleteBehavior.Cascade);
                item.ToTable(t => t.HasCheckConstraint("CK_CartItems_Quantity_Positive", "\"Quantity\" > 0"));
            });

            modelBuilder.Entity<Order>(order =>
            {
                order.Property(o => o.TotalAmount).HasPrecision(18, 2);
                order.HasIndex(o => new { o.UserID, o.OrderDate });
                order.HasIndex(o => new { o.Status, o.OrderDate });
            });

            modelBuilder.Entity<OrderItem>(item =>
            {
                item.Property(oi => oi.PriceAtPurchase).HasPrecision(18, 2);
                // Proizvod koji je u narudzbi ne smije se tiho obrisati.
                item.HasOne(oi => oi.Product)
                    .WithMany()
                    .HasForeignKey(oi => oi.ProductID)
                    .OnDelete(DeleteBehavior.Restrict);
                item.HasOne(oi => oi.Variant).WithMany().HasForeignKey(oi => oi.VariantID).OnDelete(DeleteBehavior.SetNull);
                item.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity_Positive", "\"Quantity\" > 0"));
            });

            modelBuilder.Entity<ProductVariant>(variant =>
            {
                variant.Property(v => v.Price).HasPrecision(18, 2);
                variant.HasOne(v => v.Product).WithMany(p => p.Variants).HasForeignKey(v => v.ProductID).OnDelete(DeleteBehavior.Cascade);
                variant.HasIndex(v => new { v.ProductID, v.SortOrder });
                variant.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_ProductVariants_Price_Positive", "\"Price\" > 0");
                    t.HasCheckConstraint("CK_ProductVariants_Stock_NonNegative", "\"StockQuantity\" >= 0");
                });
            });

            modelBuilder.Entity<RefreshToken>(token =>
            {
                token.HasIndex(t => t.TokenHash).IsUnique();
                token.HasIndex(t => new { t.UserID, t.ExpiresAt });
            });
        }
    }
}
