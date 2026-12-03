using CourseAPI.Data.Repos;
using CourseAPI.Data.Repos.Interfaces;
using CourseAPI.DTOs.Requests;
using CourseAPI.Entities;
using CourseAPI.Services;
using CourseAPI.Services.Validation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
// Legge til FakeLogger
using Microsoft.Extensions.Logging.Testing;
// For FakeTimeProvider
using Microsoft.Extensions.Time.Testing;
// Legger til Moq
using Moq;
using Org.BouncyCastle.Crypto;


namespace APITests
{
    public class CourseServiceUpdateEnumTests
    {
        // Fast "nå"-tidspunkt, så testene gir samme resultat uansett når de kjøres
        private static readonly DateTimeOffset Now = new(2026, 12, 3, 09, 0, 0, TimeSpan.Zero);
        private readonly Mock<IRegistrationRepo> _registrationRepo = new();
        private readonly Mock<ICourseRepo> _courseRepo = new();
        private readonly FakeTimeProvider _timeProvider = new(Now);
        private readonly FakeLogger<CourseService> _logger = new();
        private readonly CourseService _sut;


        // Kjøres før HVER test, så hver test får nye mocks og en ny klokke
        public CourseServiceUpdateEnumTests()
        {
            _sut = new CourseService(_courseRepo.Object, _registrationRepo.Object, _timeProvider, _logger);
        }

        [Fact]
        public async Task UpdateCourse_ChangedLocation_ShouldReturnSuccessEnumValue()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var course = CreatePythonCourse(ownerId);
            var courseId = course.Id;

            
            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 0));


            // Endre request lokasjon
            var request = new UpdateCourseRequest
            {
                Title = course.Title.Trim(),
                Description = course.Description.Trim(),
                StartsAtUtc = course.StartsAtUtc,
                EndsAtUtc = course.EndsAtUtc,
                Location = "Fagskolen i Agder",
                Capacity = (int)course.Capacity,
                Status = course.Status
            };

            // Act, forsøker å oppdatere et kurs 
            var result = await _sut.UpdateCourseAsync(request, ownerId, courseId);

            var actualUpdateStatus = result.Status;

            var expectedUpdateStatus = UpdateCourseStatus.Success;

            // Assert
            Assert.Equal(expectedUpdateStatus, actualUpdateStatus);
            Assert.Equal("Fagskolen i Agder", course.Location);

            // Sjekker at endringen har blitt lagret
            _courseRepo.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task UpdateCourse_NoCourse_ShouldReturnCourseNotFoundEnumValue()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var course = CreatePythonCourse(ownerId);
            var courseId = course.Id;

            // Lager ingen setup setup for _courseRepo siden vi kurset ikke skal finnes.


            // Legger ikke til noen endringer for denne testen
            var request = new UpdateCourseRequest
            {
                Title = course.Title.Trim(),
                Description = course.Description.Trim(),
                StartsAtUtc = course.StartsAtUtc,
                EndsAtUtc = course.EndsAtUtc,
                Location = course.Location.Trim(),
                Capacity = (int)course.Capacity,
                Status = course.Status
            };

            // Act, forsøker å oppdatere et kurs som ikke er i kurs repoet
            var result = await _sut.UpdateCourseAsync(request, ownerId, courseId);

            var actualUpdateStatus = result.Status;

            var expectedUpdateStatus = UpdateCourseStatus.CourseNotFound;

            // Assert
            Assert.Equal(expectedUpdateStatus, actualUpdateStatus);

            // Sjekker at ingenting ble lagret
            _courseRepo.Verify(r => r.SaveChangesAsync(), Times.Never);
        }


        [Fact]
        public async Task UpdateCourse_CapacityLowerThanRegistrations_ShouldReturnCanNotChangeCapacityEnumValue()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var course = CreatePythonCourse(ownerId);
            var courseId = course.Id;

            // Setter antall registreringer til 10
            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 10));



            // Endrer kapasitet til 9 for å trigge feil
            var request = new UpdateCourseRequest
            {
                Title = course.Title.Trim(),
                Description = course.Description.Trim(),
                StartsAtUtc = course.StartsAtUtc,
                EndsAtUtc = course.EndsAtUtc,
                Location = course.Location.Trim(),
                Capacity = 9,
                Status = course.Status
            };

            // Act, forsøker å oppdatere et kurs med sprengt kapasitet
            var result = await _sut.UpdateCourseAsync(request, ownerId, courseId);

            var actualUpdateStatus = result.Status;

            var expectedUpdateStatus = UpdateCourseStatus.CanNotChangeCapacity;

            // Assert
            Assert.Equal(expectedUpdateStatus, actualUpdateStatus);

            // Sjekker at ingenting ble lagret
            _courseRepo.Verify(r => r.SaveChangesAsync(), Times.Never);
        }


        [Fact]
        public async Task UpdateCourse_WithNotOwner_ShouldReturnNotOwnerEnumValue()
        {
            // Arrange
            var ownerId = Guid.NewGuid();
            var course = CreatePythonCourse(ownerId);
            var courseId = course.Id;

            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 0));

            // Lager en eierId som ikke eier kurset
            var notOwnerId = Guid.NewGuid();

            // Legger ikke til noen endringer for denne testen
            var request = new UpdateCourseRequest
            {
                Title = course.Title.Trim(),
                Description = course.Description.Trim(),
                StartsAtUtc = course.StartsAtUtc,
                EndsAtUtc = course.EndsAtUtc,
                Location = course.Location.Trim(),
                Capacity = (int)course.Capacity,
                Status = course.Status
            };

            // Act, forsøker å oppdatere et kurs med feil eier
            var result = await _sut.UpdateCourseAsync(request, notOwnerId, courseId);

            var actualUpdateStatus = result.Status;

            var expectedUpdateStatus = UpdateCourseStatus.NotOwner;

            // Assert
            Assert.Equal(expectedUpdateStatus, actualUpdateStatus);

            // Sjekker at ingenting ble lagret
            _courseRepo.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        private static Course CreatePythonCourse(Guid ownerId)
        {
            var grunnleggendePython = new Course()
            {

                Id = Guid.NewGuid(),
                Title = "Grunnleggende Python",
                OwnerUserId = ownerId,
                StartsAtUtc = new DateTime(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc),
                EndsAtUtc = new DateTime(2026, 12, 15, 14, 0, 0, DateTimeKind.Utc),
                Location = "Sandefjord, rom A",
                Capacity = 12,
                Status = CourseStatus.Published,
                Description = "Et Python kurs for nybegynnere uten kodeerfaring.",
                CreatedAtUtc = new DateTime(2026, 10, 10, 15, 0, 0, DateTimeKind.Utc),

                // Oppdatert settes med samme tid som opprettet. Kan senere overskrives.
                UpdatedAtUtc = new DateTime(2026, 10, 10, 15, 0, 0, DateTimeKind.Utc)
            };

            return grunnleggendePython;
        }

    }
}
