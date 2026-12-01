using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CourseAPI.Security
{
    public static class ClaimsPrincipalExtensions
    {
        // Henter brukerens id fra "sub"-claimen i JWT-en.
        // Brukes på endepunkter som krever innlogging, der claimen alltid finnes.
        public static Guid GetUserId(this ClaimsPrincipal user) =>
            Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

        // For åpne endepunkter: gir null når ingen er logget inn
        public static Guid? GetUserIdOrNull(this ClaimsPrincipal user) =>
            Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;
    }
}