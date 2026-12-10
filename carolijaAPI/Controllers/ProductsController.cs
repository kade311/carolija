using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ProductsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<PagedResultDto<ProductDto>>> GetProducts(
            [FromQuery] int? categoryId = null,
            [FromQuery] string? search = null,
            [FromQuery] decimal? minPrice = null,
            [FromQuery] decimal? maxPrice = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool? petFriendly = null,
            [FromQuery] string? lightRequirement = null,
            [FromQuery] string? wateringRequirement = null,
            [FromQuery] bool? inStock = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            pageNumber = Math.Max(pageNumber, 1);
            pageSize = Math.Clamp(pageSize, 1, 50);

            var query = _context.Products.AsNoTracking().PubliclyVisible();
            query = ApplyProductFilters(query, categoryId, search, minPrice, maxPrice, petFriendly, lightRequirement, wateringRequirement, inStock);
            query = ApplySorting(query, sortBy);

            return Ok(await ToPagedResult(query, pageNumber, pageSize, cancellationToken));
        }

        [HttpGet("category/{categoryId:int}")]
        public async Task<ActionResult<PagedResultDto<ProductDto>>> GetProductsByCategoryId(
            int categoryId,
            [FromQuery] string? search = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            return await GetProducts(categoryId: categoryId, search: search, sortBy: "name_asc", pageNumber: pageNumber, pageSize: pageSize, cancellationToken: cancellationToken);
        }

        [HttpGet("admin/category/{categoryId:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<ActionResult<PagedResultDto<ProductDto>>> GetProductsByCategoryIdAdmin(
            int categoryId,
            [FromQuery] string? search = null,
            [FromQuery] string? sortBy = null,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            pageNumber = Math.Max(pageNumber, 1);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.Products.AsNoTracking().Where(p => p.CategoryID == categoryId);
            query = ApplyProductFilters(query, null, search, null, null, null, null, null, null);
            query = ApplySorting(query, sortBy ?? "name_asc");

            return Ok(await ToPagedResult(query, pageNumber, pageSize, cancellationToken));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetProduct(int id, CancellationToken cancellationToken = default)
        {
            var dto = await _context.Products.AsNoTracking()
                .PubliclyVisible()
                .Where(p => p.ProductId == id)
                .SelectDto()
                .FirstOrDefaultAsync(cancellationToken);

            return dto is null ? NotFound() : Ok(dto);
        }

        /// <summary>Admin pregled proizvoda – radi i za sakrivene proizvode.</summary>
        [HttpGet("admin/{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> GetProductAdmin(int id, CancellationToken cancellationToken)
        {
            var dto = await _context.Products.AsNoTracking()
                .Where(p => p.ProductId == id)
                .SelectDto()
                .FirstOrDefaultAsync(cancellationToken);

            return dto is null ? NotFound() : Ok(dto);
        }

        /// <summary>Slicni proizvodi iz iste kategorije.</summary>
        [HttpGet("{id:int}/related")]
        public async Task<IActionResult> GetRelated(int id, [FromQuery] int count = 4, CancellationToken cancellationToken = default)
        {
            count = Math.Clamp(count, 1, 12);
            var categoryId = await _context.Products.Where(p => p.ProductId == id).Select(p => (int?)p.CategoryID).FirstOrDefaultAsync(cancellationToken);
            if (categoryId is null) return NotFound();

            var related = await _context.Products.AsNoTracking()
                .PubliclyVisible()
                .Where(p => p.CategoryID == categoryId && p.ProductId != id)
                .OrderByDescending(p => p.Inventories.Any(i => i.StockQuantity > 0))
                .ThenByDescending(p => p.CreatedAt)
                .Take(count)
                .SelectDto()
                .ToListAsync(cancellationToken);

            return Ok(related);
        }

        [HttpGet("latest")]
        public async Task<IActionResult> GetLatestProducts([FromQuery] int arraySize = 15, CancellationToken cancellationToken = default)
        {
            arraySize = Math.Clamp(arraySize, 1, 50);

            var products = await _context.Products.AsNoTracking()
                .PubliclyVisible()
                .OrderByDescending(p => p.CreatedAt)
                .Take(arraySize)
                .SelectDto()
                .ToListAsync(cancellationToken);

            return Ok(products);
        }

        [HttpPost]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> CreateProduct([FromForm] ProductRequest request, CancellationToken cancellationToken)
        {
            var categoryExists = await _context.Categories.AnyAsync(c => c.CategoryID == request.CategoryId && !c.IsDeleted, cancellationToken);
            if (!categoryExists)
            {
                return BadRequest(new { message = "Odabrana kategorija ne postoji ili je obrisana." });
            }

            var now = DateTime.UtcNow;
            var product = new Product
            {
                ProductName = request.Name.Trim(),
                ProductDescription = request.Description?.Trim(),
                ProductPrice = request.Price,
                CategoryID = request.CategoryId,
                LightRequirement = request.LightRequirement.Trim(),
                WateringRequirement = request.WateringRequirement.Trim(),
                IsPetFriendly = request.IsPetFriendly,
                CreatedAt = now,
                // "Available" je vidljivost u shopu; rasprodani proizvodi se prikazuju kao "Rasprodano".
                Available = true,
                Inventories = new List<Inventory>
                {
                    new() { StockQuantity = request.StockQuantity, LastUpdated = now }
                }
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync(cancellationToken);

            var dto = await _context.Products.AsNoTracking().Where(p => p.ProductId == product.ProductId).SelectDto().FirstAsync(cancellationToken);
            return CreatedAtAction(nameof(GetProductAdmin), new { id = product.ProductId }, dto);
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> UpdateProduct(int id, [FromForm] UpdateProductRequest request, CancellationToken cancellationToken)
        {
            var product = await _context.Products.Include(p => p.Inventories).FirstOrDefaultAsync(p => p.ProductId == id, cancellationToken);
            if (product == null)
            {
                return NotFound();
            }

            if (request.CategoryId is int newCategoryId && newCategoryId != product.CategoryID)
            {
                if (!await _context.Categories.AnyAsync(c => c.CategoryID == newCategoryId && !c.IsDeleted, cancellationToken))
                {
                    return BadRequest(new { message = "Odabrana kategorija ne postoji ili je obrisana." });
                }
                product.CategoryID = newCategoryId;
            }

            product.ProductName = request.Name.Trim();
            product.ProductDescription = request.Description?.Trim();
            product.ProductPrice = request.Price;
            product.LightRequirement = request.LightRequirement.Trim();
            product.WateringRequirement = request.WateringRequirement.Trim();
            product.IsPetFriendly = request.IsPetFriendly;
            product.UpdatedAt = DateTime.UtcNow;

            var inventory = product.Inventories.FirstOrDefault();
            if (inventory is null)
            {
                product.Inventories.Add(new Inventory { StockQuantity = request.StockQuantity, LastUpdated = DateTime.UtcNow });
            }
            else
            {
                inventory.StockQuantity = request.StockQuantity;
                inventory.LastUpdated = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return Ok(await _context.Products.AsNoTracking().Where(p => p.ProductId == id).SelectDto().FirstAsync(cancellationToken));
        }

        [HttpPut("restore/{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> RestoreProduct(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
            {
                return NotFound();
            }

            if (product.Category.IsDeleted)
            {
                return BadRequest(new { message = "Proizvod se ne može vratiti dok je kategorija sakrivena." });
            }

            product.Available = true;
            product.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(new { productId = product.ProductId, available = product.Available });
        }

        [HttpDelete("{id:int}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            product.Available = false;
            product.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(new { productId = product.ProductId, available = product.Available });
        }

        [HttpPut("{id:int}/stock")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> UpdateStock(int id, [FromBody] StockRequest request, CancellationToken cancellationToken)
        {
            var productExists = await _context.Products.AnyAsync(product => product.ProductId == id, cancellationToken);
            if (!productExists) return NotFound();

            var inventory = await _context.Inventories.FirstOrDefaultAsync(item => item.ProductID == id, cancellationToken);
            if (inventory is null)
            {
                inventory = new Inventory { ProductID = id };
                _context.Inventories.Add(inventory);
            }

            inventory.StockQuantity = request.StockQuantity;
            inventory.LastUpdated = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            return Ok(new { productId = id, stockQuantity = inventory.StockQuantity });
        }

        [HttpDelete("{id:int}/permanent")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> PermanentlyDeleteProduct(int id, [FromServices] ImageStorageService images, CancellationToken cancellationToken)
        {
            var product = await _context.Products
                .Include(item => item.ProductImages)
                .Include(item => item.Inventories)
                .FirstOrDefaultAsync(item => item.ProductId == id, cancellationToken);
            if (product is null) return NotFound();

            var hasOrders = await _context.OrderItems.AnyAsync(item => item.ProductID == id, cancellationToken);
            if (hasOrders)
            {
                return Conflict(new { message = "Proizvod se ne može trajno obrisati jer postoji u narudžbama. Možete ga sakriti." });
            }

            _context.Favorites.RemoveRange(_context.Favorites.Where(item => item.ProductID == id));
            _context.CartItems.RemoveRange(_context.CartItems.Where(item => item.ProductID == id));
            _context.ProductImages.RemoveRange(product.ProductImages);
            _context.Inventories.RemoveRange(product.Inventories);
            _context.Products.Remove(product);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var url in product.ProductImages.Select(i => i.ImageUrl))
            {
                await images.TryDeleteAsync(url, CancellationToken.None);
            }
            return NoContent();
        }

        private static async Task<PagedResultDto<ProductDto>> ToPagedResult(IQueryable<Product> query, int pageNumber, int pageSize, CancellationToken cancellationToken)
        {
            var totalCount = await query.CountAsync(cancellationToken);
            var items = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .SelectDto()
                .ToListAsync(cancellationToken);

            return new PagedResultDto<ProductDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }

        private IQueryable<Product> ApplyProductFilters(
            IQueryable<Product> query,
            int? categoryId,
            string? search,
            decimal? minPrice,
            decimal? maxPrice,
            bool? petFriendly,
            string? lightRequirement,
            string? wateringRequirement,
            bool? inStock)
        {
            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryID == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var words = search.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8);
                var isNpgsql = _context.Database.IsNpgsql();
                foreach (var word in words)
                {
                    if (isNpgsql)
                    {
                        // ILIKE: case-insensitive pretraga bez ToLower() nad svakim redom.
                        var pattern = $"%{EscapeLike(word)}%";
                        query = query.Where(p => EF.Functions.ILike(p.ProductName, pattern) ||
                                                 (p.ProductDescription != null && EF.Functions.ILike(p.ProductDescription, pattern)));
                    }
                    else
                    {
                        var lower = word.ToLower();
                        query = query.Where(p => p.ProductName.ToLower().Contains(lower));
                    }
                }
            }

            if (minPrice.HasValue)
            {
                query = query.Where(p => p.ProductPrice >= minPrice.Value);
            }

            if (maxPrice.HasValue)
            {
                query = query.Where(p => p.ProductPrice <= maxPrice.Value);
            }

            if (petFriendly == true)
            {
                query = query.Where(p => p.IsPetFriendly);
            }

            if (!string.IsNullOrWhiteSpace(lightRequirement))
            {
                query = query.Where(p => p.LightRequirement == lightRequirement);
            }

            if (!string.IsNullOrWhiteSpace(wateringRequirement))
            {
                query = query.Where(p => p.WateringRequirement == wateringRequirement);
            }

            if (inStock == true)
            {
                query = query.Where(p => p.Inventories.Any(i => i.StockQuantity > 0));
            }

            return query;
        }

        private static string EscapeLike(string value) =>
            value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        private static IQueryable<Product> ApplySorting(IQueryable<Product> query, string? sortBy)
        {
            return sortBy switch
            {
                "price_asc" => query.OrderBy(p => p.ProductPrice).ThenBy(p => p.ProductId),
                "price_desc" => query.OrderByDescending(p => p.ProductPrice).ThenBy(p => p.ProductId),
                "name_asc" => query.OrderBy(p => p.ProductName).ThenBy(p => p.ProductId),
                "name_desc" => query.OrderByDescending(p => p.ProductName).ThenBy(p => p.ProductId),
                "newest" => query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.ProductId),
                _ => query.OrderByDescending(p => p.ProductId)
            };
        }
    }
}
