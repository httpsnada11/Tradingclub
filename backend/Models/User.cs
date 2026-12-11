using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MyBackend.Models;

public enum AuthProvider
{
    EMAIL,
    GOOGLE
}

public enum UserStatus
{
    ACTIVE,
    SUSPENDED,
    PENDING_VERIFICATION
}

[Table("users")]
public class User
{
    [Key]
    [Column("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [Required]
    [Column("full_name")]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Column("email")]
    public string Email { get; set; } = string.Empty;

    [Column("country")]
    public string? Country { get; set; }

    [Column("phone_number")]
    public string? PhoneNumber { get; set; }

    [Column("password_hash")]
    public string? PasswordHash { get; set; }

    [Column("auth_provider")]
    public AuthProvider AuthProvider { get; set; } = AuthProvider.EMAIL;

    [Column("google_id")]
    public string? GoogleId { get; set; }

    [Column("is_email_verified")]
    public bool IsEmailVerified { get; set; } = false;

    [Column("status")]
    public UserStatus Status { get; set; } = UserStatus.ACTIVE;

    [Required]
    [Column("role")]
    public string Role { get; set; } = "customer";

    [Column("last_login_at")]
    public DateTime? LastLoginAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}