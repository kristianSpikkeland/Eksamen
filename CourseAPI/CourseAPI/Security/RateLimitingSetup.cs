using System.Threading.RateLimiting;

namespace CourseAPI.Security
{
    public static class RateLimitingSetup
    {
        // Innstillingene for én grense, hentet fra en seksjon under "RateLimiting" i konfigurasjonen
        public sealed class RateLimitPolicyOptions
        {
            public int PermitLimit { get; set; }
            public int WindowMinutes { get; set; } = 1;
        }

        // Navnet på policyen for registrering. Brukes både her og på endepunktet, så det bare står ett sted.
        public const string RegisterPolicy = "register";

        // Navnet på innloggingsendepunktet. Settes med .WithName(...) i AuthEndpoints,
        // og brukes til å kjenne igjen innloggingen i middlewaren og i den globale grensen.
        public const string LoginEndpointName = "Login";

        public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
        {
            // Standardverdiene brukes hvis seksjonen mangler i konfigurasjonen
            var loginPerIpAndEmail = ReadOptions(configuration, "RateLimiting:LoginPerIpAndEmail", defaultPermitLimit: 5, defaultWindowMinutes: 1);
            var loginPerEmail = ReadOptions(configuration, "RateLimiting:LoginPerEmail", defaultPermitLimit: 20, defaultWindowMinutes: 10);
            var loginPerIp = ReadOptions(configuration, "RateLimiting:LoginPerIp", defaultPermitLimit: 50, defaultWindowMinutes: 1);
            var register = ReadOptions(configuration, "RateLimiting:Register", defaultPermitLimit: 50, defaultWindowMinutes: 1);

            services.AddRateLimiter(limiter =>
            {
                // 429 Too Many Requests når en grense er nådd
                limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Registrering: én grense per IP, satt som policy direkte på endepunktet.
                // Per e-post ville ikke virket, fordi hver registrering bruker en ny e-post.
                limiter.AddPolicy(RegisterPolicy, context => FixedWindow(GetIp(context), register));

                // Innlogging: tre grenser i én kjede. Et endepunkt kan bare ha én policy,
                // men den globale grensen kan ha så mange ledd som trengs. Alle må godta forespørselen.
                // Kjeden stopper ved første avvisning, så den strengeste grensen står først.
                // Alle andre endepunkter får "ingen grense" her.
                limiter.GlobalLimiter = PartitionedRateLimiter.CreateChained(

                    // Ledd 1, per IP + e-post (strengest): stopper gjentatt gjetting fra én maskin mot én konto,
                    // før forsøkene når den delte telleren per e-post i ledd 2
                    PartitionedRateLimiter.Create<HttpContext, string>(context =>
                        IsLoginEndpoint(context)
                            ? FixedWindow($"{GetIp(context)}|{GetEmail(context)}", loginPerIpAndEmail)
                            : RateLimitPartition.GetNoLimiter("ingen-grense")),

                    // Ledd 2, per e-post: stopper mange IP-er som prøver samme konto.
                    // Høy grense over lang tid, så den ekte brukeren nesten aldri merker den.
                    PartitionedRateLimiter.Create<HttpContext, string>(context =>
                        IsLoginEndpoint(context)
                            ? FixedWindow($"email|{GetEmail(context)}", loginPerEmail)
                            : RateLimitPartition.GetNoLimiter("ingen-grense")),

                    // Ledd 3, per IP: stopper én IP som prøver mange forskjellige kontoer
                    PartitionedRateLimiter.Create<HttpContext, string>(context =>
                        IsLoginEndpoint(context)
                            ? FixedWindow(GetIp(context), loginPerIp)
                            : RateLimitPartition.GetNoLimiter("ingen-grense")));
            });

            return services;
        }

        // Sant når forespørselen går til innloggingsendepunktet.
        // Sjekker navnet på endepunktet rutingen har valgt, ikke stien som tekst,
        // slik at varianter som "/api/auth/login/" ikke omgår grensene.
        public static bool IsLoginEndpoint(HttpContext context) =>
            context.GetEndpoint()?.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == LoginEndpointName;

        // Leser én grense fra konfigurasjonen, eller lager standardverdier hvis den mangler
        private static RateLimitPolicyOptions ReadOptions(IConfiguration configuration, string section, int defaultPermitLimit, int defaultWindowMinutes) =>
            configuration.GetSection(section).Get<RateLimitPolicyOptions>()
                ?? new RateLimitPolicyOptions { PermitLimit = defaultPermitLimit, WindowMinutes = defaultWindowMinutes };

        // E-posten middlewaren har hentet, eller tom tekst hvis den mangler (f.eks. ugyldig JSON)
        private static string GetEmail(HttpContext context) =>
            context.Items[LoginEmailCaptureMiddleware.EmailItemKey] as string ?? "";

        // IP-adressen til klienten. Bak NAT deler mange samme adresse (se RateLimiting.md, del 1).
        private static string GetIp(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "ukjent";

        // Fast tidsvindu: maks PermitLimit forespørsler per WindowMinutes for hver nøkkel
        private static RateLimitPartition<string> FixedWindow(string key, RateLimitPolicyOptions options) =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: key,
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.PermitLimit,
                    Window = TimeSpan.FromMinutes(options.WindowMinutes)
                });
    }
}


