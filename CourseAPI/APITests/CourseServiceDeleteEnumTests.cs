using CourseAPI.Data.Repos;
using CourseAPI.Data.Repos.Interfaces;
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


namespace APITests
{
    public class CourseServiceDeleteEnumTests
    {
        // Fast "nå"-tidspunkt, så testene gir samme resultat uansett når de kjøres
        private static readonly DateTimeOffset Now = new(2026, 12, 3, 09, 0, 0, TimeSpan.Zero);
        private readonly Mock<IRegistrationRepo> _registrationRepo = new();
        private readonly Mock<ICourseRepo> _courseRepo = new();
        private readonly FakeTimeProvider _timeProvider = new(Now);
        private readonly FakeLogger<CourseService> _logger = new();
        private readonly CourseService _sut;


        // Kjøres før HVER test, så hver test får nye mocks og en ny klokke
        public CourseServiceDeleteEnumTests()
        {
            _sut = new CourseService(_courseRepo.Object, _registrationRepo.Object, _timeProvider, _logger);
        }

        // Test for å sjekke at vi ikke sletter kurs med aktive registreringer
        [Fact]
        public async Task DeleteCourse_WithActiveUsers_ShouldReturnActiveRegistrationsEnumValue()
        {
            // Arrange

            var courseId = Guid.NewGuid();
            var currentUserId = Guid.NewGuid();
            var course = new Course { Id = courseId, OwnerUserId = currentUserId, Status = CourseStatus.Published};

            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 2));

            // Act, forsøker å slette et kurs med aktive brukere
            var actualDeleteStatus = await _sut.DeleteCourseWithoutActiveRegistrationsAsync(courseId, currentUserId);

            var expectedDeleteStatus = DeleteCourseStatus.ActiveRegistrations;

            // Assert
            Assert.Equal(expectedDeleteStatus, actualDeleteStatus);

            // It.IsAny<Course>() betyr «med hvilket som helst kurs». Det spiller ingen rolle hvilket kurs, det skal ikke slettes noe.
            // Times.Never sier at kallet aldri skal ha skjedd. Andre valg er Times.Once, Times.Exactly(2) og Times.AtLeastOnce.
            _courseRepo.Verify(r => r.DeleteCourseAsync(It.IsAny<Course>()), Times.Never);
        }

        [Fact]
        public async Task DeleteCourse_ByNotOwner_ShouldReturnNotOwnerEnumValue()
        {
            // Arrange

            var courseId = Guid.NewGuid();
            var currentUserId = Guid.NewGuid();
            var course = new Course { Id = courseId, OwnerUserId = currentUserId, Status = CourseStatus.Published };

            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 0));

            // Lager en feil eierId til kurset 
            var wrongOwnerId = Guid.NewGuid();

            // Act, forsøker å slette et kurs med bruker som ikke eier kurset
            var actualDeleteStatus = await _sut.DeleteCourseWithoutActiveRegistrationsAsync(courseId, wrongOwnerId);

            var expectedDeleteStatus = DeleteCourseStatus.NotOwner;

            // Assert
            Assert.Equal(expectedDeleteStatus, actualDeleteStatus);

            // It.IsAny<Course>() betyr «med hvilket som helst kurs». Det spiller ingen rolle hvilket kurs, det skal ikke slettes noe.
            // Times.Never sier at kallet aldri skal ha skjedd. Andre valg er Times.Once, Times.Exactly(2) og Times.AtLeastOnce.
            _courseRepo.Verify(r => r.DeleteCourseAsync(It.IsAny<Course>()), Times.Never);
        }

        [Fact]
        public async Task DeleteCourse_NoRegistrations_ShouldReturnSuccessEnumValue()
        {
            // Arrange

            var courseId = Guid.NewGuid();
            var currentUserId = Guid.NewGuid();
            var course = new Course { Id = courseId, OwnerUserId = currentUserId, Status = CourseStatus.Published };

            // Ingen registreringer
            _courseRepo
                .Setup(r => r.GetWithActiveCountAsync(courseId))
                .ReturnsAsync((course, 0));


            // Act, forsøker å slette et kurs
            var actualDeleteStatus = await _sut.DeleteCourseWithoutActiveRegistrationsAsync(courseId, currentUserId);

            var expectedDeleteStatus = DeleteCourseStatus.Success;

            // Assert
            Assert.Equal(expectedDeleteStatus, actualDeleteStatus);

            // Sjekker at det ble utført sletting med Times.Once
            _courseRepo.Verify(r => r.DeleteCourseAsync(course), Times.Once);

            // Sjekker at avbestilte påmeldinger fjernes sammen med kurset, ellers blokkerer fremmednøkkelen slettingen
            _registrationRepo.Verify(r => r.RemoveByCourseIdAsync(courseId), Times.Once);
        }


        [Fact]
        public async Task DeleteCourse_NoCourse_ShouldReturnCourseNotFoundEnumValue()
        {
            // Arrange

            var courseId = Guid.NewGuid();
            var currentUserId = Guid.NewGuid();

            // Lager ingen setup setup for _courseRepo siden vi kurset ikke skal finnes.

            // Act, forsøker å slette et kurs 
            var actualDeleteStatus = await _sut.DeleteCourseWithoutActiveRegistrationsAsync(courseId, currentUserId);

            var expectedDeleteStatus = DeleteCourseStatus.CourseNotFound;

            // Assert
            Assert.Equal(expectedDeleteStatus, actualDeleteStatus);

            // It.IsAny<Course>() betyr «med hvilket som helst kurs». Det spiller ingen rolle hvilket kurs, det skal ikke slettes noe.
            // Times.Never sier at kallet aldri skal ha skjedd. Andre valg er Times.Once, Times.Exactly(2) og Times.AtLeastOnce.
            _courseRepo.Verify(r => r.DeleteCourseAsync(It.IsAny<Course>()), Times.Never);
        }
    }
}
