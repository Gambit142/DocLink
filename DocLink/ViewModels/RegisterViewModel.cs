namespace DocLink.ViewModels
{
    // View model for user registration
    using System.ComponentModel.DataAnnotations;

    public class RegisterViewModel
    {
        // Full Name property with validation
        [Required]
        [Display(Name = "Full Name")]
        public required string FullName { get; set; }

        // Email property with validation
        [Required]
        [EmailAddress]
        public required string Email { get; set; }

        // Phone Number property with validation
        [Required]
        [Phone]
        [Display(Name = "Phone Number")]
        public required string PhoneNumber { get; set; }

        // Password property with validation
        [Required]
        [DataType(DataType.Password)]
        public required string Password { get; set; }

        // Confirm Password property with comparison validation
        [DataType(DataType.Password)]
        [Display(Name = "Confirm Password")]
        [Compare("Password", ErrorMessage = "Passwords don't match.")]
        public required string ConfirmPassword { get; set; }
    }
}