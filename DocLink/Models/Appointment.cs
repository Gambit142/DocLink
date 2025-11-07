namespace DocLink.Models
{
    public enum AppointmentStatus
    {
        Pending,
        Confirmed,
        Completed,
        Cancelled
    }

    public enum HealthConcern
    {
        GeneralHealth,
        Cardiology,
        Neurology,
        Pulmonology,
        OrthopedicSurgery,
        Pediatrics,
        Dermatology,
        Gastroenterology,
        Gynaecology
    }

    public class Appointment
    {
        public int Id { get; set; }
        public string DoctorId { get; set; }
        public User Doctor { get; set; }
        public string PatientId { get; set; }
        public User Patient { get; set; }
        public HealthConcern HealthConcern { get; set; }
        public string Symptoms { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public AppointmentStatus Status { get; set; }
        public bool IsRecurring { get; set; }
        public int? RecurrenceIntervalDays { get; set; }
        public int? RecurrenceCount { get; set; }
        public AppointmentNote Note { get; set; }
        public List<Appointment> RecurringAppointments { get; set; } = new();
    }
}