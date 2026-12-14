using System.ComponentModel.DataAnnotations;

namespace MyTown.Application.Settings;

/// <summary>
/// Password-reset code settings (configuration section "PasswordReset"). Validated at startup.
/// </summary>
public class PasswordResetSettings
{
    public const string SectionName = "PasswordReset";

    /// <summary>HMAC key used to hash reset codes before they are stored in the database.</summary>
    [Required(ErrorMessage = "PasswordReset:SecretKey (RESET_CODE_SECRET_KEY) is required.")]
    [MinLength(32, ErrorMessage = "PasswordReset:SecretKey (RESET_CODE_SECRET_KEY) must be at least 32 characters.")]
    public string SecretKey { get; set; } = string.Empty;

    [Range(5, 60, ErrorMessage = "PasswordReset:CodeExpirationMinutes (EMAIL_RESET_CODE_EXPIRATION_MINUTES) must be between 5 and 60.")]
    public int CodeExpirationMinutes { get; set; } = 15;
}
