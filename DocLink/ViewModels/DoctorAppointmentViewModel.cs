using System;
using System.ComponentModel.DataAnnotations;
using DocLink.Models;

namespace DocLink.ViewModels
{
    public class DoctorAppointmentViewModel
    {
        public int Id { get; set; }

        public string DoctorId { get; set; }

        public string DoctorName { get; set; } // For display

        public string PatientId { get; set; }

        public string PatientName { get; set; } // For display

        public HealthConcern HealthConcern { get; set; }

        public string Symptoms { get; set; }

        public DateTime StartTime { get; set; }

        public DateTime EndTime { get; set; }

        public AppointmentStatus Status { get; set; }

        public bool IsRecurring { get; set; }

        public int? RecurrenceIntervalDays { get; set; }

        public int? RecurrenceCount { get; set; }

        public string Note { get; set; } // For doctor to add notes during confirmation
    }
}