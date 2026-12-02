using CourseAPI.Data;
using CourseAPI.Data.Repos;
using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.Endpoints;
using CourseAPI.Entities;
using CourseAPI.Security;
using CourseAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;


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

// Begrenser antall forespørsler til innlogging og registrering (se Security/RateLimitingSetup.cs)
builder.Services.AddApiRateLimiting(builder.Configuration);

// Lager en OpenAPI-beskrivelse av endepunktene (vises på /openapi/v1.json)
builder.Services.AddOpenApi();

var app = builder.Build();

// Fanger uventede feil (500) som ProblemDetails
app.UseExceptionHandler();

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
}


app.Run();