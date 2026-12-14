using Microsoft.Extensions.Logging;
using MyTown.Application.Ports.OutboundPorts;

namespace MyTown.Infrastructure.Services;

/// <summary>
/// Registered when SMTP is not configured: the API keeps running, and any attempt to send email
/// fails with a clear error instead of an SMTP connection failure.
/// </summary>
public sealed class DisabledEmailService : IEmailService
{
    private readonly ILogger<DisabledEmailService> _logger;

    public DisabledEmailService(ILogger<DisabledEmailService> logger)
    {
        _logger = logger;
    }

    public Task SendPasswordResetCodeAsync(string toEmail, string firstName, string code)
    {
        _logger.LogWarning(
            "Password-reset email was not sent because email delivery is not configured (Email:SenderEmail / Email:AppPassword).");

        return Task.FromException(new InvalidOperationException("Email delivery is not configured on this server."));
    }
}
