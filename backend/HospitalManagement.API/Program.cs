using HospitalManagement.API.Middleware;
using HospitalManagement.BLL.Interfaces;
using HospitalManagement.BLL.Services;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DAL.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ModelContextProtocol.AspNetCore;
using ModelContextProtocol.Server;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();
builder.Services.AddHttpClient<
    HospitalManagement.API.AI.IOpenAiAiService,
    HospitalManagement.API.AI.OpenAiAiService>();
builder.Services.AddScoped<
    HospitalManagement.API.AI.IHospitalDataChatService,
    HospitalManagement.API.AI.HospitalDataChatService>();
builder.Services.AddSingleton<HospitalManagement.API.AI.AiPendingActionStore>();
builder.Services.AddScoped<
    HospitalManagement.API.AI.IHospitalActionService,
    HospitalManagement.API.AI.HospitalActionService>();
builder.Services.AddHttpClient("google-video", client => client.Timeout = TimeSpan.FromMinutes(5));
builder.Services.AddHttpClient("qdrant");
builder.Services.AddScoped<
    HospitalManagement.API.AI.IQdrantDocumentService,
    HospitalManagement.API.AI.QdrantDocumentService>();
builder.Services.AddSingleton<
    HospitalManagement.API.AI.IGoogleVideoService,
    HospitalManagement.API.AI.GoogleVideoService>();

// Configure MySQL connection
var connectionString = builder.Configuration.GetConnectionString("AdminDatabase")
    ?? throw new InvalidOperationException("Connection string 'AdminDatabase' is not configured.");
builder.Services.AddScoped(_ => new AdminDbContext(connectionString));

// JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt");
var signingKey = jwtSettings["Key"];
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 bytes.");
}

var key = Encoding.UTF8.GetBytes(signingKey);
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSettings["Audience"],
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var tokenId = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Jti);
            if (string.IsNullOrWhiteSpace(tokenId))
            {
                context.Fail("The access token has no session identifier.");
                return;
            }

            var userService = context.HttpContext.RequestServices.GetRequiredService<IUserService>();
            if (!await userService.IsSessionActiveAsync(tokenId, context.HttpContext.RequestAborted))
            {
                context.Fail("The access token session is no longer active.");
            }
        }
    };
});

builder.Services.AddAuthorization();

// Add CORS for Angular frontend
var angularOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? new[] { "http://localhost:4200" };
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy.WithOrigins(angularOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

// Add services
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPatientService, PatientService>();
builder.Services.AddScoped<IPatientRepository, PatientRepository>();
builder.Services.AddScoped<IFacilityService, FacilityService>();
builder.Services.AddScoped<IFacilityRepository, FacilityRepository>();
builder.Services.AddScoped<IClinicalService, ClinicalService>();
builder.Services.AddScoped<IClinicalRepository, ClinicalRepository>();
builder.Services.AddScoped<IProviderService, ProviderService>();
builder.Services.AddScoped<IProviderRepository, ProviderRepository>();
builder.Services.AddScoped<IMedicationService, MedicationService>();
builder.Services.AddScoped<IMedicationRepository, MedicationRepository>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IAppointmentRepository, AppointmentRepository>();
builder.Services.AddScoped<IEncounterService, EncounterService>();
builder.Services.AddScoped<IEncounterRepository, EncounterRepository>();
builder.Services.AddScoped<ILaboratoryService, LaboratoryService>();
builder.Services.AddScoped<ILaboratoryRepository, LaboratoryRepository>();
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IBillingRepository, BillingRepository>();
builder.Services.AddScoped<IPortalService, PortalService>();
builder.Services.AddScoped<IPortalRepository, PortalRepository>();
builder.Services.AddScoped<IAdminResourceService, AdminResourceService>();
builder.Services.AddScoped<IAdminResourceRepository, AdminResourceRepository>();
builder.Services.AddScoped<IWorkRequestService, WorkRequestService>();
builder.Services.AddScoped<IWorkRequestRepository, WorkRequestRepository>();
builder.Services.AddScoped<IPortalResourceService, PortalResourceService>();
builder.Services.AddScoped<IPortalResourceRepository, PortalResourceRepository>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a valid access token."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();
var portalDatabase = new AdminDbContext(connectionString);
await portalDatabase.EnsureAdminSchemaUpdatesAsync(CancellationToken.None);
await portalDatabase.EnsurePortalSchemaUpdatesAsync(CancellationToken.None);
var authorizationInitializer = new AdminAuthorizationInitializer(portalDatabase);
await authorizationInitializer.EnsureSeededAsync(CancellationToken.None);

if (app.Environment.IsDevelopment())
{
    if (builder.Configuration.GetValue<bool>("DemoData:Enabled"))
    {
        var demoDataSeeder = new DevelopmentPortalDemoSeeder(
            portalDatabase,
            app.Services.GetRequiredService<ILogger<DevelopmentPortalDemoSeeder>>());
        await demoDataSeeder.SeedAsync(CancellationToken.None);
    }
}

// Configure HTTP pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseHttpsRedirection();
app.UseCors("AllowAngular");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapMcp("/mcp").RequireAuthorization();

app.Run();