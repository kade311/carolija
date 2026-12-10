using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace carolijaAPI.Models;

/// <summary>
/// Podaci za dostavu vezani za korisnika (1:1 sa ApplicationUser).
/// </summary>
public class UserProfile
{
    [Key]
    public string UserID { get; set; } = string.Empty;

    [ForeignKey(nameof(UserID))]
    public ApplicationUser User { get; set; } = default!;

    [MaxLength(250)]
    public string Address { get; set; } = string.Empty;

    [MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [MaxLength(20)]
    public string PostalCode { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? DeliveryNote { get; set; }

    public bool NewsletterOptIn { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
