using System.Security.Claims;
using carolijaAPI;
using carolijaAPI.Controllers;
using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace carolijaAPI.Tests.Controllers;

public class ShopFlowTests
{
    private const string UserId = "user-1";

    [Fact]
    public async Task AddToCart_RejectsQuantityAboveStock()
    {
        await using var context = await SeedAsync(stock: 2);
        var controller = WithUser(new CartController(context));

        var result = await controller.AddItem(new CartItemRequest { ProductId = 1, Quantity = 3 }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(context.CartItems);
    }

    [Fact]
    public async Task AddToCart_MergesQuantityForSameProduct()
    {
        await using var context = await SeedAsync(stock: 10);
        var controller = WithUser(new CartController(context));

        await controller.AddItem(new CartItemRequest { ProductId = 1, Quantity = 2 }, CancellationToken.None);
        await controller.AddItem(new CartItemRequest { ProductId = 1, Quantity = 3 }, CancellationToken.None);

        var item = Assert.Single(context.CartItems);
        Assert.Equal(5, item.Quantity);
    }

    [Fact]
    public async Task ToggleFavorite_ReturnsNotFound_ForUnknownProduct()
    {
        await using var context = await SeedAsync(stock: 1);
        var controller = WithUser(new FavoritesController(context));

        var result = await controller.Toggle(999, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ToggleFavorite_AddsAndRemoves()
    {
        await using var context = await SeedAsync(stock: 1);
        var controller = WithUser(new FavoritesController(context));

        await controller.Toggle(1, CancellationToken.None);
        Assert.Single(context.Favorites);

        await controller.Toggle(1, CancellationToken.None);
        Assert.Empty(context.Favorites);
    }

    [Fact]
    public async Task DeletingMainImage_PromotesNextImage()
    {
        await using var context = await SeedAsync(stock: 1);
        context.ProductImages.AddRange(
            new ProductImage { ImageID = 1, ProductID = 1, ImageUrl = "a.jpg", IsMain = true },
            new ProductImage { ImageID = 2, ProductID = 1, ImageUrl = "b.jpg", IsMain = false });
        await context.SaveChangesAsync();

        var controller = new ProductImagesController(context, CreateUnconfiguredImageStorage());
        await controller.DeleteImage(1);

        var remaining = Assert.Single(context.ProductImages);
        Assert.True(remaining.IsMain);
    }

    [Fact]
    public async Task SoldOutProducts_StayVisibleButAreFilteredByInStock()
    {
        await using var context = await SeedAsync(stock: 0);
        var controller = new ProductsController(context);

        var all = await controller.GetProducts();
        var inStock = await controller.GetProducts(inStock: true);

        Assert.Equal(1, Assert.IsType<PagedResultDto<ProductDto>>(Assert.IsType<OkObjectResult>(all.Result).Value).TotalCount);
        Assert.Equal(0, Assert.IsType<PagedResultDto<ProductDto>>(Assert.IsType<OkObjectResult>(inStock.Result).Value).TotalCount);
    }

    [Fact]
    public async Task AddToCart_RequiresVariant_WhenProductHasSizes()
    {
        await using var context = await SeedAsync(stock: 10);
        context.ProductVariants.AddRange(
            new ProductVariant { ProductVariantID = 11, ProductID = 1, Name = "Mala", Price = 8m, StockQuantity = 1 },
            new ProductVariant { ProductVariantID = 12, ProductID = 1, Name = "Velika", Price = 12m, StockQuantity = 5 });
        await context.SaveChangesAsync();
        var controller = WithUser(new CartController(context));

        Assert.IsType<BadRequestObjectResult>(await controller.AddItem(new CartItemRequest { ProductId = 1, Quantity = 1 }, CancellationToken.None));
        // Zaliha se provjerava po veličini, ne po proizvodu.
        Assert.IsType<BadRequestObjectResult>(await controller.AddItem(new CartItemRequest { ProductId = 1, VariantId = 11, Quantity = 2 }, CancellationToken.None));

        await controller.AddItem(new CartItemRequest { ProductId = 1, VariantId = 11, Quantity = 1 }, CancellationToken.None);
        await controller.AddItem(new CartItemRequest { ProductId = 1, VariantId = 12, Quantity = 2 }, CancellationToken.None);
        await controller.AddItem(new CartItemRequest { ProductId = 1, VariantId = 12, Quantity = 1 }, CancellationToken.None);

        Assert.Equal(2, context.CartItems.Count());
        Assert.Equal(3, context.CartItems.Single(i => i.VariantID == 12).Quantity);
    }

    [Theory]
    [InlineData(null, true, 0)]
    [InlineData("", true, 0)]
    [InlineData("[{\"name\":\"Mala\",\"price\":8,\"stockQuantity\":3},{\"name\":\"Velika\",\"price\":12,\"stockQuantity\":0}]", true, 2)]
    [InlineData("[{\"name\":\"Mala\",\"price\":8},{\"name\":\"mala\",\"price\":9}]", false, 0)]
    [InlineData("[{\"name\":\"\",\"price\":8}]", false, 0)]
    [InlineData("[{\"name\":\"Mala\",\"price\":0}]", false, 0)]
    [InlineData("nije json", false, 0)]
    public void TryParseVariants_ValidatesInput(string? json, bool ok, int count)
    {
        var result = ProductsController.TryParseVariants(json, out var variants, out var error);
        Assert.Equal(ok, result);
        if (ok) { Assert.Null(error); Assert.Equal(count, variants.Count); }
        else Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void OrderEmail_ListsItemsWithSizesAndEscapesHtml()
    {
        var order = new Order { OrderID = 7, TotalAmount = 28m };
        order.OrderItems.Add(new OrderItem { ProductName = "Hosta 'Patriot'", VariantName = "Velika", Quantity = 2, PriceAtPurchase = 10m });
        order.OrderItems.Add(new OrderItem { ProductName = "<script>", Quantity = 1, PriceAtPurchase = 8m });

        var html = OrderNotificationService.ItemsTable(order);

        Assert.Contains("Hosta &#39;Patriot&#39;", html);
        Assert.Contains("(Velika)", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("28,00 KM", html);
    }

    private static async Task<AppDbContext> SeedAsync(int stock)
    {
        var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        var category = new Category { CategoryID = 1, CategoryName = "Sobne biljke" };
        context.Users.Add(new ApplicationUser { Id = UserId, Email = "kupac@example.com", UserName = "kupac@example.com" });
        context.Categories.Add(category);
        context.Products.Add(new Product
        {
            ProductId = 1,
            ProductName = "Monstera",
            CategoryID = 1,
            Category = category,
            ProductPrice = 25m,
            Available = true,
            Inventories = [new Inventory { StockQuantity = stock }]
        });
        await context.SaveChangesAsync();
        return context;
    }

    private static T WithUser<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, UserId)], "test"))
            }
        };
        return controller;
    }

    private static carolijaAPI.Services.ImageStorageService CreateUnconfiguredImageStorage()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        var cloudinary = new carolijaAPI.Services.CloudinaryService(new HttpClient(), config,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<carolijaAPI.Services.CloudinaryService>.Instance);
        return new carolijaAPI.Services.ImageStorageService(cloudinary, new carolijaAPI.Services.ImgBBService(new HttpClient(), config));
    }
}
