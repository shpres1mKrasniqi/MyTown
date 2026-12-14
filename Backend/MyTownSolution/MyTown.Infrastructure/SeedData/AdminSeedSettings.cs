using System.ComponentModel.DataAnnotations;

namespace MyTown.Infrastructure.SeedData;

/// <summary>
/// Initial administrator account (configuration section "AdminSeed").
/// The account is only created when a password is configured; there is no built-in default password.
/// </summary>
public class AdminSeedSettings
{
    public const string SectionName = "AdminSeed";

    [Required(ErrorMessage = "AdminSeed:Email must not be empty.")]
    [EmailAddress(ErrorMessage = "AdminSeed:Email must be a valid email address.")]
    public string Email { get; set; } = "admin@myTown.com";

    [MinLength(8, ErrorMessage = "AdminSeed:Password (DEFAULT_ADMIN_PASSWORD) must be at least 8 characters.")]
    public string? Password { get; set; }
}
