using System.ComponentModel.DataAnnotations;

namespace DocLink.ViewModels
{
    // View model for enabling two-factor authentication
    public class Enable2faViewModel
    {
        // Shared key for 2FA setup
        [Required]
        public string SharedKey { get; set; }

        // URI for QR code generation
        [Required]
        public string AuthenticatorUri { get; set; }

        // Verification code entered by user
        [Required]
        public string Code { get; set; }

        // List of recovery codes
        public List<string> RecoveryCodes { get; set; }

        // Status message for user feedback
        public string StatusMessage { get; set; }

        // User ID for authentication
        [Required]
        public string UserId { get; set; }

        // Flag to indicate if password change is required
        public bool NeedsToChangePassword { get; set; }
    }
}