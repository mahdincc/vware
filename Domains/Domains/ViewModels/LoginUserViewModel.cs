using System.ComponentModel.DataAnnotations;

namespace Domains.ViewModels
{
    public class LoginUserViewModel
    {
        [Required]
        [EmailAddress]
        public required string Username { get; set; }

        [Required]
        public required string Password { get; set; }
    }
}
