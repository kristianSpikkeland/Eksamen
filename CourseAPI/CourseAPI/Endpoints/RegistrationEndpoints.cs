
using CourseAPI.DTOs.Responses;
using CourseAPI.Security;
using CourseAPI.Services;
using CourseAPI.Services.Validation;
using System.Security.Claims;

namespace CourseAPI.Endpoints
{
    public static class RegistrationEndpoints
    {
        public static IEndpointRouteBuilder MapRegistrationEndpoints(this IEndpointRouteBuilder app)
        {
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

            // Returnerer app, så flere kall kan kombineres. Mer lettlest kode i program.cs
            return app;
        }

        private static async Task<IResult> GetMine(ClaimsPrincipal user, RegistrationService regService)
        {
            var registrations = await regService.GetRegistrationsWithCourseByUserAsync(user.GetUserId());

            // Returnerer 200 Ok med registreringene 
            return Results.Ok(registrations);
        }

        private static async Task<IResult> Create(ClaimsPrincipal user, RegistrationService regService, Guid courseId)
        {
            var result = await regService.CreateRegistrationAsync(user.GetUserId(), courseId);
            var regStatus = result.Result;
            var reg = result.RegistrationDTO;

            switch (regStatus)
            {
                // Returnerer 404 Not Found om kurs ikke finnes
                case RegistrationResult.NoCourse:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status404NotFound,
                            title: "Kurset ikke funnet",
                            detail: "Kurset som skulle være en del av registreringen ble ikke funnet");
                            
                    }

                // Returnerer 409 Conflict om bruker allerede har registrert seg på kurset
                case RegistrationResult.AlreadyRegistered:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Bruker allerede registrert på kurs",
                            detail: "Det er ikke tillatt med flere registreringer til samme kurs");
                    }

                // Returnerer 409 Conflict om kurset allerede har startet
                case RegistrationResult.AlreadyStarted:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Kurs allerede startet",
                            detail: "Registrering til kurs som allerede har startet er ikke tillatt");
                    }

                // Returnerer 409 Conflict om kurset er fullbooket
                case RegistrationResult.FullyBooked:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Kurs fullbooket",
                            detail: "Beklager kurset er fullbooket og det tas ikke imot flere registreringer");
                    }

                // Returnerer 404 NotFound om kurset ikke er publisert
                case RegistrationResult.NotPublished:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status404NotFound,
                            title: "Kurs ikke funnet");
                    }

                // Returnerer 201 med den nye påmeldingen. Location peker på påmeldingens adresse.
                case RegistrationResult.Success:
                    {
                        return Results.Created($"/api/registrations/{reg!.Id}", reg);
                    }


                default: throw new InvalidOperationException("Ukjent feil");
            }

        }

        private static async Task<IResult> Delete(ClaimsPrincipal user, RegistrationService regService, Guid regId)
        {
            var cancelRegStatus = await regService.CancelRegistrationAsync(regId, user.GetUserId());

            switch (cancelRegStatus)
            {
                // Returnerer 404 Not Found om registrering ikke finnes
                case CancelRegistrationStatus.NoRegistration:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status404NotFound,
                            title: "Registrering ikke funnet",
                            detail: "Registrering som ønskes kansellert ble ikke funnet");

                    }

                // Returnerer 409 Conflict om bruker allerede har kansellert registreringen 
                case CancelRegistrationStatus.AlreadyCancelled:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Registrering allerede kansellert",
                            detail: "Registreringen din var allerede kansellert");
                    }


                // Returnerer 403 Forbidden om bruker forsøker å kansellere annen brukers registrering
                case CancelRegistrationStatus.NotOwner:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status403Forbidden,
                            title: "Kan ikke kansellere annen brukers registrering",
                            detail: "En annen bruker har opprettet denne registreringen");
                    }



                // Returnerer 204 NoContent om kanselleringen går bra
                case CancelRegistrationStatus.Success:
                    {
                        return Results.NoContent();
                    }


                default: throw new InvalidOperationException("Ukjent feil");

            }
        }

    }
}
