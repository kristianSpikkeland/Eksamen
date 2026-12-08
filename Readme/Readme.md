# KursAPI
## Prosjektoversikt
* Hva: opprettelse av REST API der instruktører oppretter kurs og deltakere kan melde seg på.

## Github
Lenke til GitHub: [GitHub](https://github.com/kristianSpikkeland/Eksamen)

## Videopresentasjon
* Videolenke: [Videopresentasjon](https://fagskoleniagder.cloud.panopto.eu/Panopto/Pages/Viewer.aspx?id=316fe1fe-46ac-4f46-bbba-b51a008022bc&start=0)

### Funksjoner
* Innlogging med JWT.
* Kurs med forskjellige statuser er med på å styre brukertilganger.
* Tilgangskontroll på utvalgte endepunkter etter hvilken bruker som er innlogget.
* Kapasitetskontroll for påmeldinger. Ikke mulig å endre et kurs slik at kapasiteten er mindre enn antall påmeldte.
* Rate limiting på innlogging og registrering for å stanse angripere.
* Logging av utvalgte caser i Service lag for enklere brukerstøtte i produksjon samt enklere debugging i utvikling.

### Teknologier
* ASP.NET Core 10 Minimal API
* EF Core 9 med Pomelo og MySQL
* Docker
* xUnit med Moq og Testcontainers
* Logging med Serilog

### Arkitektur

#### API-et (CourseAPI)

<details>
<summary>Vis filene: CourseAPI (prosjektmappen)</summary>

```text
appsettings.json
appsettings.Development.json
appsettings.Local.json
CourseAPI.http
docker-compose.yml
Program.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Data</summary>

```text
Data/
├── Repos/
│   ├── Interfaces/
│   │   ├── ICourseRepo.cs
│   │   ├── IRegistrationRepo.cs
│   │   └── IUserRepo.cs
│   ├── CourseRepo.cs
│   ├── RegistrationRepo.cs
│   └── UserRepo.cs
├── KursplassenDbContext.cs
├── SeedData.cs
└── UtcDateTimeConverter.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/DTOs</summary>

```text
DTOs/
├── Requests/
│   ├── CreateCourseRequest.cs
│   ├── CreateUserRequest.cs
│   ├── MyLoginRequest.cs
│   └── UpdateCourseRequest.cs
└── Responses/
    ├── CourseDetailDTO.cs
    ├── CourseSimpleDTO.cs
    ├── RegistrationDTO.cs
    ├── TokenDTO.cs
    └── UserDTO.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Endpoints</summary>

```text
Endpoints/
├── Filters/
│   └── BadRequestOnInvalidRequest.cs
├── AuthEndpoints.cs
├── CourseEndpoints.cs
└── RegistrationEndpoints.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Entities</summary>

```text
Entities/
├── Course.cs
├── Registration.cs
└── User.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Logging</summary>

```text
Logging/
└── LoggingSetup.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Migrations</summary>

```text
Migrations/
├── 20261121074032_InitialCreate.cs
├── 20261121074032_InitialCreate.Designer.cs
└── KursplassenDbContextModelSnapshot.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Security</summary>

```text
Security/
├── BearerSecuritySchemeTransformer.cs
├── ClaimsPrincipalExtensions.cs
├── JwtOptions.cs
├── JwtTokenService.cs
├── LoginEmailCaptureMiddleware.cs
└── RateLimitingSetup.cs
```

</details>

<details>
<summary>Vis filene: CourseAPI/Services</summary>

```text
Services/
├── Validation/
│   ├── Enum.cs
│   ├── InvalidRequestException.cs
│   └── RequestValidator.cs
├── CourseService.cs
├── RegistrationService.cs
└── UserService.cs
```

</details>

#### Testene (APITests)

<details>
<summary>Vis filene: APITests</summary>

```text
APITests/
├── Integration/
│   ├── KursplassenApiFactory.cs
│   └── RegistrationEndpointsTests.cs
├── CourseServiceDeleteEnumTests.cs
└── CourseServiceUpdateEnumTests.cs
```

</details>

## Forutsetninger
Docker må være installert da prosjektet er bygget rundt en MySql database i Docker.

## Instruksjoner
### Berikelse av data
I løsningen er det satt opp automatisk berikelse av eksempeldataene som oppgaveteksten gir. <br>
Det trengs ingen ekstra oppsett da alt er satt opp automatisk i Program.cs.

### Eksempelbrukere 
* Passordet for alle testbrukere er: Eksamen123!
* Eksempel på en instruktør: ida@example.com
* Eksempel på en deltaker: nora@example.com

Bruk gjerne disse brukerne for å logge inn og teste API-et.

### Starte Docker fra løsningsmappen
```bash
docker compose -f CourseAPI/docker-compose.yml up -d
```

### Byttet ut volum og data
Ofte ønsker man å resette dataene til applikasjonen. <br>
Man får tilbake utgangspunktet (seed dataen) når Docker startes på nytt og APIet startes igjen.

Kommando for å fjerne data man har lagt til:
```bash
docker compose -f CourseAPI/docker-compose.yml down -v
```

Docker må startes igjen etter at volumet er fjernet:
```bash
docker compose -f CourseAPI/docker-compose.yml up -d
```

### Docker konfigurasjon
Ingen oppsett trengs da verdier ligger hardkodet i docker-compose.yml. Denne filen inneholder ingen av mine hemmeligheter. <br>
127.0.0.1 gjør at porten bare er tilgjengelig fra din egen maskin.

Obs! Det er veldig viktig at disse verdiene blir endret i produksjon. <br>
Anser i ettertid at beste praksis er å legge hemmelighetene i en .env fil som ignoreres i .gitignore fil.

### Migrasjoner
Migrasjoner er kjørt og ligger i .git fil så sensor trenger ikke å kjøre noen migrasjoner.

### JWT token nøkkel
Nøkkel for opprettelse av JWT token er plassert i appsettings.Local.json filen. <br>
.gitignore sørger for at nøkkelen aldri havner i git historikken. Det er viktig at nøkkelen ikke lekker.

### Starte API
Start fra UI i kodeeditor eller kjør fra løsningsmappen:
```bash
dotnet run --project CourseAPI --launch-profile https
```

### Swagger
Swagger er registrer på: [https://localhost:7195/swagger](https://localhost:7195/swagger)

### Testkommando
Docker må kjøre for integrasjonstestene siden Testcontainers starter sin egen MySQL-container. <br>
Fra løsningsmappen kjør:
```bash
dotnet test
```


### Valg av code-first oppsett database
Valgte code-first oppsett av database siden det var et nytt prosjekt og en database-first tilnærming føles mer egnet for eldre prosjekter som ikke er satt opp med EF-Core.

Men det kan være ulike preferanser. Når jeg har brukt dapper tidligere har man alltid satt opp databasen først. <br>
Men det er noe mer risiko for at kode og database ikke er helt synkronisert. <br>
Videre får man migrasjonshistorikken dokumentert uten ekstra oppsett.

Code-first var den metoden som ble vist av Ali under undervisningstime. Syntes det virket logisk, men oppsettet for fremmednøkler var litt nytt for min del.


## Kort refleksjon KI bruk
### Hvordan KI ble brukt
* Brukte Claude i nettleseren. Har brukt Claude code for enkelte hobby prosjekt, men føler at man offloader for mye og at læringsprosessen blir begrenset.
* Kjørte en chat for hele eksamensperioden. Vet at det anbefales å starte nye chatter for å begrense konteksten for bedre resultat.
* Føler modellene har blitt bedre og at det var et større problem før. Tanken var å forenkle KI dokumentasjonen ved å ha alt på en plass.
* Se på eldre kode fra gamle arbeidskrav/prosjekter der man har brukt KI til å generere kode. Fint å ha et mønster i bakhånd når man forsøker selv.
* Fikk AI til å lage oversikten over mappene og filene i prosjektet til Readme. Synes det ble ganske ryddig, men det krevde en iterasjon med utgangspunkt i en skill jeg har for Readme filer.

### Hva KI bidro med
* Produsering av Readme filer se senere overskrift KI-dokumenter
* Drøftinger og anbefaling i starten rundt valg av prosjektmal.
* En del drøftinger rundt EF Core om man kunne vurdere å droppe repository lag. Fikk gode innspill og argumenter.
* Fikk tips av KI om å returnere tupple med Status og instansen for forskjellige scenarior i service klassene. Det tipset ble gull verdt da APIene og deler av testene kunne skrives veldig ryddig og logisk.
* Kvalitetssjekking av egenskrevet kode. Dagens KI modeller er gode på kontrollering og det å ikke kontrollere koden er dårlig praksis.
* Svare spørsmål knyttet til oppgavetekst.
* Noen enkle oppgaver som eks. å omskrive til camelCase i dummy klasse. Hadde skrevet PascalCase som er dårlig praksis for variabler.
* Generering av kodeforslag. Føler ofte at man finner ut av de beste løsningene når man er litt kritisk og kjører flere iterasjoner med KI forslag.
* Fått en del kode kommentarer fra KI. Det gjelder spesielt for kode som jeg ikke er så kjent med fra før. Repetisjon går enklere om man har gode kodeforklaringer.
* Drøfting rundt beste praksis knyttet til arkitektur og kode.
* Oversetting fra norsk til engelsk.
* En del git kommentarer. Men forsøker som regel først og tar en kvalitetskontroll med KI.
* Estimater på hvor mange prosent som er igjen av oppgaven.
* Forklaring av ulike tema og tetting av kunnskapshull.
* Fikk KI til å legge til breaklines og noen avsnitt der det var glemt i Readme filer. Fiksing av grove skrivefeil i Readme filer ble også gjort av KI.
* Fjernet epost fra tokenet da vi så at var inkludert. Sjekket på jwt.io siden. KI gjorde meg oppmerksom på det. 
* Tips om at oppdeling i flere filer om loggen når en hvis størrelse.
* Hjelp i sluttfasen med å sjekke at alt var med og tenkt på samt kodesjekk.


### Hvordan KI påvirket den endelige løsningen
KI har påvirket den endelige løsningen mye. Jeg ville ikke hatt forutsetning for å skrive verken så mye eller så god kode uten KI. <br>
Det har blitt hentet ut dokumenter som viser kode som er i all hovedsak 100% generert av KI. <br>
Formålet med dokumentene har vært å dokumentere kode som KI har skrevet til meg, og for at jeg har dokumenter som har blitt brukt for repetisjon.

Oversikt:

#### KI-dokumenter

- [EF Core-spørringer](<../KI dokumenter/EF_Core_Sporringer.md>)
- [Health checks](<../KI dokumenter/HealthChecks.md>)
- [Logging med Serilog](<../KI dokumenter/Logging.md>)
- [Rate limiting](<../KI dokumenter/RateLimiting.md>)
- [Swagger, JWT i Swagger og UTC-tider](<../KI dokumenter/Swagger_JWT_og_UTC.md>)
- [Tester](<../KI dokumenter/Tester.md>)

### Hva du selv har vurdert, endret eller videreutviklet
Prøver alltid å ha en kritisk sans rundt om jeg mener koden er god og om jeg mener noe kan gjøres bedre uten å overkomplisere prosjektet uten å gi tilsvarende verdi. <br>
Tenker den balansegangen der er noe av det viktigste en utvikler må beherske.

Noen trender man har sett i prosjektet:
* KI baker mye kode inn i Program.cs. Jeg utfordrer KI og ber om hjelpeklasser for å gjøre Program.cs tynnere og mer lettlest.
* På temaer som er relativt nye for meg så ber jeg om kode. Ved første øyekast ser det ofte bra ut, men graver man dypere finner man ofte ting som kan endres og forbedres.
* Ofte ber man om kvalitetskontroll av egen kode. KI ser over og finner feil. Men en del av feilene er av bagatellmessig karakter.

Noen konkrete eksempler der jeg har utfordret KI:
* KI ville at jeg skulle dele root passord i koden min for MySql. Valgte å ikke gjøre dette og heller sette opp en bruker med passord.
* KI gav meg lang og komplisert kode mtp. passord og hashing. Valgte å utfordre KI og gikk for `PasswordHasher<T>` som jeg har brukt i tidligere prosjekt. Ali har vist en annen hasher bcrypt som visstnok skal være enda vanskeligere å knekke.
* Claude ville i utgangspunktet ha Seed og SeedAsync metoder og kjøre migrasjon i Program.cs. Følte det ble en del duplisert logikk i Seed klassen og Program.cs. I tillegg måtte sensor kjøre migrasjon manuelt.
* Etter å ha utfordret Claude på dette fikk jeg kode som unngikk denne kompleksiteten og kjører ved oppstart. I tillegg tas det hensyn til at vi ikke skal berike produksjonsdatabasen kun utviklingsmiljøet. Koden er mer lik på kode man er vant med fra tidligere.
* KI mente på et tidspunkt at det kunne være en god ide å droppe repository laget siden jeg likte å ha koden "så enkel". Sa blankt nei.
* Innlogging med nøkkel IP + epost ble forseslått som policy, men jeg syntes koden ble enklere å forstå om det ble bakt inn i den globale grensen (GlobalLimiter) slik som den andre rate limitingen for innlogging. 
* Fikk forklart av KI at et endepunkt bare kan ha en policy mens GlobalLimiter kan ha så mange ledd som trengs. Se Security/RateLimitingSetup klassen for KI bearbeidet kode.  
* Massevis av småting underveis som alene ikke er verdt å dokumentere.

### Feil, begrensninger, utfordringer
Jeg har oppdaget mange feil i egen kode som KI har fanget opp. <br>
Anser muligens denne tabben som den største:

* Fikk laget endepunkter som lar hvem som helst sende eierens id og endre kurset. Det er siden jeg satte brukerId som parameter direkte.

Eksempel på dårlig og farlig kode:
```csharp
private static async Task<IResult> Update(Guid currentUserId)
```


#### Løsning
Løsningen jeg fikk fra KI var å ta ClaimsPrincipal user istedenfor som parameter.

```csharp
private static async Task<IResult> Update(ClaimsPrincipal user);
```

Opplever det som utfordrende når jeg skal sjekke om jeg har forstått noe. En del ganger svarer KI nesten og kommer med en lang forklaring. <br>
Så begynner man å gå i dybden på forklaringen og finner gjerne ut at man hadde rett hele tiden. <br>
Men det største problemet er de gangene man gir opp i å komme til bunns i den lange forklaringen for da får man ikke bekreftelsen på om det var riktig. <br>


## Andre vedlegg
### ReadmeLogByDay
Har valgt å lage en daglig logg med hva man har gjort og hvor mange timer man har brukt. <br>
Grunnen til at den er tatt med er siden man ønsker å dokumentere hvordan man har jobbet og at man har lagt ned tid og innsats i besvarelsen.

Lenke: [Logg per dag](ReadmeLogByDay.md)


### ReadmeDesginChoices.md
Tenker det å kunne dokumentere hvorfor man har tatt de valgene man har tatt er viktig. Programvareutvikling handler mye om å ta valg etter hva som passer prosjektet best. <br>
Ble forholdsvis mye om rate limiting, men ble litt oppslukt av det den dagen og tenker det er en viktig del av APIer.

Lenke: [Design valg](ReadmeDesginChoices.md)


### ReadmePriorKnowledge.md
Et enkelt dokument som burde vært utvidet. <br>
Kunne fjernet det, men følte det var fint å dokumentere at oppgaven inneholdt noen elementer man ikke har brukt i prosjekt tidligere.

Lenke: [Noen første tanker](ReadmePriorKnowledge.md)

### ReadmeDetailsAI
Har gjennom prosjektperioden notert klasser der jeg har fått AI til å generere kode mens man selv gjerne bare har kommet med innspill og ikke generert selve koden. <br>
Tenker det er en fin dokumentasjon.

Lenke: [KI generert](ReadmeDetailsAI.md)


### Hva som ikke ble med
Hadde tenkt at det var en god ide å oppsummere egen KI bruk ved å ta hele chatten samt noen egenskrevne dokumenter med kontekst og be KI om å lage en mer detaljert beskrivelse av KI bruk. <br>
Det funket på et vis, men synes egentlig ikke det gav noe særlig verdi. Følte det jeg fikk gav mer hodepine enn verdi :)

## Databaseopsett
![Databaseoppsett](../Bilder/Databaseoppsett.png)