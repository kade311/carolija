using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace carolijaAPI.Services;

public record GoogleUserInfo(string Subject, string Email, bool EmailVerified, string? GivenName, string? FamilyName, string? Picture);

/// <summary>
/// Validira Google ID token (Google Identity Services "credential") preko Google-ovih javnih kljuceva.
/// Kljucevi se kesiraju i automatski osvjezavaju.
/// </summary>
public class GoogleTokenValidator
{
    public const string ProviderName = "Google";

    private static readonly string[] ValidIssuers = ["accounts.google.com", "https://accounts.google.com"];

    private readonly IConfiguration _configuration;
    private readonly ConfigurationManager<OpenIdConnectConfiguration> _configurationManager;
    private readonly ILogger<GoogleTokenValidator> _logger;

    public GoogleTokenValidator(IConfiguration configuration, ILogger<GoogleTokenValidator> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _configurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
            "https://accounts.google.com/.well-known/openid-configuration",
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever { RequireHttps = true });
    }

    public string? ClientId => _configuration["Google:ClientId"];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId);

    public async Task<GoogleUserInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(idToken)) return null;

        var openIdConfig = await _configurationManager.GetConfigurationAsync(cancellationToken);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(idToken, new TokenValidationParameters
        {
            ValidIssuers = ValidIssuers,
            ValidAudience = ClientId,
            IssuerSigningKeys = openIdConfig.SigningKeys,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        });

        if (!result.IsValid)
        {
            _logger.LogWarning(result.Exception, "Google ID token nije validan.");
            // Kljucevi su mozda rotirani – sljedeci poziv ce ih ponovo preuzeti.
            if (result.Exception is SecurityTokenSignatureKeyNotFoundException)
            {
                _configurationManager.RequestRefresh();
            }
            return null;
        }

        string? Claim(string type) => result.Claims.TryGetValue(type, out var value) ? value?.ToString() : null;

        var subject = Claim("sub");
        var email = Claim("email");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email)) return null;

        var emailVerified = string.Equals(Claim("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
        return new GoogleUserInfo(subject, email, emailVerified, Claim("given_name"), Claim("family_name"), Claim("picture"));
    }
}
