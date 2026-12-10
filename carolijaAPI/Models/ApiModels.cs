using System.ComponentModel.DataAnnotations;

namespace carolijaAPI.Models
{
    public class CategoryRequest
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }
    }

    public class ProductRequest
    {
        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [Range(typeof(decimal), "0.01", "9999999")]
        public decimal Price { get; set; }

        [Range(1, int.MaxValue)]
        public int CategoryId { get; set; }

        [RegularExpression("^(Direct|Indirect|Low)$", ErrorMessage = "Nepoznata vrijednost za svjetlost.")]
        public string LightRequirement { get; set; } = "Indirect";

        [RegularExpression("^(Low|Moderate|High)$", ErrorMessage = "Nepoznata vrijednost za zalijevanje.")]
        public string WateringRequirement { get; set; } = "Moderate";
        public bool IsPetFriendly { get; set; }
        [Range(0, int.MaxValue)]
        public int StockQuantity { get; set; }

        /// <summary>
        /// Opcionalno: JSON niz veličina [{ "id": 1?, "name": "Mala", "price": 8, "stockQuantity": 5 }].
        /// Prazno/izostavljeno = proizvod bez veličina (koriste se Price i StockQuantity).
        /// </summary>
        [MaxLength(10000)]
        public string? VariantsJson { get; set; }
    }

    public class UpdateProductRequest
    {
        /// <summary>Opcionalno premjestanje proizvoda u drugu kategoriju.</summary>
        public int? CategoryId { get; set; }

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [Range(typeof(decimal), "0.01", "9999999")]
        public decimal Price { get; set; }

        [RegularExpression("^(Direct|Indirect|Low)$", ErrorMessage = "Nepoznata vrijednost za svjetlost.")]
        public string LightRequirement { get; set; } = "Indirect";

        [RegularExpression("^(Low|Moderate|High)$", ErrorMessage = "Nepoznata vrijednost za zalijevanje.")]
        public string WateringRequirement { get; set; } = "Moderate";
        public bool IsPetFriendly { get; set; }
        [Range(0, int.MaxValue)]
        public int StockQuantity { get; set; }

        /// <summary>
        /// Opcionalno: JSON niz veličina [{ "id": 1?, "name": "Mala", "price": 8, "stockQuantity": 5 }].
        /// Prazno/izostavljeno = proizvod bez veličina (koriste se Price i StockQuantity).
        /// </summary>
        [MaxLength(10000)]
        public string? VariantsJson { get; set; }
    }

    public class CategoryDto
    {
        public int CategoryID { get; set; }
        public string? CategoryName { get; set; }
        public string? CategoryDescription { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsDeleted { get; set; }
        public int ProductCount { get; set; }
    }

    public class ProductImageDto
    {
        public int ImageID { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsMain { get; set; }
    }

    public class ProductDto
    {
        public int ProductId { get; set; }
        public int CategoryID { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductDescription { get; set; }
        public decimal ProductPrice { get; set; }
        public bool Available { get; set; }
        public string LightRequirement { get; set; } = string.Empty;
        public string WateringRequirement { get; set; } = string.Empty;
        public bool IsPetFriendly { get; set; }
        public int StockQuantity { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CategoryName { get; set; }
        public ICollection<ProductImageDto> ProductImages { get; set; } = new List<ProductImageDto>();
        public ICollection<ProductVariantDto> Variants { get; set; } = new List<ProductVariantDto>();
    }

    public class ProductVariantDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
    }

    public class VariantInput
    {
        public int? Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int StockQuantity { get; set; }
    }

    public class PagedResultDto<T>
    {
        public ICollection<T> Items { get; set; } = new List<T>();
        public int TotalCount { get; set; }
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
    }

    public class ImgBbUploadResult
    {
        public string Url { get; set; } = string.Empty;
    }

    public class CartItemRequest
    {
        [Range(1, int.MaxValue)]
        public int ProductId { get; set; }

        /// <summary>Obavezno ako proizvod ima veličine.</summary>
        public int? VariantId { get; set; }

        [Range(1, 100)]
        public int Quantity { get; set; } = 1;
    }

    public class CartQuantityRequest
    {
        [Range(1, 100)]
        public int Quantity { get; set; } = 1;
    }

    public class CheckoutRequest
    {
        [Required, MaxLength(150)]
        public string CustomerName { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string Address { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(20)]
        public string? PostalCode { get; set; }

        [Required, MaxLength(30), RegularExpression(@"^[0-9+()\-\s/]{6,30}$", ErrorMessage = "Broj telefona nije ispravan.")]
        public string Phone { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Note { get; set; }

        /// <summary>Ako je true, podaci za dostavu se spremaju u profil.</summary>
        public bool SaveToProfile { get; set; }
    }

    public class OrderStatusRequest
    {
        [Required]
        public string Status { get; set; } = string.Empty;
    }

    public class ProfileRequest
    {
        [Required, MaxLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? LastName { get; set; }

        [MaxLength(250)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(20)]
        public string? PostalCode { get; set; }

        [MaxLength(30), RegularExpression(@"^[0-9+()\-\s/]{0,30}$", ErrorMessage = "Broj telefona nije ispravan.")]
        public string? Phone { get; set; }

        [MaxLength(500)]
        public string? DeliveryNote { get; set; }

        public bool NewsletterOptIn { get; set; }
    }

    public class ChangePasswordRequest
    {
        /// <summary>Nije obavezno ako korisnik jos nema lozinku (npr. prijavljen preko Google-a).</summary>
        public string? CurrentPassword { get; set; }

        [Required, MinLength(8), MaxLength(128)]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class StockRequest
    {
        [Range(0, int.MaxValue)]
        public int StockQuantity { get; set; }
    }
}
