namespace DocLink.ViewModels
{
    public class PatientProfileViewModel
    {
        public string Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public List<DoctorAppointmentViewModel> Appointments { get; set; } = new();
    }
}