using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.DTOs.Requests;
using CourseAPI.DTOs.Responses;
using CourseAPI.Entities;
using CourseAPI.Security;
using CourseAPI.Services.Validation;
using Microsoft.AspNetCore.Identity;


namespace CourseAPI.Services
{
    public class UserService(IUserRepo userRepo, ILogger<UserService> logger, TimeProvider timeProvider, IPasswordHasher<User> hasher, JwtTokenService tokens)
    {

        public static UserDTO ToDTO(User user) => new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.Role
            );
    
        // Endepunkt i oppgavetekst krever opprettelse av deltakerkonto. Derfor får rollen en fast verdi som Participant.
        public async Task<(UserDTO? UserDto, CreateUserStatus Status)>CreateParticipantAsync(CreateUserRequest request)
        {
            RequestValidator.Validate(request);

            // Formaterer mail. Ingen mellomrom i start eller til slutt. Gjør om til små bokstaver
            var email = request.Email.Trim().ToLowerInvariant();

            bool emailExists = await userRepo.EmailExistsAsync(email);

            // Returnerer om email allerede er registrert
            if (emailExists)
            {
                return (null, CreateUserStatus.UserAlreadyExists);
            }

            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

            var user = new User { 
                Email = email,
                DisplayName = request.DisplayName.Trim(),
                Role = UserRole.Participant,
                CreatedAtUtc = nowUtc
                };
            user.PasswordHash = hasher.HashPassword(user, request.Password);

            var createdUser = await userRepo.CreateUserAsync(user);


            // Hvis to brukere har prøvd å registrere seg samtidig med samme mail, fanger repo det og returnerer null
            // Da reporterer vi CreateUserStatus.UserAlreadyExists
            if (createdUser is null)
            {
                return (null, CreateUserStatus.UserAlreadyExists);
            }


            // Velger å ikke logge epost da det er en personopplysning. Om noen hacker loggen vår lekker ikke denne opplysningen. 
            logger.LogInformation("Bruker med id {UserId} og rolle {UserRole} opprettet", createdUser.Id, createdUser.Role);

            var dto = ToDTO(createdUser);
            return (dto, CreateUserStatus.Success);

        }

        
        public async Task<(TokenDTO? TokenDto, LoginResult Result)> LoginAsync(MyLoginRequest request)
        {
            RequestValidator.Validate(request);

            var email = request.Email.Trim().ToLowerInvariant();
            var user = await userRepo.GetUserByEmailAsync(email);

            if (user is null)
            {
                logger.LogWarning("Innlogging feiler grunnet ukjent epost");
                return (null, LoginResult.InvalidCredentials);                
            }

            if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                == PasswordVerificationResult.Failed)
            {
                logger.LogWarning("Feil passord for bruker: {UserId}", user.Id);
                return (null, LoginResult.InvalidCredentials);
            }

            logger.LogInformation("Bruker med id {UserId} logget inn", user.Id);

            // Lager token først etter at vi har sjekket epost og passord
            var token = tokens.CreateToken(user);
            return (token, LoginResult.Success);
        }
    }
}
