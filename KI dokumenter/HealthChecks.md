# Health checks

*Vedlegg: hva en health check er, forskjellen på liveness og readiness, og hvordan Kursplassen-API-et sjekker seg selv og databasen.*

Dokumentet går gjennom:

1. **Hva en health check er**, og hvem som bruker den.
2. **Liveness og readiness**, og hvorfor databasesjekken bare hører hjemme i readiness.
3. **Implementasjonen** i `Program.cs`.
4. **Testing** av endepunktene.
5. **Repetisjonsspørsmål** for å friske opp temaet senere.
6. **Bruk av KI** i arbeidet med health checks.

## Innhold

- [Bildet først](#bildet-først)
- [Del 1: Hva en health check er](#del-1-hva-en-health-check-er)
- [Del 2: Liveness og readiness](#del-2-liveness-og-readiness)
- [Del 3: Implementasjon](#del-3-implementasjon)
- [Del 4: Test](#del-4-test)
- [Del 5: Repetisjon](#del-5-repetisjon)
- [Del 6: Bruk av KI](#del-6-bruk-av-ki)
- [Hele flyten på én side](#hele-flyten-på-én-side)

## Bildet først

En **health check** er et endepunkt som svarer på ett spørsmål: «Er API-et friskt?» Svaret er enten `Healthy` med statuskode 200, eller `Unhealthy` med statuskode 503.

Det er sjelden et menneske som spør. Det er **infrastrukturen rundt API-et** som spør automatisk og med jevne mellomrom, og som handler ut fra svaret:

| Spør | Gjør ved feil |
|---|---|
| **Docker og Kubernetes** | Starter appen på nytt |
| **Lastbalanserer** | Slutter å sende brukere til den instansen som feiler |
| **Skytjenester** som Azure App Service | Bytter ut eller tar ut instansen |
| **Overvåking** som Uptime Kuma, Grafana eller Azure Monitor | Varsler driften før brukerne klager |

Kursplassen har to endepunkter:

| Endepunkt | Spørsmål | Sjekker databasen |
|---|---|---|
| `/health/live` | Lever appen? | Nei |
| `/health/ready` | Er appen klar til å ta imot brukere? | Ja |

## Del 1: Hva en health check er

### 1. Kravet i oppgaven

Oppgaven ber om en health check, i samme kategori som strukturert logging og global feilhåndtering. Kravene handler om at API-et er **klart for drift**, ikke bare at det fungerer på utviklerens maskin.

### 2. Hvorfor verdien er lett å overse lokalt

Med én utvikler og én instans på egen maskin ser health checken nesten verdiløs ut. Utvikleren ser selv at Docker er stoppet. Verdien kommer når ingen følger med:

- **Flere instanser:** kjører tre kopier av API-et og én mister kontakten med databasen, tar lastbalansereren den ut. Brukerne merker ingenting.
- **Om natten:** overvåkingen oppdager feilen og varsler, i stedet for at brukerne oppdager den om morgenen.
- **Automatisk gjenoppretting:** en app som har hengt seg, startes på nytt uten at noen må gjøre det manuelt.

### 3. Hva en health check ikke gjør

- **Den hindrer ingen krasj.** Den rapporterer bare status når noen spør.
- **Den erstatter ikke feilhåndteringen.** Er databasen nede, svarer vanlige endepunkter fortsatt med 500 og ProblemDetails fra `UseExceptionHandler`. Health checken gjør det bare mulig å se årsaken uten å prøve ekte endepunkter.
- **Den hjelper ikke ved oppstart i Development.** Migrering og seeding i `Program.cs` kjører før appen tar imot forespørsler. Kjører ikke MySQL-containeren når appen startes, krasjer appen før `/health/ready` rekker å svare.

> **Merk:** health checken er nyttig mens appen kjører, for eksempel hvis databasen går ned underveis.

## Del 2: Liveness og readiness

### 1. To spørsmål, to reaksjoner

| Type | Spørsmål | Reaksjon ved feil | Når det hjelper |
|---|---|---|---|
| **Liveness** | Lever appen, eller har den hengt seg? | Plattformen **dreper** appen og starter den på nytt | Når selve appen er syk, f.eks. en vranglås |
| **Readiness** | Er appen klar til å ta imot trafikk? | Plattformen **slutter å sende brukere** til appen, men lar den leve | Når appen er frisk, men noe den trenger mangler, som databasen |

### 2. Hvorfor databasen ikke hører hjemme i liveness

Eksempel: databasen er nede i fem minutter.

- **Med databasesjekken i liveness:** plattformen ser feil og starter appen på nytt. Den nye appen kan fortsatt ikke nå databasen, så den startes på nytt igjen, og igjen. Feilen lå aldri i appen, så omstarten hjelper ikke. Med ti instanser startes alle ti på nytt samtidig, og når databasen kommer tilbake, prøver alle å koble til på én gang.
- **Med databasesjekken i readiness:** plattformen sender ingen brukere til appen mens databasen er nede. Appen kjører videre og venter. Når databasen er oppe igjen, blir `/health/ready` grønn, og trafikken kommer tilbake av seg selv, uten omstart.

**Bilanalogi:** er bensinstasjonen tom for bensin, hjelper det ikke å bytte motor. En venter til bensinen kommer.

### 3. Gir databasesjekken verdi i produksjon?

Ja, mest i produksjon. Den vanligste feilen i et API som Kursplassen er at databasen ikke kan nås. En sjekk som bare sier at appen kjører, ville svart `Healthy` mens alle forespørsler feiler. Databasesjekken avslører nettopp den feilen. Det eneste som avgjør om den gjør nytte eller skade, er at den ligger i readiness og ikke i liveness.

## Del 3: Implementasjon

### 1. Pakken

Databasesjekken kommer fra pakken `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore`.

- **Versjon 9.x:** alle EF Core-pakkene i prosjektet er låst til 9.x, fordi Pomelo 9.0.0 ikke støtter EF Core 10. En 10.x-versjon av denne pakken ville dratt inn EF Core 10 og gitt versjonskonflikt.
- **Selve health check-systemet** (`AddHealthChecks`, `MapHealthChecks`) er innebygd i ASP.NET Core og trenger ingen pakke.

### 2. Registrering

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, AddHealthChecks</summary>

```csharp
// Legger til helsesjekk og helsesjekk av database. Om database går ned skal vi ikke prøve å restarte
builder.Services.AddHealthChecks()
    .AddDbContextCheck<KursplassenDbContext>(tags: ["ready"]);
```

</details>

- **`AddHealthChecks()`** registrerer health check-systemet.
- **`AddDbContextCheck<KursplassenDbContext>()`** legger til en sjekk som bruker `KursplassenDbContext` til å spørre om databasen kan nås (`CanConnectAsync`).
- **`tags: ["ready"]`** er en etikett som sier hvilket endepunkt sjekken hører til. Navnet betyr ingenting for ASP.NET Core. Det må bare stemme med filteret på endepunktet. `"ready"` og `"live"` er vanlige navn fordi de gjør det tydelig hvor sjekken hører hjemme.

### 3. Endepunktene

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, MapHealthChecks</summary>

```csharp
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
```

</details>

- **`HealthCheckOptions`** ligger i navnerommet `Microsoft.AspNetCore.Diagnostics.HealthChecks`, som er lagt til øverst i `Program.cs`.
- **`Predicate`** får inn én registrert sjekk om gangen og returnerer om endepunktet skal kjøre den.
- **`_ => false`** betyr «ingen sjekker». Da svarer `/health/live` `Healthy` så lenge appen klarer å svare i det hele tatt.
- **`check => check.Tags.Contains("ready")`** kjører bare sjekkene med taggen `"ready"`, altså databasesjekken.

### 4. Åpent og uten rate limiting

Plattformen som spør, er ikke logget inn, og den spør ofte. Derfor må endepunktene være åpne og ikke begrenset:

- **Anonymt:** API-et har ingen fallback-policy for autorisasjon, så endepunkter uten `RequireAuthorization` er åpne.
- **Ingen rate limiting:** den globale grensen i `RateLimitingSetup` gjelder bare login-endepunktet, og registreringspolicyen er bare lagt på registreringen.

### 5. Mulige forbedringer i produksjon

- **Detaljert svar:** som standard svarer endepunktene bare med teksten `Healthy` eller `Unhealthy`. Med en egen `ResponseWriter` kan svaret vise hver sjekk for seg. Slike detaljer bør da ikke være åpne for alle, fordi de forteller om infrastrukturen.
- **Flere sjekker i readiness:** finnes det andre avhengigheter senere, for eksempel en e-posttjeneste, kan de få taggen `"ready"` på samme måte.

## Del 4: Test

Testen gjøres ved å stoppe MySQL-containeren **etter** at appen har startet (`docker compose stop`). Stoppes den før, krasjer appen ved migreringen.

| Situasjon | `/health/live` | `/health/ready` | Resultat |
|---|---|---|---|
| MySQL kjører | 200 `Healthy` | 200 `Healthy` | Ikke testet ennå |
| MySQL stoppet mens appen kjører | 200 `Healthy` | 503 `Unhealthy` | Ikke testet ennå |
| MySQL startet igjen (`docker compose start`) | 200 `Healthy` | 200 `Healthy` | Ikke testet ennå |

Den siste raden viser poenget med readiness: appen blir frisk igjen av seg selv, uten omstart.

## Del 5: Repetisjon

| Spørsmål | Svar |
|---|---|
| Hva er en health check? | Et endepunkt som svarer `Healthy` (200) eller `Unhealthy` (503) på spørsmålet «er API-et friskt?» |
| Hvem spør? | Maskiner: Docker, Kubernetes, lastbalanserere, skytjenester og overvåkingsverktøy |
| Hva skjer når liveness feiler? | Appen startes på nytt |
| Hva skjer når readiness feiler? | Appen får ikke trafikk, men får leve videre |
| Hvorfor er databasen ikke med i liveness? | En omstart hjelper ikke når feilen ligger i databasen. Det gir bare en løkke av omstarter. |
| Hva gjør `tags: ["ready"]`? | Merker sjekken, så endepunktet kan velge den med `Predicate` |
| Hva gjør `Predicate = _ => false`? | Kjører ingen sjekker. Endepunktet svarer `Healthy` så lenge appen lever. |
| Hindrer health checken at appen krasjer? | Nei, den rapporterer bare status |
| Hvorfor versjon 9.x av EF-pakken? | Pomelo støtter ikke EF Core 10, så alle EF-pakker er låst til 9.x |
| Hvorfor anonymt og uten rate limiting? | Plattformen som spør er ikke innlogget, og spør ofte |

## Del 6: Bruk av KI

### 1. Utgangspunkt

Health checks var et helt ukjent tema ved start. Uten forkunnskaper var det ikke mulig å vite hva kravet betydde, hvilke mønstre som fantes, eller hvordan de skulle implementeres. Arbeidet ble derfor gjort med mye hjelp fra KI (Claude), i form av en samtale der forklaringene kom før koden.

### 2. Hva KI ble brukt til

| Spørsmål til KI | Hva KI bidro med |
|---|---|
| Hva er en health check, og finnes det en mal? | Forklaring av begrepet og det innebygde oppsettet i ASP.NET Core |
| Gjelder kravet login og registrering, eller hele API-et? | Avklaring sammen med oppgaveteksten: health check gjelder hele API-et, rate limiting gjelder login og registrering |
| Gir databasesjekken verdi i produksjon? | Forklaring av liveness og readiness |
| Hindrer health checken krasj lokalt? | Korrigering av en misforståelse: den rapporterer bare status |
| Hvorfor er det med i oppgaven? | Forklaring av hvem som bruker endepunktet i drift |
| Hvordan lages readiness? | Hint om tags og `Predicate`, deretter ferdig kode for `HealthCheckOptions` |
| Hvorfor taggen `"ready"`? | Forklaring av at taggen bare er en etikett som må stemme med filteret |

### 3. Hva som ble gjort selv

- **Første versjon:** pakken, `AddHealthChecks().AddDbContextCheck<KursplassenDbContext>()` og `MapHealthChecks("/health")` ble satt sammen ut fra den innebygde malen som KI viste, og hint om databasesjekken.
- **Kommentarene i koden** ble skrevet selv. KI pekte på en faktafeil i den første kommentaren, som sa at sjekken var nyttig for omstart. Kommentaren ble skrevet om.
- **Kode fra KI:** de to `MapHealthChecks`-kallene med `HealthCheckOptions` og `Predicate` ble gitt som ferdig kode og limt inn etter at mønsteret var forklart.

### 4. Vurdering

- **KI som lærer:** spørsmål som «hvorfor?» og «skjønner ikke helt» ga nye forklaringer med eksempler og analogier, til mønsteret satt. Det fungerte bedre enn å lese dokumentasjon uten forkunnskaper.
- **KI var ikke ufeilbarlig:** forklaringene ble sjekket mot oppførselen til API-et, og testene i del 4 er det som til slutt bekrefter at oppsettet virker.
- **Forståelse foran kode:** koden er kort, og det meste av den er standardoppsett. Det viktige er forståelsen av liveness og readiness, og den er dokumentert her for repetisjon.

## Hele flyten på én side

```text
Plattformen (Docker / Kubernetes / lastbalanserer / overvåking)
   │
   ├─ GET /health/live
   │     Predicate = _ => false → ingen sjekker
   │     Svarer appen?        → 200 Healthy
   │     Svarer ikke appen?   → plattformen starter appen på nytt
   │
   └─ GET /health/ready
         Predicate = tag "ready" → AddDbContextCheck<KursplassenDbContext>
         Databasen svarer       → 200 Healthy   → brukere sendes til appen
         Databasen svarer ikke  → 503 Unhealthy → ingen brukere sendes til appen,
                                                  appen lever videre og venter
```

| Del | Fil | Hva den gjør |
|---|---|---|
| Pakke | `CourseAPI/CourseAPI.csproj` | `Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore` 9.x |
| Registrering | `CourseAPI/Program.cs` | Registrerer health checks og databasesjekken med taggen `"ready"` |
| Endepunkter | `CourseAPI/Program.cs` | `/health/live` uten sjekker og `/health/ready` med databasesjekken |
