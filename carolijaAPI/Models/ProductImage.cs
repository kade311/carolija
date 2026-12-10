using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace carolijaAPI.Models
{
    public class ProductImage
    {
        [Key] public int ImageID { get; set; }
        public int ProductID { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        [Column("isMain")]
        public bool IsMain { get; set; } = false;

        public Product? Product { get; set; }
    }
}
