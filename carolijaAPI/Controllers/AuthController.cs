using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using static carolijaAPI.Models.AuthModels;

namespace carolijaAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly TurnstileService _turnstileService;
        private readonly GoogleTokenValidator _googleValidator;
        private readonly TokenService _tokenService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            UserManager<ApplicationUser> userManager,
            TurnstileService turnstileService,
            GoogleTokenValidator googleValidator,
            TokenService tokenService,
            ILogger<AuthController> logger)
        {
            _userManager = userManager;
            _turnstileService = turnstileService;
            _googleValidator = googleValidator;
            _tokenService = tokenService;
            _logger = logger;
        }

        private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

        /// <summary>Javna konfiguracija potrebna frontendu (Turnstile site key, Google client id).</summary>
        [HttpGet("config")]
        public ActionResult<PublicAuthConfig> GetConfig() => Ok(new PublicAuthConfig
        {
            TurnstileSiteKey = _turnstileService.IsConfigured ? _turnstileService.GetSiteKey() : null,
            GoogleClientId = _googleValidator.IsConfigured ? _googleValidator.ClientId : null
        });

        // Zadrzano zbog kompatibilnosti sa starijim frontendom.
        [HttpGet("turnstile-site-key")]
        public IActionResult GetTurnstileSiteKey()
        {
            var siteKey = _turnstileService.GetSiteKey();
            return string.IsNullOrWhiteSpace(siteKey) ? NotFound() : Ok(new { siteKey });
        }

        [HttpPost("login")]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login([FromBody] LoginModel model, CancellationToken cancellationToken)
        {
            if (!await _turnstileService.VerifyTokenAsync(model.TurnstileToken, ClientIp, cancellationToken))
            {
                return BadRequest(new { message = "Provjera da niste robot nije uspjela. Pokušajte ponovo." });
            }

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user is null)
            {
                return Unauthorized(new { message = "Pogrešan email ili lozinka." });
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                return Unauthorized(new { message = "Nalog je privremeno zaključan zbog previše neuspjelih pokušaja. Pokušajte za nekoliko minuta." });
            }

            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                return Unauthorized(new { message = "Ovaj nalog koristi Google prijavu. Kliknite na \"Nastavi s Google-om\"." });
            }

            if (!await _userManager.CheckPasswordAsync(user, model.Password))
            {
                await _userManager.AccessFailedAsync(user);
                return Unauthorized(new { message = "Pogrešan email ili lozinka." });
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            return Ok(await _tokenService.IssueAsync(user, ClientIp, cancellationToken));
        }

        [HttpPost("register")]
        [EnableRateLimiting("register")]
        public async Task<IActionResult> Register([FromBody] RegisterModel model, CancellationToken cancellationToken)
        {
            if (!await _turnstileService.VerifyTokenAsync(model.TurnstileToken, ClientIp, cancellationToken))
            {
                return BadRequest(new { message = "Provjera da niste robot nije uspjela. Pokušajte ponovo." });
            }

            var email = model.Email.Trim();
            if (await _userManager.FindByEmailAsync(email) is not null)
            {
                return BadRequest(new { message = "Korisnik s ovim emailom već postoji." });
            }

            var user = new ApplicationUser
            {
                Email = email,
                UserName = email,
                FirstName = model.FirstName?.Trim() ?? string.Empty,
                LastName = model.LastName?.Trim() ?? string.Empty,
                CreatedAt = DateTime.UtcNow
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                return BadRequest(new { message = TranslateIdentityErrors(result.Errors) });
            }

            await _userManager.AddToRoleAsync(user, Roles.User);

            // Odmah prijavi korisnika nakon registracije.
            return Ok(await _tokenService.IssueAsync(user, ClientIp, cancellationToken));
        }

        [HttpPost("google")]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginModel model, CancellationToken cancellationToken)
        {
            if (!_googleValidator.IsConfigured)
            {
                return BadRequest(new { message = "Google prijava nije konfigurisana na serveru." });
            }

            var google = await _googleValidator.ValidateAsync(model.IdToken, cancellationToken);
            if (google is null)
            {
                return Unauthorized(new { message = "Google prijava nije uspjela. Pokušajte ponovo." });
            }

            if (!google.EmailVerified)
            {
                return BadRequest(new { message = "Google email adresa nije verifikovana." });
            }

            var user = await _userManager.FindByLoginAsync(GoogleTokenValidator.ProviderName, google.Subject);
            if (user is null)
            {
                user = await _userManager.FindByEmailAsync(google.Email);
                if (user is null)
                {
                    user = new ApplicationUser
                    {
                        Email = google.Email,
                        UserName = google.Email,
                        EmailConfirmed = true,
                        FirstName = google.GivenName ?? string.Empty,
                        LastName = google.FamilyName ?? string.Empty,
                        AvatarUrl = google.Picture,
                        CreatedAt = DateTime.UtcNow
                    };

                    var createResult = await _userManager.CreateAsync(user);
                    if (!createResult.Succeeded)
                    {
                        _logger.LogWarning("Kreiranje Google korisnika nije uspjelo: {Errors}", string.Join("; ", createResult.Errors.Select(e => e.Description)));
                        return BadRequest(new { message = TranslateIdentityErrors(createResult.Errors) });
                    }

                    await _userManager.AddToRoleAsync(user, Roles.User);
                }

                // Povezi Google nalog sa postojecim (ili novim) korisnikom – email je verifikovan od strane Google-a.
                var linkResult = await _userManager.AddLoginAsync(user, new UserLoginInfo(GoogleTokenValidator.ProviderName, google.Subject, "Google"));
                if (!linkResult.Succeeded)
                {
                    return BadRequest(new { message = "Google nalog nije moguće povezati." });
                }
            }

            if (await _userManager.IsLockedOutAsync(user))
            {
                return Unauthorized(new { message = "Nalog je privremeno zaključan." });
            }

            // Popuni prazna polja profila podacima sa Google-a.
            var changed = false;
            if (string.IsNullOrWhiteSpace(user.FirstName) && !string.IsNullOrWhiteSpace(google.GivenName)) { user.FirstName = google.GivenName; changed = true; }
            if (string.IsNullOrWhiteSpace(user.LastName) && !string.IsNullOrWhiteSpace(google.FamilyName)) { user.LastName = google.FamilyName; changed = true; }
            if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(google.Picture)) { user.AvatarUrl = google.Picture; changed = true; }
            if (!user.EmailConfirmed) { user.EmailConfirmed = true; changed = true; }
            if (changed) await _userManager.UpdateAsync(user);

            return Ok(await _tokenService.IssueAsync(user, ClientIp, cancellationToken));
        }

        [HttpPost("refresh")]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Refresh([FromBody] RefreshModel model, CancellationToken cancellationToken)
        {
            var response = await _tokenService.RefreshAsync(model.RefreshToken, ClientIp, cancellationToken);
            return response is null
                ? Unauthorized(new { message = "Sesija je istekla. Prijavite se ponovo." })
                : Ok(response);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshModel model, CancellationToken cancellationToken)
        {
            await _tokenService.RevokeAsync(model.RefreshToken, cancellationToken);
            return NoContent();
        }

        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            var user = await _userManager.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            if (user is null) return Unauthorized();
            return Ok(await _tokenService.BuildUserDtoAsync(user));
        }

        internal static string TranslateIdentityErrors(IEnumerable<IdentityError> errors)
        {
            var messages = errors.Select(error => error.Code switch
            {
                nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName) => "Korisnik s ovim emailom već postoji.",
                nameof(IdentityErrorDescriber.PasswordTooShort) => "Lozinka mora imati najmanje 8 karaktera.",
                nameof(IdentityErrorDescriber.PasswordRequiresDigit) => "Lozinka mora sadržavati broj.",
                nameof(IdentityErrorDescriber.PasswordRequiresLower) => "Lozinka mora sadržavati malo slovo.",
                nameof(IdentityErrorDescriber.PasswordRequiresUpper) => "Lozinka mora sadržavati veliko slovo.",
                nameof(IdentityErrorDescriber.PasswordMismatch) => "Trenutna lozinka nije ispravna.",
                nameof(IdentityErrorDescriber.InvalidEmail) => "Email adresa nije ispravna.",
                _ => error.Description
            }).Distinct();

            return string.Join(" ", messages);
        }
    }
}
