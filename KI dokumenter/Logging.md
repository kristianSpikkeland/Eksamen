# Logging med Serilog

*Vedlegg: hvorfor og hvordan Kursplassen-API-et logger med Serilog, hva som logges, og hvordan sensitive data holdes ute av loggen.*

Dokumentet går gjennom:

1. **Utgangspunktet:** den innebygde loggingen og hva som manglet.
2. **Oppsettet:** pakker, `Program.cs` og konfigurasjonen i appsettings.
3. **Request-loggingen:** én linje per forespørsel og hvordan nivåene velges.
4. **Personvern:** hva som aldri logges, bruker-ID og lagringstid.
5. **Forbedringer** for produksjon.
6. **Bruk av KI** i arbeidet med loggingen.

## Innhold

- [Bildet først](#bildet-først)
- [Del 1: Utgangspunktet](#del-1-utgangspunktet)
- [Del 2: Oppsett](#del-2-oppsett)
- [Del 3: Request-logging](#del-3-request-logging)
- [Del 4: Personvern og sensitive data](#del-4-personvern-og-sensitive-data)
- [Del 5: Forbedringer i produksjon](#del-5-forbedringer-i-produksjon)
- [Del 6: Test](#del-6-test)
- [Del 7: Bruk av KI](#del-7-bruk-av-ki)
- [Hvordan alt henger sammen](#hvordan-alt-henger-sammen)

## Bildet først

API-et har to typer logging som utfyller hverandre:

| Type | Hvor | Hva den beskriver | Eksempel |
|---|---|---|---|
| **Hendelseslogging** | Egen kode i servicene og filteret, via `ILogger<T>` | Hva som skjedde i forretningslogikken | «Kurs {CourseId} opprettet av {OwnerId}» |
| **Request-logging** | `UseApiRequestLogging` i `LoggingSetup`, kalt fra `Program.cs` | Hver forespørsel, også de koden aldri ser | «HTTP POST /api/courses svarte 403 på 4 ms for {UserId}» |

Serilog endrer ikke hvordan koden logger. Det bestemmer **hvor** loggene skrives og **hvilke** som tas med.

## Del 1: Utgangspunktet

### 1. Strukturert logging fantes fra før

Koden logget allerede med meldingsmaler, for eksempel i `CourseService`:

```text
"Kurs {CourseId} med tittel {CourseTitle} opprettet av {OwnerId}"
```

Feltene i krøllparentes lagres som egne verdier, ikke bare som tekst. Loggen var altså strukturert allerede.

### 2. Hva som manglet

- **Et sted å lagre loggene.** Den innebygde loggingen skriver i praksis bare til konsollen. Når appen stopper, er loggen borte.
- **Søk på feltene.** Strukturen var der, men ingen kunne søke i den.
- **Forespørsler koden aldri ser.** 401 og 403 fra autorisasjonen, 404 på ukjente ruter og 429 fra rate limiteren skjer før endepunktene kjører, og ble ikke logget av egen kode.
- **Støy fra rammeverket.** ASP.NET Core skriver flere linjer per forespørsel.

### 3. Hvorfor Serilog

Serilog er et mye brukt loggbibliotek for .NET. Det kobles inn bak `ILogger<T>`, så koden i servicene trenger ingen endringer. Det gir:

- **Flere mål (sinks):** konsoll, fil, Seq, CloudWatch med mer.
- **Filer per dag** med automatisk sletting.
- **Én linje per forespørsel** i stedet for mange.
- **Konfigurasjon i appsettings**, så nivåer kan endres uten ny kompilering.

## Del 2: Oppsett

### 1. Pakker

Fil: `CourseAPI/CourseAPI.csproj`

| Pakke | Hva den gir |
|---|---|
| `Serilog.AspNetCore` (10.x) | Serilog, konsoll-sink, lesing fra appsettings og request-logging |
| `Serilog.Sinks.File` | Logging til fil. Følger ikke med `Serilog.AspNetCore`. |

- **Versjon 10.x** av `Serilog.AspNetCore` følger ASP.NET Core 10. Pakken har ingenting med EF Core å gjøre, så låsingen til 9.x gjelder ikke.
- **Kjernepakken `Serilog`** velges ikke selv. Riktig versjon følger med.

### 2. LoggingSetup og Program.cs

Filer: `CourseAPI/Logging/LoggingSetup.cs`, `CourseAPI/Program.cs`

Oppsettet ligger i en egen statisk klasse med to utvidelsesmetoder, på samme måte som `RateLimitingSetup`. `Program.cs` får da bare én linje for tjenestene og én for pipelinen, og leses som en innholdsfortegnelse.

- **Egen mappe:** klassen ligger i `Logging` og ikke i `Security`, fordi logging ikke er sikkerhet.

<details>
<summary>Vis koden: CourseAPI/Logging/LoggingSetup.cs (forslag)</summary>

```csharp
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
```

</details>

<details>
<summary>Vis koden: CourseAPI/Program.cs, AddApiLogging</summary>

```csharp
// Logging med Serilog (se Logging/LoggingSetup.cs)
builder.Services.AddApiLogging(builder.Configuration);
```

</details>

- **`ReadFrom.Configuration`** henter alt oppsett fra `Serilog`-seksjonen i appsettings, også hvor loggene skal skrives.

> **Merk:** mangler `Serilog`-seksjonen, eller mangler den `WriteTo`, forsvinner all logging uten noen feilmelding.

### 3. Konfigurasjon

Fil: `CourseAPI/appsettings.json`

<details>
<summary>Vis koden: CourseAPI/appsettings.json, Serilog (forslag)</summary>

```json
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.AspNetCore.Authorization": "Information",
      "Microsoft.EntityFrameworkCore": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  },
  "WriteTo": [
    { "Name": "Console" },
    {
      "Name": "File",
      "Args": {
        "path": "logs/kursplassen-.log",
        "rollingInterval": "Day",
        "retainedFileCountLimit": 14,
        "fileSizeLimitBytes": 52428800,
        "rollOnFileSizeLimit": true,
        "outputTemplate": "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj} {Properties:j}{NewLine}{Exception}"
      }
    }
  ],
  "Enrich": [ "FromLogContext" ]
}
```

</details>

| Innstilling | Verdi | Hvorfor |
|---|---|---|
| `Default` | `Information` | Normalt nivå i drift |
| `Microsoft.AspNetCore` | `Warning` | Fjerner støyen fra rammeverket. Request-loggingen tar over. |
| `Microsoft.AspNetCore.Authorization` | `Information` | Strengere for autorisasjon: ved avslag logges *hvilket* krav som ikke ble oppfylt, f.eks. rollen. Ingen tokens logges. |
| `Microsoft.EntityFrameworkCore` | `Warning` | Ingen SQL i loggen til vanlig |
| `rollingInterval` | `Day` | Én fil per dag: `kursplassen-20261204.log` |
| `retainedFileCountLimit` | `14` | Filer eldre enn 14 dager slettes automatisk |
| `fileSizeLimitBytes` og `rollOnFileSizeLimit` | 50 MB, `true` | En ny fil startes ved 50 MB, så et angrep med mange forespørsler ikke fyller disken |

> **Merk:** autorisasjon på `Information` kan også logge en linje for hver *vellykkede* autorisasjon. Gir det for mye støy, kan den settes til `Warning`. Request-loggingen viser uansett 401 og 403.

### 4. Mer logging i Development

Fil: `CourseAPI/appsettings.Development.json`

<details>
<summary>Vis koden: CourseAPI/appsettings.Development.json, Serilog (forslag)</summary>

```json
"Serilog": {
  "MinimumLevel": {
    "Default": "Debug"
  }
}
```

</details>

- **Slås sammen med appsettings.json:** bare `Default` endres. Overstyringene for rammeverket gjelder fortsatt, så egen kode logger mer uten at rammeverket drukner alt.
- **Hvorfor:** `Debug` gjør det enklere å feilsøke lokalt, og viser også helsesjekkene.
- **SQL ved behov:** med `"Microsoft.EntityFrameworkCore.Database.Command": "Information"` under `Override` vises spørringene EF Core kjører, men ikke parameterverdiene.

### 5. Den gamle Logging-seksjonen

Når Serilog brukes, leses ikke `"Logging"`-seksjonen i appsettings. Den er fjernet fra begge filene, slik at den ikke gir inntrykk av å styre noe.

## Del 3: Request-logging

### 1. Koden

Filer: `CourseAPI/Logging/LoggingSetup.cs`, `CourseAPI/Program.cs`

Selve oppsettet står i `UseApiRequestLogging` i `LoggingSetup` (se del 2, avsnitt 2). I `Program.cs` står bare kallet:

<details>
<summary>Vis koden: CourseAPI/Program.cs, UseApiRequestLogging</summary>

```csharp
// Én logglinje per forespørsel, uten sensitive data (se Logging/LoggingSetup.cs)
app.UseApiRequestLogging();
```

</details>

### 2. Nivåene

| Situasjon | Nivå | Hvorfor |
|---|---|---|
| Unntak eller 5xx | `Error` | Noe er galt i API-et |
| `/health` | `Debug` | Plattformen spør ofte. Synes bare i Development. |
| 4xx (400, 401, 403, 404, 409, 429) | `Warning` | Skiller seg ut fra vellykkede kall. Mange 401, 403 eller 429 kan tyde på angrep. |
| Alt annet | `Information` | Vanlige, vellykkede kall |

`GetLevel` er et sammensatt `? :`-uttrykk. Det leses ovenfra og ned: første betingelse som er sann, bestemmer nivået.

### 3. Plassering i pipelinen

`app.UseApiRequestLogging()` står rett etter `app.UseExceptionHandler()`, før `UseStatusCodePages`, autentisering, autorisasjon og rate limiting.

Middleware fungerer som et skall: hver del gjør noe på vei inn, sender forespørselen videre med `next`, og kan gjøre noe på vei ut. Request-loggingen starter en stoppeklokke på vei inn og skriver logglinjen på vei ut, når hele svaret er klart. Samme mønster finnes i `LoginEmailCaptureMiddleware`, med `await next(context)` i midten.

```text
Forespørsel →  UseExceptionHandler
               UseApiRequestLogging       (start klokke)
               UseStatusCodePages
               UseAuthentication / UseAuthorization
               LoginEmailCaptureMiddleware / UseRateLimiter
               Endepunkt
Svar        ←  UseApiRequestLogging       (skriv én linje med statuskode og tid)
```

- **Fordi den står tidlig,** kommer 401 og 403 fra autorisasjonen og 429 fra rate limiteren med i loggen.
- **Bruker-ID-en virker** selv om `UseAuthentication` står senere. `EnrichDiagnosticContext` kjøres først når svaret er ferdig, og da har autentiseringen satt `http.User`.

### 4. Samspillet med valideringen

`RequestValidator` logger ingenting selv. Den kaster `InvalidRequestException`, som `BadRequestOnInvalidRequest` fanger og logger med `{Method}`, `{Path}` og feltnavnene. Med Serilog går det samme loggkallet gjennom Serilog, uten endringer i koden. Feltene blir søkbare, så det går an å se hvilke endepunkter og felt som oftest feiler. Filteret logger feltnavnene og aldri verdiene, så passord og e-poster havner aldri i loggen.

## Del 4: Personvern og sensitive data

### 1. Hva som aldri logges

| Data | Hvor den finnes | Hvorfor den ikke logges |
|---|---|---|
| Passord | Body ved registrering og innlogging | Request-loggingen leser aldri body |
| JWT | `Authorization`-headeren | Headere logges ikke |
| E-post | Body, og `LoginEmailCaptureMiddleware` | Brukes bare til rate limiting, logges ikke |
| IP-adresse | `RemoteIpAddress` | Ikke tatt med i malen |
| Query string | URL-en | `RequestPath` er bare stien. Alle ID-er i stien er GUID-er som kurs-ID. |
| Feltverdier ved valideringsfeil | `InvalidRequestException` | Filteret logger bare feltnavnene |

### 2. Bruker-ID

Request-loggingen tar med bruker-ID-en, en GUID fra `sub` i tokenet. Det samme gjør `CourseService` fra før (`OwnerId`).

- **Ikke e-post eller navn:** `NameClaimType` er satt til `sub`, så `http.User` gir ID-en.
- **Personopplysning:** en bruker-ID regnes som en pseudonym personopplysning etter GDPR, fordi den kan kobles til en bruker.
- **Lovlig formål:** sikkerhet og feilsøking regnes vanligvis som en berettiget interesse. Logging av ID-er er vanlig praksis så lenge loggene har begrenset levetid og tilgang.

### 3. Lagringstid

Loggfilene slettes etter 14 dager (`retainedFileCountLimit`). Lagringstid er det tilsynsmyndigheter oftest spør etter. Kortere tid betyr mindre risiko hvis loggene skulle komme på avveie.

### 4. Loggene leveres ikke

`.gitignore` ignorerer `logs/` og `*.log`. Loggfilene inneholder bruker-ID-er og skal verken i git eller i ZIP-leveransen. Den siste må sjekkes manuelt, fordi `.gitignore` bare gjelder git.

## Del 5: Forbedringer i produksjon

Loggene skrives i dag til konsoll og fil på samme maskin. I produksjon bør de sendes til et sentralt sted, i JSON-format, slik at de kan søkes på felt som `CourseId` og `UserId`:

- **AWS:** CloudWatch Logs, med CloudWatch Logs Insights for søk. Kjører appen i ECS, Lambda eller EKS, plukkes konsollen opp automatisk, og JSON til konsollen er nok (`CompactJsonFormatter`). Pakken `AWS.Logger.SeriLog` kan også sende direkte.
- **Andre:** Seq, Elasticsearch eller Application Insights, med egne sinks.
- **Tilgang:** loggene bør bare kunne leses av dem som drifter systemet.

## Del 6: Test

| Test | Forventet | Resultat |
|---|---|---|
| Appen starter og logger til konsollen | Oppstartslinjer vises | Ikke testet ennå |
| Forespørsler fra `CourseAPI.http` | Én linje per forespørsel, 4xx som `WRN` | Ikke testet ennå |
| Loggfil | `CourseAPI/logs/kursplassen-ÅÅÅÅMMDD.log` finnes | Ikke testet ennå |
| Sensitive data | Ingen e-poster, passord eller tokens i loggfilen | Ikke testet ennå |

## Del 7: Bruk av KI

### 1. Utgangspunkt

Oppsettet av Serilog og request-loggingen kom opprinnelig fra et tidligere prosjekt, laget med hjelp fra KI (Claude). I dette prosjektet ble det tilpasset i samtale med KI.

### 2. Fordeling

| Del | Hvem |
|---|---|
| Valg av Serilog som forbedring | Egen vurdering etter forklaring fra KI om sinks, søk og AWS |
| `AddSerilog` og `Serilog`-seksjonen | Fra tidligere prosjekt. KI pekte på at `ReadFrom.Services` og kommentaren om tester ikke passet, og at fil-sinken krever egen pakke. |
| Lagringstid og filnavn | Eget forslag (14 dager, nytt filnavn). KI la til størrelsesgrense per fil. |
| Request-loggingen | Fra tidligere prosjekt. Skrevet om av KI etter krav om at sensitive data ikke skal logges, og etter spørsmål om designvalg. |
| `Debug` i Development | Eget valg |
| `LoggingSetup` med utvidelsesmetoder | Egen idé om å flytte koden ut av `Program.cs`. Klassen ble skrevet av KI. |

### 3. Designvalg som ble tatt

- **Bruker-ID logges:** valgt etter spørsmål om personvern. KI forklarte at det ikke er ulovlig, men krever formål, begrenset lagringstid og tilgang.
- **4xx som `Warning` og `/health` som `Debug`:** valgt av KI som rimelige standarder da spørsmålene ikke ble besvart. Kan endres ved behov.
- **`/account` og `/admin` fjernet:** de fantes i det gamle prosjektet, men ikke i dette API-et.

### 4. Vurdering

- **KI korrigerte en overdrivelse:** påstanden om at Serilog er «mest brukt i bransjen» ble nyansert til «et mye brukt loggbibliotek for .NET».
- **Juridiske vurderinger** fra KI er ikke juridisk rådgivning, men ga et grunnlag for valget om bruker-ID og lagringstid.

## Hvordan alt henger sammen

```text
Forespørsel
   │
   ├─ UseApiRequestLogging:     start klokke
   │     ... autentisering, autorisasjon, rate limiting, endepunkt ...
   │     Egen kode logger hendelser via ILogger<T> ──┐
   └─ UseApiRequestLogging:     én linje             │
         metode, sti, status, tid, bruker-ID         │
                    │                                │
                    ▼                                ▼
                 Serilog (nivåer fra appsettings, Debug i Development)
                    │
           ┌────────┴────────┐
           ▼                 ▼
        Konsoll     logs/kursplassen-ÅÅÅÅMMDD.log
                    (ny fil per dag og ved 50 MB, slettes etter 14 dager)
```

| Del | Fil | Hva den gjør |
|---|---|---|
| Pakker | `CourseAPI/CourseAPI.csproj` | `Serilog.AspNetCore`, `Serilog.Sinks.File` |
| Oppsett | `CourseAPI/Logging/LoggingSetup.cs` | `AddApiLogging` og `UseApiRequestLogging` |
| Kall | `CourseAPI/Program.cs` | Én linje for tjenestene, én for pipelinen |
| Konfigurasjon | `CourseAPI/appsettings.json` | Nivåer, konsoll, fil og lagringstid |
| Development | `CourseAPI/appsettings.Development.json` | `Debug` lokalt |
| Git | `.gitignore` | `logs/` og `*.log` holdes utenfor |
