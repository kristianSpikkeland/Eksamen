using System.Security.Claims;                 // Claim, ClaimTypes
using System.Text;                            // Encoding (gjør nøkkelen om til bytes)
using Microsoft.IdentityModel.Tokens;         // SymmetricSecurityKey, SigningCredentials, SecurityAlgorithms, SecurityTokenDescriptor
using Microsoft.IdentityModel.JsonWebTokens;  // JsonWebTokenHandler, JwtRegisteredClaimNames
using CourseAPI.Entities;                     // User
using CourseAPI.DTOs.Responses;
using Microsoft.Extensions.Options;


namespace CourseAPI.Security
{
    public class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
    {
        private readonly JwtOptions _jwt = options.Value;

        // Lager en signert JWT for en bruker som allerede har logget inn med riktig passord.
        // Tokenet sendes til klienten, som legger det ved i headeren "Authorization: Bearer <token>" i senere forespørsler.
        public TokenDTO CreateToken(User user)
        {
            // Claims er påstander om brukeren som legges inn i tokenet.
            // Tokenet er bare signert, ikke kryptert, så alle kan lese innholdet. Derfor aldri passord eller andre hemmeligheter her.
            var claims = new List<Claim>
    {
        // "sub" (subject): hvem tokenet gjelder. Leses senere ut som brukerens id i endepunktene.
        new (JwtRegisteredClaimNames.Sub, user.Id.ToString()),

        // E-posten til brukeren
        new (JwtRegisteredClaimNames.Email, user.Email),

        // Rollen brukes av RequireAuthorization til å skille Participant og Instructor
        new("role", user.Role.ToString()),

        // "jti" (JWT id): en unik id for akkurat dette tokenet
        new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
    };

            // Den hemmelige nøkkelen fra konfigurasjonen gjøres om til bytes.
            // Den samme nøkkelen brukes av AddJwtBearer til å sjekke at tokenet ikke er endret.
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_jwt.Key));

            // Signeringen: tokenet signeres med nøkkelen og algoritmen HMAC-SHA256.
            // Endrer noen innholdet i tokenet, stemmer ikke signaturen lenger, og tokenet avvises.
            var creds = new SigningCredentials(
                key, SecurityAlgorithms.HmacSha256);

            // Tiden hentes fra TimeProvider, slik at den kan styres i tester
            var now = timeProvider.GetUtcNow().UtcDateTime;

            // Kort levetid begrenser skaden hvis et token kommer på avveie
            var expires = now.AddMinutes(_jwt.ExpiresMinutes);

            // Beskriver hva tokenet skal inneholde. Handleren under lager og signerer det.
            var descriptor = new SecurityTokenDescriptor
            {
                // Brukeropplysningene fra listen over
                Subject = new ClaimsIdentity(claims),

                // Hvem som har laget tokenet, og hvem det er ment for.
                // AddJwtBearer sjekker at begge stemmer, slik at tokens fra andre systemer avvises.
                Issuer = _jwt.Issuer,
                Audience = _jwt.Audience,

                // Når tokenet ble laget, når det tidligst gjelder, og når det utløper
                IssuedAt = now,
                NotBefore = now,
                Expires = expires,

                // Nøkkelen og algoritmen fra over
                SigningCredentials = creds
            };

            // Lager selve tokenet som en tekststreng på formen header.payload.signatur
            var tokenString = new JsonWebTokenHandler().CreateToken(descriptor);

            // Returnerer både tokenet og utløpstiden, så klienten vet når den må logge inn på nytt
            return new TokenDTO(tokenString, expires);
        }

    }
}
