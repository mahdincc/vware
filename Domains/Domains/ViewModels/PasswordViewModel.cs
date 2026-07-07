

namespace Domains.ViewModels
{
    public class PasswordViewModel
    {
        public string Password { get; set; }
        public byte[] PasswordHash { get; set; }
        public byte[] PasswordSalt { get; set; }
    }
}
