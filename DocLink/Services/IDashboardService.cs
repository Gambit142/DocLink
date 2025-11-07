using System.Collections.Generic;
using System.Threading.Tasks;
using DocLink.ViewModels;

namespace DocLink.Services
{
    public interface IDashboardService
    {
        Task<PatientProfileViewModel> GetPatientProfileAsync(string patientId);
        Task<List<DoctorAppointmentViewModel>> GetDoctorAppointmentsAsync(string doctorId, string dateFilter, string patientName, string visitType);
        Task<List<PatientAppointmentViewModel>> GetPatientAppointmentsAsync(string patientId);
        Task<object> GetDoctorCalendarAppointmentsAsync(string doctorId);
    }
}