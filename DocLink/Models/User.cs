using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace DocLink.Models
{
    // User model extending IdentityUser for custom properties
    public class User : IdentityUser
    {
        // Full name of the user with validation
        [Required]
        [StringLength(100)]
        public required string FullName { get; set; }

        // Phone number with length validation
        [StringLength(15)]
        public required string Phone { get; set; }

        // Medical specialty for doctors (e.g., "Cardiology", "Pediatrics")
        [StringLength(100)]
        public string? Speciality { get; set; }

        // URL or path for the user's profile image
        [Display(Name = "Profile Image")]
        [StringLength(200)]
        public string? ProfileImageUrl { get; set; }

        // Brief professional bio or summary
        [Display(Name = "Professional Summary")]
        [StringLength(2000)]
        public string? ProfessionalSummary { get; set; }

        // Tracks whether the user has changed their password
        public bool HasChangedPassword { get; set; } = false;

        // Override to enable/disable two-factor authentication
        public override bool TwoFactorEnabled { get; set; }

        // Stores the authenticator key for 2FA
        public string? AuthenticatorKey { get; set; }

        // Stores JSON serialized array of recovery codes
        public string? RecoveryCodes { get; set; }

        // Returns a string representation of the user
        public override string ToString()
        {
            return $"User: {Email}, 2FA Enabled: {TwoFactorEnabled}, AuthKey: {AuthenticatorKey}, HasChangedPassword: {HasChangedPassword}";
        }

        // Validates that an authenticator key is present for 2FA setup
        public void Validate2FASetup()
        {
            if (string.IsNullOrEmpty(AuthenticatorKey))
            {
                throw new InvalidOperationException("Authenticator key not generated");
            }
        }

        // Navigation property for appointments where the user is the doctor
        public ICollection<Appointment> DoctorAppointments { get; set; } = new List<Appointment>();

        // Navigation property for appointments where the user is the patient
        public ICollection<Appointment> PatientAppointments { get; set; } = new List<Appointment>();
    }
}