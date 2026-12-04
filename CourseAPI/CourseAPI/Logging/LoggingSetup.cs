using CourseAPI.Security;
using Serilog;
using Serilog.Events;

namespace CourseAPI.Logging
{
    public static class LoggingSetup
    {
        // Logging med Serilog. Oppsettet (nivåer, konsoll og fil) står i appsettings.json.
        public static IServiceCollection AddApiLogging(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSerilog((_, logger) => logger.ReadFrom.Configuration(configuration));
            return services;
        }

        // Én logglinje per forespørsel i stedet for mange fra rammeverket.
        // Logger bare metode, sti, statuskode, tid og bruker-ID. Aldri body, headere, query string eller IP-adresse.
        public static IApplicationBuilder UseApiRequestLogging(this IApplicationBuilder app)
        {
            return app.UseSerilogRequestLogging(options =>
            {
                options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} svarte {StatusCode} på {Elapsed:0} ms for {UserId}";

                // Bruker-ID-en (GUID fra "sub" i tokenet), aldri e-post eller navn
                options.EnrichDiagnosticContext = (diagnostics, http) =>
                    diagnostics.Set("UserId", http.User.GetUserIdOrNull()?.ToString() ?? "anonym");

                // Feil er Error, klientfeil (401, 403, 429 osv.) er Warning, helsesjekker er Debug (skjules normalt)
                options.GetLevel = (http, _, exception) =>
                    exception is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
                    : http.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Debug
                    : http.Response.StatusCode >= 400 ? LogEventLevel.Warning
                    : LogEventLevel.Information;
            });
        }
    }
}