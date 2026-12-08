using CourseAPI.Data.Repos;
using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.DTOs.Responses;
using CourseAPI.Entities;
using CourseAPI.Services.Validation;

namespace CourseAPI.Services
{
    public class RegistrationService(IRegistrationRepo registrationRepo, TimeProvider timeProvider, ILogger<RegistrationService> logger)
    {

        public static RegistrationDTO ToDTO(Registration registration) => new(
            registration.Id,
            registration.RegisteredAtUtc,
            registration.CancelledAtUtc,
            registration.CourseId,
            registration.Course.Title,
            registration.Course.Description,
            registration.Course.StartsAtUtc,
            registration.Course.EndsAtUtc,
            registration.Course.Location
            );
            

        public async Task<(RegistrationDTO? RegistrationDTO, RegistrationResult Result)> CreateRegistrationAsync(Guid userId, Guid courseId)
        {
            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

            var registration = new Registration
            {
                ParticipantUserId = userId,
                CourseId = courseId,
                RegisteredAtUtc = nowUtc
            };

            var regResult = await registrationRepo.CreateRegistrationAsync(registration, nowUtc);
       

            if (regResult != RegistrationResult.Success)
            {
                logger.LogInformation("Registrering av kurs {CourseId} av bruker {UserId} feilet med beskjed: {RegResult}", courseId, userId, regResult);

                return (null, regResult);
            }

            logger.LogInformation("Registrering {RegId} til kurs {CourseId} opprettet av deltaker {ParticipantId}", registration.Id, courseId, userId);
            var dto = ToDTO(registration);

            return (dto, regResult);

        }


        public async Task<List<RegistrationDTO>> GetRegistrationsWithCourseByUserAsync(Guid userId)
        {
            var regsByUser =  await registrationRepo.GetRegistrationsWithCourseByUserAsync(userId);

            var regDtoList = new List<RegistrationDTO>();

            foreach (var reg in regsByUser)
            {
                regDtoList.Add(ToDTO(reg));
            }
            return regDtoList;
        }

       
        public async Task<CancelRegistrationStatus> CancelRegistrationAsync(Guid regId, Guid userId)
        {

            var reg = await registrationRepo.GetByIdAsync(regId);

            if (reg == null)
            {
                return CancelRegistrationStatus.NoRegistration;
            }

            // Bruker kan ikke kansellere annen brukers registrering.
            if (reg.ParticipantUserId != userId)
            {
                logger.LogWarning("Bruker med Id: {UserId} er ikke samme bruker som er registrert i database som: {User}", userId, reg.ParticipantUserId);
                return CancelRegistrationStatus.NotOwner;           
            }

            // Hvis bruker allerede har tilbakestilt kurs returnerer vi AlreadyCancelled
            if (reg.ActiveParticipantUserId == null)
            {
                return CancelRegistrationStatus.AlreadyCancelled;
            }

            // Nullstiller slik at brukerId for registrering ikke er aktiv
            reg.ActiveParticipantUserId = null;

            // Setter tidspunkt for kansellrering
            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
            reg.CancelledAtUtc = nowUtc;

            // Lagrer til databasen
            await registrationRepo.SaveChangesAsync();

            // Logger
            logger.LogInformation("Bruker med Id {UserId} kansellerte registrering {RegId}", userId, reg.Id);            

            return CancelRegistrationStatus.Success;
        }
    }
}
