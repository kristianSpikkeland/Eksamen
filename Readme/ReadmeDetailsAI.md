# Kode 100% generert av KI, men ofte med innspill og bearbeidelse fra meg
## Readme
Alle readme filer i KI dokumenter mappen. Koden i readme filene er også generert av KI.

## Data
KursplassenDbContext.cs. Senere fikk jeg KI kode og utvidet med ConfigureConventions metode. <br>
EF Core var nytt for meg så fikk laget EF_Core_Sporringer.md (vedleggsmappen) som en hjelp på vei.

## Repo
Metoden `GetWithActiveCountAsync(Guid courseId)`.

## Service
InvalidRequestException, RequestValidator.cs og BadRequestOnInvalidRequest.cs er kode som KI har bearbeidet med utgangspunkt i tidligere KI generert kode. <br>
Problemet i den tidligere koden var at feilmeldinger ikke var koblet til felt. Det gjorde at klienten ikke ville kunne vise feilmeldingen på riktig plass.

## Security
* Bearbeidet koden JwtTokenService.cs med KI. Tok utgangspunkt i kode vist av Ali under samling. Fikk KI til å lage kommentarer for meg da det var en del nytt for meg og man vil forstå koden.
* Fikk klassen ClaimsPrincipalExtensions for å hente brukerId fra ClaimsPrincipal user.
* RateLimitingSetup fikk jeg fra KI, men kom med innspill.
* LoginEmailCaptureMiddleware ble generert av KI.
* BearerSecuritySchemeTransformer ble generert av KI.
* JwtOptions.cs

## Endpoints
Produces-kallene som dokumenterer statuskodene i OpenAPI-beskrivelsen.

## Converters
UtcDateTimeConverter

## Program.cs
* Fikk kode for oppsett av jwt token og policies. En del hjelp med kommentarer.
* Rate Limiting ble hentet fra et tidligere prosjekt KI har generert for meg, men måtte tilpasses eksamensoppgaven. Fikk KI til å hente ut kodelogikk fra Program.cs til en egen klasse for ryddigere oppsett.
* RateLimitingSetup
* RateLimitPolicyOptions (ligger inne i RateLimitingSetup)
* MapHealthChecks kall fikk jeg fra KI.
* AddOpenApi med transformeren
* Logging oppsett med serilog

## Logging
LoggingSetup

## Tester
* KursplassenApiFactory.cs
* RegistrationEndpointsTests.cs

## Git
.gitignore
