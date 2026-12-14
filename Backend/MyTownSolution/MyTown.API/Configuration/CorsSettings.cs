using System.ComponentModel.DataAnnotations;

namespace MyTown.API.Configuration;

/// <summary>
/// Browser origins allowed to call the API with credentials (configuration section "Cors").
/// Example: "Cors": { "AllowedOrigins": [ "https://mytown.example.com" ] }.
/// </summary>
public sealed class CorsSettings : IValidatableObject
{
    public const string SectionName = "Cors";
    public const string FrontendPolicy = "AllowFrontend";

    public string[] AllowedOrigins { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var origin in AllowedOrigins)
        {
            var isOrigin = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && uri.AbsolutePath == "/"
                && !origin.EndsWith('/');

            if (!isOrigin)
            {
                yield return new ValidationResult(
                    $"Cors:AllowedOrigins contains '{origin}', which is not an origin such as https://app.example.com (no path, no trailing slash).",
                    [nameof(AllowedOrigins)]);
            }
        }
    }
}
