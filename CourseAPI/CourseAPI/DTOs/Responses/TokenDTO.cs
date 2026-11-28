namespace CourseAPI.DTOs.Responses
{
    public sealed record TokenDTO(
        string Token,
        DateTime ExpiresAtUtc);

}
