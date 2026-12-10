using carolijaAPI.Services;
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
