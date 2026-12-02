using CourseAPI.DTOs.Requests;
using CourseAPI.DTOs.Responses;
using CourseAPI.Endpoints.Filters;
using CourseAPI.Security;
using CourseAPI.Services;
using CourseAPI.Services.Validation;
using System.Security.Claims;


namespace CourseAPI.Endpoints
{
    public static class CourseEndpoints
    {
        public static IEndpointRouteBuilder MapCourseEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/courses");

            group.MapGet("", GetAll)
                .Produces<IReadOnlyList<CourseSimpleDTO>>(StatusCodes.Status200OK);

            group.MapGet("{courseId:guid}", GetById)
                .Produces<CourseDetailDTO>(StatusCodes.Status200OK)
                .ProducesProblem(StatusCodes.Status404NotFound);

            group.MapPost("", Create)
                // Policyer satt i program.cs, kun instruktører kan opprette kurs
                .RequireAuthorization("Instructor")
                .AddEndpointFilter<BadRequestOnInvalidRequest>()
                .Produces<CourseSimpleDTO>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden);

            group.MapPut("{courseId:guid}", Update)
                // Policyer satt i program.cs, kun instruktører kan endre kurs
                .RequireAuthorization("Instructor")
                .AddEndpointFilter<BadRequestOnInvalidRequest>()
                .Produces<CourseSimpleDTO>(StatusCodes.Status200OK)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict);

            group.MapDelete("{courseId:guid}", Delete)
                // Policyer satt i program.cs, kun instruktører kan slette kurs
                .RequireAuthorization("Instructor")
                .Produces(StatusCodes.Status204NoContent)
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict);

            // Returnerer app, så flere kall kan kombineres. Mer lettlest kode i program.cs
            return app;

        }

        private static async Task<IResult> GetAll(CourseService courseService)
        {
            var courses = await courseService.GetPublishedAndFutureCoursesAsync();
            return Results.Ok(courses);
        }


        private static async Task<IResult> GetById(Guid courseId, ClaimsPrincipal user, CourseService courseService)
        {
            var course = await courseService.GetCourseDetailsAsync(courseId, user.GetUserIdOrNull());
            return course is null ? Results.NotFound() : Results.Ok(course);
        }


        // Returnerer 201 med det nye kurset eller 400 ved ugyldige data ved hjelp av BadRequestOnInvalidRequest
        private static async Task<IResult> Create(CreateCourseRequest request, ClaimsPrincipal user, CourseService courseService)
        {
            var course = await courseService.CreateCourseAsync(request, user.GetUserId());
            return Results.Created($"/api/courses/{course.Id}", course);
        }

        private static async Task<IResult> Update(Guid courseId, ClaimsPrincipal user, UpdateCourseRequest request, CourseService courseService)
        {
            var result = await courseService.UpdateCourseAsync(request, user.GetUserId(), courseId);
            var updatedCourseDto = result.CourseDto;
            var updateStatus = result.Status;

            switch (updateStatus)
            {
                // Returnerer 404 Not Found om kurs ikke finnes
                case UpdateCourseStatus.CourseNotFound:
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Kurset du vil oppdatere ble ikke funnet");
                }

                // Returnerer 403 Forbidden om bruker ikke er eier av kurs
                case UpdateCourseStatus.NotOwner:
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status403Forbidden,
                        title: "Du er ikke eier av kurset");
                }

                // Returnerer 409 Conflict om bruker forsøker å ta ned kapasiteten mer enn antall påmeldte
                case UpdateCourseStatus.CanNotChangeCapacity:
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Kapasiteten kan ikke reduseres",
                        detail: "Kurset har flere aktive påmeldinger enn den nye kapasiteten.");
                }

                // Returnerer 200 Ok med oppdatert Dto om oppdateringen går bra
                case UpdateCourseStatus.Success:
                {
                    return Results.Ok(updatedCourseDto);
                }

                default: throw new InvalidOperationException("Ukjent feil");
            }
        }

        private static async Task<IResult> Delete(Guid courseId, ClaimsPrincipal user, CourseService courseService)
        {
            var deleteStatus = await courseService.DeleteCourseWithoutActiveRegistrationsAsync(courseId, user.GetUserId());

            switch (deleteStatus)
            {
                // Returnerer 404 Not Found om kurs ikke finnes
                case DeleteCourseStatus.CourseNotFound:
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Kurset du vil slette ble ikke funnet");
                }

                // Returnerer 403 Forbidden om bruker ikke er eier av kurs
                case DeleteCourseStatus.NotOwner:
                {   
                    return Results.Problem(
                        statusCode: StatusCodes.Status403Forbidden,
                        title: "Du er ikke eier av kurset");
                }

                // Returnerer 409 Conflict om bruker forsøker å slette et kurs med aktive registreringer
                case DeleteCourseStatus.ActiveRegistrations:
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Kurs har aktive påmeldinger",
                        detail: "Kurs med aktive påmeldinger kan ikke slettes");
                }

                // Returnerer 204 No Content om sletting går bra. Da er det ingenting å sende tilbake
                case DeleteCourseStatus.Success:
                {
                    return Results.NoContent();
                }

                default: throw new InvalidOperationException("Ukjent feil");


            }

        }
    }
}
