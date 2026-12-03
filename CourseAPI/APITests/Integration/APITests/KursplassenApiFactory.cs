using Microsoft.EntityFrameworkCore;
using CourseAPI.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MySql;


namespace APITests.Integration.APITests
{
    // Starter API-et i minnet mot en egen MySQL-container, så testene aldri rører den vanlige databasen
    public class KursplassenApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        // Samme MySQL-versjon som i docker-compose.yml, så testene oppfører seg som den ekte databasen
        private readonly MySqlContainer _mySql = new MySqlBuilder("mysql:8.4").Build();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // "Testing" gjør at Development-blokken i Program.cs (migrering og seeding) ikke kjører.
            // Testene tar ansvar for databasen selv.
            builder.UseEnvironment("Testing");

            // Peker API-et mot test-containeren i stedet for den vanlige databasen
            builder.UseSetting("ConnectionStrings:Kursplassen", _mySql.GetConnectionString());

            // JWT-innstillingene ligger i appsettings.Development.json, som ikke lastes i "Testing".
            // Nøkkelen er bare for tester og beskytter ingenting.
            builder.UseSetting("Jwt:Issuer", "CourseAPI");
            builder.UseSetting("Jwt:Audience", "CourseAPI");
            builder.UseSetting("Jwt:ExpiresMinutes", "60");
            builder.UseSetting("Jwt:Key", "test-key-only-for-integration-tests-123456");
        }

        // Kjøres av xUnit én gang før testene: starter containeren, lager tabellene og legger inn testdata
        public async Task InitializeAsync()
        {
            await _mySql.StartAsync();

            // Services bygger API-et (første gang det brukes), så containeren må være startet først
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<KursplassenDbContext>();

            // Samme migreringer som den ekte databasen, så skjemaet er identisk
            await db.Database.MigrateAsync();

            // Samme seed-data som i Development: Nora, Ida og de andre, med passordet Eksamen123!
            await SeedData.SeedAsync(db);
        } 

        // Kjøres av xUnit én gang etter testene: stopper og sletter containeren
        public new Task DisposeAsync() => _mySql.DisposeAsync().AsTask();
    }
}