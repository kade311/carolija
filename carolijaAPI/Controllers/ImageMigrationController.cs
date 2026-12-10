using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI.Controllers
{
    /// <summary>
    /// Jednokratno prebacivanje postojećih slika (ImgBB i sl.) na Cloudinary.
    /// Sigurno je pozvati više puta: slike koje su već na Cloudinaryju se preskaču.
    /// </summary>
    [ApiController]
    [Route("api/admin/images")]
    [Authorize(Roles = Roles.Admin)]
    public class ImageMigrationController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly CloudinaryService _cloudinary;
        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<ImageMigrationController> _logger;

        public ImageMigrationController(AppDbContext context, CloudinaryService cloudinary, IHttpClientFactory httpFactory, ILogger<ImageMigrationController> logger)
        {
            _context = context;
            _cloudinary = cloudinary;
            _httpFactory = httpFactory;
            _logger = logger;
        }

        [HttpGet("status")]
        public async Task<IActionResult> Status(CancellationToken ct)
        {
            var productUrls = await _context.ProductImages.Select(i => i.ImageUrl).ToListAsync(ct);
            var categoryUrls = await _context.Categories.Where(c => c.ImageUrl != null).Select(c => c.ImageUrl!).ToListAsync(ct);
            var all = productUrls.Concat(categoryUrls).ToList();
            return Ok(new
            {
                cloudinaryConfigured = _cloudinary.IsConfigured,
                total = all.Count,
                onCloudinary = all.Count(_cloudinary.IsCloudinaryUrl),
                remaining = all.Count(u => !_cloudinary.IsCloudinaryUrl(u))
            });
        }

        /// <summary>Prebacuje do <paramref name="batchSize"/> slika po pozivu (da zahtjev ne traje predugo).</summary>
        [HttpPost("migrate-to-cloudinary")]
        public async Task<IActionResult> Migrate([FromQuery] int batchSize = 25, CancellationToken ct = default)
        {
            if (!_cloudinary.IsConfigured)
            {
                return BadRequest(new { message = "Cloudinary nije konfigurisan na serveru." });
            }
            batchSize = Math.Clamp(batchSize, 1, 100);

            var http = _httpFactory.CreateClient();
            http.Timeout = TimeSpan.FromSeconds(30);
            var migrated = 0;
            var failed = new List<object>();

            var images = (await _context.ProductImages.OrderBy(i => i.ImageID).ToListAsync(ct))
                .Where(i => !_cloudinary.IsCloudinaryUrl(i.ImageUrl))
                .Take(batchSize)
                .ToList();

            foreach (var image in images)
            {
                var newUrl = await CopyAsync(http, image.ImageUrl, "products", ct);
                if (newUrl is null) { failed.Add(new { type = "product", id = image.ImageID, productId = image.ProductID, url = image.ImageUrl }); continue; }
                image.ImageUrl = newUrl;
                migrated++;
                await _context.SaveChangesAsync(ct);
            }

            var remainingBudget = batchSize - images.Count;
            if (remainingBudget > 0)
            {
                var categories = (await _context.Categories.Where(c => c.ImageUrl != null).OrderBy(c => c.CategoryID).ToListAsync(ct))
                    .Where(c => !_cloudinary.IsCloudinaryUrl(c.ImageUrl))
                    .Take(remainingBudget)
                    .ToList();
                foreach (var category in categories)
                {
                    var newUrl = await CopyAsync(http, category.ImageUrl!, "categories", ct);
                    if (newUrl is null) { failed.Add(new { type = "category", id = category.CategoryID, url = category.ImageUrl }); continue; }
                    category.ImageUrl = newUrl;
                    migrated++;
                    await _context.SaveChangesAsync(ct);
                }
            }

            var productUrls = await _context.ProductImages.Select(i => i.ImageUrl).ToListAsync(ct);
            var categoryUrls = await _context.Categories.Where(c => c.ImageUrl != null).Select(c => c.ImageUrl!).ToListAsync(ct);
            var remaining = productUrls.Concat(categoryUrls).Count(u => !_cloudinary.IsCloudinaryUrl(u));

            return Ok(new { migrated, failed, remaining });
        }

        private async Task<string?> CopyAsync(HttpClient http, string url, string folder, CancellationToken ct)
        {
            try
            {
                using var response = await http.GetAsync(url, ct);
                if (!response.IsSuccessStatusCode) return null;
                var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
                if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                if (bytes.Length == 0) return null;
                var fileName = Path.GetFileName(new Uri(url).AbsolutePath);
                return await _cloudinary.UploadAsync(bytes, fileName, contentType, folder, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Prebacivanje slike {Url} nije uspjelo", url);
                return null;
            }
        }
    }
}
