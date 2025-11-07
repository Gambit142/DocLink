using System;
using System.ComponentModel.DataAnnotations;
using DocLink.Models;

namespace DocLink.ViewModels
{
    public class PatientAppointmentViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please select a doctor.")]
        public string DoctorId { get; set; }

        public string DoctorName { get; set; } 

        [Required(ErrorMessage = "Please select a health concern.")]
        public HealthConcern HealthConcern { get; set; }

        [Required(ErrorMessage = "Please provide a reason or symptoms.")]
        public string Symptoms { get; set; }

        [Required(ErrorMessage = "Please select a start time.")]
        public DateTime StartTime { get; set; }

        [Required(ErrorMessage = "Please select an end time.")]
        public DateTime EndTime { get; set; }

        public AppointmentStatus Status { get; set; } 

        public bool IsRecurring { get; set; }

        public int? RecurrenceIntervalDays { get; set; }

        [Range(1, 4, ErrorMessage = "Recurrence count must be between 1 and 4.")]
        public int? RecurrenceCount { get; set; }
    }
}