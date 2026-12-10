using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace carolijaAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/favorites")]
public class FavoritesController : ControllerBase
{
    private readonly AppDbContext _context;
    public FavoritesController(AppDbContext context) => _context = context;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var ids = await _context.Favorites.AsNoTracking()
            .Where(f => f.UserID == UserId)
            .Select(f => f.ProductID)
            .ToListAsync(cancellationToken);
        return Ok(ids);
    }

    /// <summary>Svi omiljeni proizvodi korisnika u jednom upitu.</summary>
    [HttpGet("products")]
    public async Task<IActionResult> GetProducts(CancellationToken cancellationToken)
    {
        var products = await _context.Favorites.AsNoTracking()
            .Where(f => f.UserID == UserId)
            .OrderByDescending(f => f.FavoriteID)
            .Select(f => f.Product)
            .Where(p => !p.Category.IsDeleted)
            .SelectDto()
            .ToListAsync(cancellationToken);
        return Ok(products);
    }

    [HttpPost("{productId:int}")]
    public async Task<IActionResult> Toggle(int productId, CancellationToken cancellationToken)
    {
        var favorite = await _context.Favorites.FirstOrDefaultAsync(f => f.UserID == UserId && f.ProductID == productId, cancellationToken);
        if (favorite is null)
        {
            if (!await _context.Products.AnyAsync(p => p.ProductId == productId, cancellationToken))
            {
                return NotFound(new { message = "Proizvod nije pronađen." });
            }
            _context.Favorites.Add(new Favorite { UserID = UserId, ProductID = productId });
        }
        else
        {
            _context.Favorites.Remove(favorite);
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (favorite is null)
        {
            // Dupli klik – favorit je vec dodan paralelnim zahtjevom.
        }
        return Ok(new { isFavorite = favorite is null });
    }
}
