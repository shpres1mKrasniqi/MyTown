using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Memory;

namespace MyTown.API.Configuration;

/// <summary>
/// Maps the flat variable names used by existing .env files (JWT_SECRET_KEY, CONNECTION_STRING, ...)
/// onto the hierarchical configuration keys the settings classes bind to, so those files keep working.
/// Precedence: appsettings*.json &lt; these names &lt; standard "Section__Key" variables &lt; command line.
/// </summary>
public static class LegacyEnvironmentVariables
{
    public static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["CONNECTION_STRING"] = "ConnectionStrings:DefaultConnection",
        ["MONGO_CONNECTION_STRING"] = "Mongo:ConnectionString",
        ["MONGO_DATABASE"] = "Mongo:Database",
        ["JWT_SECRET_KEY"] = "Jwt:SecretKey",
        ["JWT_ISSUER"] = "Jwt:Issuer",
        ["JWT_AUDIENCE"] = "Jwt:Audience",
        ["JWT_ACCESS_TOKEN_MINUTES"] = "Jwt:AccessTokenExpirationMinutes",
        ["JWT_REFRESH_TOKEN_DAYS"] = "Jwt:RefreshTokenExpirationDays",
        ["REFRESH_TOKEN_SECRET_KEY"] = "Jwt:RefreshTokenSecretKey",
        ["RESET_CODE_SECRET_KEY"] = "PasswordReset:SecretKey",
        ["EMAIL_RESET_CODE_EXPIRATION_MINUTES"] = "PasswordReset:CodeExpirationMinutes",
        ["EMAIL_SMTP_HOST"] = "Email:SmtpHost",
        ["EMAIL_SMTP_PORT"] = "Email:SmtpPort",
        ["EMAIL_SENDER"] = "Email:SenderEmail",
        ["EMAIL_SENDER_NAME"] = "Email:SenderName",
        ["EMAIL_APP_PASSWORD"] = "Email:AppPassword",
        ["AZURE_DOC_ENDPOINT"] = "AzureDocumentIntelligence:Endpoint",
        ["AZURE_DOC_KEY"] = "AzureDocumentIntelligence:ApiKey",
        ["DEFAULT_ADMIN_PASSWORD"] = "AdminSeed:Password",
    };

    /// <summary>Comma-separated list of origins, mapped to Cors:AllowedOrigins:0..n.</summary>
    public const string CorsAllowedOrigins = "CORS_ALLOWED_ORIGINS";

    public static ConfigurationManager AddLegacyEnvironmentVariables(this ConfigurationManager configuration)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (variable, key) in Map)
        {
            var value = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrWhiteSpace(value))
            {
                values[key] = value;
            }
        }

        var origins = Environment.GetEnvironmentVariable(CorsAllowedOrigins);
        if (!string.IsNullOrWhiteSpace(origins))
        {
            var index = 0;
            foreach (var origin in origins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                values[$"Cors:AllowedOrigins:{index++}"] = origin;
            }
        }

        if (values.Count == 0)
        {
            return configuration;
        }

        // Insert just before the unprefixed environment-variable source so that "Section__Key" variables still win.
        var sources = configuration.Sources;
        var position = sources.Count;
        for (var i = 0; i < sources.Count; i++)
        {
            if (sources[i] is EnvironmentVariablesConfigurationSource { Prefix: null or "" })
            {
                position = i;
                break;
            }
        }

        sources.Insert(position, new MemoryConfigurationSource { InitialData = values });
        return configuration;
    }
}
