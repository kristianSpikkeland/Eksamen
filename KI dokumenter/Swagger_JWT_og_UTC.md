# Swagger UI, JWT i Swagger og UTC-tider

*Vedlegg: oppsett av API-dokumentasjon med Swagger UI, innlogging med JWT i Swagger, retting av tidssone i JSON-svarene og dokumentasjon av statuskoder.*

Dokumentet går gjennom fire endringer i Kursplassen-API-et:

1. **Swagger UI**, en nettside som viser og lar en prøve alle endepunktene.
2. **JWT-støtte i Swagger**, slik at beskyttede endepunkter kan testes med et token fra innlogging.
3. **UTC-tider**, slik at alle tidspunkter i JSON-svarene er merket som UTC.
4. **Statuskoder i dokumentasjonen**, slik at Swagger viser alle svarene hvert endepunkt kan gi.

> **Merk:** dokumentet er utarbeidet med hjelp fra KI (Claude). Koden er gjennomgått og testet i prosjektet slik det står under hver del.

## Innhold

- [Bildet først](#bildet-først)
- [Del 1: Swagger UI](#del-1-swagger-ui)
- [Del 2: JWT-støtte i Swagger](#del-2-jwt-støtte-i-swagger)
- [Del 3: UTC-tider i JSON-svarene](#del-3-utc-tider-i-json-svarene)
- [Del 4: Statuskoder i Swagger-dokumentasjonen](#del-4-statuskoder-i-swagger-dokumentasjonen)
- [Hvordan alt henger sammen](#hvordan-alt-henger-sammen)

## Bildet først

| Del | Problem | Løsning |
|---|---|---|
| 1 | OpenAPI-beskrivelsen finnes bare som rå JSON på `/openapi/v1.json` | Swagger UI leser JSON-en og viser den som en nettside på `/swagger` |
| 2 | Beskyttede endepunkter gir 401 i Swagger, fordi Swagger ikke vet om JWT | En document transformer legger Bearer-autentisering inn i OpenAPI-beskrivelsen |
| 3 | Tidspunkter fra databasen mangler `Z` og kan tolkes som lokal tid | En value converter i EF Core merker alle `DateTime`-verdier som UTC |
| 4 | Swagger dokumenterer bare 200, selv om endepunktene også kan gi 401, 403, 404, 409 osv. | `Produces`-metadata på hvert endepunkt forteller generatoren hvilke svar som finnes |

## Del 1: Swagger UI

### 1. Dokumentasjon og HTTP-klient er to forskjellige ting

| Type | Eksempler | Hva den gjør |
|---|---|---|
| **API-dokumentasjon** | Swagger UI, Scalar | Lager en nettside ut fra OpenAPI-beskrivelsen. Viser alle endepunkter og lar en prøve dem. |
| **HTTP-klient** | `.http`-fil, Thunder Client, Postman | Forespørslene skrives for hånd og sendes. |

Prosjektet bruker begge: Swagger UI til dokumentasjon, og en `.http`-fil til testing. Visual Studio har innebygd støtte for `.http`-filer, så det trengs ingen egen klient.

### 2. OpenAPI-beskrivelsen fantes fra før

Fil: `CourseAPI/Program.cs`

`AddOpenApi()` og `MapOpenApi()` var allerede på plass. De lager en JSON-beskrivelse av alle endepunktene på `/openapi/v1.json`. Det som manglet, var en side som viser beskrivelsen.

- **Hvorfor `v1`:** ruten til `MapOpenApi` er `/openapi/{documentName}.json`. Dokumentet heter `v1` fordi det er standardnavnet når `AddOpenApi()` kalles uten argumenter.

### 3. Pakken

Swagger UI kommer fra pakken `Swashbuckle.AspNetCore.SwaggerUI`.

- **Bare UI-pakken:** hele Swashbuckle kan også lage selve beskrivelsen, men det gjør allerede Microsoft sin egen pakke (`Microsoft.AspNetCore.OpenApi`). Derfor trengs bare visningsdelen.
- **Versjon:** pakken har ingenting med EF Core å gjøre, så den følger ikke låsingen til EF Core 9.x.

### 4. Koble Swagger UI til beskrivelsen

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, API-dokumentasjon</summary>

```csharp
// API-dokumentasjon (kun lokalt)
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "Kursplassen v1");
    });
}
```

</details>

- **Swagger UI lager ingen beskrivelse selv.** Den leser JSON-filen og tegner opp endepunktene. `SwaggerEndpoint` sier hvor filen ligger.
- **Den faktiske adressen, ikke mønsteret:** Swagger UI vet ingenting om ruteparametere, så den får `/openapi/v1.json`, ikke `/openapi/{documentName}.json`.
- **Visningsnavnet** `"Kursplassen v1"` vises i en nedtrekksmeny øverst. Med flere versjoner av et API kan en velge mellom dem der. Her finnes bare én.
- **Lambda med innstillinger:** `UseSwaggerUI` tar ikke stien direkte, men en lambda som får et innstillingsobjekt (`SwaggerUIOptions`). Mønsteret er det samme som `AddJwtBearer(o => { ... })`.
- **Kun i Development:** dokumentasjonen viser hele API-et, så den er ikke åpen i produksjon.

### 5. Adressen

Swagger UI ligger på `https://localhost:<port>/swagger`. Porten står i konsollen ved oppstart (`Now listening on: ...`) og i `CourseAPI/Properties/launchSettings.json`.

- **To adresser i konsollen:** én for `https` og én for `http`. Http-adressen sendes videre til https av `UseHttpsRedirection()`.
- **Åpne automatisk:** med `"launchUrl": "swagger"` i profilen i `launchSettings.json` åpnes Swagger når appen startes.

## Del 2: JWT-støtte i Swagger

### 1. Problemet

Uten mer oppsett gir alle beskyttede endepunkter 401 i Swagger. Swagger vet ikke at API-et bruker JWT, og har derfor ingen måte å sende med et token.

Løsningen er å beskrive autentiseringen i OpenAPI-dokumentet. Da viser Swagger UI en **Authorize**-knapp der tokenet kan limes inn.

### 2. Document transformer

Fil: `CourseAPI/Security/BearerSecuritySchemeTransformer.cs`

En **document transformer** er en klasse som får tilgang til OpenAPI-dokumentet og kan endre det før det sendes ut. Klassen implementerer interfacet `IOpenApiDocumentTransformer`, som har én metode: `TransformAsync`.

<details>
<summary>Vis koden: CourseAPI/Security/BearerSecuritySchemeTransformer.cs (39 linjer)</summary>

```csharp
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CourseAPI.Security
{
    // Endrer OpenAPI-dokumentet før det sendes ut, slik at Swagger vet at API-et bruker JWT.
    // Resultatet er en Authorize-knapp i Swagger UI der man kan lime inn tokenet fra login.
    public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
    {
        private const string SchemeName = "Bearer";

        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            // Components og SecuritySchemes finnes ikke alltid fra før, så de opprettes ved behov
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

            // Beskriver HVORDAN API-et autentiseres: et token i headeren "Authorization: Bearer <token>".
            // Dette er det som lager Authorize-knappen.
            document.Components.SecuritySchemes[SchemeName] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            };

            // Sier at schemet over GJELDER for API-et, slik at Swagger sender tokenet med i forespørslene.
            // Den tomme listen er scopes, som bare brukes av OAuth.
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = []
            });

            // Ingenting asynkront skjer her, men interfacet krever at metoden returnerer en Task
            return Task.CompletedTask;
        }
    }
}
```

</details>

### 3. Definisjon og bruk

Transformeren gjør to ting, og skillet mellom dem er det viktigste å forstå:

| Del | Hvor | Hva den sier | Effekt i Swagger UI |
|---|---|---|---|
| **Security scheme** (definisjon) | `document.Components.SecuritySchemes` | «Det finnes noe som heter Bearer, og det er et token i Authorization-headeren» | Authorize-knappen |
| **Security requirement** (bruk) | `document.Security` | «Dette API-et krever Bearer» | Tokenet sendes med i forespørslene, og endepunktene får hengelås |

Det ligner en metode: først defineres den, så kalles den. Schemet alene gir bare knappen. Kravet får Swagger til å faktisk sende tokenet.

- **Navnet må stemme:** `OpenApiSecuritySchemeReference` peker på schemet med navnet `"Bearer"`. Derfor ligger navnet i konstanten `SchemeName`, så det ikke kan skrives ulikt to steder.
- **`??=`:** `Components`, `SecuritySchemes` og `Security` er ikke alltid opprettet. `??=` lager dem bare hvis de er `null`.
- **`Task.CompletedTask`:** interfacet krever en `Task`, men ingenting i metoden er asynkront.

### 4. Registrering

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, AddOpenApi</summary>

```csharp
// Lager en OpenAPI-beskrivelse av endepunktene (vises på /openapi/v1.json), med JWT-støtte i Swagger
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
```

</details>

- **Egen klasse i stedet for lambda:** transformeren kunne stått som en lambda direkte i `AddOpenApi`, men da ville Program.cs blitt lang. Grepet er det samme som med `AddApiRateLimiting`.
- **Generisk registrering:** med `AddDocumentTransformer<T>()` lages klassen via dependency injection. Trenger den andre tjenester senere, kan de tas inn i konstruktøren.

### 5. Versjonsforskjell i Microsoft.OpenApi

Prosjektet bruker `Microsoft.AspNetCore.OpenApi` 10.x, som bygger på biblioteket `Microsoft.OpenApi` 2.x. Klassene endret seg fra versjon 1.x:

| Microsoft.OpenApi 1.x (eldre eksempler) | Microsoft.OpenApi 2.x (prosjektet) |
|---|---|
| `using Microsoft.OpenApi.Models;` | `using Microsoft.OpenApi;` |
| `Reference = new OpenApiReference { Type = ..., Id = "Bearer" }` | `new OpenApiSecuritySchemeReference("Bearer", document)` |
| `Dictionary<string, OpenApiSecurityScheme>` | `Dictionary<string, IOpenApiSecurityScheme>` |

> **Merk:** mange eksempler på nettet er skrevet for 1.x og kompilerer ikke i dette prosjektet.

### 6. Bruk i Swagger UI

1. Kjør `POST /api/auth/login` med en seedet bruker, for eksempel `nora@example.com` (Participant).
2. Kopier tokenstrengen fra svaret, uten anførselstegn.
3. Trykk **Authorize** og lim tokenet inn i **Value**. Swagger legger selv til «Bearer » foran.
4. Kall et beskyttet endepunkt, for eksempel `GET /api/registrations/mine`.

| Test | Forventet | Resultat |
|---|---|---|
| Authorize-dialogen viser «Bearer (http, Bearer)» | Schemet er lest | Testet, OK |
| `POST /api/auth/login` som Nora | 200 med token | Testet, OK |
| `GET /api/registrations/mine` med Noras token | 200 med Noras påmeldinger | Testet, OK |
| `GET /api/registrations/mine` med Instructor-token (`ida@example.com`) | 403 med ProblemDetails | Testet, OK |

- **Tokenet kan leses av alle:** payloaden i en JWT er bare base64-kodet. På jwt.io vises `sub`, `email`, `role` og tidsstemplene. Signaturen hindrer at innholdet endres, men den skjuler det ikke.

### 7. Kjent begrensning

Kravet er lagt på hele dokumentet, så alle endepunkter får hengelås i Swagger UI, også åpne endepunkter som login og registrering. Det påvirker bare visningen. Det er fortsatt API-et som avgjør hva som krever innlogging. Å vise låsen bare på beskyttede endepunkter krever en operation transformer som leser autorisasjonsmetadata per endepunkt, og det er ikke tatt med her.

## Del 3: UTC-tider i JSON-svarene

### 1. Symptomet

Under testingen i Swagger viste to svar tidspunkter i ulikt format.

Fra `POST /api/auth/login`:

```text
"expiresAtUtc": "2026-12-02T19:31:49.2031761Z"
```

Fra `GET /api/registrations/mine`:

```text
"courseStartsAtUtc": "2026-12-15T09:00:00"
```

Det første slutter på `Z`, det andre gjør ikke det.

### 2. Hvorfor det er et problem

`Z` betyr UTC. Uten `Z` sier ISO-formatet ingenting om tidssone, og de fleste klienter tolker da tiden som **lokal tid**. En nettleser i Norge leser `"2026-12-15T09:00:00"` som 09:00 norsk tid. Riktig tid er 09:00 UTC, altså 10:00 norsk tid. Kurset vises en time feil.

### 3. Årsaken: DateTimeKind

En `DateTime` har egenskapen `Kind`, som kan være `Utc`, `Local` eller `Unspecified`. JSON-serialiseringen skriver bare `Z` når `Kind` er `Utc`.

| Verdi | Hvor den kommer fra | `Kind` | `Z` i JSON |
|---|---|---|---|
| `expiresAtUtc` | Lages i koden fra `TimeProvider` | `Utc` | Ja |
| `courseStartsAtUtc` og andre tider fra databasen | Leses av EF Core fra en MySQL `datetime`-kolonne | `Unspecified` | Nei |

MySQL sin `datetime` lagrer ingen tidssone. Informasjonen om at verdien er UTC, forsvinner derfor på veien gjennom databasen, selv om det er UTC som lagres.

### 4. Value converter

Fil: `CourseAPI/Data/Converters/UtcDateTimeConverter.cs`

En **value converter** står mellom C#-verdien og databaseverdien. Første lambda kjøres når verdien lagres, andre når den leses.

<details>
<summary>Vis koden: CourseAPI/Data/Converters/UtcDateTimeConverter.cs (17 linjer)</summary>

```csharp
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CourseAPI.Data.Converters
{
    // MySQL sin datetime-kolonne lagrer ingen tidssone. Uten denne converteren får verdiene
    // DateTimeKind.Unspecified når de leses, og JSON-svaret mangler "Z" (UTC-markøren).
    public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter() : base(
            // Til databasen: gjør om lokal tid til UTC, så det alltid er UTC som lagres
            v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
            // Fra databasen: stempler verdien som UTC, siden alt som lagres er UTC
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        {
        }
    }
}
```

</details>

- **`SpecifyKind` endrer ikke tidspunktet,** bare merkelappen. 09:00 forblir 09:00, men nå med beskjed om at det er UTC.
- **Lagring:** skulle en verdi med `Kind = Local` likevel komme inn, gjøres den om til UTC før den lagres. Verdier som allerede er UTC eller `Unspecified`, lagres uendret.
- **Forutsetning:** converteren er bare riktig fordi alt som lagres er UTC. Det sikres ved at tidspunkter lages med `TimeProvider` i UTC.

### 5. Én konvensjon for hele modellen

Fil: `CourseAPI/Data/KursplassenDbContext.cs`

<details>
<summary>Vis koden: CourseAPI/Data/KursplassenDbContext.cs, ConfigureConventions</summary>

```csharp
// Konvensjoner som gjelder hele modellen. Her: alle DateTime-egenskaper leses og skrives som UTC.
protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
{
    configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
}
```

</details>

- **`ConfigureConventions` i stedet for `OnModelCreating`:** converteren kunne vært satt på hver egenskap i `OnModelCreating`, men da må hver ny `DateTime`-egenskap huskes. En konvensjon gjelder alle egenskaper av typen i hele modellen.
- **`DateTime?`:** dekker nullbare felt som `CancelledAtUtc`. Null-verdier går forbi converteren uendret.
- **Ingen ny migrering:** kolonnetypen er fortsatt `datetime`. Det er bare tolkningen i C# som endres.

### 6. Resultat

Etter endringen gir `GET /api/registrations/mine` tider med `Z`. Testet, OK:

```text
"courseStartsAtUtc": "2026-12-15T09:00:00Z"
```

## Del 4: Statuskoder i Swagger-dokumentasjonen

### 1. Symptomet

Under testen av `GET /api/registrations/mine` med en Instructor-bruker svarte API-et riktig med 403. Swagger UI merket likevel svaret som «Undocumented», og under **Responses** sto bare 200.

Swagger UI viser to forskjellige ting på samme side:

| Del av siden | Hva den viser |
|---|---|
| **Server response** (øverst) | Det faktiske svaret på forespørselen som ble sendt, her 403 |
| **Responses** (nederst) | Dokumentasjonen: alle svarene endepunktet *kan* gi |

API-et oppførte seg altså riktig. Det var dokumentasjonen som var ufullstendig.

### 2. Hvorfor generatoren ikke finner statuskodene selv

Det er `Microsoft.AspNetCore.OpenApi` som lager `/openapi/v1.json`. Swagger UI viser bare det som står der.

- **Beskrivelsen lages uten å kjøre koden.** Ved oppstart ser generatoren på ruten, parameterne, returtypen og metadataen til hvert endepunkt. Handlerne returnerer `Task<IResult>`, som bare betyr «et eller annet svar». At `Update` kan gi 409 i ett av fire `case`-er i en `switch`, avgjøres først når koden kjører, og kan ikke ses på forhånd.
- **401 og 403 kommer fra middleware.** De lages av autentiseringen og autorisasjonen før handleren kjøres, og synes derfor ikke i handlerens kode.
- **Prinsippet:** beskrivelsen inneholder bare det som sikkert stemmer. Resten må utvikleren legge til.

### 3. Hvorfor det gir verdi

Endringen påvirker ikke hvordan API-et oppfører seg. Klienten får de samme svarene som før. Verdien ligger hos dem som skal bruke API-et uten å kjenne koden:

- **Utviklere som lager en klient**, for eksempel en Blazor-frontend, ser i Swagger hvilke feil de må håndtere. Står ikke 409 på påmeldingen, oppdager de først at kurset kan være fullt når det skjer.
- **Kodegeneratorer** som NSwag og Kiota lager klientkode ut fra `/openapi/v1.json`, og lager bare håndtering for statuskodene som står der.

Det er dokumentasjon for andre, på samme måte som en README.

### 4. Løsningen: Produces-metadata

Metadata legges til i samme kjede som `.RequireAuthorization(...)`:

| Metode | Brukes til | Eksempel |
|---|---|---|
| `.Produces<T>(statuskode)` | Vellykket svar med body | 200, 201 |
| `.Produces(statuskode)` | Vellykket svar uten body | 204 |
| `.ProducesProblem(statuskode)` | Feil med ProblemDetails | 401, 403, 404, 409, 429 |
| `.ProducesValidationProblem()` | 400 fra `BadRequestOnInvalidRequest` | Ugyldig request |

- **200 og 201 må også stå der.** Uten egne `Produces`-linjer antar generatoren 200. Den antakelsen faller bort når statuskoder legges til, så de vellykkede svarene må dokumenteres eksplisitt. `Produces<T>` gir i tillegg et eksempel på svaret med alle feltene i DTO-en.
- **404 på `GetById` er `ProducesProblem`.** `Results.NotFound()` gir et tomt svar, men `UseStatusCodePages` gjør det om til ProblemDetails.
- **429 på login og registrering** kommer fra rate limiteren, og får også ProblemDetails-body via `UseStatusCodePages`.
- **`StatusCodes.Status403Forbidden`** og lignende brukes i stedet for tall, så koden blir lettere å lese.

### 5. Kurs-endepunktene

Fil: `CourseAPI/Endpoints/CourseEndpoints.cs`

401 og 403 settes per endepunkt, fordi de to GET-endepunktene i gruppen er åpne for alle.

<details>
<summary>Vis koden: CourseAPI/Endpoints/CourseEndpoints.cs, MapCourseEndpoints (37 linjer)</summary>

```csharp
var group = app.MapGroup("/api/courses");

group.MapGet("", GetAll)
    .Produces<IReadOnlyList<CourseSimpleDTO>>(StatusCodes.Status200OK);

group.MapGet("{courseId:guid}", GetById)
    .Produces<CourseDetailDTO>(StatusCodes.Status200OK)
    .ProducesProblem(StatusCodes.Status404NotFound);

group.MapPost("", Create)
    // Policyer satt i program.cs, kun instruktører kan opprette kurs
    .RequireAuthorization("Instructor")
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    .Produces<CourseSimpleDTO>(StatusCodes.Status201Created)
    .ProducesValidationProblem()
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

group.MapPut("{courseId:guid}", Update)
    // Policyer satt i program.cs, kun instruktører kan endre kurs
    .RequireAuthorization("Instructor")
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    .Produces<CourseSimpleDTO>(StatusCodes.Status200OK)
    .ProducesValidationProblem()
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

group.MapDelete("{courseId:guid}", Delete)
    // Policyer satt i program.cs, kun instruktører kan slette kurs
    .RequireAuthorization("Instructor")
    .Produces(StatusCodes.Status204NoContent)
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);
```

</details>

Filen trenger `using CourseAPI.DTOs.Responses;`.

### 6. Påmeldings-endepunktene

Fil: `CourseAPI/Endpoints/RegistrationEndpoints.cs`

Alle endepunktene i gruppen krever innlogget deltaker, så 401 og 403 legges på gruppen én gang. `POST`-endepunktet ligger utenfor gruppen, fordi ruten starter med `/api/courses`, og får dem derfor for seg selv.

<details>
<summary>Vis koden: CourseAPI/Endpoints/RegistrationEndpoints.cs, MapRegistrationEndpoints (25 linjer)</summary>

```csharp
// Alle endepunktene i gruppen krever innlogget deltaker, så 401 og 403 dokumenteres én gang her
var group = app.MapGroup("/api/registrations")
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden);

group.MapGet("mine", GetMine)
    // Kun deltakere kan se sine registreringer
    .RequireAuthorization("Participant")
    .Produces<IReadOnlyList<RegistrationDTO>>(StatusCodes.Status200OK);


group.MapDelete("{regId:guid}", Delete)
    // Kun deltakere kan avbestille registreringer
    .RequireAuthorization("Participant")
    .Produces(StatusCodes.Status204NoContent)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);

app.MapPost("/api/courses/{courseId:guid}/registrations", Create)
    .RequireAuthorization("Participant")
    .Produces<RegistrationDTO>(StatusCodes.Status201Created)
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status403Forbidden)
    .ProducesProblem(StatusCodes.Status404NotFound)
    .ProducesProblem(StatusCodes.Status409Conflict);
```

</details>

Filen trenger `using CourseAPI.DTOs.Responses;`. Listetypen i `Produces<...>` for `GetMine` må stemme med det `GetRegistrationsWithCourseByUserAsync` returnerer.

### 7. Auth-endepunktene

Fil: `CourseAPI/Endpoints/AuthEndpoints.cs`

<details>
<summary>Vis koden: CourseAPI/Endpoints/AuthEndpoints.cs, MapAuthEndpoints (16 linjer)</summary>

```csharp
group.MapPost("register", Create)
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    .RequireRateLimiting(RateLimitingSetup.RegisterPolicy)
    .Produces<UserDTO>(StatusCodes.Status201Created)
    .ProducesValidationProblem()
    .ProducesProblem(StatusCodes.Status409Conflict)
    .ProducesProblem(StatusCodes.Status429TooManyRequests);

group.MapPost("login", Login)
    .AddEndpointFilter<BadRequestOnInvalidRequest>()
    // Navnet brukes av den globale grensen og middlewaren til å kjenne igjen innloggingen
    .WithName(RateLimitingSetup.LoginEndpointName)
    .Produces<TokenDTO>(StatusCodes.Status200OK)
    .ProducesValidationProblem()
    .ProducesProblem(StatusCodes.Status401Unauthorized)
    .ProducesProblem(StatusCodes.Status429TooManyRequests);
```

</details>

Filen trenger `using CourseAPI.DTOs.Responses;`. Login bruker `.WithName(...)` fra rate limiting-oppsettet (se `RateLimiting.md`), ikke `RequireRateLimiting`.

### 8. Alternativer som ble vurdert

| Alternativ | Fordel | Ulempe |
|---|---|---|
| **`TypedResults`** med returtyper som `Results<Ok<T>, ProblemHttpResult, NoContent>` | Microsoft sin anbefalte vei. Statuskoder leses fra returtypen. | `ProblemHttpResult` er én type for alle problemsvar, så 404 og 409 må likevel dokumenteres for hånd. Krever ombygging av alle handlere. |
| **Operation transformer** som legger til 401 og 403 på alle endepunkter med `RequireAuthorization` | Én klasse, ingen linjer per endepunkt | Dekker bare 401 og 403 |
| **Utvidelsesmetode**, f.eks. `.ProducesAuthProblems()` | Mindre gjentakelse | Enda en hjelpeklasse å forstå |
| **`Produces` per endepunkt** (valgt) | Eksplisitt og lett å lese: alt om et endepunkt står samlet | Mye gjentakelse |

`Produces` per endepunkt ble valgt fordi det krever minst ombygging, og fordi hvert endepunkt viser alle sine svar på ett sted.

### 9. Test

| Test | Forventet | Resultat |
|---|---|---|
| **Responses** i Swagger viser alle statuskodene per endepunkt | 200/201/204 og feilkodene fra kodeblokkene over | Testet, OK |
| `GET /api/registrations/mine` med Instructor-token | 403 uten «Undocumented» | Testet, OK |


## Hvordan alt henger sammen

```text
Nettleser → /swagger (Swagger UI)
              │
              ├─ henter /openapi/v1.json  ← AddOpenApi + BearerSecuritySchemeTransformer
              │     (endepunkter + Bearer-scheme + krav)
              │
              ├─ Authorize: token fra POST /api/auth/login lagres i Swagger UI
              │
              └─ kaller f.eks. GET /api/registrations/mine
                    med "Authorization: Bearer <token>"
                          │
                          ▼
                    API-et validerer tokenet og rollen
                          │
                          ▼
                    EF Core leser fra MySQL → UtcDateTimeConverter merker tidene som UTC
                          │
                          ▼
                    JSON-svar med "Z" på alle tidspunkter
```

| Del | Fil | Hva den løser |
|---|---|---|
| Swagger UI | `CourseAPI/Program.cs` | Viser OpenAPI-beskrivelsen som en nettside |
| JWT i Swagger | `CourseAPI/Security/BearerSecuritySchemeTransformer.cs`, `CourseAPI/Program.cs` | Gjør det mulig å teste beskyttede endepunkter |
| UTC-tider | `CourseAPI/Data/Converters/UtcDateTimeConverter.cs`, `CourseAPI/Data/KursplassenDbContext.cs` | Sørger for at klienter tolker tidspunktene riktig |
| Statuskoder | `CourseAPI/Endpoints/CourseEndpoints.cs`, `CourseAPI/Endpoints/RegistrationEndpoints.cs`, `CourseAPI/Endpoints/AuthEndpoints.cs` | Viser klientutviklere hvilke svar og feil de må håndtere |
