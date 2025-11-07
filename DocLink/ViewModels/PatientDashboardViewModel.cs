using DocLink.Models;

namespace DocLink.ViewModels
{
    public class PatientDashboardViewModel
    {
        public List<Appointment> UpcomingAppointments { get; set; }
        public List<Appointment> PastAppointments { get; set; }

        // Patient-specific stats
        public int TotalUpcoming => UpcomingAppointments?.Count ?? 0;
        public int TotalPast => PastAppointments?.Count ?? 0;
    }
}