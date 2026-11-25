using RoofingCRM.Auth;
using RoofingCRM.DataLayer.Interfaces.Claims;
using RoofingCRM.DataLayer.Interfaces.Contractors;
using RoofingCRM.DataLayer.Interfaces.Users;
using RoofingCRM.DataLayer.Repository.Claims;
using RoofingCRM.DataLayer.Repository.Contractors;
using RoofingCRM.DataLayer.Repository.Users;
using RoofingCRM.Infrastructure.Json;
using RoofingCRM.Infrastructure.Notifications;
using RoofingCRM.Infrastructure.Storage;
using RoofingCRM.Services.Claims;
using RoofingCRM.Services.Interfaces.Claims;
using RoofingCRM.Services.Interfaces.Invites;
using RoofingCRM.Services.Interfaces.Notifications;
using RoofingCRM.Services.Invites;
using RoofingCRM.Services.Notifications;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

var builder = WebApplication.CreateBuilder(args);

// Local secrets (connection strings with the SA password). Gitignored; see README.md.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var services = builder.Services;
var config = builder.Configuration;

// ---------- platform ----------
services.AddControllers(o =>
    {
        // Validation error keys use the JSON (camelCase) names, e.g. "homeownerName".
        o.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
services.AddOpenApi();
services.AddProblemDetails();
services.AddMemoryCache();
services.AddHealthChecks();

services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

services.AddRoofingAuth(config, builder.Environment);
services.Configure<Auth0ManagementOptions>(config.GetSection(Auth0ManagementOptions.Section));
services.AddHttpClient(Auth0Management.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15));
services.AddSingleton<Auth0Management>();

// ---------- repositories ----------
services.AddScoped<IAppUserRepository, AppUserRepository>();
services.AddScoped<IClaimRepository, ClaimRepository>();
services.AddScoped<IClaimFileRepository, ClaimFileRepository>();
services.AddScoped<IFindingRepository, FindingRepository>();
services.AddScoped<IContractorRepository, ContractorRepository>();

// ---------- services ----------
services.AddScoped<IClaimService, ClaimService>();
services.AddScoped<IClaimFileService, ClaimFileService>();
services.AddScoped<IInviteService, InviteService>();
services.AddScoped<INotificationService, NotificationService>();

// ---------- storage / email ----------
services.Configure<BlobStorageOptions>(config.GetSection(BlobStorageOptions.Section));
services.AddSingleton(sp => new BlobServiceClient(sp.GetRequiredService<IOptions<BlobStorageOptions>>().Value.ConnectionString));
services.AddSingleton<BlobStorage>();
services.AddHostedService<BlobStorageInitializer>();

services.Configure<NotificationOptions>(config.GetSection(NotificationOptions.Section));
services.AddSingleton<IEmailSender, LoggingEmailSender>();   // swap for a real sender (ACS/SendGrid) later

var app = builder.Build();

// ---------- pipeline ----------
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();   // /openapi/v1.json
else
    app.UseHttpsRedirection();

app.UseCors();
app.UseAuthentication();
app.UseMiddleware<CurrentUserMiddleware>();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();

/// <summary>Lets RoofingCRM.Tests start the API in-process (WebApplicationFactory&lt;Program&gt;).</summary>
public partial class Program;
