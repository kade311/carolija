using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace carolijaAPI.Services
{
    /// <summary>
    /// Upload i brisanje slika na Cloudinary preko REST API-ja (potpisani zahtjevi, bez SDK-a).
    /// Konfiguracija: Cloudinary:CloudName, Cloudinary:ApiKey, Cloudinary:ApiSecret, opcionalno Cloudinary:Folder.
    /// </summary>
    public partial class CloudinaryService
    {
        // Pri uploadu se original ograniči na 2000 px i razumno kompresuje — mobilne slike od 5 MB
        // postaju par stotina KB, pa i 2000 slika lako stane u besplatni paket.
        private const string IncomingTransformation = "c_limit,w_2000,h_2000/q_auto:good";
        // Pri prikazu Cloudinary sam bira format (WebP/AVIF) i kvalitet za preglednik.
        private const string DeliveryTransformation = "f_auto,q_auto";

        private readonly HttpClient _http;
        private readonly ILogger<CloudinaryService> _logger;
        private readonly string? _cloudName;
        private readonly string? _apiKey;
        private readonly string? _apiSecret;
        private readonly string _folder;

        public CloudinaryService(HttpClient http, IConfiguration configuration, ILogger<CloudinaryService> logger)
        {
            _http = http;
            _logger = logger;
            _cloudName = configuration["Cloudinary:CloudName"]?.Trim();
            _apiKey = configuration["Cloudinary:ApiKey"]?.Trim();
            _apiSecret = configuration["Cloudinary:ApiSecret"]?.Trim();

            // Alternativa: jedna varijabla CLOUDINARY_URL=cloudinary://<api_key>:<api_secret>@<cloud_name>
            if (!IsConfigured && TryParseUrl(configuration["CLOUDINARY_URL"] ?? configuration["Cloudinary:Url"], out var parsed))
            {
                (_cloudName, _apiKey, _apiSecret) = parsed;
            }
            _folder = configuration["Cloudinary:Folder"]?.Trim() is { Length: > 0 } f ? f : "carolija";
        }

        public bool IsConfigured =>
            !string.IsNullOrEmpty(_cloudName) && !string.IsNullOrEmpty(_apiKey) && !string.IsNullOrEmpty(_apiSecret);

        public bool IsCloudinaryUrl(string? url) =>
            !string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(_cloudName) &&
            url.Contains($"res.cloudinary.com/{_cloudName}/", StringComparison.OrdinalIgnoreCase);

        public async Task<string> UploadAsync(byte[] bytes, string fileName, string contentType, string subFolder, CancellationToken ct = default)
        {
            EnsureConfigured();

            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            var folder = $"{_folder}/{subFolder}".TrimEnd('/');
            var signed = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["folder"] = folder,
                ["timestamp"] = timestamp,
                ["transformation"] = IncomingTransformation
            };

            using var content = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
            content.Add(file, "file", string.IsNullOrWhiteSpace(fileName) ? "image" : fileName);
            foreach (var (key, value) in signed) content.Add(new StringContent(value), key);
            content.Add(new StringContent(_apiKey!), "api_key");
            content.Add(new StringContent(Sign(signed)), "signature");

            using var response = await _http.PostAsync($"https://api.cloudinary.com/v1_1/{_cloudName}/image/upload", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Cloudinary upload nije uspio ({(int)response.StatusCode}): {ExtractError(body)}");
            }

            using var json = JsonDocument.Parse(body);
            var url = json.RootElement.TryGetProperty("secure_url", out var u) ? u.GetString() : null;
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException("Cloudinary nije vratio URL slike.");
            }

            return url.Replace("/image/upload/", $"/image/upload/{DeliveryTransformation}/");
        }

        public async Task<string> UploadAsync(IFormFile file, string subFolder, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            return await UploadAsync(ms.ToArray(), file.FileName, file.ContentType, subFolder, ct);
        }

        /// <summary>Briše sliku s Cloudinaryja. Greške se samo loguju — brisanje iz baze ne smije pasti zbog toga.</summary>
        public async Task TryDeleteAsync(string? url, CancellationToken ct = default)
        {
            if (!IsConfigured || !IsCloudinaryUrl(url)) return;
            var publicId = PublicIdFromUrl(url!);
            if (publicId is null) return;

            try
            {
                var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
                var signed = new SortedDictionary<string, string>(StringComparer.Ordinal)
                {
                    ["public_id"] = publicId,
                    ["timestamp"] = timestamp
                };
                using var content = new FormUrlEncodedContent(new Dictionary<string, string>(signed)
                {
                    ["api_key"] = _apiKey!,
                    ["signature"] = Sign(signed)
                });
                using var response = await _http.PostAsync($"https://api.cloudinary.com/v1_1/{_cloudName}/image/destroy", content, ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Cloudinary brisanje {PublicId} nije uspjelo: {Status}", publicId, (int)response.StatusCode);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Cloudinary brisanje {PublicId} nije uspjelo", publicId);
            }
        }

        /// <summary>
        /// .../image/upload/[transformacije/][v123/]folder/ime.jpg  →  folder/ime
        /// </summary>
        public static string? PublicIdFromUrl(string url)
        {
            var marker = "/image/upload/";
            var idx = url.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) return null;
            var segments = url[(idx + marker.Length)..].Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();

            // Cloudinary URL uvijek ima verziju (v12345): public_id je sve iza nje.
            // Bez verzije skidamo samo našu poznatu transformaciju za prikaz.
            var versionIndex = segments.FindIndex(seg => VersionRegex().IsMatch(seg));
            if (versionIndex >= 0) segments = segments.Skip(versionIndex + 1).ToList();
            else if (segments.Count > 1 && segments[0] == DeliveryTransformation) segments.RemoveAt(0);

            var path = string.Join('/', segments);
            var dot = path.LastIndexOf('.');
            if (dot > path.LastIndexOf('/')) path = path[..dot];
            return path.Length == 0 ? null : Uri.UnescapeDataString(path);
        }

        public static bool TryParseUrl(string? value, out (string CloudName, string ApiKey, string ApiSecret) result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(value) ||
                !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, "cloudinary", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var userInfo = uri.UserInfo.Split(':', 2);
            if (userInfo.Length != 2 || userInfo[0].Length == 0 || userInfo[1].Length == 0 || uri.Host.Length == 0)
            {
                return false;
            }

            result = (uri.Host, Uri.UnescapeDataString(userInfo[0]), Uri.UnescapeDataString(userInfo[1]));
            return true;
        }

        private string Sign(SortedDictionary<string, string> parameters)
        {
            var toSign = string.Join('&', parameters.Select(p => $"{p.Key}={p.Value}")) + _apiSecret;
            var hash = SHA1.HashData(Encoding.UTF8.GetBytes(toSign));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private void EnsureConfigured()
        {
            if (!IsConfigured)
            {
                throw new InvalidOperationException("Cloudinary nije konfigurisan (Cloudinary:CloudName/ApiKey/ApiSecret).");
            }
        }

        private static string ExtractError(string body)
        {
            try
            {
                using var json = JsonDocument.Parse(body);
                if (json.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("message", out var m))
                    return m.GetString() ?? body;
            }
            catch (JsonException) { }
            return body.Length > 300 ? body[..300] : body;
        }

        [GeneratedRegex(@"^v\d+$")]
        private static partial Regex VersionRegex();
    }
}
