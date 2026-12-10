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
            .Select(p => new { p.ProductId, Stock = p.Inventories.Select(i => (int?)i.StockQuantity).FirstOrDefault() })
            .FirstOrDefaultAsync(cancellationToken);
        if (product is null) return NotFound(new { message = "Proizvod nije pronađen ili nije dostupan." });

        var cart = await GetOrCreateCart(cancellationToken);
        var item = await _context.CartItems.FirstOrDefaultAsync(i => i.CartID == cart.CartID && i.ProductID == request.ProductId, cancellationToken);
        var desired = Math.Min((item?.Quantity ?? 0) + request.Quantity, MaxQuantityPerItem);

        if (product.Stock is int stock && desired > stock)
        {
            if (stock <= 0) return BadRequest(new { message = "Proizvod je rasprodan." });
            return BadRequest(new { message = $"Na stanju je samo {stock} kom. ovog proizvoda." });
        }

        if (item is null) _context.CartItems.Add(new CartItem { CartID = cart.CartID, ProductID = request.ProductId, Quantity = desired });
        else item.Quantity = desired;

        await _context.SaveChangesAsync(cancellationToken);
        return Ok(await MapCart(cart.CartID, cancellationToken));
    }

    [HttpPut("items/{productId:int}")]
    public async Task<IActionResult> UpdateItem(int productId, CartItemRequest request, CancellationToken cancellationToken)
    {
        var cart = await GetOrCreateCart(cancellationToken);
        var item = await _context.CartItems.FirstOrDefaultAsync(i => i.CartID == cart.CartID && i.ProductID == productId, cancellationToken);
        if (item is null) return NotFound(new { message = "Stavka nije u košarici." });

        var stock = await _context.Inventories.Where(i => i.ProductID == productId).Select(i => (int?)i.StockQuantity).FirstOrDefaultAsync(cancellationToken);
        if (stock is int available && request.Quantity > available)
        {
            return BadRequest(new { message = $"Na stanju je samo {available} kom. ovog proizvoda." });
        }

        item.Quantity = request.Quantity;
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(await MapCart(cart.CartID, cancellationToken));
    }

    [HttpDelete("items/{productId:int}")]
    public async Task<IActionResult> RemoveItem(int productId, CancellationToken cancellationToken)
    {
        var cartId = await _context.Carts.Where(c => c.UserID == UserId).Select(c => (int?)c.CartID).FirstOrDefaultAsync(cancellationToken);
        if (cartId is not null)
        {
            await _context.CartItems.Where(i => i.CartID == cartId && i.ProductID == productId).ExecuteDeleteAsync(cancellationToken);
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
                productId = i.ProductID,
                quantity = i.Quantity,
                product = new
                {
                    productId = i.Product.ProductId,
                    productName = i.Product.ProductName,
                    productPrice = i.Product.ProductPrice,
                    available = i.Product.Available && !i.Product.Category.IsDeleted,
                    stockQuantity = i.Product.Inventories.Select(inv => (int?)inv.StockQuantity).FirstOrDefault() ?? 0,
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
