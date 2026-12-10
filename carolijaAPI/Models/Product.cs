using System.ComponentModel.DataAnnotations;

namespace carolijaAPI.Models
{
    public class Product
    {
        public int ProductId { get; set; }
        public int CategoryID { get; set; }

        [MaxLength(150)]
        public string ProductName { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? ProductDescription { get; set; }

        public decimal ProductPrice { get; set; }
        public bool Available { get; set; } = true;

        [MaxLength(50)]
        public string LightRequirement { get; set; } = "Indirect";

        [MaxLength(50)]
        public string WateringRequirement { get; set; } = "Moderate";

        public bool IsPetFriendly { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public Category Category { get; set; } = default!;
        public ICollection<ProductImage> ProductImages { get; set; } = new List<ProductImage>();
        public ICollection<Inventory> Inventories { get; set; } = new List<Inventory>();
        public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    }
}
