using System.ComponentModel.DataAnnotations;

namespace MyTown.Application.Settings
{
    /// <summary>
    /// SMTP settings (configuration section "Email").
    /// Email delivery is optional: without SenderEmail and AppPassword the API still starts,
    /// and sending a password-reset email fails with a clear "not configured" error.
    /// </summary>
    public class EmailSettings : IValidatableObject
    {
        public const string SectionName = "Email";

        [Required(ErrorMessage = "Email:SmtpHost (EMAIL_SMTP_HOST) must not be empty.")]
        public string SmtpHost { get; set; } = "smtp.gmail.com";

        [Range(1, 65535, ErrorMessage = "Email:SmtpPort (EMAIL_SMTP_PORT) must be a valid port number.")]
        public int SmtpPort { get; set; } = 587;

        public string? SenderEmail { get; set; }

        public string SenderName { get; set; } = "MyTown";

        public string? AppPassword { get; set; }

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(SenderEmail) && !string.IsNullOrWhiteSpace(AppPassword);

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!string.IsNullOrWhiteSpace(SenderEmail) && !new EmailAddressAttribute().IsValid(SenderEmail))
            {
                yield return new ValidationResult(
                    "Email:SenderEmail (EMAIL_SENDER) must be a valid email address.",
                    [nameof(SenderEmail)]);
            }
        }
    }
}
