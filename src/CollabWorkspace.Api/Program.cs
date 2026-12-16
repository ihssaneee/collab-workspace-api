// ============================================================
// Imports
// ============================================================

using CollabWorkspace.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using CollabWorkspace.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using CollabWorkspace.Infrastructure.Authentication;
using Microsoft.OpenApi;
using CollabWorkspace.Infrastructure.Services;
using System.Text.Json.Serialization;
using CollabWorkspace.Application.Interfaces;
using CollabWorkspace.Application.features.Workspaces.Commands.CreateWorkspace;
using FluentValidation;
using CollabWorkspace.Application.Behaviors;
using CollabWorkspace.Api.Exceptions;
using CollabWorkspace.Infrastructure.Settings;
using CollabWorkspace.Infrastructure.Persistence.Interceptors;



var builder = WebApplication.CreateBuilder(args);


// ============================================================
// API / Swagger
// ============================================================

// Register controller support so ASP.NET Core can discover controllers.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });


var myAngularPolicy = "_myAngularPolicy";

builder.Services.AddCors(options =>
{
    options.AddPolicy(name: myAngularPolicy,
        policy =>
        {
            policy.WithOrigins("http://localhost:4200") 
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
});

// Register services needed by Swagger/OpenAPI.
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
        Description = "Enter your JWT token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});


// ============================================================
// Database
// ============================================================

// Register EF Core DbContext.
// The connection string is read from application configuration / User Secrets.
builder.Services.AddDbContext<CollabWorkspaceDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
    .AddInterceptors(new UniqueConstraintInterceptor()));

builder.Services.AddScoped<ICollabWorkspaceDbContext>(provider =>
    provider.GetRequiredService<CollabWorkspaceDbContext>());


// ============================================================
// ASP.NET Core Identity
// ============================================================

// Register Identity for user management:
// - creating users
// - password hashing and verification
// - user/account management
// - roles
//
// Identity stores its data through our EF Core DbContext.
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole<Guid>>()
.AddEntityFrameworkStores<CollabWorkspaceDbContext>();


// ============================================================
// JWT Configuration
// ============================================================

// Bind the "Authentication:Jwt" configuration section
// to the JwtOptions class so we can inject JWT settings.
builder.Services
    .AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("Authentication:Jwt"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<EmailSettings>()
    .BindConfiguration("EmailSettings")
    .Validate(s => !string.IsNullOrWhiteSpace(s.FrontendBaseUrl), "FrontendBaseUrl is required.")
    .Validate(s => !string.IsNullOrWhiteSpace(s.SmtpHost), "SmtpHost is required.")
    .ValidateOnStart();

builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();

builder.Services.AddScoped<IWorkspaceService, WorkspaceService>();

builder.Services.AddScoped<IInvitationTokenGenerator, InvitationTokenGenerator>();


builder.Services.AddHostedService<OutboxProcessor>();

// ============================================================
// Authentication
// ============================================================

// Tell ASP.NET Core that JWT Bearer tokens are the authentication
// mechanism used to identify users making API requests.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Keep JWT claim names as they appear in the token
        // instead of mapping them to older .NET claim names.
        options.MapInboundClaims = false;

        // Rules used to decide whether an incoming JWT is valid.
        options.TokenValidationParameters = new TokenValidationParameters
        {
            // Token must have our expected issuer.
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Authentication:Jwt:Issuer"],

            // Token must have our expected audience.
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Authentication:Jwt:Audience"],

            // Reject expired tokens.
            ValidateLifetime = true,

            // Verify that the token was signed with our trusted key.
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    builder.Configuration["Authentication:Jwt:Secret"]!)),

            // Only accept tokens signed using HMAC-SHA256.
            ValidAlgorithms = new[]
            {
                SecurityAlgorithms.HmacSha256
            }
        };
    });

builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();

// ============================================================
// Application
// ============================================================

builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblyContaining<ICollabWorkspaceDbContext>();
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});

builder.Services.AddValidatorsFromAssemblyContaining<CreateWorkspaceCommandValidator>();

builder.Services.AddScoped<IUserService, UserService>();

// ============================================================
// Exception Handling
// ============================================================

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ============================================================
// Authorization
// ============================================================

// Enables authorization checks such as [Authorize]
// after authentication has identified the user.
builder.Services.AddAuthorization();


// ============================================================
// Authentication Services
// ============================================================

// Register our JWT token service with dependency injection.
// Whenever ITokenService is requested, provide JwtTokenService.
builder.Services.AddScoped<ITokenService, JwtTokenService>();


var app = builder.Build();

app.UseExceptionHandler();


// ============================================================
// HTTP Request Pipeline
// ============================================================

// Swagger is enabled only during development.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Redirect HTTP requests to HTTPS.
app.UseHttpsRedirection();

// Enable CORS.
app.UseCors(myAngularPolicy);

// Authenticate the request and build HttpContext.User.
app.UseAuthentication();


// Check whether the authenticated user is allowed
// to access the requested resource.
app.UseAuthorization();

// Connect controller routes to the HTTP pipeline.
app.MapControllers();


// Start the application.
app.Run();