using System.ComponentModel.DataAnnotations;

namespace carolijaAPI.Models
{
    public class Category
    {
        public int CategoryID { get; set; }

        [MaxLength(100)]
        public string? CategoryName { get; set; }

        [MaxLength(1000)]
        public string? CategoryDescription { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        public bool IsDeleted { get; set; } = false;
        public ICollection<Product>? Products { get; set; }
    }
}
