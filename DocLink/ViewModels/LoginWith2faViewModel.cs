using System.ComponentModel.DataAnnotations;

namespace DocLink.ViewModels
{
    // View model for two-factor authentication login
    public class LoginWith2faViewModel
    {
        // Two-factor authentication code with validation
        [Required]
        [StringLength(7, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 6)]
        [DataType(DataType.Text)]
        [Display(Name = "Authenticator code")]
        public required string TwoFactorCode { get; set; }

        // Option to remember the machine
        [Display(Name = "Remember this machine")]
        public bool RememberMachine { get; set; }

        // Option to remember login session
        public bool RememberMe { get; set; }

        // Return URL for redirect after login
        public string? ReturnUrl { get; set; }
    }
}