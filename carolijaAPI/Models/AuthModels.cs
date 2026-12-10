using System.ComponentModel.DataAnnotations;

namespace carolijaAPI.Models
{
    public class AuthModels
    {
        public class RegisterModel
        {
            [Required, EmailAddress, MaxLength(256)]
            public string Email { get; set; } = string.Empty;

            [Required, MinLength(8), MaxLength(128)]
            public string Password { get; set; } = string.Empty;

            [MaxLength(100)]
            public string? FirstName { get; set; }

            [MaxLength(100)]
            public string? LastName { get; set; }

            public string TurnstileToken { get; set; } = string.Empty;
        }

        public class LoginModel
        {
            [Required, EmailAddress]
            public string Email { get; set; } = string.Empty;

            [Required]
            public string Password { get; set; } = string.Empty;

            public string TurnstileToken { get; set; } = string.Empty;
        }

        public class GoogleLoginModel
        {
            /// <summary>ID token (credential) koji vraca Google Identity Services.</summary>
            [Required]
            public string IdToken { get; set; } = string.Empty;
        }

        public class RefreshModel
        {
            [Required]
            public string RefreshToken { get; set; } = string.Empty;
        }

        public class AuthResponse
        {
            public string Token { get; set; } = string.Empty;
            public DateTime Expiration { get; set; }
            public string RefreshToken { get; set; } = string.Empty;
            public DateTime RefreshTokenExpiration { get; set; }
            public UserDto User { get; set; } = new();
        }

        public class UserDto
        {
            public string Id { get; set; } = string.Empty;
            public string Email { get; set; } = string.Empty;
            public string FirstName { get; set; } = string.Empty;
            public string LastName { get; set; } = string.Empty;
            public string? AvatarUrl { get; set; }
            public bool HasPassword { get; set; }
            public bool HasGoogleLogin { get; set; }
            public DateTime CreatedAt { get; set; }
            public IList<string> Roles { get; set; } = new List<string>();
        }

        public class PublicAuthConfig
        {
            public string? TurnstileSiteKey { get; set; }
            public string? GoogleClientId { get; set; }
        }
    }
}
