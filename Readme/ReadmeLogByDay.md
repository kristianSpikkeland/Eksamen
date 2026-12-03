# Fredag 20.11
Leste gjennom oppgavetekst. 
Så gjennom et Dometrain kurs som handler om JWT da man ikke har jobbet med JWT før.
Opprettet et API prisjekt og satte opp domene klassene.
Satte opp Readme filer med ulikt formål.
Opprettet domeneklasser.
Fikk hjelp av KI med oppsett av DbContext fil.

## Timer
Totalt: Rundt 9 timer arbeid.


## Utfordringer 
Installerte Pomelo men fikk beskjed om at den innholdt en sårbarhet. Løsningen ble å oppdater MySqlConnector.
Navnekonvensjonen i C# samavarer ikke med databasen. Løsningen ble å installere pakken EFCore.NamingConventions.

Og legge den til i Program.cs
```C#
builder.Services.AddDbContext<KursplassenDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
           .UseSnakeCaseNamingConvention());
```

# Lørdag 21.11
La til docker-compose.yml fil slik at sensor enkelt kan teste løsningen mot database.
Fikk kjørt migrasjonen og sjekket med MySql Workbench at databasen og kolonenne ble opprettet.
Brukte ganske mye tid på å fa settet opp en seed klasse med brukere, kurs og registreringer.
Startet APIet på nytt og sjekket at seed dataene ble opprettet i databasen. 
Fikk KI til å generere et dokument som omahandlet EF Core spørringer og leste meg opp på dette.
En del drodling med KI rundt JWT vs Cookie. Det viste seg at mye rundt det er helt likt.
Fikk såvidt begynt på repo spørringer. 

## Timer
Totalt rundt 9,5 timer brukt.

# Mandag 22.11
Jobbet ikke direkte med oppgaven. Leste gjennom ukens plan og deltok på undervisning-

# Tirsdag 23.11

Fikk skrevet ferdig all repository kode og laget interface for repone.
Laget request og update DTO for kurs.

## Utfordringer
Brukte mye tid og fikk god KI hjelp for å lage logikken rundt registrering. Det var mange sjekker som måtte settes opp for å unngå "ulovlige" registreringer.

## Timer
Totalt rundt 9 timer brukt.

# Onsdag 24.11
Laget request DTO for brukere. 

## Timer
Ca. 1. time

# Fredag 27.11
Produserte response DTOer.
Videre laget jeg ferdig CourseService klasse med CRUD metoder og implementerte samme DataAnotations validering som request DTOene har. 
Fikk KI til å lage InvalidRequestException, RequestValidator klasse og endepunktfilter BadRequestOnInvalidRequest.cs.
Klassene bygger videre på et gammelt KI prosjekt jeg hadde liggende, men nå ble det forbedret slik at klient kan vise feilmelding på riktig plass.  

## Timer
Ca. 9. timer

# Lørdag 28.11
Laget RegistrationService og UserService ferdig.
En del jobbing med opprettelse av JWT token.

## Utfordring
Måtte bruke KI en del for oppsettet med JWT token da jeg inntill nylig ikke har jobbet med disse tokene. 

## Timer
Ca. 10 timer

# Tirsdag 01.12
Bygget ferdig minimal API endepunkter for kurs og registreringer. 

## Utfordring
Fikk kode fra KI for å konvertere ClaimsPrincipal user til vanlig brukerId.

## Timer
ca. 8,5 timer.

# Onsdag 02.12
Laget ferdig endepunkter for oppretting av bruker og login. 
Laget rate limiting for login med utgangspunkt i tidligere KI generet kode. Program.cs ble noe tung så fikk KI til å lage RateLimitingSetup klasse. Videre laget KI LoginRateLimitOptions klasse slik at man kan har forskjellig rate limit i ulike miljøer. Måtte ha en LoginEmailCaptureMiddleware for å hente ut emailen før rate limiteren kjører. Det ble en del runder med KI før man endelig ble fornøyd. 

Satte opp health checks endepunkter. Fikk god hjelp av KI.

Videre satte man opp swagger, sørget for at tidspunkter fra databasen merkes som UTC i JSON-svarene, la til response alternativer til klienten, la til JWT støtte i swagger og testet enkelte endepunkt. Fikk god hjelp av KI. 

## Utfordring
Hadde brukt Microsoft sin ferdige LoginRequest. Ble rådet av KI til å lage min egen siden da vil DataAnotations funke. I tillegg kunne det ha fremstått for klienten som at jeg støtter tofaktorinnlogging og jeg kan  bli sårbar om Microsoft endrer på denne LoginRequest klassen i en oppdatering. Synes KI hadde gode argumenter så opprettet heller min egen MyLoginRequest klasse.

Mye frem og tilbake rundt grenser for API kall. Fikk god hjelp av KI til å lage disse grensene som tar hensyn til flere tilfeller.

Health checks og Swagger var nytt for min del så måtte lene på KI. 
 
Har hentet ut Readme filer produsert av KI som viser RateLimiting, Swagger oppsett og Health check. Mye nytt for meg så trenger en del repetisjon. Dokumentene er for repetisjon for min del samt dokumentasjon av KI bruk. Se mappen KI dokumenter.


## Timer
ca. 10 timer. Må bruke en del tid på repetisjon av KI generert kode. Men har hvertfall fine dokumenter generert av KI for repetisjon og evt. videre bearbeidelse om man finner utbedringspotensiale. Tenker første utkast for health checks muligens har forbedringspotensiale etter hvert som min egen forståelse bygges opp for temaet.

# Torsdag 03.12
Laget tre unit tester for å sjekke at CourseService sin Delete metode returnerer riktig verdi for DeleteCourseStatus enumen. Endret verdier som det mocede repositoriet returnerte slik at forskjellige tilfeller ble triggget.

Fikk KI til å generere oppsett for at programflyt kan kjøres i egen testdatabase med Testcontainers. Denne klassen heter KursplassenApiFactory. Videre fikk man en integrasjonstest fra KI som tester flyten fra innlogging til henting av innlogget brukers påmeldinger. Fikk AI til å dokumenterte fremgangsm og litt AI bruk knyttet til testene i dokument med navn Tester.md. Se mappen KI dokumenter. 

Endret litt på logikken rundt når bruker og kurs blir opprettet. Satte det tilbake i tid istedenofor å bruke now variablen jeg hadde satt opp. Det ble mer logisk og enklrer for testene sin del.

Skrev fire tester som dekker alle utfallene av UpdateCourseStatus. 

Begynte å skrive en integrasjonstest som skulle registrere bruker og lage registrering. Slet med å hente ut Id fra et kurs til ruten så endte til slutt opp med en del KI hjelp og noen hjelpemetoder for å få det til.

## Utfordring
Tok litt tid å komme skikkelig igang. Men ting ble mer forståelig etterhvet. Har brukt moq i et prosjekt for litt over et halvårstid siden, men mye var glemt. 

## Timer
ca. 9,5 timer.