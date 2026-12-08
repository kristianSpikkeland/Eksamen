# Arkitektur valg
## Rene domeneklasser
Jeg valgte å holde domeneklassene relativt rene for valideringslogikk. På denne måten blir koden mer lettlest. <br>
Men det ligger "overskrifter" som `[Column(TypeName = "text")]` og `[MaxLength]` for at EF setter kolonnetypen med dem.

I tillegg mangler domeneklassene konstruktør som gir mer fleksibilitet, men samtidig må man være mer bevisst ved opprettelse av instanser. <br>
Testingen blir enklere når man kun trenger å fylle ut de egenskapene som betyr noe for testen.

## Repository lag
Videre valgte jeg å lage et eget repository lag. Hovedgrunnen er at det gjør servicen tynnere og lettere å teste. <br>
Fra repository laget hentes entiteter med hovedgrunn at oppdatering blir enklere.

Kunne valgt DTOer og vært mer selektiv, men det var en avveining jeg gjorde. <br>
Føler koden blir mer lettlest når man slipper å jobbe med DTOer i enda et lag.

## Validering
Jeg valgte å bruke DataAnnotations som en felles kilde for å validere RequestDtoer og Servicene. <br>
Oppsettet er relativt enkelt og jeg liker at man slipper å skrive dobbelt opp med validering.

## Logging
Satte opp Serilog for å få en søkbar logg. Grensen i appsettings.json er satt til 14 dagers lagring og maks 50 MB per fil, slik at loggene ikke lagres lenger enn nødvendig og et angrep med mange forespørsler ikke fyller disken.

## Spare API kall
Jeg har forsøkt å tenke på at clienten skal begrense antall API kall som trengs ved å returnere objekter ved endring og opprettelse. <br>
Det var en problemstilling jeg opplevde under det forrige prosjektet mitt som jeg har hatt i bakhodet.

## Enums istedenfor exception
Enum er brukt som returverdi i Service/Repository. Sammen med instansen som returneres det som en tupple. <br>
Kunne kastet flere exception, men de er dyre (ytelse) og man måtte gjerne laget en exception klasse per utfall.

## Rate Limiting
Opprinnelig plan var å sette Rate Limiting på login siden det er vanlig praksis for å unngå at en hacker kan kjøre veldig mange forsøk på innlogging i løpet av kort tid. <br>
Jeg tenker det er viktigere å beskytte pålogging enn antall registreringer. Først satte jeg grensen til 4 forsøk per minutt.

Videre var min opprinnelige plan å vurdere å sette rate limiting på registrering. <br>
Grunnen til det er siden jeg ikke ønsker at noen registrer masse brukere i løpet av kort tid som må slettes fra databasen og i kneler databasen.

Faktisk plan ble mer komplisert etter drøftinger med KI. Tenker disse kursene er noe som kanskje skal bli brukt i en skoleklasse. <br>
Om jeg har 30 elever som logger inn samtidig via skolens nettverk vil serveren få flere forespørsler enn grensen som opprinnelig var 4. <br>
Har forstått det slik at elever på et vanlig skolenett/bedriftsnett vil få samme IP-adresse som serveren kan lese, og ikke sin unike.

Er vi heldig klarer 4 å logge inn om ikke noen av disse bommer på innloggingsdetaljene sine. Men hva med de 26 andre? <br>
Da har man 2 alternativer. Enten kan man sette opp grensen for antall pålogginger, men da blir det enklere for hackere, eller hente brukerens epost og se på antall forsøk med denne eposten fra en ip adresse.

Fikk kode fra KI med den avanserte varianten som har forsøk med epost samt antall registreringer fra en ip adresse. <br>
Det var i tillegg lagt inn en romslig grense med høyt antall innlogginger for å stoppe en hacker som rullerer med ulike eposter fra en Ip adresse. <br>
Finnes sikkert måter for hackere å hurtig rullere Ip adresse, men tenker allikevel det er en viktig sikring.

Fikk tips av KI om at man kan endre nøkkelen i innloggingspolicyen i RateLimitingSetup til å kun ta email i innloggingspolicyen og ikke Ip adresse. <br>
Dette vil beskytte om vi setter opp at bruker kun får et visst antall forsøk innenfor en tidsramme per epost. <br>
Dermed kan vi beskytte oss mot hackere som har mange Ip adresser som rulleres, da eposten uansett har et tak per forsøk innenfor en viss tid.

Ulempen som KI nevnte for meg var at da kan en bruker bli utestengt om en hacker forsøker deres epost adresse opp til grensen. Da kan en bruker bli utestengt over lengre tid. <br>
Tenker det er en betydelig sårbarhet om en hacker vil ødelegge renommeet til applikasjonene ved å holde flere brukere ute. <br>
Men det krever at hackeren har epostene til brukerene våre. Men vi bør anta at hackerene har disse. <br>
Men vi har et ansvar som app utviklere å ikke logge disse eller røpe dem ved databaselekkasjer eller på annet vis.

Fikk tips fra KI om at man evt. for produksjonskode kunne legge til antall feilede forsøk og låst til-tidspunkt kolonner i databasen. <br>
Ikke aktuelt da det bryter med datamodellen til oppgaven.

Ble først rådet av KI til å droppe det og kjøre den enkle varianten jeg først tenkte. <br>
Jeg landet på motsatt konklusjon da koden ikke var for gal å sette seg inn i og resonnere rundt. <br>
Videre tenker jeg at det er viktig å tenke produksjonskode da man ikke alltid vil kunne tenke pedagogisk og lettlest kode når man evt. får seg en jobb som utvikler.

Rådførte meg med KI om hvordan man kunne tette mest mulig hull for hackere da man ikke var helt fornøyd da hvert forslag fra KI ikke klarte å fjerne alle sårbarhetene. <br>
Fikk foreslått en kjede som setter sammen flere tilfeller til en sjekk. Da får man fjernet flere sårbarheter. <br>
Men konklusjonen ble at rate limiting dessverre ikke løser alt, da må vi ha en metode for å verifisere at den som prøver å logge inn faktisk er brukeren. <br>
Fikk hentet ut en Readme fil generert av KI som ligger vedlagt oppgaven i KI dokumenter mappen med navn: RateLimiting.md

Tenker man må se an antall brukere, forventet vekst og slikt før man setter grenser. Men lander på følgende grenser:

### Globale grense (Sjekkes for alle forespørsler, men gjelder bare innlogging)
* Innlogging med nøkkel IP har 50 forsøk per minutt. Hvorfor: Høyt nok til at en skoleklasse kan logge inn. Lavt nok til at hackere kan teste et sterkt begrenset antall passord/epost kombinasjoner.

Jeg misforsto: Trodde dette kunne ha sammenheng med DDoS angrep men fikk avklart med KI at dette hovedsakelig styres på nettverksnivå med f.eks Cloudflare før forespørslene når API-et.

Faktisk ulempe (presisert fra KI): Om det ikke er andre pålogginger kan en bruker logge på 50 ganger fra en og samme IP. <br>
Det er et betydelig antall forsøk, men vi har andre grenser som reduserer dette ned.

* Innlogging med nøkkel e-post har 20 forsøk per 10 minutter. Forhindrer at angripere kan kjøre veldig mange forsøk på innlogging mot en bruker. <br>
Ulempen er at om brukeren prøver å logge inn så kan hackere ha oversvømmet kontoen med høyere antall forespørsler enn grensen og bruker kommer derfor ikke inn.

* Innlogging med nøkkel IP + e-post har 5 per minutt. Beskytter gjetting fra en IP mot en konto. Litt smalt tilfelle men er allikevel dekket.

### Policy (Settes på utvalg)
* Registrering med nøkkel IP 50 per minutt. Begrenser antall kontoer som kan lages per IP, men IP kan rulleres. Tenker backup av database og mulighet for å rullere tilbake er viktig.

## Validering innerst i database
Nærmest databasen ligger modelbuilder sjekken. Et eksempel er om bruker registrer seg flere ganger veldig hurtig. <br>
Da kan valideringen slippe gjennom servicen og inn til databasen. Har ikke reflektert noe over dette tidligere når jeg har jobbet med Dapper.

Under er et eksempel fra metoden OnModelCreating i KursplassenDbContext.cs:
```csharp
// Unik e-post håndheves av databasen
e.HasIndex(u => u.Email).IsUnique();
```

## Hemmeligheter
Jwt nøkkel er plassert i appsettings.Local.json filen og er ikke pushet til git. <br>
docker-compose.yml er pushet til Github. Det var en vurdering jeg mente var ok med tanke på at den ikke inneholder noen hemmeligheter som jeg bruker. <br>
Jeg kunne med fordel opprettet en .env fil med miljøvariablene for å være mer ryddig på det. Tenker jeg gjør det til neste prosjekt. 
