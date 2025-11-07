using System;
using System.Threading.Tasks;
using DocLink.Models;
using DocLink.ViewModels;

namespace DocLink.Services
{
    public interface IAppointmentService
    {
        Task<object> BookAppointmentAsync(PatientAppointmentViewModel model, string patientId);
        Task<object> AddNoteAsync(int appointmentId, string content, string doctorId);
        Task<object> UpdateStatusAsync(int appointmentId, AppointmentStatus status, string doctorId, string cancelNote = null);
        Task<object> CancelAppointmentAsync(int appointmentId, string patientId);
        Task<PatientAppointmentViewModel> GetAppointmentForRescheduleAsync(int appointmentId, string patientId);
        Task<object> RescheduleAppointmentAsync(PatientAppointmentViewModel model, string patientId);
    }
}