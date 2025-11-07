namespace DocLink.Models
{
    public class AppointmentNote
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public Appointment Appointment { get; set; }
        public string Content { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}