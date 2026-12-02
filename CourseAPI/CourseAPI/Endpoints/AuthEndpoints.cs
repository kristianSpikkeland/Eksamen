using CourseAPI.DTOs.Requests;
using CourseAPI.DTOs.Responses;
using CourseAPI.Endpoints.Filters;
using CourseAPI.Security;
using CourseAPI.Services;
using CourseAPI.Services.Validation;




namespace CourseAPI.Endpoints
{
    public static class AuthEndpoints
    {
        public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("/api/auth");

            group.MapPost("register", Create)
                .AddEndpointFilter<BadRequestOnInvalidRequest>()
                .RequireRateLimiting(RateLimitingSetup.RegisterPolicy)
                .Produces<UserDTO>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);

            group.MapPost("login", Login)
                .AddEndpointFilter<BadRequestOnInvalidRequest>()
                // Navnet brukes av den globale grensen og middlewaren til å kjenne igjen innloggingen
                .WithName(RateLimitingSetup.LoginEndpointName)
                .Produces<TokenDTO>(StatusCodes.Status200OK)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);

            // Returnerer app, så flere kall kan kombineres. Mer lettlest kode i program.cs
            return app;
        }

        private static async Task<IResult> Create(CreateUserRequest request, UserService userService)
        {
            var result = await userService.CreateParticipantAsync(request);
            var userDto = result.UserDto;
            var status = result.Status;

            // I et virkelig system hadde man gjeren satt opp epost bekreftelse og returnert samme status til bruker. 
            // Dette for at angriper ikke skal vite hvilke eposter som er registrert ved gjetting og advare registrert bruker om noen forsøker å registrer ny bruker på deres mail.
            switch (status)
            {
                // Returnerer 409 Conflict om bruker finnes fra før
                case CreateUserStatus.UserAlreadyExists:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status409Conflict,
                            title: "Bruker finnes fra før");
                    }

                // Returnerer 201 med den nye brukeren eller 400 ved ugyldige data ved hjelp av BadRequestOnInvalidRequest
                case CreateUserStatus.Success:
                    {
                        return Results.Created((string?)null, userDto);
                    }

                default: throw new InvalidOperationException("Ukjent feil");

            }
        }

        private static async Task<IResult> Login(MyLoginRequest request, UserService userService)
        {
            var result = await userService.LoginAsync(request);
            var tokenDto = result.TokenDto;
            var status = result.Result;

            switch (status)
            {
                // Returnerer 401 Unauthorized om epost eller passord ikke stemmer
                case LoginResult.InvalidCredentials:
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status401Unauthorized,
                            // Avslører ikke om det er epost eller passord som er feil av sikkerhetshensyn
                            title: "Feil epost eller passord");
                    }

                // Returnerer 200 eller 400 ved ugyldige data ved hjelp av BadRequestOnInvalidRequest
                case LoginResult.Success:
                    {
                        return Results.Ok(tokenDto);
                    }

                default: throw new InvalidOperationException("Ukjent feil");

            }
        }
    }
}
