namespace DocLink.ViewModels
{
    public class DoctorScheduleViewModel
    {
        public int Id { get; set; }
        public string DoctorId { get; set; }
        public DayOfWeek DayOfWeek { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public TimeSpan? LunchStart { get; set; }
        public TimeSpan? LunchEnd { get; set; }
        public bool IsHoliday { get; set; }
    }
}