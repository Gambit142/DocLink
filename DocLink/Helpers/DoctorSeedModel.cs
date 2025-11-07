namespace DocLink.Helpers
{
    public class DoctorSeedModel
    {
        public string Id { get; set; }
        public string UserName { get; set; }
        public string Email { get; set; }
        public string PhoneNumber { get; set; }
        public string FullName { get; set; }
        public string Speciality { get; set; }
        public string ProfileImageUrl { get; set; }
        public string ProfessionalSummary { get; set; }
        public string AuthenticatorKey { get; set; }
        public List<string> RecoveryCodes { get; set; }
    }
}
