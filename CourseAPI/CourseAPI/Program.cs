using CourseAPI.Data;
using CourseAPI.Data.Repos;
using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.Endpoints;
using CourseAPI.Entities;
using CourseAPI.Logging;
using CourseAPI.Security;
using CourseAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using System.Text;
using System.Text.Json.Serialization;


var builder = WebApplication.CreateBuilder(args);

// Lokale hemmeligheter (JWT-nøkkel). Filen er ignorert av git, men følger med i ZIP-leveransen.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var connectionString = builder.Configuration.GetConnectionString("Kursplassen")
    ?? throw new InvalidOperationException("Connection string 'Kursplassen' mangler i konfigurasjonen.");



// Registrer repositoryene som tjenester
builder.Services.AddScoped<ICourseRepo, CourseRepo>();
builder.Services.AddScoped<IRegistrationRepo, RegistrationRepo>();
builder.Services.AddScoped<IUserRepo, UserRepo>();

// Registrerer servicene som tjenester  
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<CourseService>();

// Sikkerhet
// Leser JWT-innstillingene én gang, slik at både token-servicen og valideringen bruker de samme verdiene
var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Seksjonen 'Jwt' mangler i konfigurasjonen.");

if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key mangler eller er kortere enn 32 tegn. Legg den i appsettings.Local.json (se README).");
}

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<JwtTokenService>();

// Validerer JWT-en i Authorization-headeren på hver forespørsel
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        // Behold claim-navnene slik de står i tokenet ("sub", "role") i stedet for å gjøre dem om til lange .NET-navn
        o.MapInboundClaims = false;

        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,

            ValidateAudience = true,
            ValidAudience = jwt.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),   // standard er 5 minutter

            // Forteller ASP.NET Core hvilke claims som er navn og rolle
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });

// Rolle-policyer som brukes på endepunktene med RequireAuthorization("...")
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Participant", p => p.RequireRole("Participant"))
    .AddPolicy("Instructor", p => p.RequireRole("Instructor"));


// Registrer password hasher som en tjeneste
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();


builder.Services.AddDbContext<KursplassenDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
           .UseSnakeCaseNamingConvention());

// Enumer sendes og leses som tekst i JSON, f.eks. "Published" i stedet for 1
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Registrerer TimeProvider
builder.Services.AddSingleton(TimeProvider.System);

// Registrer ProblemDetails
builder.Services.AddProblemDetails();

// Returner 400 ved ugyldig JSON også i Development.
builder.Services.Configure<RouteHandlerOptions>(options =>
{
    options.ThrowOnBadRequest = false;
});

// Begrenser antall forespørsler til innlogging og registrering (se Security/RateLimitingSetup.cs)
builder.Services.AddApiRateLimiting(builder.Configuration);

// Legger til helsesjekk og helsesjekk av database. Om database går ned skal vi ikke prøve å restarte
builder.Services.AddHealthChecks()
    .AddDbContextCheck<KursplassenDbContext>(tags: ["ready"]);

// Logging med Serilog (se Logging/LoggingSetup.cs)
builder.Services.AddApiLogging(builder.Configuration);

// Lager en OpenAPI-beskrivelse av endepunktene (vises på /openapi/v1.json), med JWT-støtte i Swagger
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
var app = builder.Build();

// Fanger uventede feil (500) som ProblemDetails
app.UseExceptionHandler();

// Én logglinje per forespørsel, uten sensitive data (se Logging/LoggingSetup.cs)
app.UseApiRequestLogging();

// Tomme svar som 401, 403 og 404 får en ProblemDetails-body
app.UseStatusCodePages();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Middlewaren må komme før rate limiteren, så e-posten er lest når grensen avgjøres
app.UseMiddleware<LoginEmailCaptureMiddleware>();
app.UseRateLimiter();

// Legger til endepunkter
app.MapCourseEndpoints();
app.MapRegistrationEndpoints();
app.MapAuthEndpoints();

// Ved feil: Appen kan stoppes og startes på nytt 
// Liveness: kjører ingen sjekker, svarer bare om appen lever
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});


// Ved feil: Slutter å sende brukere til appen, men lar den leve
// Readiness: kjører bare sjekkene med taggen "ready" (databasen)
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// Samlet helsesjekk 
// Returnerer 200 Healthy om ok, 503 Unhealthy hvis databasen ikke svarer
app.MapHealthChecks("/health");

// Database: migrer og legg inn testdata (kun lokalt)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<KursplassenDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.SeedAsync(db);
}

// API-dokumentasjon (kun lokalt)
if (app.Environment.IsDevelopment())
{   
    app.MapOpenApi();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Kursplassen v1");
    });
}


app.Run();

// Gjør Program synlig for integrasjonstestene (WebApplicationFactory<Program>)
public partial class Program { }