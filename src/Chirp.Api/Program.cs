using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chirp.Api;
using Chirp.Core;
using Chirp.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// JWT signing key comes from the JWT_KEY environment variable in production,
// with a development-only fallback so the demo runs out of the box.
var jwtKey = Environment.GetEnvironmentVariable("JWT_KEY")
    ?? builder.Configuration["Jwt:Key"]
    ?? "chirp-dev-signing-key-change-me-in-production-0123456789";
var signingKeyBytes = Encoding.UTF8.GetBytes(jwtKey);
if (signingKeyBytes.Length < 32)
{
    // HS256 needs at least 256 bits of key material; derive it from short keys.
    signingKeyBytes = SHA256.HashData(signingKeyBytes);
}

// Storage: PostgreSQL via EF Core when DATABASE_URL (Neon/Render URI) or
// ConnectionStrings__ChirpDb is set; otherwise the seeded in-memory demo
// store. The connection string is a secret and only comes from the
// environment, never from source control.
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
var configuredConnectionString = builder.Configuration.GetConnectionString("ChirpDb");
string? chirpConnectionString;
try
{
    chirpConnectionString = ChirpDatabase.ResolveConnectionString(
        databaseUrl, configuredConnectionString);
    // Secret-free shape of the DB config (host/port/database/username,
    // password length + special-char classes, raw-value flags). This
    // is the line that tells us what the hosting dashboard actually
    // handed the app when a login 500s on host parsing.
    Console.WriteLine(ChirpDatabase.SafeDiagnostic(
        databaseUrl, configuredConnectionString, chirpConnectionString));
}
catch (Exception ex)
{
    Console.WriteLine(ChirpDatabase.SafeDiagnostic(
        databaseUrl, configuredConnectionString, null));
    Console.WriteLine(
        $"Chirp DB configuration error: {ex.GetType().Name}: {ex.Message}");
    throw;
}
if (chirpConnectionString is not null)
{
    builder.Services.AddSingleton<IChirpStore>(_ => new EfChirpStore(
        ChirpDatabase.NpgsqlOptions(chirpConnectionString),
        message => Console.WriteLine(message)));
    Console.WriteLine("Chirp storage: PostgreSQL (EF Core, Code First migrations).");
}
else
{
    builder.Services.AddSingleton<IChirpStore, InMemoryChirpStore>();
    Console.WriteLine(
        "Chirp storage: in-memory demo store (data resets on restart). " +
        "Set DATABASE_URL to use PostgreSQL.");
}
builder.Services.AddSingleton<IAuthService>(sp =>
    new AuthService(sp.GetRequiredService<IChirpStore>()));
builder.Services.AddSingleton<IEmailService, SmtpEmailService>();
builder.Services.AddSingleton<IPostService, PostService>();
builder.Services.AddSingleton<IUserService, UserService>();
builder.Services.AddSingleton<IDiscoveryService, DiscoveryService>();
builder.Services.AddSingleton<ICommunityService, CommunityService>();
builder.Services.AddSingleton<IPageService, PageService>();
builder.Services.AddSingleton(new JwtTokenService(signingKeyBytes));
builder.Services.AddHttpClient<GoogleTokenVerifier>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy => policy
        .AllowAnyOrigin()
        .AllowAnyHeader()
        .AllowAnyMethod());
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtTokenService.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtTokenService.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new
                    {
                        message = "Unauthorized. Please log in with a valid token.",
                    }));
                }
            },
            OnForbidden = async context =>
            {
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(JsonSerializer.Serialize(new
                    {
                        message = "Forbidden.",
                    }));
                }
            },
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Chirp API",
        Version = "v1",
        Description = "REST API for Chirp, a social app built with ASP.NET Core 8 and React.",
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT returned by POST /api/auth/login.",
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer",
                },
            },
            Array.Empty<string>()
        },
    });
});

var app = builder.Build();

// Uniform JSON error shape: { "message": "..." } for every failure.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (ChirpValidationException ex)
    {
        await WriteError(context, StatusCodes.Status400BadRequest, ex.Message);
    }
    catch (ChirpConflictException ex)
    {
        await WriteError(context, StatusCodes.Status409Conflict, ex.Message);
    }
    catch (ChirpNotFoundException ex)
    {
        await WriteError(context, StatusCodes.Status404NotFound, ex.Message);
    }
    catch (ChirpForbiddenException ex)
    {
        await WriteError(context, StatusCodes.Status403Forbidden, ex.Message);
    }
    catch (Exception ex)
    {
        // Never swallow the exception: the response stays generic, but
        // the full error goes to the logs. A silent handler once hid a
        // broken database connection behind "Something went wrong."
        // while /health reported ok.
        app.Logger.LogError(
            ex, "Unhandled exception handling {Method} {Path}",
            context.Request.Method, context.Request.Path);
        await WriteError(context, StatusCodes.Status500InternalServerError, "Something went wrong.");
    }
});

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "Chirp API v1");
});

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new
{
    name = "Chirp API",
    status = "ok",
    docs = "/swagger",
})).AllowAnonymous();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    version = "1.0.0",
})).AllowAnonymous();

app.MapControllers();

// Build the store eagerly so a broken database connection shows up in
// the startup logs immediately instead of failing the first login with
// a bare 500 while /health reports ok. The singleton factory is not
// cached on failure, so later requests retry construction.
try
{
    var store = app.Services.GetRequiredService<IChirpStore>();
    app.Logger.LogInformation(
        "Chirp store ready: {Users} users, {Posts} posts.",
        store.Users.Count, store.Posts.Count);
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Chirp store failed to initialise at startup.");
}

// Listening address comes from ASPNETCORE_HTTP_PORTS / ASPNETCORE_URLS when set
// (the Dockerfile defaults ASPNETCORE_HTTP_PORTS to 10000).
app.Run();

static async Task WriteError(HttpContext context, int statusCode, string message)
{
    if (context.Response.HasStarted)
    {
        return;
    }

    context.Response.StatusCode = statusCode;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsync(JsonSerializer.Serialize(new { message }));
}
