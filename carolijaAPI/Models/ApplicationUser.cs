using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace carolijaAPI.Models;

/// <summary>
/// Korisnik aplikacije. Prosiruje standardni Identity korisnicki zapis
/// (email, lozinka, telefon, eksterni login-i) sa osnovnim podacima profila.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public UserProfile? Profile { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}
