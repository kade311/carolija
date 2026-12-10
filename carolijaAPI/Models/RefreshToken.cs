using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace carolijaAPI.Models;

/// <summary>
/// Refresh token (cuva se samo SHA-256 hash, nikad sirova vrijednost).
/// </summary>
public class RefreshToken
{
    public int RefreshTokenID { get; set; }

    [Required]
    public string UserID { get; set; } = string.Empty;

    [ForeignKey(nameof(UserID))]
    public ApplicationUser User { get; set; } = default!;

    [Required, MaxLength(128)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    [MaxLength(128)]
    public string? ReplacedByHash { get; set; }

    [MaxLength(64)]
    public string? CreatedByIp { get; set; }

    [NotMapped]
    public bool IsActive => RevokedAt is null && ExpiresAt > DateTime.UtcNow;
}
