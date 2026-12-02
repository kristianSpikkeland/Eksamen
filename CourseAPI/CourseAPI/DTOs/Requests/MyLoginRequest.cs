using System.ComponentModel.DataAnnotations;

namespace CourseAPI.DTOs.Requests
{
    public class MyLoginRequest
    {
        [EmailAddress(ErrorMessage = "Ugyldig epost")]
        [Required(ErrorMessage = "Epost må fylles ut")]
        [MaxLength(254, ErrorMessage = "For lang epost, maksimum {1} tegn")]
        public string Email { get; set; } = null!;


        [Required(ErrorMessage = "Passord må fylles ut")]
        [MaxLength(255, ErrorMessage = "For langt passord, maksimum {1} tegn")]
        public string Password { get; set; } = null!;
    }
}
