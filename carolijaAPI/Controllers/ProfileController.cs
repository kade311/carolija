using carolijaAPI.Models;
using carolijaAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace carolijaAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly TokenService _tokenService;

    public ProfileController(AppDbContext context, UserManager<ApplicationUser> userManager, TokenService tokenService)
    {
        _context = context;
        _userManager = userManager;
        _tokenService = tokenService;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var user = await _context.Users.AsNoTracking()
            .Include(u => u.Profile)
            .FirstOrDefaultAsync(u => u.Id == UserId, cancellationToken);
        if (user is null) return Unauthorized();

        var stats = await _context.Orders.AsNoTracking()
            .Where(o => o.UserID == UserId)
            .GroupBy(_ => 1)
            .Select(g => new { count = g.Count(), spent = g.Where(o => o.Status != OrderStatuses.Canceled).Sum(o => (decimal?)o.TotalAmount) ?? 0 })
            .FirstOrDefaultAsync(cancellationToken);
        var favoriteCount = await _context.Favorites.CountAsync(f => f.UserID == UserId, cancellationToken);

        return Ok(MapProfile(user, stats?.count ?? 0, stats?.spent ?? 0, favoriteCount));
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] ProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.Include(u => u.Profile)
            .FirstOrDefaultAsync(u => u.Id == UserId, cancellationToken);
        if (user is null) return Unauthorized();

        user.FirstName = request.FirstName.Trim();
        user.LastName = request.LastName?.Trim() ?? string.Empty;

        user.Profile ??= new UserProfile { UserID = user.Id };
        user.Profile.Address = request.Address?.Trim() ?? string.Empty;
        user.Profile.City = request.City?.Trim() ?? string.Empty;
        user.Profile.PostalCode = request.PostalCode?.Trim() ?? string.Empty;
        user.Profile.Phone = request.Phone?.Trim() ?? string.Empty;
        user.Profile.DeliveryNote = string.IsNullOrWhiteSpace(request.DeliveryNote) ? null : request.DeliveryNote.Trim();
        user.Profile.NewsletterOptIn = request.NewsletterOptIn;
        user.Profile.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return await Get(cancellationToken);
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(UserId);
        if (user is null) return Unauthorized();

        IdentityResult result;
        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            // Korisnik prijavljen preko Google-a postavlja lozinku prvi put.
            result = await _userManager.AddPasswordAsync(user, request.NewPassword);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            {
                return BadRequest(new { message = "Unesite trenutnu lozinku." });
            }
            result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        }

        if (!result.Succeeded)
        {
            return BadRequest(new { message = AuthController.TranslateIdentityErrors(result.Errors) });
        }

        // Odjavi sve ostale sesije nakon promjene lozinke i vrati nove tokene za ovu.
        await _tokenService.RevokeAllAsync(user.Id, cancellationToken);
        return Ok(await _tokenService.IssueAsync(user, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken));
    }

    private static object MapProfile(ApplicationUser user, int orderCount, decimal totalSpent, int favoriteCount) => new
    {
        email = user.Email,
        firstName = user.FirstName,
        lastName = user.LastName,
        fullName = user.FullName,
        avatarUrl = user.AvatarUrl,
        hasPassword = !string.IsNullOrEmpty(user.PasswordHash),
        memberSince = user.CreatedAt,
        address = user.Profile?.Address ?? string.Empty,
        city = user.Profile?.City ?? string.Empty,
        postalCode = user.Profile?.PostalCode ?? string.Empty,
        phone = user.Profile?.Phone ?? string.Empty,
        deliveryNote = user.Profile?.DeliveryNote,
        newsletterOptIn = user.Profile?.NewsletterOptIn ?? false,
        stats = new { orderCount, totalSpent, favoriteCount }
    };
}
