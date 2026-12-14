using System.ComponentModel.DataAnnotations;

namespace MyTown.Application.Settings
{
    /// <summary>
    /// JWT access-token and refresh-token settings (configuration section "Jwt").
    /// Validated at startup; the API does not start without them.
    /// </summary>
    public class JwtSettings
    {
        public const string SectionName = "Jwt";

        [Required(ErrorMessage = "Jwt:SecretKey (JWT_SECRET_KEY) is required.")]
        [MinLength(32, ErrorMessage = "Jwt:SecretKey (JWT_SECRET_KEY) must be at least 32 characters (256 bits for HS256).")]
        public string SecretKey { get; set; } = string.Empty;

        [Required(ErrorMessage = "Jwt:Issuer (JWT_ISSUER) is required.")]
        public string Issuer { get; set; } = string.Empty;

        [Required(ErrorMessage = "Jwt:Audience (JWT_AUDIENCE) is required.")]
        public string Audience { get; set; } = string.Empty;

        [Range(1, 1440, ErrorMessage = "Jwt:AccessTokenExpirationMinutes (JWT_ACCESS_TOKEN_MINUTES) must be between 1 and 1440.")]
        public int AccessTokenExpirationMinutes { get; set; } = 15;

        [Range(1, 90, ErrorMessage = "Jwt:RefreshTokenExpirationDays (JWT_REFRESH_TOKEN_DAYS) must be between 1 and 90.")]
        public int RefreshTokenExpirationDays { get; set; } = 7;

        /// <summary>HMAC key used to hash refresh tokens before they are stored in the database.</summary>
        [Required(ErrorMessage = "Jwt:RefreshTokenSecretKey (REFRESH_TOKEN_SECRET_KEY) is required.")]
        [MinLength(32, ErrorMessage = "Jwt:RefreshTokenSecretKey (REFRESH_TOKEN_SECRET_KEY) must be at least 32 characters.")]
        public string RefreshTokenSecretKey { get; set; } = string.Empty;
    }
}
