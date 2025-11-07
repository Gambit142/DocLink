using System.ComponentModel.DataAnnotations;

namespace DocLink.ViewModels
{
    public class LoginWithRecoveryCodeViewModel
    {
        [Required]
        [DataType(DataType.Text)]
        [Display(Name = "Recovery Code")]
        public required string RecoveryCode { get; set; }
    }
}
