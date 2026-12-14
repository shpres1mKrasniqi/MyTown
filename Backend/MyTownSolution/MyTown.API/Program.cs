using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MyTown.API.Configuration;
using MyTown.API.Extensions;
using MyTown.API.Hubs.Problems;
using MyTown.API.Hubs.Proposals;
using MyTown.API.Hubs.Votat;
using MyTown.API.Services;
using MyTown.Application;
using MyTown.Application.Authorization;
using MyTown.Application.DTOs.ProjectProposals;
using MyTown.Application.Ports.InboundPorts;
using MyTown.Application.Ports.OutboundPorts;
using MyTown.Application.Services;
using MyTown.Application.Settings;
using MyTown.Application.Validators;
using MyTown.Infrastructure;
using MyTown.Infrastructure.Hubs;
using MyTown.Infrastructure.Persistence.Data;
using MyTown.Infrastructure.Persistence.Mongo;
using MyTown.Infrastructure.Repositories;
using MyTown.Infrastructure.SeedData;
using MyTown.Infrastructure.Services;
using System.Security.Claims;
using System.Text;
using QuestPDF.Infrastructure;


// Local development: load a .env file from the working directory (see .env.example).
// Variables already set in the real environment take precedence over the file.
var dotEnvPath = Path.Combine(Directory.GetCurrentDirectory(), ".env");
if (File.Exists(dotEnvPath))
{
    DotNetEnv.Env.NoClobber().Load(dotEnvPath);
}

var builder = WebApplication.CreateBuilder(args);

// Configuration: appsettings*.json < legacy .env names (JWT_SECRET_KEY, ...) < Section__Key environment variables < command line.
// All settings are bound to typed, validated options; see Extensions/ServiceCollectionExtensions.cs.
builder.Configuration.AddLegacyEnvironmentVariables();
builder.Services.AddMyTownOptions();

//Quest PDF
QuestPDF.Settings.License = LicenseType.Community;


// Add services to the container
builder.Services.AddControllers();
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<CreateDepartmentValidator>();
builder.Services.AddOpenApi();

// Databaza (connection string validated at startup through DatabaseSettings)
builder.Services.AddDbContext<MyTownDbContext>((serviceProvider, options) =>
    options.UseSqlServer(serviceProvider.GetRequiredService<IOptions<DatabaseSettings>>().Value.ConnectionString));

// Pjesa e Authit: JWT from the "accessToken" HttpOnly cookie, settings from the "Jwt" section
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, jwtOptions) =>
    {
        var jwtSettings = jwtOptions.Value;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.ContainsKey("accessToken"))
                {
                    context.Token = context.Request.Cookies["accessToken"];
                }
                return Task.CompletedTask;
            }
        };
    });

//CORS: allowed origins from the "Cors" section (Development allows http://localhost:5173)
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>()
    .Configure<IOptions<CorsSettings>>((options, corsSettings) =>
    {
        options.AddPolicy(CorsSettings.FrontendPolicy, policy =>
        {
            policy
                .WithOrigins(corsSettings.Value.AllowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });

// Repot
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRoleRepository, RoleRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IDepartmentRepository, DepartmentRepository>();
builder.Services.AddScoped<IKomunaRepository, KomunaRepository>();
builder.Services.AddScoped<IStaffRepository, StaffRepository>();
builder.Services.AddScoped<IAuditRepository, AuditRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<ICitizenRepository, CitizenRepository>();
builder.Services.AddScoped<IIssueCategoryRepository, IssueCategoryRepository>();
builder.Services.AddScoped<IIssueRepository, IssueRepository>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IEventRepository, EventRepository>();
builder.Services.AddScoped<IProjectProposalRepository, ProjectProposalRepository>();
builder.Services.AddScoped<ISettingRepository, SettingRepository>();
builder.Services.AddScoped<IUserLockoutRepository, UserLockoutRepository>();
builder.Services.AddScoped<IMeetingRequestRepository, MeetingRequestRepository>();
builder.Services.AddScoped<IConstructionPermitRequestRepository, ConstructionPermitRequestRepository>();
builder.Services.AddScoped<IHistoryRepository, HistoryRepository>();
builder.Services.AddScoped<IWorkScheduleRepository, WorkScheduleRepository>();


// Servicet
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IDepartmentService, DepartmentService>();
builder.Services.AddScoped<IKomunaService, KomunaService>();
builder.Services.AddScoped<IStaffService, StaffService>();
builder.Services.AddScoped<ICitizenService, CitizenService>();
builder.Services.AddScoped<IIssueCategoryService, IssueCategoryService>();
builder.Services.AddScoped<IIssueService, IssueService>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddScoped<IPostInteractionService, PostInteractionService>();
builder.Services.AddScoped<IRealtimeInteractionNotifier, RealtimeInteractionNotifier>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
builder.Services.AddEmailDelivery();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IEventReactionService, EventReactionService>();
builder.Services.AddScoped<IProjectProposalService, ProjectProposalService>();
builder.Services.AddScoped<IProposalVotes, ProposalVotesService>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateProposalValidator>();
builder.Services.AddScoped<IMeetingRequestService, MeetingRequestService>();
builder.Services.AddScoped<IConstructionPermitRequestService, ConstructionPermitRequestService>();
builder.Services.AddScoped<IDocumentFileService, DocumentFileService>();
builder.Services.AddScoped<IHistoryService, HistoryService>();
builder.Services.AddScoped<IAdvancedSearchService, AdvancedSearchService>();
builder.Services.AddScoped<IAdvancedStaffSearch, AdvancedStaffSearch>();
builder.Services.AddScoped<IAdvancedMeetingRequestSearch, AdvancedMeetingRequestService>();
builder.Services.AddScoped<IDataExchangeService, DataExchangeService>();
builder.Services.AddScoped<IWorkScheduleService, WorkScheduleService>();

// Optional: Azure ID-card scanning (falls back to "not configured" when the settings are absent)
builder.Services.AddIdScanning();

//DI per mongo:
builder.Services.AddSingleton<MongoDbContext>();

//SignalR:

builder.Services.AddSignalR();
builder.Services.AddScoped<INotificationSender, SignalRNotificationSender>();

builder.Services.AddAuthorization(options =>
{
    var permissions = new[]
 {
    Permissions.CanCreateDepartment,
    Permissions.CanUpdateDepartment,
    Permissions.CanDeleteDepartment,
    Permissions.CanViewDepartments,

    Permissions.CanCreateStaff,
    Permissions.CanEditStaff,
    Permissions.CanDeleteStaff,
    Permissions.CanViewStaff,

    Permissions.CanCreateCitizen,
    Permissions.CanEditCitizen,
    Permissions.CanDeleteCitizen,
    Permissions.CanViewCitizen,

    Permissions.CanCreateKomuna,
    Permissions.CanEditKomuna,
    Permissions.CanDeleteKomuna,
    Permissions.CanViewKomuna,

    Permissions.CanCreateIssueCategory,
    Permissions.CanEditIssueCategory,
    Permissions.CanDeleteIssueCategory,
    Permissions.CanViewIssueCategory,

    Permissions.CanCreateEvent,
    Permissions.CanEditEvent,
    Permissions.CanDeleteEvent,
    Permissions.CanViewEvent,

    Permissions.CanCreateIssue,
    Permissions.CanEditIssue,
    Permissions.CanDeleteIssue,
    Permissions.CanViewIssue,

    Permissions.CanDeleteProjectProposal,
    Permissions.CanCreateProjectProposal,
    Permissions.CanEditProjectProposal,
    Permissions.CanViewProjectProposal,

    Permissions.CanVote,

    Permissions.CanCreateMeetingRequest,
    Permissions.CanEditMeetingRequestStatus,
    Permissions.CanDeleteMeetingRequest,
    Permissions.CanViewMeetingRequests,

    Permissions.CanExportHistoryPdf,
    Permissions.CanViewHistory,

    Permissions.CanCreateWorkSchedule,
    Permissions.CanEditWorkSchedule,
    Permissions.CanViewWorkSchedule,
    Permissions.CanDeleteWorkSchedule
};
    foreach (var premission in permissions)
    {
        options.AddPolicy(premission, policy => policy.RequireClaim(CustomClaimTypes.Permission, premission));
    }

});

var app = builder.Build();
//Pjesa e Seed Data
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<MyTownDbContext>();

    await RoleSeed.SeedRoleAsync(dbContext);
    await PermissionSeed.SeedPermissionsAsync(dbContext);
    await AdminSeed.SeedAdminAsync(
        dbContext,
        scope.ServiceProvider.GetRequiredService<IOptions<AdminSeedSettings>>().Value,
        app.Logger);
    await SettingsSeed.SeedSettingsAsync(dbContext);
}

//Kontrollojna a u lidh mongo apo jo:
using (var scope = app.Services.CreateScope())
{
    try
    {
        var mongoContext = scope.ServiceProvider.GetRequiredService<MongoDbContext>();

        var command = new MongoDB.Bson.BsonDocument("ping", 1);
        await mongoContext.Database.RunCommandAsync<MongoDB.Bson.BsonDocument>(command);
        await mongoContext.EnsureIndexesAsync();

        app.Logger.LogInformation("MongoDB connection established.");
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex,
            "MongoDB is not reachable or not configured; likes, comments, reactions and votes are unavailable until it is.");
    }
}

app.Logger.LogInformation(
    "Optional integrations: email delivery {EmailState}, ID scanning {IdScanState}.",
    app.Services.GetRequiredService<IOptions<EmailSettings>>().Value.IsConfigured ? "enabled" : "disabled",
    app.Services.GetRequiredService<IOptions<AzureDocumentIntelligenceSettings>>().Value.IsConfigured ? "enabled" : "disabled");

// --- HTTP PIPELINE ---
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

//app.UseHttpsRedirection();
app.UseRouting();
app.UseCors(CorsSettings.FrontendPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<EventHub>("/hubs/events");
app.MapHub<ProblemHub>("/hubs/problems");
app.MapHub<NotificationHub>("/hubs/notifications");
app.MapHub<VotatHub>("/hubs/votat");
app.MapHub<ProposalsHub>("/hubs/proposals");
app.UseStaticFiles();
app.MapControllers();


app.Run();
