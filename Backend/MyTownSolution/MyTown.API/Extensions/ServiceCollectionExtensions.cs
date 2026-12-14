using Azure;
using Azure.AI.FormRecognizer.DocumentAnalysis;
using Microsoft.Extensions.Options;
using MyTown.API.Configuration;
using MyTown.Application.Ports.InboundPorts;
using MyTown.Application.Ports.OutboundPorts;
using MyTown.Application.Services;
using MyTown.Application.Settings;
using MyTown.Infrastructure.Persistence.Mongo;
using MyTown.Infrastructure.Repositories;
using MyTown.Infrastructure.SeedData;
using MyTown.Infrastructure.Services;

namespace MyTown.API.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Binds every settings class to its configuration section and validates it.
    /// Required settings (database, JWT, password reset) and the shape of optional ones are checked at startup,
    /// so a misconfigured API fails immediately with a message naming the missing key.
    /// </summary>
    public static IServiceCollection AddMyTownOptions(this IServiceCollection services)
    {
        services.AddOptions<DatabaseSettings>()
            .Configure<IConfiguration>((settings, configuration) =>
                settings.ConnectionString = configuration.GetConnectionString(DatabaseSettings.ConnectionStringName) ?? string.Empty)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddValidatedOptions<JwtSettings>(JwtSettings.SectionName, validateOnStart: true);
        services.AddValidatedOptions<PasswordResetSettings>(PasswordResetSettings.SectionName, validateOnStart: true);
        services.AddValidatedOptions<EmailSettings>(EmailSettings.SectionName, validateOnStart: true);
        services.AddValidatedOptions<AzureDocumentIntelligenceSettings>(AzureDocumentIntelligenceSettings.SectionName, validateOnStart: true);
        services.AddValidatedOptions<CorsSettings>(CorsSettings.SectionName, validateOnStart: true);
        services.AddValidatedOptions<FileStorageSettings>(FileStorageSettings.SectionName, validateOnStart: true);

        // Validated on first use: the API can start without MongoDB, and the admin seed only runs in Development.
        services.AddValidatedOptions<MongoSettings>(MongoSettings.SectionName, validateOnStart: false);
        services.AddValidatedOptions<AdminSeedSettings>(AdminSeedSettings.SectionName, validateOnStart: false);

        return services;
    }

    /// <summary>SMTP email when configured, otherwise a service that reports email as unavailable.</summary>
    public static IServiceCollection AddEmailDelivery(this IServiceCollection services)
    {
        services.AddScoped<IEmailService>(serviceProvider =>
            serviceProvider.GetRequiredService<IOptions<EmailSettings>>().Value.IsConfigured
                ? ActivatorUtilities.CreateInstance<SmtpEmailService>(serviceProvider)
                : ActivatorUtilities.CreateInstance<DisabledEmailService>(serviceProvider));

        return services;
    }

    /// <summary>Azure ID-card scanning when configured, otherwise a service that reports scanning as unavailable.</summary>
    public static IServiceCollection AddIdScanning(this IServiceCollection services)
    {
        services.AddSingleton(serviceProvider =>
        {
            var settings = serviceProvider.GetRequiredService<IOptions<AzureDocumentIntelligenceSettings>>().Value;
            if (!settings.IsConfigured)
            {
                throw new InvalidOperationException("Azure Document Intelligence is not configured.");
            }

            return new DocumentAnalysisClient(new Uri(settings.Endpoint!), new AzureKeyCredential(settings.ApiKey!));
        });

        services.AddScoped<IIdScanService>(serviceProvider =>
            serviceProvider.GetRequiredService<IOptions<AzureDocumentIntelligenceSettings>>().Value.IsConfigured
                ? ActivatorUtilities.CreateInstance<AzureIdScanService>(serviceProvider)
                : new UnavailableIdScanService());

        return services;
    }

    private static void AddValidatedOptions<TOptions>(this IServiceCollection services, string sectionName, bool validateOnStart)
        where TOptions : class
    {
        var builder = services.AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations();

        if (validateOnStart)
        {
            builder.ValidateOnStart();
        }
    }
}
