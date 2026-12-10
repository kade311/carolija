namespace carolijaAPI.Services
{
    /// <summary>
    /// Jedno mjesto za upload slika: koristi Cloudinary kad je konfigurisan, inače ImgBB (stari način).
    /// </summary>
    public class ImageStorageService
    {
        private readonly CloudinaryService _cloudinary;
        private readonly ImgBBService _imgBB;

        public ImageStorageService(CloudinaryService cloudinary, ImgBBService imgBB)
        {
            _cloudinary = cloudinary;
            _imgBB = imgBB;
        }

        public string ProviderName => _cloudinary.IsConfigured ? "Cloudinary" : "ImgBB";

        /// <param name="subFolder">npr. "products" ili "categories" (koristi se samo na Cloudinaryju).</param>
        public async Task<string> UploadAsync(IFormFile file, string subFolder, CancellationToken ct = default)
        {
            if (_cloudinary.IsConfigured)
            {
                return await _cloudinary.UploadAsync(file, subFolder, ct);
            }

            var result = await _imgBB.UploadImageAsync(file)
                ?? throw new InvalidOperationException("Upload slike nije uspio.");
            return result.Url;
        }

        public Task TryDeleteAsync(string? url, CancellationToken ct = default) => _cloudinary.TryDeleteAsync(url, ct);
    }
}
