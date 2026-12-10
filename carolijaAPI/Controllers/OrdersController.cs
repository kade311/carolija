using carolijaAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace carolijaAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    public const int LowStockThreshold = 3;

    private readonly AppDbContext _context;
    public OrdersController(AppDbContext context) => _context = context;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        var orders = await _context.Orders.AsNoTracking()
            .Where(o => o.UserID == UserId)
            .OrderByDescending(o => o.OrderDate)
            .Select(o => new
            {
                orderId = o.OrderID,
                orderDate = o.OrderDate,
                updatedAt = o.UpdatedAt,
                totalAmount = o.TotalAmount,
                status = o.Status,
                customerName = o.CustomerName,
                address = o.Address,
                city = o.City,
                postalCode = o.PostalCode,
                phone = o.Phone,
                note = o.Note,
                items = o.OrderItems.Select(i => new
                {
                    productId = i.ProductID,
                    productName = i.ProductName != "" ? i.ProductName : i.Product.ProductName,
                    variantName = i.VariantName,
                    quantity = i.Quantity,
                    price = i.PriceAtPurchase,
                    imageUrl = i.Product.ProductImages.OrderByDescending(x => x.IsMain).ThenBy(x => x.ImageID).Select(x => x.ImageUrl).FirstOrDefault()
                })
            })
            .ToListAsync(cancellationToken);
        return Ok(orders);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CheckoutRequest request, [FromServices] carolijaAPI.Services.OrderNotificationService notifications, CancellationToken cancellationToken)
    {
        int? orderId = null;
        var result = await InRetryableTransactionAsync(async () =>
        {
            var (res, id) = await CreateCoreAsync(request, cancellationToken);
            orderId = id;
            return res;
        });
        if (orderId is int placed) await notifications.OrderPlacedAsync(placed, CancellationToken.None);
        return result;
    }

    /// <summary>
    /// EnableRetryOnFailure ne dozvoljava ručne transakcije van execution strategy-ja:
    /// cijela transakcija se izvršava kao jedna cjelina koja se može ponoviti pri prolaznoj grešci baze.
    /// </summary>
    private Task<IActionResult> InRetryableTransactionAsync(Func<Task<IActionResult>> work)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async () =>
        {
            _context.ChangeTracker.Clear();
            return await work();
        });
    }

    private async Task<(IActionResult Result, int? OrderId)> CreateCoreAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var cart = await _context.Carts
            .Include(c => c.CartItems).ThenInclude(i => i.Product).ThenInclude(p => p.Category)
            .Include(c => c.CartItems).ThenInclude(i => i.Variant)
            .FirstOrDefaultAsync(c => c.UserID == UserId, cancellationToken);
        if (cart is null || cart.CartItems.Count == 0) return (BadRequest(new { message = "Košarica je prazna." }), null);

        var unavailable = cart.CartItems.FirstOrDefault(i => !i.Product.Available || i.Product.Category.IsDeleted);
        if (unavailable is not null)
        {
            return (BadRequest(new { message = $"Proizvod \"{unavailable.Product.ProductName}\" više nije dostupan. Uklonite ga iz košarice." }), null);
        }

        // Stavka bez veličine za proizvod koji je u međuvremenu dobio veličine.
        var noVariantProductIds = cart.CartItems.Where(i => i.VariantID == null).Select(i => i.ProductID).ToList();
        var missingVariant = await _context.ProductVariants
            .Where(v => noVariantProductIds.Contains(v.ProductID))
            .Select(v => v.Product.ProductName)
            .FirstOrDefaultAsync(cancellationToken);
        if (missingVariant is not null)
        {
            return (BadRequest(new { message = $"Za \"{missingVariant}\" odaberite veličinu (uklonite biljku iz košarice i dodajte je ponovo)." }), null);
        }

        var now = DateTime.UtcNow;
        var order = new Order
        {
            UserID = UserId,
            Status = OrderStatuses.Pending,
            OrderDate = now,
            CustomerName = request.CustomerName.Trim(),
            Address = request.Address.Trim(),
            City = request.City?.Trim() ?? string.Empty,
            PostalCode = request.PostalCode?.Trim() ?? string.Empty,
            Phone = request.Phone.Trim(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        };

        foreach (var item in cart.CartItems)
        {
            if (item.VariantID is int variantId)
            {
                // Zaliha veličine (atomično); zbirna zaliha proizvoda se umanjuje ispod.
                var variantUpdated = await _context.ProductVariants
                    .Where(v => v.ProductVariantID == variantId && v.StockQuantity >= item.Quantity)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity - item.Quantity), cancellationToken);
                if (variantUpdated == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return (BadRequest(new { message = $"Nema dovoljno zalihe za: {item.Product.ProductName} ({item.Variant!.Name})." }), null);
                }
            }

            // Atomicno umanjenje zalihe: uspijeva samo ako ima dovoljno na stanju (bez race condition-a).
            var hasInventory = await _context.Inventories.AnyAsync(i => i.ProductID == item.ProductID, cancellationToken);
            if (hasInventory)
            {
                var updated = await _context.Inventories
                    .Where(i => i.ProductID == item.ProductID && i.StockQuantity >= item.Quantity)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(i => i.StockQuantity, i => i.StockQuantity - item.Quantity)
                        .SetProperty(i => i.LastUpdated, now), cancellationToken);

                if (updated == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return (BadRequest(new { message = $"Nema dovoljno zalihe za proizvod: {item.Product.ProductName}." }), null);
                }
            }

            order.OrderItems.Add(new OrderItem
            {
                ProductID = item.ProductID,
                ProductName = item.Product.ProductName,
                VariantID = item.VariantID,
                VariantName = item.Variant?.Name,
                Quantity = item.Quantity,
                PriceAtPurchase = item.Variant?.Price ?? item.Product.ProductPrice
            });
        }

        order.TotalAmount = order.OrderItems.Sum(i => i.Quantity * i.PriceAtPurchase);
        _context.Orders.Add(order);
        _context.CartItems.RemoveRange(cart.CartItems);

        if (request.SaveToProfile)
        {
            var user = await _context.Users.Include(u => u.Profile).FirstAsync(u => u.Id == UserId, cancellationToken);
            user.Profile ??= new UserProfile { UserID = UserId };
            user.Profile.Address = order.Address;
            user.Profile.City = order.City;
            user.Profile.PostalCode = order.PostalCode;
            user.Profile.Phone = order.Phone;
            user.Profile.UpdatedAt = now;
            if (string.IsNullOrWhiteSpace(user.FirstName))
            {
                var parts = order.CustomerName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                user.FirstName = parts.ElementAtOrDefault(0) ?? string.Empty;
                user.LastName = parts.ElementAtOrDefault(1) ?? string.Empty;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (Ok(new { orderId = order.OrderID, totalAmount = order.TotalAmount }), order.OrderID);
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, [FromServices] carolijaAPI.Services.OrderNotificationService notifications, CancellationToken cancellationToken)
    {
        var result = await InRetryableTransactionAsync(() => CancelCoreAsync(id, cancellationToken));
        if (result is OkObjectResult) await notifications.CanceledByCustomerAsync(id, CancellationToken.None);
        return result;
    }

    private async Task<IActionResult> CancelCoreAsync(int id, CancellationToken cancellationToken)
    {
        var order = await _context.Orders.Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderID == id && o.UserID == UserId, cancellationToken);
        if (order is null) return NotFound();
        if (order.Status != OrderStatuses.Pending)
        {
            return BadRequest(new { message = "Samo narudžbe na čekanju se mogu otkazati." });
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        await RestockAsync(order, cancellationToken);
        order.Status = OrderStatuses.Canceled;
        order.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(new { orderId = order.OrderID, status = order.Status });
    }

    [HttpGet("admin")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(pageNumber, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(o => o.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            if (int.TryParse(term.TrimStart('#'), out var orderId))
            {
                query = query.Where(o => o.OrderID == orderId);
            }
            else
            {
                var pattern = $"%{term}%";
                query = query.Where(o =>
                    EF.Functions.ILike(o.CustomerName, pattern) ||
                    EF.Functions.ILike(o.Phone, pattern) ||
                    EF.Functions.ILike(o.Address, pattern) ||
                    EF.Functions.ILike(o.User.Email!, pattern));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.OrderDate)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new
            {
                orderId = o.OrderID,
                orderDate = o.OrderDate,
                updatedAt = o.UpdatedAt,
                status = o.Status,
                customerName = o.CustomerName,
                address = o.Address,
                city = o.City,
                postalCode = o.PostalCode,
                phone = o.Phone,
                note = o.Note,
                userEmail = o.User.Email,
                totalAmount = o.TotalAmount,
                items = o.OrderItems.Select(i => new
                {
                    productId = i.ProductID,
                    productName = i.ProductName != "" ? i.ProductName : i.Product.ProductName,
                    variantName = i.VariantName,
                    quantity = i.Quantity,
                    price = i.PriceAtPurchase
                })
            })
            .ToListAsync(cancellationToken);

        return Ok(new { items, totalCount, pageNumber, pageSize });
    }

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] OrderStatusRequest request, [FromServices] carolijaAPI.Services.OrderNotificationService notifications, CancellationToken cancellationToken)
    {
        var changed = false;
        var result = await InRetryableTransactionAsync(async () =>
        {
            var (res, didChange) = await UpdateStatusCoreAsync(id, request, cancellationToken);
            changed = didChange;
            return res;
        });
        if (changed) await notifications.StatusChangedAsync(id, CancellationToken.None);
        return result;
    }

    private async Task<(IActionResult Result, bool Changed)> UpdateStatusCoreAsync(int id, OrderStatusRequest request, CancellationToken cancellationToken)
    {
        if (!OrderStatuses.All.Contains(request.Status))
        {
            return (BadRequest(new { message = "Status narudžbe nije validan." }), false);
        }

        var order = await _context.Orders.Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.OrderID == id, cancellationToken);
        if (order is null) return (NotFound(), false);
        if (order.Status == request.Status) return (Ok(new { orderId = order.OrderID, status = order.Status }), false);

        if (order.Status == OrderStatuses.Canceled)
        {
            return (BadRequest(new { message = "Otkazana narudžba se ne može ponovo aktivirati." }), false);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        if (request.Status == OrderStatuses.Canceled)
        {
            // Bug fix: otkazivanje iz admin panela sada vraca robu na stanje.
            await RestockAsync(order, cancellationToken);
        }

        order.Status = request.Status;
        order.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (Ok(new { orderId = order.OrderID, status = order.Status }), true);
    }

    [HttpGet("admin/summary")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var revenueOrders = _context.Orders.AsNoTracking().Where(o => OrderStatuses.Revenue.Contains(o.Status));
        var revenue = await revenueOrders.SumAsync(o => (decimal?)o.TotalAmount, cancellationToken) ?? 0;

        var statusCounts = await _context.Orders.AsNoTracking()
            .GroupBy(o => o.Status)
            .Select(g => new { status = g.Key, count = g.Count() })
            .ToListAsync(cancellationToken);

        var since = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);
        var monthly = await revenueOrders
            .Where(o => o.OrderDate >= since)
            .GroupBy(o => new { o.OrderDate.Year, o.OrderDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, revenue = g.Sum(o => o.TotalAmount), orders = g.Count() })
            .ToListAsync(cancellationToken);
        var monthlyRevenue = Enumerable.Range(0, 6)
            .Select(offset => since.AddMonths(offset))
            .Select(month =>
            {
                var match = monthly.FirstOrDefault(m => m.Year == month.Year && m.Month == month.Month);
                return new { month = month.ToString("yyyy-MM"), revenue = match?.revenue ?? 0, orders = match?.orders ?? 0 };
            });

        var topProducts = await _context.OrderItems.AsNoTracking()
            .Where(i => i.Order.Status != OrderStatuses.Canceled)
            .GroupBy(i => new { i.ProductID, i.Product.ProductName })
            .Select(g => new { productId = g.Key.ProductID, productName = g.Key.ProductName, quantity = g.Sum(i => i.Quantity), revenue = g.Sum(i => i.Quantity * i.PriceAtPurchase) })
            .OrderByDescending(x => x.quantity)
            .Take(5)
            .ToListAsync(cancellationToken);

        var criticalStock = await _context.Inventories.AsNoTracking()
            .Where(i => i.StockQuantity < LowStockThreshold && i.Product.Available)
            .OrderBy(i => i.StockQuantity).ThenBy(i => i.Product.ProductName)
            .Select(i => new
            {
                productId = i.ProductID,
                productName = i.Product.ProductName,
                categoryId = i.Product.CategoryID,
                stockQuantity = i.StockQuantity
            })
            .ToListAsync(cancellationToken);

        var productStats = await _context.Products.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                total = g.Count(),
                available = g.Count(p => p.Available && !p.Category.IsDeleted),
                totalUnits = g.Sum(p => p.Inventories.Select(i => (int?)i.StockQuantity).FirstOrDefault() ?? 0)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new
        {
            revenue,
            pendingOrders = statusCounts.FirstOrDefault(s => s.status == OrderStatuses.Pending)?.count ?? 0,
            totalOrders = statusCounts.Sum(s => s.count),
            statusCounts,
            monthlyRevenue,
            topProducts,
            criticalStock,
            productCount = productStats?.total ?? 0,
            availableProductCount = productStats?.available ?? 0,
            totalUnitsInStock = productStats?.totalUnits ?? 0,
            categoryCount = await _context.Categories.CountAsync(c => !c.IsDeleted, cancellationToken),
            customerCount = await _context.Users.CountAsync(cancellationToken)
        });
    }

    private async Task RestockAsync(Order order, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        foreach (var item in order.OrderItems)
        {
            if (item.VariantID is int variantId)
            {
                await _context.ProductVariants
                    .Where(v => v.ProductVariantID == variantId)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, v => v.StockQuantity + item.Quantity), cancellationToken);
            }
            await _context.Inventories
                .Where(i => i.ProductID == item.ProductID)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(i => i.StockQuantity, i => i.StockQuantity + item.Quantity)
                    .SetProperty(i => i.LastUpdated, now), cancellationToken);
        }
    }
}
