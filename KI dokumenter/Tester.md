# Tester

*Vedlegg: integrasjonstest med Testcontainers og WebApplicationFactory, enhetstester med Moq, og det som ble lært underveis.*

Dokumentet går gjennom:

1. **Integrasjonstesten:** oppsettet med en egen MySQL-container, factory-klassen og selve testen.
2. **Valget av testdatabase:** Testcontainers sammenlignet med en egen testdatabase i den eksisterende Docker-containeren.
3. **Enhetstestene med Moq:** `Setup`, `Verify` og hva en mock er.
4. **Lærdommer:** feil og misforståelser underveis, og hvordan de ble løst.
5. **Bruk av KI** i arbeidet med testene.

## Innhold

- [Bildet først](#bildet-først)
- [Del 1: Integrasjonstesten](#del-1-integrasjonstesten)
- [Del 2: Valg av testdatabase](#del-2-valg-av-testdatabase)
- [Del 3: Enhetstester med Moq](#del-3-enhetstester-med-moq)
- [Del 4: Lærdommer](#del-4-lærdommer)
- [Del 5: Bruk av KI](#del-5-bruk-av-ki)
- [Hvordan alt henger sammen](#hvordan-alt-henger-sammen)

## Bildet først

Prosjektet har to typer tester, og de tester forskjellige ting:

| | Enhetstest | Integrasjonstest |
|---|---|---|
| **Hva testes** | Logikken i én service, f.eks. `CourseService` | Hele kjeden fra HTTP-forespørsel til database og tilbake |
| **Database** | Ingen. Repoene er mocket med Moq. | Ekte MySQL i en egen container |
| **HTTP og statuskoder** | Nei. Servicen returnerer enumer som `DeleteCourseStatus`. | Ja. Testen sender ekte forespørsler og sjekker statuskoden. |
| **Hastighet** | Millisekunder | Sekunder, fordi containeren må startes |
| **Finner** | Feil i forretningslogikken | Feil i samspillet: routing, autorisasjon, JWT, EF Core, SQL |

## Del 1: Integrasjonstesten

### 1. Hva testen viser

Testen logger inn som en seedet deltaker, bruker tokenet til å hente egne påmeldinger, og sjekker svaret. Én test går dermed gjennom hele kjeden:

```text
POST /api/auth/login → validering → UserService → PasswordHasher → JwtTokenService
GET /api/registrations/mine → JWT-validering → Participant-policy → RegistrationService
                            → RegistrationRepo → EF Core → MySQL
```

Dette kan ikke en enhetstest med mocks vise, fordi mocks bare later som de er databasen.

### 2. Pakker

Fil: `APITests/APITests.csproj`

| Pakke | Hva den gir |
|---|---|
| `Microsoft.AspNetCore.Mvc.Testing` (10.x) | `WebApplicationFactory`, som kjører API-et i minnet |
| `Testcontainers.MySql` | Starter og stopper en MySQL-container fra testkoden |

- **Versjon 10.x** av `Mvc.Testing`, fordi API-et bruker ASP.NET Core 10.
- **Docker må kjøre** når testene kjøres. Første kjøring tar lengre tid, fordi MySQL-imaget lastes ned.

### 3. Gjøre Program synlig for testene

Fil: `CourseAPI/Program.cs`

<details>
<summary>Vis koden: CourseAPI/Program.cs, nederst</summary>

```csharp
// Gjør Program synlig for integrasjonstestene (WebApplicationFactory<Program>)
public partial class Program { }
```

</details>

- **Hvorfor:** med top-level statements lager kompilatoren klassen `Program` selv, men som `internal`. `WebApplicationFactory<Program>` må kunne se den fra testprosjektet.
- **`partial`** betyr at linjen legger til i klassen kompilatoren lager. Den lager ikke en ny.
- **Plassering:** helt nederst, etter `app.Run();`. Klasser må stå etter den vanlige koden i en fil med top-level statements.

### 4. Factory-klassen

Fil: `APITests/Integration/KursplassenApiFactory.cs`

Factoryen har tre oppgaver: starte MySQL-containeren, starte API-et i minnet, og peke API-et mot containeren.

<details>
<summary>Vis koden: APITests/Integration/KursplassenApiFactory.cs</summary>

```csharp
using CourseAPI.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MySql;

namespace APITests.Integration
{
    // Starter API-et i minnet mot en egen MySQL-container, så testene aldri rører den vanlige databasen
    public class KursplassenApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        // Samme MySQL-versjon som i docker-compose.yml, så testene oppfører seg som den ekte databasen
        private readonly MySqlContainer _mySql = new MySqlBuilder("mysql:8.4").Build();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // "Testing" gjør at Development-blokken i Program.cs (migrering og seeding) ikke kjører.
            // Testene tar ansvar for databasen selv.
            builder.UseEnvironment("Testing");

            // Peker API-et mot test-containeren i stedet for den vanlige databasen
            builder.UseSetting("ConnectionStrings:Kursplassen", _mySql.GetConnectionString());

            // JWT-innstillingene ligger i appsettings.Development.json, som ikke lastes i "Testing".
            // Nøkkelen er bare for tester og beskytter ingenting.
            builder.UseSetting("Jwt:Issuer", "CourseAPI");
            builder.UseSetting("Jwt:Audience", "CourseAPI");
            builder.UseSetting("Jwt:ExpiresMinutes", "60");
            builder.UseSetting("Jwt:Key", "test-key-only-for-integration-tests-123456");
        }

        // Kjøres av xUnit én gang før testene: starter containeren, lager tabellene og legger inn testdata
        public async Task InitializeAsync()
        {
            await _mySql.StartAsync();

            // Services bygger API-et (første gang det brukes), så containeren må være startet først
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<KursplassenDbContext>();

            // Samme migreringer som den ekte databasen, så skjemaet er identisk
            await db.Database.MigrateAsync();

            // Samme seed-data som i Development: Nora, Ida og de andre, med passordet Eksamen123!
            await SeedData.SeedAsync(db);
        }

        // Kjøres av xUnit én gang etter testene: stopper og sletter containeren
        public new Task DisposeAsync() => _mySql.DisposeAsync().AsTask();
    }
}
```

</details>

| Del | Hva den gjør |
|---|---|
| `WebApplicationFactory<Program>` | Kjører `Program.cs` i minnet og gir en `HttpClient` som snakker direkte med API-et, uten nettverk |
| `ConfigureWebHost` | Endrer oppsettet før API-et starter |
| `UseEnvironment("Testing")` | Hindrer at Development-blokken migrerer og seeder den vanlige databasen |
| `UseSetting` | Overstyrer en konfigurasjonsverdi, som en linje i appsettings |
| `IAsyncLifetime` | Lar xUnit starte containeren før testene og rydde opp etterpå |
| `Services.CreateScope()` | `KursplassenDbContext` er scoped, så utenfor en forespørsel må scopet lages manuelt |
| `MigrateAsync` | Bruker de samme migreringene som produksjon, så tabeller, enumer og indekser er identiske |
| `SeedData.SeedAsync` | Gjenbruker seed-brukerne, så testen kan logge inn med en kjent bruker |
| `new Task DisposeAsync()` | Både `WebApplicationFactory` og `IAsyncLifetime` har en `DisposeAsync`. `new` sier at dette er den xUnit skal bruke. |

**Rekkefølgen er viktig:** xUnit kaller `InitializeAsync`, og containeren starter først. API-et bygges først når `Services` brukes. Da kjører containeren, og `GetConnectionString()` gir riktig adresse.

> **Merk:** seed-dataene gjenbrukes bare i integrasjonstesten. Enhetstestene har ingen database og lager i stedet de objektene hver test trenger.

### 5. Selve testen

Fil: `APITests/Integration/RegistrationEndpointsTests.cs`

<details>
<summary>Vis koden: APITests/Integration/RegistrationEndpointsTests.cs</summary>

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CourseAPI.DTOs.Responses;

namespace APITests.Integration
{
    // IClassFixture: xUnit lager én factory (og én container) som deles av alle testene i klassen
    public class RegistrationEndpointsTests : IClassFixture<KursplassenApiFactory>
    {
        private readonly HttpClient _client;

        public RegistrationEndpointsTests(KursplassenApiFactory factory)
        {
            // Klienten snakker direkte med API-et i minnet, uten nettverk
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task GetMine_LoggedInAsParticipant_ReturnsOwnRegistrations()
        {
            // Arrange: logger inn som Nora (fra SeedData) og legger tokenet i Authorization-headeren
            var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new { email = "nora@example.com", password = "Eksamen123!" });
            loginResponse.EnsureSuccessStatusCode();

            var token = await loginResponse.Content.ReadFromJsonAsync<TokenDTO>();
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);

            // Act
            var response = await _client.GetAsync("/api/registrations/mine");

            // Assert: 200 og Noras to påmeldinger fra SeedData
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var registrations = await response.Content.ReadFromJsonAsync<List<RegistrationDTO>>();
            Assert.Equal(2, registrations!.Count);
        }
    }
}
```

</details>

- **`IClassFixture<KursplassenApiFactory>`:** xUnit lager én factory og én container for hele testklassen. Uten den måtte containeren startes for hver test.
- **`CreateClient()`** gir en `HttpClient` som går rett inn i API-et i minnet.
- **Tokenet** hentes på samme måte som en ekte klient gjør det: login, les `token` fra svaret, legg det i `Authorization`-headeren.

### 6. Hvorfor testen ikke avhenger av dato

Seed-kursene starter 15. og 16. desember 2026, og API-et bruker den ekte klokken. En test som melder seg på et kurs, ville derfor begynt å feile av seg selv etter at kurset har startet.

Å gi API-et en `FakeTimeProvider` i factoryen løser ikke det. JWT-valideringen sjekker utløpstiden mot den ekte klokken og ikke mot `TimeProvider`, så en falsk klokke kan gi tokens som regnes som utløpt eller ikke gyldige ennå.

Testen er derfor valgt slik at den ikke avhenger av datoen: Noras påmeldinger finnes uansett når testen kjøres.

### 7. Test

| Test | Forventet | Resultat |
|---|---|---|
| `GetMine_LoggedInAsParticipant_ReturnsOwnRegistrations` | 200 og to påmeldinger | Ikke kjørt ennå |

## Del 2: Valg av testdatabase

### 1. Hvorfor ikke SQLite eller EF InMemory

Mange eksempler bruker SQLite eller EF Core InMemory i integrasjonstester. Det passer ikke for dette prosjektet:

- **`SELECT ... FOR UPDATE`** i `RegistrationRepo` er MySQL-spesifikt. Låsen som hindrer overbooking, ville ikke virket, og påmeldingen ville feilet i testen selv om den virker i virkeligheten.
- **MySQL-enumene** i `OnModelCreating` (`HasColumnType("enum(...)")`) er også MySQL-spesifikke.

En test mot en annen database tester altså ikke det som faktisk kjører i produksjon.

### 2. Testcontainers eller egen testdatabase i Docker-containeren

| | Testcontainers (valgt) | Egen testdatabase i den eksisterende containeren |
|---|---|---|
| **Oppsett** | Én pakke og en factory-klasse | Bare en annen connection string (`Database=kursplassen_test`) |
| **Rettigheter** | Ingen oppsett. Containeren er laget for testen. | MySQL-imaget gir `kursUser` tilgang bare til `kursplassen`. Testdatabasen krever et init-skript med `GRANT`. |
| **Avhengigheter** | Bare at Docker kjører | At `docker compose up` er kjørt på forhånd |
| **Isolasjon** | Helt ren database for hver testkjøring, slettes etterpå | Deler MySQL-instans med utviklingsdatabasen |
| **For sensor** | `dotnet test` er nok | Må huske å starte containeren først, ellers en uforståelig tilkoblingsfeil |
| **Hastighet** | 10–20 sekunder ekstra for å starte containeren | Raskere, containeren kjører allerede |
| **Nye pakker** | `Testcontainers.MySql` | Ingen |

**Valget:** Testcontainers er det som regnes som beste praksis for integrasjonstester mot ekte databaser. Testen tar ansvar for sin egen database og avhenger ikke av noe på maskinen utenom Docker. Det gjør testene mest robuste for den som skal kjøre dem. Prisen er noen sekunders oppstart.

## Del 3: Enhetstester med Moq

### 1. Oppsett

Fil: `APITests/CourseTests.cs`

| Pakke | Brukes til |
|---|---|
| `Moq` | Mocking av repoene via interfacene (`ICourseRepo`, `IRegistrationRepo`) |
| `Microsoft.Extensions.TimeProvider.Testing` | `FakeTimeProvider`, navnerom `Microsoft.Extensions.Time.Testing` |
| `Microsoft.Extensions.Diagnostics.Testing` | `FakeLogger<T>`, navnerom `Microsoft.Extensions.Logging.Testing` |

- **Hvorfor interfacene ble laget:** repoene er registrert via interfaces, så testene kan sende inn mocks i stedet for ekte repoer.
- **Moq og SponsorLink:** Moq 4.20.0 samlet inn hashede e-postadresser via SponsorLink i 2023. Det ble fjernet i 4.20.2, og innsamlede data ble senere slettet. Siste versjon er trygg å bruke.

### 2. Felt og konstruktør

Avhengighetene ligger i felt og lages på nytt for hver test. xUnit lager **en ny instans av testklassen for hver test**, så konstruktøren kjører hver gang. Testene kan dermed ikke påvirke hverandre.

<details>
<summary>Vis koden: APITests/CourseTests.cs, felt og konstruktør</summary>

```csharp
// Fast "nå"-tidspunkt, så testene gir samme resultat uansett når de kjøres
private static readonly DateTimeOffset Now = new(2026, 12, 3, 09, 0, 0, TimeSpan.Zero);
private readonly Mock<IRegistrationRepo> _registrationRepo = new();
private readonly Mock<ICourseRepo> _courseRepo = new();
private readonly FakeTimeProvider _timeProvider = new();
private readonly FakeLogger<CourseService> _logger = new();
private readonly CourseService _sut;


// Kjøres før HVER test, så hver test får nye mocks og en ny klokke
public CourseServiceTests()
{
    _sut = new CourseService(_courseRepo.Object, _registrationRepo.Object, _timeProvider, _logger);
}
```

</details>

- **`_sut`** står for «system under test», klassen som testes.
- **`.Object`:** en `Mock<ICourseRepo>` er en innpakning. Selve mocken, som servicen får, ligger i `.Object`.

### 3. Setup: bestemme hva repoet svarer

```text
"Når denne metoden kalles med disse argumentene, returner dette."
```

<details>
<summary>Vis koden: Setup for et kurs med to aktive påmeldinger</summary>

```csharp
_courseRepo
    .Setup(r => r.GetWithActiveCountAsync(courseId))
    .ReturnsAsync((course, 2));
```

</details>

- **Lambdaen** beskriver kallet. Den kjøres ikke, Moq leser den som en beskrivelse.
- **Argumentet** må stemme. `courseId` gjelder bare den ID-en. `It.IsAny<Guid>()` gjelder alle.
- **`ReturnsAsync`** for metoder som returnerer `Task<T>`. Metoder som bare returnerer `Task`, trenger ikke oppsett, eller bruker `.Returns(Task.CompletedTask)`.
- **`null` må castes:** `.ReturnsAsync(((Course, int)?)null)`, ellers vet ikke kompilatoren typen.
- **Uten `Setup`** svarer mocken med standardverdier: `null`, `0` eller `false`.

### 4. Verify: sjekke hva som ble kalt

<details>
<summary>Vis koden: Verify at ingenting ble slettet</summary>

```csharp
_courseRepo.Verify(r => r.DeleteCourseAsync(It.IsAny<Course>()), Times.Never);
```

</details>

- **Hører hjemme i Assert**, etter `Assert.Equal`.
- **`Times.Never`, `Times.Once`, `Times.Exactly(2)`, `Times.AtLeastOnce`** sier hvor mange ganger kallet skal ha skjedd.
- **Verdien:** testen sjekker både at svaret er riktig, og at ingenting ble slettet. En service kunne svart `ActiveRegistrations` og likevel slettet kurset.

### 5. En mock lagrer ingenting

En mock er ikke en database. Den husker bare to ting: hva den skal svare (`Setup`) og hvilke kall den har fått (`Verify`). Kall som `CreateCourseAsync` på mocken lagrer ingenting og returnerer `null`. Testdata «legges inn» derfor med `Setup`, ikke ved å kalle repoets lagringsmetoder.

### 6. Navngiving

Formen er **`Metode_Scenario_ForventetResultat`**, for eksempel `DeleteCourse_WithActiveUsers_ShouldProduceActiveRegistrations`. Når en test feiler i Test Explorer, viser navnet hva som gikk galt uten at koden må åpnes.

## Del 4: Lærdommer

| Feil eller misforståelse | Hva som var galt | Løsning |
|---|---|---|
| `new CourseEndpoints()` i testen | `CourseEndpoints` er en `static class`, og handlerne er `private` | Test servicene med mocks. Endepunktene testes i integrasjonstesten. |
| `[Theory]` med `DeleteCourseStatus` og statuskode | Servicen returnerer en enum. Statuskoden lages i endepunktet, ikke i servicen. | Sjekk bare enumen i enhetstesten. Statuskoder hører til integrasjonstesten. |
| `[Theory]` for slettescenariene | Hvert scenario trenger forskjellig `Setup` | Én `[Fact]` per scenario |
| `await` i en `void`-test | En metode med `await` må returnere `Task` | `public async Task` |
| `new Guid()` | Gir `Guid.Empty`, så alle ID-er blir like | `Guid.NewGuid()` |
| Lagre et kurs i mocken med `CreateCourseAsync` | En mock lagrer ingenting | `Setup` på metoden servicen faktisk kaller |
| Teste med seed-brukerne i enhetstester | Det finnes ingen database i en enhetstest | Lag objektene testen trenger. Seed-data brukes i integrasjonstesten. |
| `MigrateAsync` ble ikke funnet | Utvidelsesmetode i et navnerom som manglet | `using Microsoft.EntityFrameworkCore;` |

Andre valg:

- **xUnit 2.9.3** er merket som utdatert til fordel for xUnit v3, men virker fullt ut. Det ble beholdt bevisst, fordi v3 har strukturelle endringer (testprosjektet blir et program, nye pakker og endrede API-er) som ikke gir gevinst i dette prosjektet.
- **`NullLogger` eller `FakeLogger`:** `NullLogger<T>.Instance` kaster loggmeldingene. `FakeLogger<T>` samler dem opp, slik at testen kan sjekke loggingen, for eksempel at e-postadresser ikke logges.

## Del 5: Bruk av KI

### 1. Utgangspunkt

Mocking med Moq og integrasjonstester med Testcontainers var nytt. Arbeidet ble gjort i samtale med KI (Claude), der forklaringer og hint kom først og koden ble skrevet selv der det var mulig.

### 2. Fordeling

| Del | Hvem |
|---|---|
| Testene i `CourseTests.cs` (Arrange, Act, Assert, `Setup`, `Verify`) | Skrevet selv ut fra forklaringer og hint. KI fant feil i koden (`void`, mocken som skulle lagre, blanding av enum og statuskode). |
| Felt og konstruktør i `CourseTests.cs` | Mønsteret vist av KI, tilpasset selv |
| `KursplassenApiFactory` | Gitt som ferdig kode av KI, med forklaring steg for steg |
| `RegistrationEndpointsTests` | Gitt som ferdig kode av KI |
| `public partial class Program { }` | Gitt av KI |
| Valg av Testcontainers fremfor egen testdatabase | Tatt selv etter sammenligning fra KI |

### 3. Vurdering

- **KI tok feil én gang:** KI foreslo først å bruke `FakeTimeProvider` i integrasjonstesten, men trakk det tilbake fordi JWT-valideringen bruker den ekte klokken (se del 1, avsnitt 6).
- **Misforståelsene ble verdifulle:** feilene i del 4 ga en bedre forståelse av forskjellen på enhetstester og integrasjonstester enn ferdig kode ville gitt.

## Hvordan alt henger sammen

```text
dotnet test
   │
   ├─ CourseServiceTests (enhetstester)
   │     ny testklasse per test → nye Mock<ICourseRepo>, FakeTimeProvider, FakeLogger
   │     Setup: "repoet svarer slik"  →  _sut.DeleteCourse...  →  Assert på enumen
   │                                                          →  Verify på repo-kallene
   │
   └─ RegistrationEndpointsTests (integrasjonstest)
         IClassFixture → KursplassenApiFactory
            InitializeAsync: start MySQL-container → MigrateAsync → SeedAsync
            ConfigureWebHost: miljø "Testing", connection string til containeren, JWT-innstillinger
         Test: login som Nora → token → GET /api/registrations/mine → 200 og to påmeldinger
         DisposeAsync: containeren stoppes og slettes
```

| Del | Fil | Hva den gjør |
|---|---|---|
| Program synlig | `CourseAPI/Program.cs` | `public partial class Program { }` |
| Factory | `APITests/Integration/KursplassenApiFactory.cs` | Container, konfigurasjon, migrering og seeding |
| Integrasjonstest | `APITests/Integration/RegistrationEndpointsTests.cs` | Hele kjeden fra login til database |
| Enhetstester | `APITests/CourseTests.cs` | `CourseService` med mockede repoer |
