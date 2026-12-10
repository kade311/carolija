using carolijaAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace carolijaAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController : ControllerBase
{
    public const int MaxQuantityPerItem = 100;

    private readonly AppDbContext _context;

    public CartController(AppDbContext context) => _context = context;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> GetCart(CancellationToken cancellationToken)
    {
        var cartId = await _context.Carts.Where(c => c.UserID == UserId).Select(c => (int?)c.CartID).FirstOrDefaultAsync(cancellationToken);
        return Ok(await MapCart(cartId, cancellationToken));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem(CartItemRequest request, CancellationToken cancellationToken)
    {
        var product = await _context.Products
            .Where(p => p.ProductId == request.ProductId && p.Available && !p.Category.IsDeleted)
            .Select(p => new
            {
                p.ProductId,
                Stock = p.Inventories.Select(i => (int?)i.StockQuantity).FirstOrDefault(),
                HasVariants = p.Variants.Any()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (product is null) return NotFound(new { message = "Proizvod nije pronađen ili nije dostupan." });

        int? stock = product.Stock;
        int? variantId = null;
        if (product.HasVariants)
        {
            if (request.VariantId is null) return BadRequest(new { message = "Odaberite veličinu." });
            var variant = await _context.ProductVariants
                .Where(v => v.ProductVariantID == request.VariantId && v.ProductID == request.ProductId)
                .Select(v => new { v.ProductVariantID, v.StockQuantity })
                .FirstOrDefaultAsync(cancellationToken);
            if (variant is null) return BadRequest(new { message = "Odabrana veličina ne postoji." });
            variantId = variant.ProductVariantID;
            stock = variant.StockQuantity;
        }

        var cart = await GetOrCreateCart(cancellationToken);
        var item = await _context.CartItems.FirstOrDefaultAsync(
            i => i.CartID == cart.CartID && i.ProductID == request.ProductId && i.VariantID == variantId, cancellationToken);
        var desired = Math.Min((item?.Quantity ?? 0) + request.Quantity, MaxQuantityPerItem);

        if (stock is int available && desired > available)
        {
            if (available <= 0) return BadRequest(new { message = "Proizvod je rasprodan." });
            return BadRequest(new { message = $"Na stanju je samo {available} kom." });
        }

        if (item is null) _context.CartItems.Add(new CartItem { CartID = cart.CartID, ProductID = request.ProductId, VariantID = variantId, Quantity = desired });
        else item.Quantity = desired;

        await _context.SaveChangesAsync(cancellationToken);
        return Ok(await MapCart(cart.CartID, cancellationToken));
    }

    /// <summary>Mijenja količinu stavke (po id-u stavke košarice).</summary>
    [HttpPut("items/{itemId:int}")]
    public async Task<IActionResult> UpdateItem(int itemId, CartQuantityRequest request, CancellationToken cancellationToken)
    {
        var item = await _context.CartItems
            .Include(i => i.Variant)
            .FirstOrDefaultAsync(i => i.CartItemID == itemId && i.Cart.UserID == UserId, cancellationToken);
        if (item is null) return NotFound(new { message = "Stavka nije u košarici." });

        var stock = item.Variant is not null
            ? item.Variant.StockQuantity
            : await _context.Inventories.Where(i => i.ProductID == item.ProductID).Select(i => (int?)i.StockQuantity).FirstOrDefaultAsync(cancellationToken);
        if (stock is int available && request.Quantity > available)
        {
            return BadRequest(new { message = $"Na stanju je samo {available} kom." });
        }

        item.Quantity = request.Quantity;
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(await MapCart(item.CartID, cancellationToken));
    }

    [HttpDelete("items/{itemId:int}")]
    public async Task<IActionResult> RemoveItem(int itemId, CancellationToken cancellationToken)
    {
        var cartId = await _context.Carts.Where(c => c.UserID == UserId).Select(c => (int?)c.CartID).FirstOrDefaultAsync(cancellationToken);
        if (cartId is not null)
        {
            await _context.CartItems.Where(i => i.CartID == cartId && i.CartItemID == itemId).ExecuteDeleteAsync(cancellationToken);
        }
        return Ok(await MapCart(cartId, cancellationToken));
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        var cartId = await _context.Carts.Where(c => c.UserID == UserId).Select(c => (int?)c.CartID).FirstOrDefaultAsync(cancellationToken);
        if (cartId is not null)
        {
            await _context.CartItems.Where(i => i.CartID == cartId).ExecuteDeleteAsync(cancellationToken);
        }
        return Ok(await MapCart(cartId, cancellationToken));
    }

    private async Task<Cart> GetOrCreateCart(CancellationToken cancellationToken)
    {
        var cart = await _context.Carts.FirstOrDefaultAsync(c => c.UserID == UserId, cancellationToken);
        if (cart is not null) return cart;

        cart = new Cart { UserID = UserId };
        _context.Carts.Add(cart);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return cart;
        }
        catch (DbUpdateException)
        {
            // Paralelni zahtjev je vec kreirao kosaricu (unique index na UserID).
            _context.Entry(cart).State = EntityState.Detached;
            return await _context.Carts.FirstAsync(c => c.UserID == UserId, cancellationToken);
        }
    }

    private async Task<object> MapCart(int? cartId, CancellationToken cancellationToken)
    {
        if (cartId is null) return new { items = Array.Empty<object>(), total = 0m, itemCount = 0 };

        var items = await _context.CartItems.AsNoTracking()
            .Where(i => i.CartID == cartId)
            .OrderBy(i => i.CartItemID)
            .Select(i => new
            {
                itemId = i.CartItemID,
                productId = i.ProductID,
                variantId = i.VariantID,
                variantName = i.Variant != null ? i.Variant.Name : null,
                quantity = i.Quantity,
                product = new
                {
                    productId = i.Product.ProductId,
                    productName = i.Product.ProductName,
                    productPrice = i.Variant != null ? i.Variant.Price : i.Product.ProductPrice,
                    available = i.Product.Available && !i.Product.Category.IsDeleted,
                    stockQuantity = i.Variant != null ? i.Variant.StockQuantity : (i.Product.Inventories.Select(inv => (int?)inv.StockQuantity).FirstOrDefault() ?? 0),
                    imageUrl = i.Product.ProductImages.OrderByDescending(x => x.IsMain).ThenBy(x => x.ImageID).Select(x => x.ImageUrl).FirstOrDefault()
                }
            })
            .ToListAsync(cancellationToken);

        return new
        {
            items,
            total = items.Where(i => i.product.available).Sum(i => i.quantity * i.product.productPrice),
            itemCount = items.Sum(i => i.quantity)
        };
    }
}
