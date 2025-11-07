using System.ComponentModel.DataAnnotations;

namespace DocLink.ViewModels
{
    // View model for user login
    public class LoginViewModel
    {
        // Email property with validation
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        // Password property with validation
        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        // Remember Me option for persistent login
        [Display(Name = "Remember me?")]
        public bool RememberMe { get; set; }

        // Return URL for redirect after login
        public string? ReturnUrl { get; set; }
    }
}