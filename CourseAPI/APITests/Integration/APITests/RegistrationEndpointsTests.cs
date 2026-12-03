using APITests.Integration.APITests;
using CourseAPI.DTOs.Responses;
using CourseAPI.Entities;
using Microsoft.Win32;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace APITests.Integration
{
    // IClassFixture: xUnit lager én factory (og én container) som deles av alle testene i klassen
    public class RegistrationEndpointsTests : IClassFixture<KursplassenApiFactory>
    {

        // Samme enum-format som API-et (tekst i stedet for tall), ellers kan ikke svarene leses
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };


        private readonly HttpClient _client;

        public RegistrationEndpointsTests(KursplassenApiFactory factory)
        {
            // Klienten snakker direkte med API-et i minnet, uten nettverk
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task GetMine_LoggedInAsParticipant_ReturnsOwnRegistrations()
        {
            // Arrange: logger inn som Nora (fra SeedData)
            await LoginAsync("nora@example.com");

            // Act
            var response = await _client.GetAsync("/api/registrations/mine");

            // Assert: 200 og Noras to påmeldinger fra SeedData
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var registrations = await response.Content.ReadFromJsonAsync<List<RegistrationDTO>>(JsonOptions);
            Assert.Equal(2, registrations!.Count);
        }

        [Fact]
        public async Task Courses_InstructorCreatsNewCourse_ReturnsNewCourseSimpleDto()
        {
            // Arrange: logger inn som Ida (instruktør fra SeedData)
            await LoginAsync("ida@example.com");


            // Act
            var response = await _client.PostAsJsonAsync("/api/courses", new
            {
                Title = "Claude",
                Description = "Claude for eksperter",
                StartsAtUtc = DateTime.UtcNow.AddDays(30),
                EndsAtUtc = DateTime.UtcNow.AddDays(30).AddHours(5),
                Location = "Gokstad nett",
                Capacity = 35,
                Status = "Published"
            });

            // Assert
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            var course = await response.Content.ReadFromJsonAsync<CourseSimpleDTO>(JsonOptions);
            Assert.Equal("Claude", course!.Title);
            Assert.NotEqual(Guid.Empty, course.Id);

        }

        [Fact]
        public async Task Registrations_NewUserRegistersAndSignsUp_ReturnsCreatedRegistration()
        {
            // Arrange: et kurs å melde seg på, og en ny bruker med unik e-post
            var course = await CreateCourseAsync();
            var email = $"test-{Guid.NewGuid()}@example.com";

            var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", new { displayName = "Test Testesen", email, password = "Eksamen123!" });
            Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

            // Bytter token fra Ida til den nye brukeren
            await LoginAsync(email);

            // Act
            var response = await _client.PostAsync($"/api/courses/{course.Id}/registrations", null);

            // Assert
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            var registration = await response.Content.ReadFromJsonAsync<RegistrationDTO>(JsonOptions);
            Assert.Equal(course.Id, registration!.CourseId);
        }



        // Logger inn og setter tokenet i Authorization-headeren, så resten av forespørslene går som denne brukeren
        private async Task LoginAsync(string email, string password = "Eksamen123!")
        {
            var response = await _client.PostAsJsonAsync("/api/auth/login", new { email, password });
            response.EnsureSuccessStatusCode();

            var token = await response.Content.ReadFromJsonAsync<TokenDTO>(JsonOptions);
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        }

        // Oppretter et publisert kurs 30 dager fram i tid som Ida, så testen ikke avhenger av datoen
        private async Task<CourseSimpleDTO> CreateCourseAsync()
        {
            await LoginAsync("ida@example.com");

            var response = await _client.PostAsJsonAsync("/api/courses", new
            {
                Title = "Claude",
                Description = "Claude for eksperter",
                StartsAtUtc = DateTime.UtcNow.AddDays(30),
                EndsAtUtc = DateTime.UtcNow.AddDays(30).AddHours(5),
                Location = "Gokstad nett",
                Capacity = 35,
                Status = "Published"
            });
            response.EnsureSuccessStatusCode();

            return (await response.Content.ReadFromJsonAsync<CourseSimpleDTO>(JsonOptions))!;
        }
    }
}