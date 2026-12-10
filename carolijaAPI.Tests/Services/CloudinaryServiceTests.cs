using carolijaAPI.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace carolijaAPI.Tests.Services;

public class CloudinaryServiceTests
{
    [Theory]
    [InlineData("https://res.cloudinary.com/demo/image/upload/f_auto,q_auto/v1712345678/carolija/products/abc123.jpg", "carolija/products/abc123")]
    [InlineData("https://res.cloudinary.com/demo/image/upload/v1712345678/carolija/products/abc123.webp", "carolija/products/abc123")]
    [InlineData("https://res.cloudinary.com/demo/image/upload/v1/moj_folder/slika.png", "moj_folder/slika")]
    [InlineData("https://res.cloudinary.com/demo/image/upload/f_auto,q_auto/carolija/x.jpg", "carolija/x")]
    public void PublicIdFromUrl_StripsTransformationsVersionAndExtension(string url, string expected)
    {
        Assert.Equal(expected, CloudinaryService.PublicIdFromUrl(url));
    }

    [Fact]
    public void PublicIdFromUrl_ReturnsNullForNonCloudinaryUrl()
    {
        Assert.Null(CloudinaryService.PublicIdFromUrl("https://i.ibb.co/abc/slika.jpg"));
    }
}

public class CloudinaryUrlTests
{
    [Fact]
    public void TryParseUrl_ReadsKeySecretAndCloudName()
    {
        Assert.True(CloudinaryService.TryParseUrl("cloudinary://123456:abc_DEF-xyz@mycloud", out var r));
        Assert.Equal(("mycloud", "123456", "abc_DEF-xyz"), r);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://123:abc@mycloud")]
    [InlineData("cloudinary://<your_api_key>@mycloud")]
    public void TryParseUrl_RejectsInvalidValues(string? value)
    {
        Assert.False(CloudinaryService.TryParseUrl(value, out _));
    }
}

/// <summary>Pravi upload/brisanje — pokreće se samo kad je postavljena varijabla CLOUDINARY_URL.</summary>
public class CloudinaryLiveTests
{
    [Fact]
    public async Task UploadAndDelete_WorksAgainstRealAccount()
    {
        var url = Environment.GetEnvironmentVariable("CLOUDINARY_URL");
        if (string.IsNullOrWhiteSpace(url)) return;

        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["CLOUDINARY_URL"] = url, ["Cloudinary:Folder"] = "carolija-test" })
            .Build();
        using var http = new HttpClient();
        var service = new CloudinaryService(http, config, Microsoft.Extensions.Logging.Abstractions.NullLogger<CloudinaryService>.Instance);
        Assert.True(service.IsConfigured);

        // 1x1 PNG
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        var imageUrl = await service.UploadAsync(png, "test.png", "image/png", "products");

        Assert.Contains("/image/upload/f_auto,q_auto/", imageUrl);
        Assert.True(service.IsCloudinaryUrl(imageUrl));
        using (var response = await http.GetAsync(imageUrl))
        {
            Assert.True(response.IsSuccessStatusCode, $"Slika nije dostupna: {(int)response.StatusCode}");
        }

        await service.TryDeleteAsync(imageUrl);
        var publicId = CloudinaryService.PublicIdFromUrl(imageUrl)!;
        Assert.StartsWith("carolija-test/products/", publicId);
    }
}
