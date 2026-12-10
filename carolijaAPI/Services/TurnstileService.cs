using System.Text.Json;

namespace carolijaAPI.Services
{
    public class TurnstileService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;

        public TurnstileService(HttpClient httpClient, IConfiguration configuration, IWebHostEnvironment environment)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _environment = environment;
        }

        public string? GetSiteKey() => _configuration["Turnstile:SiteKey"];

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_configuration["Turnstile:SiteKey"]) &&
            !string.IsNullOrWhiteSpace(_configuration["Turnstile:SecretKey"]);

        public async Task<bool> VerifyTokenAsync(string? token, string? remoteIp = null, CancellationToken cancellationToken = default)
        {
            if (!IsConfigured)
            {
                // Lokalni razvoj bez Turnstile kljuceva: preskoci provjeru.
                if (_environment.IsDevelopment()) return true;
                throw new InvalidOperationException("Turnstile nije konfigurisan na serveru.");
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = _configuration["Turnstile:SecretKey"]!,
                ["response"] = token,
                ["remoteip"] = remoteIp ?? string.Empty
            });

            using var response = await _httpClient.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<TurnstileVerifyResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result?.Success == true;
        }
    }

    public class TurnstileVerifyResponse
    {
        public bool Success { get; set; }
    }
}
