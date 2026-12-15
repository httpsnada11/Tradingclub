using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyBackend.Data;
using MyBackend.Models;

namespace MyBackend.Auth;

public record RegisterRequest(string FullName, string Email, string? Country, string? PhoneNumber, string Password);
public record LoginRequest(string Email, string Password, bool KeepSignedIn = false);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");
        var hasher = new PasswordHasher<User>();

        group.MapPost("/register", async (RegisterRequest req, AppDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(req.Password) || req.Password.Length < 10)
                return Results.BadRequest(new { error = "Password must be at least 10 characters." });
            if (req.Password.Length > 128)
                return Results.BadRequest(new { error = "Password must be 128 characters or fewer." });

            var fullName = req.FullName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(fullName))
                return Results.BadRequest(new { error = "Name is required." });
            if (fullName.Length > 80)
                return Results.BadRequest(new { error = "Name must be 80 characters or fewer." });

            var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(email))
                return Results.BadRequest(new { error = "Email is required." });
            if (!email.Contains('@') || email.Length > 254)
                return Results.BadRequest(new { error = "Please enter a valid email address." });

            var phone = req.PhoneNumber?.Trim();
            if (!string.IsNullOrEmpty(phone) && !System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\+?[0-9]{6,15}$"))
                return Results.BadRequest(new { error = "Please enter a valid phone number." });

            if (await db.Users.AnyAsync(u => u.Email == email))
                return Results.Conflict(new { error = "Email already registered." });

            var user = new User
            {
                FullName = fullName,
                Email = email,
                Country = req.Country,
                PhoneNumber = string.IsNullOrEmpty(phone) ? null : phone,
                AuthProvider = AuthProvider.EMAIL,
                Role = "customer"
            };
            user.PasswordHash = hasher.HashPassword(user, req.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Ok(new { user = new { user.Id, user.FullName, user.Email, user.Role } });
        });

        group.MapPost("/login", async (LoginRequest req, AppDbContext db, IConfiguration config) =>
        {
            var email = (req.Email ?? string.Empty).Trim().ToLowerInvariant();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user is null || user.PasswordHash is null)
                return Results.Unauthorized();

            var result = hasher.VerifyHashedPassword(user, user.PasswordHash, req.Password);
            if (result == PasswordVerificationResult.Failed)
                return Results.Unauthorized();

            user.LastLoginAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            var token = JwtTokenService.CreateToken(user, config);
            return Results.Ok(new { token, user = new { user.Id, user.FullName, user.Email, user.Role } });
        });

        group.MapGet("/me", async (HttpContext http, AppDbContext db) =>
        {
            var userId = http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? http.User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
            if (string.IsNullOrWhiteSpace(userId)) return Results.Unauthorized();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null) return Results.Unauthorized();
            return Results.Ok(new { user = new { user.Id, user.FullName, user.Email, user.Role } });
        }).RequireAuthorization();

        group.MapPost("/logout", () => Results.Ok(new { status = "logged_out" }));
    }
}
