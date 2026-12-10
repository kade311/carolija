using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductImagesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ImageStorageService _images;

        public ProductImagesController(AppDbContext context, ImageStorageService images)
        {
            _context = context;
            _images = images;
        }

        [HttpGet("{productId}/images")]
        public async Task<IActionResult> GetImagesByProduct(int productId)
        {
            var productExists = await _context.Products.AnyAsync(p => p.ProductId == productId);
            if (!productExists)
            {
                return NotFound("Proizvod nije pronadjen");
            }

            var images = await _context.ProductImages
                .Where(pi => pi.ProductID == productId)
                .OrderByDescending(pi => pi.IsMain)
                .ThenBy(pi => pi.ImageID)
                .Select(pi => new
                {
                    imageID = pi.ImageID,
                    imageUrl = pi.ImageUrl,
                    isMain = pi.IsMain
                })
                .ToListAsync();

            return Ok(images);
        }

        [HttpPost("{productId}")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> UploadImage(int productId, [FromForm] IFormFile? image, CancellationToken cancellationToken = default)
        {
            var productExists = await _context.Products.AnyAsync(p => p.ProductId == productId && !p.Category.IsDeleted);
            if (!productExists)
            {
                return BadRequest(new { message = "Proizvod nije pronađen ili nije dostupan." });
            }

            var validationError = ImageValidation.Validate(image);
            if (validationError is not null)
            {
                return BadRequest(new { message = validationError });
            }

            string url;
            try
            {
                url = await _images.UploadAsync(image!, "products", cancellationToken);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = $"Upload slike nije uspio ({_images.ProviderName}). {ex.Message}" });
            }

            // Prva slika proizvoda automatski postaje glavna.
            var hasMain = await _context.ProductImages.AnyAsync(pi => pi.ProductID == productId && pi.IsMain);
            var productImage = new ProductImage
            {
                ProductID = productId,
                ImageUrl = url,
                IsMain = !hasMain
            };

            _context.ProductImages.Add(productImage);
            await _context.SaveChangesAsync();

            return Ok(new { imageID = productImage.ImageID, imageUrl = productImage.ImageUrl, isMain = productImage.IsMain });
        }

        [HttpPut("{id}/set-main")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> UpdateImage(int id)
        {
            var imageToSetMain = await _context.ProductImages.FirstOrDefaultAsync(pi => pi.ImageID == id);
            if (imageToSetMain == null)
            {
                return NotFound("Slika nije pronadjena");
            }

            var currentMains = await _context.ProductImages
                .Where(pi => pi.ProductID == imageToSetMain.ProductID && pi.IsMain && pi.ImageID != id)
                .ToListAsync();
            foreach (var currentMain in currentMains)
            {
                currentMain.IsMain = false;
            }

            imageToSetMain.IsMain = true;
            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpDelete("{id}/delete-image")]
        [Authorize(Roles = Roles.Admin)]
        public async Task<IActionResult> DeleteImage(int id, CancellationToken cancellationToken = default)
        {
            var image = await _context.ProductImages.FirstOrDefaultAsync(pi => pi.ImageID == id);
            if (image == null)
            {
                return NotFound();
            }

            _context.ProductImages.Remove(image);

            // Ako je obrisana glavna slika, sljedeca slika postaje glavna.
            if (image.IsMain)
            {
                var next = await _context.ProductImages
                    .Where(pi => pi.ProductID == image.ProductID && pi.ImageID != id)
                    .OrderBy(pi => pi.ImageID)
                    .FirstOrDefaultAsync();
                if (next is not null) next.IsMain = true;
            }

            await _context.SaveChangesAsync();
            await _images.TryDeleteAsync(image.ImageUrl, cancellationToken);
            return Ok();
        }
    }
}
