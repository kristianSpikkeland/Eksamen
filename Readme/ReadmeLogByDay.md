# Fredag 20.11
Leste gjennom oppgavetekst. <br>
Så gjennom et Dometrain kurs som handler om JWT da man ikke har jobbet med JWT før. <br>
Opprettet et API prosjekt og satte opp domene klassene. <br>
Satte opp Readme filer med ulikt formål. <br>
Opprettet domeneklasser. <br>
Fikk hjelp av KI med oppsett av DbContext fil.

## Timer
Totalt: Rundt 9 timer arbeid.

## Utfordringer
Installerte Pomelo men fikk beskjed om at den inneholdt en sårbarhet. Løsningen ble å oppdatere MySqlConnector.

Navnekonvensjonen i C# samsvarte ikke med databasen. Løsningen ble å installere pakken EFCore.NamingConventions. <br>
Og legge den til i Program.cs:
```csharp
builder.Services.AddDbContext<KursplassenDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
           .UseSnakeCaseNamingConvention());
```

# Lørdag 21.11
La til docker-compose.yml fil slik at sensor enkelt kan teste løsningen mot database. <br>
Fikk kjørt migrasjonen og sjekket med MySql Workbench at databasen og kolonnene ble opprettet. <br>
Brukte ganske mye tid på å få satt opp en seed klasse med brukere, kurs og registreringer. <br>
Startet APIet på nytt og sjekket at seed dataene ble opprettet i databasen.

Fikk KI til å generere et dokument som omhandlet EF Core spørringer og leste meg opp på dette. <br>
En del drodling med KI rundt JWT vs Cookie. Det viste seg at mye rundt det er helt likt. <br>
Fikk såvidt begynt på repo spørringer.

## Timer
Totalt rundt 9,5 timer brukt.

# Mandag 23.11
Jobbet ikke direkte med oppgaven. Leste gjennom ukens plan og deltok på undervisning.

# Tirsdag 24.11
Fikk skrevet ferdig all repository kode og laget interface for repoene. <br>
Laget request og update DTO for kurs.

## Utfordringer
Brukte mye tid og fikk god KI hjelp for å lage logikken rundt registrering. <br>
Det var mange sjekker som måtte settes opp for å unngå "ulovlige" registreringer.

## Timer
Totalt rundt 9 timer brukt.

# Onsdag 25.11
Laget request DTO for brukere.

## Timer
Ca. 1 time

# Fredag 27.11
Produserte response DTOer. <br>
Videre laget jeg ferdig CourseService klasse med CRUD metoder og implementerte samme DataAnnotations validering som request DTOene har.

Fikk KI til å lage InvalidRequestException, RequestValidator klasse og endepunktfilter BadRequestOnInvalidRequest.cs. <br>
Klassene bygger videre på et gammelt KI prosjekt jeg hadde liggende, men nå ble det forbedret slik at klient kan vise feilmelding på riktig plass.

## Timer
Ca. 9 timer

# Lørdag 28.11
Laget RegistrationService og UserService ferdig. <br>
En del jobbing med opprettelse av JWT token.

## Utfordring
Måtte bruke KI en del for oppsettet med JWT token da jeg inntil nylig ikke har jobbet med disse tokene.

## Timer
Ca. 10 timer

# Tirsdag 01.12
Bygget ferdig minimal API endepunkter for kurs og registreringer.

## Utfordring
Fikk kode fra KI for å konvertere ClaimsPrincipal user til vanlig brukerId.

## Timer
Ca. 8,5 timer.

# Onsdag 02.12
Laget ferdig endepunkter for oppretting av bruker og login.

Laget rate limiting for login med utgangspunkt i tidligere KI generert kode. <br>
Program.cs ble noe tung så fikk KI til å lage RateLimitingSetup klasse. <br>
Videre laget KI LoginRateLimitOptions klasse slik at man kan ha forskjellig rate limit i ulike miljøer. <br>
Måtte ha en LoginEmailCaptureMiddleware for å hente ut emailen før rate limiteren kjører. <br>
Det ble en del runder med KI før man endelig ble fornøyd.

Satte opp health checks endepunkter. Fikk god hjelp av KI.

Videre satte man opp swagger, sørget for at tidspunkter fra databasen merkes som UTC i JSON-svarene, la til response alternativer til klienten, la til JWT støtte i swagger og testet enkelte endepunkt. <br>
Fikk god hjelp av KI.

## Utfordring
Hadde brukt Microsoft sin ferdige LoginRequest. Ble rådet av KI til å lage min egen siden da vil DataAnnotations funke. <br>
I tillegg kunne det ha fremstått for klienten som at jeg støtter tofaktorinnlogging og jeg kan bli sårbar om Microsoft endrer på denne LoginRequest klassen i en oppdatering. <br>
Synes KI hadde gode argumenter så opprettet heller min egen MyLoginRequest klasse.

Mye frem og tilbake rundt grenser for API kall. Fikk god hjelp av KI til å lage disse grensene som tar hensyn til flere tilfeller.

Health checks og Swagger var nytt for min del så måtte lene på KI.

Har hentet ut Readme filer produsert av KI som viser RateLimiting, Swagger oppsett og Health check. Mye nytt for meg så trenger en del repetisjon. <br>
Dokumentene er for repetisjon for min del samt dokumentasjon av KI bruk. Se mappen KI dokumenter.

## Timer
Ca. 10 timer. Må bruke en del tid på repetisjon av KI generert kode. <br>
Men har i hvert fall fine dokumenter generert av KI for repetisjon og evt. videre bearbeidelse om man finner utbedringspotensiale. <br>
Tenker første utkast for health checks muligens har forbedringspotensiale etter hvert som min egen forståelse bygges opp for temaet.

# Torsdag 03.12
Laget tre unit tester for å sjekke at CourseService sin Delete metode returnerer riktig verdi for DeleteCourseStatus enumen. <br>
Endret verdier som det mockede repositoriet returnerte slik at forskjellige tilfeller ble trigget.

Fikk KI til å generere oppsett for at programflyt kan kjøres i egen testdatabase med Testcontainers. Denne klassen heter KursplassenApiFactory. <br>
Videre fikk man en integrasjonstest fra KI som tester flyten fra innlogging til henting av innlogget brukers påmeldinger. <br>
Fikk AI til å dokumentere fremgangsmåten og litt AI bruk knyttet til testene i dokument med navn Tester.md. Se mappen KI dokumenter.

Endret litt på logikken rundt når bruker og kurs blir opprettet. Satte det tilbake i tid istedenfor å bruke now variabelen jeg hadde satt opp. <br>
Det ble mer logisk og enklere for testene sin del.

Skrev fire tester som dekker alle utfallene av UpdateCourseStatus.

Begynte å skrive en integrasjonstest som skulle registrere bruker og lage registrering. <br>
Slet med å hente ut Id fra et kurs til ruten så endte til slutt opp med en del KI hjelp og noen hjelpemetoder for å få det til.

## Utfordring
Tok litt tid å komme skikkelig i gang. Men ting ble mer forståelig etter hvert. <br>
Har brukt moq i et prosjekt for litt over et halvårs tid siden, men mye var glemt.

## Timer
Ca. 9,5 timer.

# Fredag 04.12
Begynte med å sette opp http spørringer. Fikk god hjelp av KI der man sto fast.

Deretter skrev man Readme fil om prosjektet, oppsett, hvordan kjøre og slikt.

Ønsket noe mer søkbar og proff logging så satte opp Serilog logging ved hjelp av KI. <br>
Se KI dokument mappen og dokument med navn: Logging.md

Jobbet en del med KI dokumentasjon.

## Timer
Ca. 9 timer.

# Lørdag 05.12
Laget en plan for videopresentasjon.

Hentet ut en databaseoversikt fra MySql Workbench.

Repetisjon av autentisering og autorisasjon i API-et.

Hentet ut en video som forklarer autentisering og eierskap.

## Timer
Ca. 5 timer

# Tirsdag 08.12
Laget ferdig videopresentasjon.

Leste gjennom besvarelsen, enkelte utbedringer og levering.

Fikk hjelp på slutten av både Claude og ChatGPT for gjennomgang.
Konsekvens av KI gjennomgang: <br>
* Endepunkt /health ble lagt til i Program.cs
* Fikk rettet at enum fikk 500 feil til 400 i utvikling.
* Fikk rettet en logger med feil service.

Fikk tips om et par punkter som kunne blitt fikset mtp. samtidighet. Men lot det ligge. Hadde rettet det om man viste at systemet skulle håndtere mange samtidige brukere. 

## Timer
Ca. 8,5 timer.


# Totale timer
ca. 98