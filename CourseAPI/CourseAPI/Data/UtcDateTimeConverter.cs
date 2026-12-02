using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CourseAPI.Data.Converters
{
    // MySQL sin datetime-kolonne lagrer ingen tidssone. Uten denne converteren får verdiene
    // DateTimeKind.Unspecified når de leses, og JSON-svaret mangler "Z" (UTC-markøren).
    public sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
    {
        public UtcDateTimeConverter() : base(
            // Til databasen: gjør om lokal tid til UTC, så det alltid er UTC som lagres
            v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
            // Fra databasen: stempler verdien som UTC, siden alt som lagres er UTC
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
        {
        }
    }
}