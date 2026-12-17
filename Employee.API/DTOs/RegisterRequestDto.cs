
using System.ComponentModel.DataAnnotations;

namespace Employee.API.DTOs
{
    public class RegisterRequestDto
    {
        [Required]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8)]
        public string Password { get; set; } = string.Empty;

        public string Role { get; set; } = "User";
    }
}
