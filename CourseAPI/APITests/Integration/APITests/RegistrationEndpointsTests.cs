using APITests.Integration.APITests;
using CourseAPI.DTOs.Responses;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace APITests.Integration
{
    // IClassFixture: xUnit lager én factory (og én container) som deles av alle testene i klassen
    public class RegistrationEndpointsTests : IClassFixture<KursplassenApiFactory>
    {
        private readonly HttpClient _client;

        public RegistrationEndpointsTests(KursplassenApiFactory factory)
        {
            // Klienten snakker direkte med API-et i minnet, uten nettverk
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task GetMine_LoggedInAsParticipant_ReturnsOwnRegistrations()
        {
            // Arrange: logger inn som Nora (fra SeedData) og legger tokenet i Authorization-headeren
            var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", new { email = "nora@example.com", password = "Eksamen123!" });
            loginResponse.EnsureSuccessStatusCode();

            var token = await loginResponse.Content.ReadFromJsonAsync<TokenDTO>();
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);

            // Act
            var response = await _client.GetAsync("/api/registrations/mine");

            // Assert: 200 og Noras to påmeldinger fra SeedData
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var registrations = await response.Content.ReadFromJsonAsync<List<RegistrationDTO>>();
            Assert.Equal(2, registrations!.Count);
        }
    }
}