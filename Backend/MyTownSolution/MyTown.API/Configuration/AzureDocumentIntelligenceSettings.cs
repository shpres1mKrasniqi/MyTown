using System.ComponentModel.DataAnnotations;

namespace MyTown.API.Configuration;

/// <summary>
/// Azure AI Document Intelligence, used for ID-card scanning during registration
/// (configuration section "AzureDocumentIntelligence"). Optional: without it the scan endpoint reports that
/// scanning is not configured and everything else works.
/// </summary>
public sealed class AzureDocumentIntelligenceSettings : IValidatableObject
{
    public const string SectionName = "AzureDocumentIntelligence";

    public string? Endpoint { get; set; }

    public string? ApiKey { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Endpoint) && !string.IsNullOrWhiteSpace(ApiKey);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Endpoint)
            && !(Uri.TryCreate(Endpoint, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
        {
            yield return new ValidationResult(
                "AzureDocumentIntelligence:Endpoint (AZURE_DOC_ENDPOINT) must be an absolute https URL.",
                [nameof(Endpoint)]);
        }
    }
}
