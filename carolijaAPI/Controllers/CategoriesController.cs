using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ImageStorageService _images;

        public CategoriesController(AppDbContext context, ImageStorageService images)
        {
            _context = context;
            _images = images;
        }

        [HttpGet]
        public async Task<IActionResult> GetCategories()
        {
            var categories = await _context.Categories.AsNoTracking()
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.CategoryName)
                .Select(c => new CategoryDto
                {
                    CategoryID = c.CategoryID,
                    CategoryName = c.CategoryName,
                    CategoryDescription = c.CategoryDescription,
                    ImageUrl = c.ImageUrl,
                    IsDeleted = c.IsDeleted,
                    ProductCount = c.Products!.Count(p => p.Available)
                })
                .ToListAsync();

            return Ok(categories);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetCategory(int id)
        {
            var category = await _context.Categories
                .Where(c => c.CategoryID == id && !c.IsDeleted)
                .Select(c => new CategoryDto
                {
                    CategoryID = c.CategoryID,
                    CategoryName = c.CategoryName,
                    CategoryDescription = c.CategoryDescription,
                    ImageUrl = c.ImageUrl,
                    IsDeleted = c.IsDeleted
                })
                .FirstOrDefaultAsync();

            if (category == null)
            {
                return NotFound();
            }

            return Ok(category);
        }

        [HttpGet("admin/{id}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> GetCategoryAdmin(int id)
        {
            var category = await _context.Categories
                .Select(c => new CategoryDto
                {
                    CategoryID = c.CategoryID,
                    CategoryName = c.CategoryName,
                    CategoryDescription = c.CategoryDescription,
                    ImageUrl = c.ImageUrl,
                    IsDeleted = c.IsDeleted
                })
                .FirstOrDefaultAsync(c => c.CategoryID == id);

            if (category == null)
            {
                return NotFound();
            }

            return Ok(category);
        }

        [HttpGet("admin")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> GetCategoriesWithDeleted()
        {
            var categories = await _context.Categories.AsNoTracking()
                .OrderBy(c => c.IsDeleted).ThenBy(c => c.CategoryName)
                .Select(c => new
                {
                    categoryID = c.CategoryID,
                    categoryName = c.CategoryName,
                    categoryDescription = c.CategoryDescription,
                    imageUrl = c.ImageUrl,
                    isDeleted = c.IsDeleted,
                    productCount = c.Products!.Count(),
                    availableProductCount = c.Products!.Count(p => p.Available)
                })
                .ToListAsync();

            return Ok(categories);
        }

        [HttpPost]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> CreateCategory([FromForm] CategoryRequest request, [FromForm] IFormFile? image)
        {
            if (image is not null)
            {
                var validationError = ImageValidation.Validate(image);
                if (validationError is not null)
                {
                    return BadRequest(new { message = validationError });
                }
            }

            string? url = null;
            if (image is not null)
            {
                try { url = await _images.UploadAsync(image, "categories", HttpContext.RequestAborted); }
                catch (InvalidOperationException ex) { return BadRequest(new { message = $"Upload slike kategorije nije uspio. {ex.Message}" }); }
            }

            var category = new Category
            {
                CategoryName = request.Name.Trim(),
                CategoryDescription = request.Description?.Trim(),
                ImageUrl = url
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetCategory), new { id = category.CategoryID }, ToDto(category));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> UpdateCategory(int id, [FromForm] CategoryRequest request, [FromForm] IFormFile? image)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            if (image is not null)
            {
                var validationError = ImageValidation.Validate(image);
                if (validationError is not null)
                {
                    return BadRequest(new { message = validationError });
                }
            }

            category.CategoryName = request.Name.Trim();
            category.CategoryDescription = request.Description?.Trim();

            if (image is not null && image.Length > 0)
            {
                var oldUrl = category.ImageUrl;
                try { category.ImageUrl = await _images.UploadAsync(image, "categories", HttpContext.RequestAborted); }
                catch (InvalidOperationException ex) { return BadRequest(new { message = $"Upload slike kategorije nije uspio. {ex.Message}" }); }
                await _context.SaveChangesAsync();
                await _images.TryDeleteAsync(oldUrl, HttpContext.RequestAborted);
                return Ok(ToDto(category));
            }

            await _context.SaveChangesAsync();
            return Ok(ToDto(category));
        }

        [HttpPut("restore/{id}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> RestoreCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            category.IsDeleted = false;
            await _context.SaveChangesAsync();
            return Ok(ToDto(category));
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);

            if (category == null)
            {
                return NotFound();
            }

            // Proizvodi sakrivene kategorije su automatski nevidljivi u shopu (filter po Category.IsDeleted),
            // pa ne diramo njihov pojedinacni status – nakon vracanja kategorije sve je kao prije.
            category.IsDeleted = true;
            await _context.SaveChangesAsync();
            return Ok(ToDto(category));
        }

        private static CategoryDto ToDto(Category category) => new()
        {
            CategoryID = category.CategoryID,
            CategoryName = category.CategoryName,
            CategoryDescription = category.CategoryDescription,
            ImageUrl = category.ImageUrl,
            IsDeleted = category.IsDeleted
        };

        [HttpDelete("{id}/permanent")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> PermanentlyDeleteCategory(int id)
        {
            var category = await _context.Categories
                .Include(item => item.Products)
                .FirstOrDefaultAsync(item => item.CategoryID == id);
            if (category is null) return NotFound();

            var productIds = category.Products?.Select(product => product.ProductId).ToList() ?? [];
            var hasOrders = await _context.OrderItems.AnyAsync(item => productIds.Contains(item.ProductID));
            if (hasOrders)
            {
                return Conflict(new { message = "Kategorija se ne može trajno obrisati jer njeni proizvodi postoje u narudžbama." });
            }

            _context.CartItems.RemoveRange(_context.CartItems.Where(item => productIds.Contains(item.ProductID)));
            _context.Favorites.RemoveRange(_context.Favorites.Where(item => productIds.Contains(item.ProductID)));
            var imageUrls = await _context.ProductImages.Where(item => productIds.Contains(item.ProductID)).Select(item => item.ImageUrl).ToListAsync();
            if (category.ImageUrl is not null) imageUrls.Add(category.ImageUrl);
            _context.ProductImages.RemoveRange(_context.ProductImages.Where(item => productIds.Contains(item.ProductID)));
            _context.Inventories.RemoveRange(_context.Inventories.Where(item => productIds.Contains(item.ProductID)));
            _context.Products.RemoveRange(category.Products ?? []);
            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            foreach (var url in imageUrls)
            {
                await _images.TryDeleteAsync(url, CancellationToken.None);
            }
            return NoContent();
        }
    }
}
