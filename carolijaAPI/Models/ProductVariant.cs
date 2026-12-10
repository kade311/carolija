using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace carolijaAPI.Models
{
    /// <summary>
    /// Veličina (varijanta) biljke s vlastitom cijenom i zalihom, npr. "Mala" / "Velika".
    /// Kad proizvod ima varijante, Product.ProductPrice je najniža cijena varijante,
    /// a Inventory.StockQuantity zbir zaliha svih varijanti (radi filtera i sortiranja).
    /// </summary>
    public class ProductVariant
    {
        public int ProductVariantID { get; set; }
        public int ProductID { get; set; }
        [ForeignKey(nameof(ProductID))]
        public Product Product { get; set; } = default!;

        [MaxLength(50)]
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
        public int SortOrder { get; set; }
    }
}
