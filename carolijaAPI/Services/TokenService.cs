using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using carolijaAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using static carolijaAPI.Models.AuthModels;

namespace carolijaAPI.Services;

/// <summary>
/// Izdaje kratkotrajne JWT access tokene i dugotrajne refresh tokene (rotacija pri svakom osvjezavanju).
/// </summary>
public class TokenService
{
    private readonly IConfiguration _configuration;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public TokenService(IConfiguration configuration, UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _configuration = configuration;
        _userManager = userManager;
        _context = context;
    }

    private TimeSpan AccessTokenLifetime =>
        TimeSpan.FromMinutes(_configuration.GetValue("JWT:AccessTokenMinutes", 60));

    private TimeSpan RefreshTokenLifetime =>
        TimeSpan.FromDays(_configuration.GetValue("JWT:RefreshTokenDays", 30));

    public async Task<AuthResponse> IssueAsync(ApplicationUser user, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var (accessToken, accessExpires) = CreateAccessToken(user, roles);

        var rawRefresh = GenerateRefreshToken();
        var refresh = new RefreshToken
        {
            UserID = user.Id,
            TokenHash = Hash(rawRefresh),
            ExpiresAt = DateTime.UtcNow.Add(RefreshTokenLifetime),
            CreatedByIp = ipAddress
        };
        _context.RefreshTokens.Add(refresh);

        user.LastLoginAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResponse
        {
            Token = accessToken,
            Expiration = accessExpires,
            RefreshToken = rawRefresh,
            RefreshTokenExpiration = refresh.ExpiresAt,
            User = await BuildUserDtoAsync(user, roles)
        };
    }

    /// <summary>Zamjenjuje vazeci refresh token novim parom tokena. Vraca null ako token nije vazeci.</summary>
    public async Task<AuthResponse?> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var hash = Hash(rawRefreshToken);
        var existing = await _context.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (existing is null) return null;

        if (!existing.IsActive)
        {
            // Ponovna upotreba vec rotiranog tokena = moguca kradja; opozovi sve tokene korisnika.
            if (existing.ReplacedByHash is not null)
            {
                await RevokeAllAsync(existing.UserID, cancellationToken);
            }
            return null;
        }

        if (await _userManager.IsLockedOutAsync(existing.User)) return null;

        var response = await IssueAsync(existing.User, ipAddress, cancellationToken);
        existing.RevokedAt = DateTime.UtcNow;
        existing.ReplacedByHash = Hash(response.RefreshToken);
        await _context.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task RevokeAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        var hash = Hash(rawRefreshToken);
        var token = await _context.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (token is { RevokedAt: null })
        {
            token.RevokedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RevokeAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        await _context.RefreshTokens
            .Where(t => t.UserID == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

        // Ocisti stare istekle/opozvane tokene da tabela ne raste unedogled.
        var cutoff = now.AddDays(-7);
        await _context.RefreshTokens
            .Where(t => t.UserID == userId && (t.ExpiresAt < cutoff || (t.RevokedAt != null && t.RevokedAt < cutoff)))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<UserDto> BuildUserDtoAsync(ApplicationUser user, IList<string>? roles = null)
    {
        roles ??= await _userManager.GetRolesAsync(user);
        var logins = await _userManager.GetLoginsAsync(user);
        return new UserDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            AvatarUrl = user.AvatarUrl,
            HasPassword = !string.IsNullOrEmpty(user.PasswordHash),
            HasGoogleLogin = logins.Any(l => l.LoginProvider == GoogleTokenValidator.ProviderName),
            CreatedAt = user.CreatedAt,
            Roles = roles
        };
    }

    private (string token, DateTime expires) CreateAccessToken(ApplicationUser user, IList<string> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Email!),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        if (!string.IsNullOrWhiteSpace(user.FirstName))
        {
            claims.Add(new Claim(ClaimTypes.GivenName, user.FirstName));
        }

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["JWT:Secret"]!));
        var expires = DateTime.UtcNow.Add(AccessTokenLifetime);
        var token = new JwtSecurityToken(
            issuer: _configuration["JWT:ValidIssuer"],
            audience: _configuration["JWT:ValidAudience"],
            expires: expires,
            claims: claims,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), token.ValidTo);
    }

    private static string GenerateRefreshToken() =>
        Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
