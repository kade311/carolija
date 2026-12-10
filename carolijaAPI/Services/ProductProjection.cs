using System.Linq.Expressions;
using carolijaAPI.Models;

namespace carolijaAPI.Services;

/// <summary>
/// Projekcija proizvoda direktno u DTO na nivou SQL upita (bez ucitavanja cijelih entiteta i Include-ova).
/// </summary>
public static class ProductProjection
{
    public static readonly Expression<Func<Product, ProductDto>> ToDto = p => new ProductDto
    {
        ProductId = p.ProductId,
        CategoryID = p.CategoryID,
        CategoryName = p.Category.CategoryName,
        ProductName = p.ProductName,
        ProductDescription = p.ProductDescription,
        ProductPrice = p.ProductPrice,
        Available = p.Available,
        LightRequirement = p.LightRequirement == null || p.LightRequirement == "" ? "Indirect" : p.LightRequirement,
        WateringRequirement = p.WateringRequirement == null || p.WateringRequirement == "" ? "Moderate" : p.WateringRequirement,
        IsPetFriendly = p.IsPetFriendly,
        StockQuantity = p.Inventories.Select(i => (int?)i.StockQuantity).FirstOrDefault() ?? 0,
        CreatedAt = p.CreatedAt,
        ProductImages = p.ProductImages
            .OrderByDescending(img => img.IsMain)
            .ThenBy(img => img.ImageID)
            .Select(img => new ProductImageDto
            {
                ImageID = img.ImageID,
                ImageUrl = img.ImageUrl,
                IsMain = img.IsMain
            })
            .ToList(),
        Variants = p.Variants
            .OrderBy(v => v.SortOrder)
            .ThenBy(v => v.ProductVariantID)
            .Select(v => new ProductVariantDto
            {
                Id = v.ProductVariantID,
                Name = v.Name,
                Price = v.Price,
                StockQuantity = v.StockQuantity
            })
            .ToList()
    };

    public static IQueryable<ProductDto> SelectDto(this IQueryable<Product> query) => query.Select(ToDto);

    /// <summary>Javno vidljivi proizvodi: dostupni i u aktivnoj kategoriji.</summary>
    public static IQueryable<Product> PubliclyVisible(this IQueryable<Product> query) =>
        query.Where(p => p.Available && !p.Category.IsDeleted);
}
