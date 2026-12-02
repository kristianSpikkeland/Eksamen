using System.Text.Json;
using CourseAPI.DTOs.Requests;

namespace CourseAPI.Security
{
    // Rate limiteren avgjør før endepunktet kjøres, og kan ikke selv vente på at body-en leses.
    // Denne middlewaren leser derfor e-posten fra innloggingsforespørselen først,
    // og legger den i HttpContext.Items, der rate limiteren kan hente den.
    public sealed class LoginEmailCaptureMiddleware(RequestDelegate next)
    {
        // Nøkkelen e-posten lagres under i HttpContext.Items
        public const string EmailItemKey = "LoginEmail";

        public async Task InvokeAsync(HttpContext context)
        {
            // Gjelder bare innloggingsendepunktet. Alle andre forespørsler går rett videre.
            if (RateLimitingSetup.IsLoginEndpoint(context))
            {
                // Body-en kan normalt bare leses én gang. Buffering gjør at endepunktet kan lese den igjen etterpå.
                context.Request.EnableBuffering();
                try
                {
                    // JsonSerializerDefaults.Web gjør at "email" i JSON matcher propertyen Email
                    var request = await JsonSerializer.DeserializeAsync<MyLoginRequest>(
                        context.Request.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web), context.RequestAborted);

                    // Samme normalisering som i UserService, så " Ola@X.no" og "ola@x.no" får samme teller
                    var email = request?.Email?.Trim().ToLowerInvariant();
                    if (!string.IsNullOrEmpty(email))
                    {
                        context.Items[EmailItemKey] = email;
                    }
                }
                catch (JsonException)
                {
                    // Ugyldig JSON: ingen e-post å hente. Endepunktet svarer med 400 senere.
                }
                finally
                {
                    // Spoler tilbake til starten, så endepunktet leser hele body-en
                    context.Request.Body.Position = 0;
                }
            }

            await next(context);
        }
    }
}
