# Rate limiting i Kursplassen

*Hvordan innlogging og registrering er begrenset, hvilke svakheter løsningen har, og hvorfor rate limiting alene ikke kan løse alle problemene.*

Dokumentet går gjennom:

1. Hvorfor en grense per IP-adresse alene ikke er nok.
2. Forskjellen på en global grense og en policy, og hvorfor innloggingen bruker den globale.
3. De tre grensene som beskytter innloggingen, og grensen på registreringen.
4. All koden, fil for fil.
5. Svakhetene som står igjen, og én som er rettet.
6. Hvorfor rate limiting alene ikke kan løse dem, og hvordan problemet kan løses.

## Innhold

- [Bildet først](#bildet-først)
- [Del 1: Hvorfor IP-adresse alene ikke holder](#del-1-hvorfor-ip-adresse-alene-ikke-holder)
- [Del 2: Global grense og policy](#del-2-global-grense-og-policy)
- [Del 3: Grensene i løsningen](#del-3-grensene-i-løsningen)
- [Del 4: Koden](#del-4-koden)
- [Del 5: Svakheter](#del-5-svakheter)
- [Del 6: Hvorfor rate limiting ikke kan løse dette alene](#del-6-hvorfor-rate-limiting-ikke-kan-løse-dette-alene)
- [Del 7: Hvordan problemet kan løses](#del-7-hvordan-problemet-kan-løses)
- [Hele bildet på én side](#hele-bildet-på-én-side)

## Bildet først

En **rate limiter** teller forespørsler og avviser dem med **429 Too Many Requests** når en grense er nådd. Det viktigste valget er hva som telles sammen. Det bestemmes av **nøkkelen**: alle forespørsler med samme nøkkel deler én teller.

**Innloggingen** har tre grenser med hver sin nøkkel, samlet i én kjede i den globale grensen. Alle tre må godta forespørselen.

```text
POST /api/auth/login
        │
        ▼
LoginEmailCaptureMiddleware      sjekker at det er innloggingsendepunktet, leser e-posten
                                 fra body og legger den i HttpContext.Items
        │
        ▼
Global grense (kjede)
   ledd 1: IP + e-post           5 per minutt
   ledd 2: e-post                20 per 10 minutter
   ledd 3: IP                    50 per minutt
        │
        ▼
Login i AuthEndpoints            sjekker e-post og passord
```

**Registreringen** har én grense per IP-adresse, satt som en policy direkte på endepunktet.

## Del 1: Hvorfor IP-adresse alene ikke holder

### 1. Mange brukere deler samme IP-adresse

De fleste skole-, bedrifts- og hjemmenettverk bruker **NAT** (Network Address Translation). Hver maskin har en privat adresse inne på nettverket, men all trafikk ut mot internett får nettverkets felles offentlige adresse. API-et ser derfor en hel skoleklasse som én og samme klient.

Med en grense på 3 innlogginger per minutt per IP-adresse kan bare tre elever i en klasse på 30 logge inn i løpet av ett minutt.

### 2. Høyere grense per IP gjør gjetting enklere

En grense på 50 per minutt slipper hele klassen gjennom, men gir også en angriper 50 gjetninger i minuttet. En grense per IP-adresse kan altså ikke være både romslig for brukerne og streng mot angriperen samtidig.

### 3. Løsningen er flere grenser med forskjellige nøkler

| Nøkkel | Hvem deler telleren | Stopper |
|---|---|---|
| IP + e-post | Bare én IP mot én konto | Gjentatt gjetting fra én maskin mot én konto |
| e-post | Alle som prøver samme konto, fra hvor som helst | Mange IP-er som prøver én konto |
| IP | Alle fra samme nettverk | Én IP som prøver mange kontoer |

Hver nøkkel tetter et hull de andre har.

## Del 2: Global grense og policy

ASP.NET Core har to steder en grense kan settes. Et bilde gjør forskjellen enklere å se: API-et er et bygg med mange dører, én for hvert endepunkt.

| | Policy | Global grense |
|---|---|---|
| **Bildet** | En dørvakt ved **én** bestemt dør | En vakt ved **hovedinngangen**, som alle må forbi |
| **Settes med** | `AddPolicy(...)` og `.RequireRateLimiting(...)` på endepunktet | `GlobalLimiter` i oppsettet |
| **Gjelder** | Bare endepunktet den er satt på | Alle forespørsler |
| **Antall grenser** | **Én** per endepunkt | Så mange som trengs, satt i kjede med `CreateChained` |

### 1. Hvorfor innloggingen bruker den globale grensen

Et endepunkt kan bare ha **én** policy. Innloggingen trenger **tre** grenser. Derfor ligger alle tre i den globale grensen, satt etter hverandre i en kjede. Vakten ved hovedinngangen har fått beskjed om å bare bry seg om forespørsler til innloggingen. Alle andre slipper rett gjennom.

Alle grensene for innloggingen står dermed samlet på ett sted, og det er enklere å se hva som gjelder.

### 2. Hvorfor registreringen bruker en policy

Registreringen trenger bare **én** grense. Da er en policy direkte på endepunktet det enkleste, og det står synlig i `AuthEndpoints` at registreringen er begrenset.

## Del 3: Grensene i løsningen

| Gjelder | Hvor | Nøkkel | Grense | Hindrer |
|---|---|---|---|---|
| Innlogging | Global, ledd 1 | IP + e-post | 5 per minutt | Gjetting fra én IP mot én konto |
| Innlogging | Global, ledd 2 | e-post | 20 per 10 minutter | Mange IP-er mot én konto |
| Innlogging | Global, ledd 3 | IP | 50 per minutt | Én IP mot mange kontoer |
| Registrering | Policyen `register` | IP | 50 per minutt | Masseopprettelse av kontoer |

- **Registreringen har bare IP som nøkkel.** Hver registrering bruker en ny e-post, så en nøkkel med e-post ville gitt hver forespørsel sin egen teller, og grensen ville aldri slått til.
- **Grensen per e-post er høy og over lang tid.** Den ekte brukeren stoppes av den strengere grensen i ledd 1 lenge før, og merker ledd 2 nesten aldri. En angriper med 1000 IP-adresser får likevel bare 20 forsøk på 10 minutter mot én konto, i stedet for 5000 per minutt.
- **Alle tall kommer fra konfigurasjonen**, så de kan settes forskjellig per miljø uten at koden endres.

### 1. Hvorfor den strengeste grensen står først

Kjeden sjekker leddene i rekkefølge og stopper ved første avvisning. Et ledd som allerede har godtatt forespørselen, får ikke forsøket tilbake, fordi faste tidsvinduer ikke gir tilbake forsøk.

Ledd 2 (per e-post) er en teller som **deles** med den ekte brukeren. Står den strenge grensen per IP + e-post først, stopper den en angriper som hamrer på én konto fra én maskin **før** forsøkene når den delte telleren. Da bruker angriperen opp færre av den ekte brukerens forsøk.

## Del 4: Koden

Endepunktet for innlogging får et **navn** med `.WithName(...)`. Både middlewaren og den globale grensen kjenner igjen innloggingen på dette navnet, ikke på stien. Se del 5, punkt 3 for hvorfor.

### 1. Middleware som henter e-posten

Fil: `CourseAPI/Security/LoginEmailCaptureMiddleware.cs`

Rate limiteren avgjør før endepunktet kjøres, og kan ikke selv vente på at body-en leses. Middlewaren leser derfor e-posten først og legger den i `HttpContext.Items`, der rate limiteren kan hente den.

<details>
<summary>Vis koden: CourseAPI/Security/LoginEmailCaptureMiddleware.cs (forslag, ny fil, 48 linjer)</summary>

```csharp
using System.Text.Json;
using CourseAPI.DTOs.Requests;

namespace CourseAPI.Security
{
    // Rate limiteren avgjør før endepunktet kjøres, og kan ikke selv vente på at body-en leses.
    // Denne middlewaren leser derfor e-posten fra innloggingsforespørselen først,
    // og legger den i HttpContext.Items, der rate limiteren kan hente den.
    public sealed class LoginEmailCaptureMiddleware(RequestDelegate next)
    {
        // Nøkkelen e-posten lagres under i HttpContext.Items
        public const string EmailItemKey = "LoginEmail";

        public async Task InvokeAsync(HttpContext context)
        {
            // Gjelder bare innloggingsendepunktet. Alle andre forespørsler går rett videre.
            if (RateLimitingSetup.IsLoginEndpoint(context))
            {
                // Body-en kan normalt bare leses én gang. Buffering gjør at endepunktet kan lese den igjen etterpå.
                context.Request.EnableBuffering();
                try
                {
                    // JsonSerializerDefaults.Web gjør at "email" i JSON matcher propertyen Email
                    var request = await JsonSerializer.DeserializeAsync<MyLoginRequest>(
                        context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web), context.RequestAborted);

                    // Samme normalisering som i UserService, så " Ola@X.no" og "ola@x.no" får samme teller
                    var email = request?.Email?.Trim().ToLowerInvariant();
                    if (!string.IsNullOrEmpty(email))
                    {
                        context.Items[EmailItemKey] = email;
                    }
                }
                catch (JsonException)
                {
                    // Ugyldig JSON: ingen e-post å hente. Endepunktet svarer med 400 senere.
                }
                finally
                {
                    // Spoler tilbake til starten, så endepunktet leser hele body-en
                    context.Request.Body.Position = 0;
                }
            }

            await next(context);
        }
    }
}
```

</details>

- **`IsLoginEndpoint`** sjekker hvilket endepunkt rutingen har valgt, ikke stien som tekst.
- **`EnableBuffering()`** gjør at body-en kan leses to ganger: her, og senere av endepunktet.
- **`Body.Position = 0`** spoler tilbake. Uten den ville endepunktet fått en tom body.
- **Samme normalisering som i `UserService`** gjør at store bokstaver og mellomrom ikke gir en ny teller for samme konto.

### 2. Oppsettet av grensene

Fil: `CourseAPI/Security/RateLimitingSetup.cs`

<details>
<summary>Vis koden: CourseAPI/Security/RateLimitingSetup.cs (forslag, 97 linjer)</summary>

```csharp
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
```

</details>

- **`AddPolicy`** lager policyen for registreringen. Endepunktet velger den med `.RequireRateLimiting(...)`.
- **`GlobalLimiter`** gjelder alle forespørsler. For alt som ikke er innlogging, gir hvert ledd `GetNoLimiter`, altså ingen grense.
- **`CreateChained`** setter de tre leddene etter hverandre. En forespørsel slipper bare gjennom hvis alle godtar den.
- **`IsLoginEndpoint`** leser navnet `.WithName(...)` har gitt endepunktet. `IEndpointNameMetadata` ligger i `Microsoft.AspNetCore.Routing`, som er tilgjengelig automatisk i et web-prosjekt.
- **`email|`** foran e-posten i ledd 2 skiller den nøkkelen tydelig fra nøklene i de andre leddene.
- **Tom e-post:** mangler e-posten, f.eks. ved ugyldig JSON, deler alle slike forsøk fra én IP samme teller i ledd 1. Det er strengere, ikke mindre strengt.

### 3. Konfigurasjonen

Filer: `CourseAPI/appsettings.json`, `CourseAPI/appsettings.Development.json`

<details>
<summary>Vis koden: CourseAPI/appsettings.json, seksjonen RateLimiting</summary>

```json
"RateLimiting": {
  "LoginPerIpAndEmail": {
    "PermitLimit": 5,
    "WindowMinutes": 1
  },
  "LoginPerIp": {
    "PermitLimit": 50,
    "WindowMinutes": 1
  },
  "LoginPerEmail": {
    "PermitLimit": 20,
    "WindowMinutes": 10
  },
  "Register": {
    "PermitLimit": 50,
    "WindowMinutes": 1
  }
}
```

</details>

> **Merk:** Finnes en seksjon i konfigurasjonen, brukes ikke standardverdiene i `ReadOptions`. Manglende verdier får da standardverdien fra klassen: `PermitLimit` blir 0, som avviser alle forespørsler, og `WindowMinutes` blir 1. Hver seksjon i `appsettings.json` må derfor ha både `PermitLimit` og `WindowMinutes`.

Under utvikling kommer alle forespørsler fra samme maskin (`::1` eller `127.0.0.1`), så grensene nås fort. `appsettings.Development.json` overstyrer derfor med høyere tall. Verdier som ikke nevnes der, hentes fra `appsettings.json`.

<details>
<summary>Vis koden: CourseAPI/appsettings.Development.json, seksjonen RateLimiting</summary>

```json
// Øker antall forespørsler i utvikling
"RateLimiting": {
  "LoginPerIpAndEmail": { "PermitLimit": 50 },
  "LoginPerEmail": { "PermitLimit": 200 }
}
```

</details>

### 4. Registrering i `Program.cs`

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, tjenesten</summary>

```csharp
// Begrenser antall forespørsler til innlogging og registrering (se Security/RateLimitingSetup.cs)
builder.Services.AddApiRateLimiting(builder.Configuration);
```

</details>

<details>
<summary>Vis koden: CourseAPI/Program.cs, pipelinen</summary>

```csharp
// Middlewaren må komme før rate limiteren, så e-posten er lest når grensen avgjøres
app.UseMiddleware<LoginEmailCaptureMiddleware>();
app.UseRateLimiter();
```

</details>

`WebApplication` legger til rutingen automatisk først i pipelinen. Derfor vet både middlewaren og rate limiteren hvilket endepunkt forespørselen går til.

### 5. Endepunktene

Fil: `CourseAPI/Endpoints/AuthEndpoints.cs`

<details>
<summary>Vis koden: CourseAPI/Endpoints/AuthEndpoints.cs, MapAuthEndpoints (forslag)</summary>

```csharp
group.MapPost("register", Create)
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    // Policy for registrering (se Security/RateLimitingSetup.cs)
    .RequireRateLimiting(RateLimitingSetup.RegisterPolicy);

group.MapPost("login", Login)
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    // Navnet brukes av den globale grensen og middlewaren til å kjenne igjen innloggingen
    .WithName(RateLimitingSetup.LoginEndpointName);
```

</details>

Innloggingen har ingen `.RequireRateLimiting(...)`. Alle grensene for innloggingen ligger i den globale grensen, og navnet er det eneste som trengs for å koble dem til endepunktet.

## Del 5: Svakheter

### 1. Hva kjeden løser

Eksempel: en angriper vil gjette passordet til `nora@example.com` og har 1000 IP-adresser.

| Oppsett | Gjetninger mot Nora |
|---|---|
| Bare IP + e-post (5 per minutt) | 1000 × 5 = **5000 per minutt** |
| Med ledd 2, per e-post (20 per 10 minutter) | **2 per minutt**, uansett antall IP-adresser |

Det farligste hullet, at noen faktisk gjetter passordet med mange IP-adresser, er dermed tettet.

### 2. Hva kjeden ikke løser: utestengning av den ekte brukeren

Telleren i ledd 2 deles av **alle** som prøver Noras e-post, også Nora selv. En angriper med mange IP-adresser trenger bare å sende 20 feilede forsøk hvert tiende minutt, altså 2 per minutt, for å holde telleren full. Da avvises også Noras egne innlogginger med 429, selv om hun skriver riktig passord.

| Hull | Bare IP + e-post | Med kjeden |
|---|---|---|
| Én IP mot mange kontoer | Tettet | Tettet |
| Mange IP-er mot én konto | **Åpent** | Tettet |
| Angriper sperrer ute den ekte brukeren | Tettet | **Delvis åpent** |

At den strengeste grensen står først (del 3, punkt 1), gjør at én enkelt maskin bare kan bruke 5 av Noras forsøk per minutt. Med mange IP-adresser er hullet likevel der.

### 3. Rettet: stien som tekst kunne omgå grensene

En tidligere versjon kjente igjen innloggingen ved å sammenligne stien med teksten `/api/auth/login`. Men rutingen i ASP.NET Core sender også `/api/auth/login/`, med skråstrek til slutt, til samme endepunkt. Med den stien hentet ikke middlewaren e-posten, og grensene for innloggingen ble hoppet over.

| 1000 IP-adresser mot Nora | Uten skråstrek | Med skråstrek (før rettingen) |
|---|---|---|
| Forsøk | 20 per 10 minutter totalt | 1000 × 5 = **5000 per minutt** |

Rettingen er at `IsLoginEndpoint` sjekker **hvilket endepunkt** rutingen har valgt, ved navnet fra `.WithName(...)`, i stedet for stien. Da gir alle varianter rutingen godtar, samme resultat.

### 4. Andre begrensninger

- **Tellerne ligger i minnet.** De nullstilles når API-et startes på nytt, og gjelder bare én instans av serveren. Med flere servere bak en lastbalanserer har hver server sine egne tellere.
- **IP-adressen bak en proxy.** Står API-et bak en proxy eller lastbalanserer, er `RemoteIpAddress` proxyens adresse, ikke klientens. Da må den ekte adressen hentes fra headeren `X-Forwarded-For`, med `UseForwardedHeaders()`.
- **Rotasjon av IP-adresser** gir en angriper nye tellere i ledd 1 og ledd 3. Det er ledd 2 som stopper dette, med svakheten beskrevet i punkt 2.
- **E-postadresser er ikke hemmelige.** De finnes i datalekkasjer og kan ofte gjettes. Registreringsendepunktet avslører i tillegg om en e-post finnes (409). Utestengning krever derfor lite forhåndskunnskap.

## Del 6: Hvorfor rate limiting ikke kan løse dette alene

En rate limiter vet bare to ting om en forespørsel: **nøkkelen** og **hvor mange** forespørsler med den nøkkelen som har kommet. Den vet ikke om forespørselen kommer fra et menneske eller et script, eller om det er den ekte eieren av kontoen.

Det gir et dilemma som ikke kan løses ved å velge en annen nøkkel:

| Nøkkel per konto | Konsekvens |
|---|---|
| **Inkluderer IP** | Den ekte brukeren har sin egen teller og kan ikke sperres ute, men angrep fra mange IP-er får mange tellere |
| **Uten IP** | Angrep fra mange IP-er deler én teller, men angriperen kan bruke opp telleren for den ekte brukeren |

Så lenge alle som prøver samme konto deler en teller, kan noen andre bruke den opp. Så lenge de ikke deler en teller, kan en angriper med mange IP-adresser få mange tellere. Rate limiting kan bare flytte balansen mellom de to, ikke fjerne dilemmaet.

> **Merk:** Rate limiteren teller **alle** forespørsler, også vellykkede innlogginger. Den kan ikke skille mellom et riktig og et feil passord, fordi grensen avgjøres før passordet sjekkes.

## Del 7: Hvordan problemet kan løses

Løsningen er å legge til noe som skiller **den ekte brukeren** fra **et script**, eller som gjør et gjettet passord **verdiløst**.

| Tiltak | Hvordan det virker | Løser utestengning? | Ulemper |
|---|---|---|---|
| **CAPTCHA etter noen feil** | Etter et antall feilede forsøk må klienten sende et bevis fra en CAPTCHA-tjeneste, f.eks. Cloudflare Turnstile, Google reCAPTCHA eller hCaptcha. API-et sjekker beviset før passordet. | **Ja.** Nora sperres ikke ute, hun må bare bevise at hun er et menneske. | Krever en tredjepartstjeneste og endringer i klienten |
| **Tofaktorautentisering (2FA)** | En kode fra en app eller telefon kreves i tillegg til passordet | **Ja,** fordi et gjettet passord ikke er nok til å logge inn | Mer for brukeren å gjøre. Krever lagring av hemmeligheter per bruker. |
| **Passkeys** | Innlogging uten passord, med en nøkkel lagret på enheten og låst opp med fingeravtrykk eller ansikt | **Ja,** fordi det ikke finnes noe passord å gjette | Krever støtte i klienten og nettleseren. Større ombygging. |
| **Lockout i databasen** | Teller bare *feilede* forsøk per konto, nullstiller ved vellykket innlogging, og låser kontoen en kort periode | Delvis. Telleren kan fortsatt brukes opp av en angriper. | Nye kolonner som ikke står i ER-diagrammet |
| **Stigende ventetid** | Hvert feilet forsøk gir lengre ventetid før neste, f.eks. 1, 2, 4, 8 sekunder | Delvis. Nora blir forsinket i stedet for sperret. | Ventetiden er knyttet til kontoen og rammer også Nora |

### 1. Hvordan CAPTCHA kunne vært koblet til Kursplassen

```text
1. Nora feiler innlogging noen ganger (rate limiteren eller en teller i databasen ser det)
2. API-et svarer at neste innlogging krever en CAPTCHA
3. Klienten viser CAPTCHA-en og får et engangsbevis (token) fra tjenesten
4. Klienten sender beviset sammen med e-post og passord
5. API-et sjekker beviset hos tjenesten, og deretter passordet
```

Et script klarer ikke steg 3 i stor skala, mens Nora gjør det på noen sekunder. Grensen per e-post kunne da byttet fra «avvis» til «krev CAPTCHA», og utestengningen ville forsvunnet.

### 2. Hvorfor dette ikke er gjort i Kursplassen

- Oppgaven gjelder et REST API uten egen klient. CAPTCHA, 2FA og passkeys krever alle endringer i klienten.
- Lockout i databasen krever kolonner som ikke finnes i ER-diagrammet, som implementasjonen skal følge.
- Oppgaven krever rate limiting på innlogging eller registrering. Løsningen her går lenger enn kravet, og de gjenværende svakhetene er beskrevet over.

## Hele bildet på én side

| Spørsmål | Svar |
|---|---|
| Hvorfor ikke bare IP? | Mange brukere deler IP-adresse bak NAT. En streng grense stenger dem ute, og en romslig grense gjør gjetting enkelt. |
| Hva er forskjellen på global grense og policy? | En policy gjelder ett endepunkt, og hvert endepunkt kan bare ha én. Den globale grensen gjelder alle forespørsler og kan ha flere ledd i kjede. |
| Hvorfor ligger innloggingen i den globale grensen? | Innloggingen trenger tre grenser, og et endepunkt kan bare ha én policy. Alle tre ligger derfor samlet i kjeden. |
| Hva gjør de tre leddene? | IP + e-post stopper gjetting fra én maskin mot én konto. E-post stopper mange IP-er mot én konto. IP stopper én IP mot mange kontoer. |
| Hvorfor står den strengeste grensen først? | Kjeden stopper ved første avvisning. Da når færre av angriperens forsøk den delte telleren per e-post. |
| Hvorfor er registreringen en policy per IP? | Den trenger bare én grense. Hver registrering bruker en ny e-post, så en nøkkel med e-post ville aldri begrenset noe. |
| Hvorfor kjennes innloggingen igjen på navnet? | Rutingen godtar varianter av stien, f.eks. med skråstrek til slutt. En sammenligning av tekst kunne derfor omgås. |
| Hva er svakheten? | En angriper med mange IP-adresser kan bruke opp telleren per e-post og sperre ute den ekte brukeren med svært få forespørsler. |
| Hvorfor løser ikke rate limiting det? | En rate limiter kan bare telle per nøkkel. Den kan ikke skille den ekte brukeren fra en angriper. |
| Hva ville løst det? | CAPTCHA etter noen feil, tofaktorautentisering eller passkeys. |
