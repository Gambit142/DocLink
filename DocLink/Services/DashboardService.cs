using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocLink.Models;
using DocLink.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocLink.Services
{
    // Service for managing dashboard-related operations
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DashboardService> _logger;

        // Constructor to initialize dependencies
        public DashboardService(ApplicationDbContext context, ILogger<DashboardService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Retrieves patient profile with appointments
        public async Task<PatientProfileViewModel> GetPatientProfileAsync(string patientId)
        {
            _logger.LogInformation("Fetching patient profile for PatientId: {PatientId}", patientId);
            // Retrieve appointments for the patient
            var appointments = await _context.Appointments
                .Include(a => a.Doctor)
                .Include(a => a.Note)
                .Where(a => a.PatientId == patientId)
                .Select(a => new DoctorAppointmentViewModel
                {
                    Id = a.Id,
                    DoctorId = a.DoctorId,
                    DoctorName = a.Doctor.FullName,
                    PatientId = a.PatientId,
                    PatientName = a.Patient.FullName,
                    HealthConcern = a.HealthConcern,
                    Symptoms = a.Symptoms,
                    StartTime = a.StartTime,
                    EndTime = a.EndTime,
                    Status = a.Status,
                    IsRecurring = a.IsRecurring,
                    RecurrenceIntervalDays = a.RecurrenceIntervalDays,
                    RecurrenceCount = a.RecurrenceCount,
                    Note = a.Note != null ? a.Note.Content : null
                })
                .ToListAsync();

            // Retrieve patient profile
            var profile = await _context.Users
                .Where(u => u.Id == patientId)
                .Select(u => new PatientProfileViewModel
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email,
                    Phone = u.Phone,
                    Appointments = appointments
                })
                .FirstOrDefaultAsync();

            _logger.LogInformation("Fetched profile for PatientId: {PatientId} with {Count} appointments", patientId, appointments.Count);
            return profile;
        }

        // Retrieves appointments for a doctor with optional filters
        public async Task<List<DoctorAppointmentViewModel>> GetDoctorAppointmentsAsync(string doctorId, string dateFilter, string patientName, string visitType)
        {
            _logger.LogInformation("Fetching appointments for DoctorId: {DoctorId}, DateFilter: {DateFilter}, PatientName: {PatientName}, VisitType: {VisitType}", doctorId, dateFilter, patientName, visitType);
            var query = _context.Appointments
                .Include(a => a.Patient)
                .Include(a => a.Note)
                .Where(a => a.DoctorId == doctorId);

            // Apply date filter
            if (!string.IsNullOrEmpty(dateFilter))
            {
                if (DateTime.TryParse(dateFilter, out var date))
                {
                    query = query.Where(a => a.StartTime.Date == date.Date);
                }
            }

            // Apply patient name filter
            if (!string.IsNullOrEmpty(patientName))
            {
                query = query.Where(a => a.Patient.FullName.Contains(patientName));
            }

            // Apply visit type (health concern) filter
            if (!string.IsNullOrEmpty(visitType) && Enum.TryParse<HealthConcern>(visitType, out var concern))
            {
                query = query.Where(a => a.HealthConcern == concern);
            }

            // Retrieve appointments
            var appointments = await query
                .Select(a => new DoctorAppointmentViewModel
                {
                    Id = a.Id,
                    DoctorId = a.DoctorId,
                    DoctorName = a.Doctor.FullName,
                    PatientId = a.PatientId,
                    PatientName = a.Patient.FullName,
                    HealthConcern = a.HealthConcern,
                    Symptoms = a.Symptoms,
                    StartTime = a.StartTime,
                    EndTime = a.EndTime,
                    Status = a.Status,
                    IsRecurring = a.IsRecurring,
                    RecurrenceIntervalDays = a.RecurrenceIntervalDays,
                    RecurrenceCount = a.RecurrenceCount,
                    Note = a.Note != null ? a.Note.Content : null
                })
                .ToListAsync();

            _logger.LogInformation("Fetched {Count} appointments for DoctorId: {DoctorId}", appointments.Count, doctorId);
            return appointments;
        }

        // Retrieves appointments for a doctor's calendar
        public async Task<object> GetDoctorCalendarAppointmentsAsync(string doctorId)
        {
            _logger.LogInformation("Fetching calendar appointments for DoctorId: {DoctorId}", doctorId);
            try
            {
                // Retrieve appointments formatted for FullCalendar
                var appointments = await _context.Appointments
                    .Include(a => a.Patient)
                    .Include(a => a.Note)
                    .Where(a => a.DoctorId == doctorId)
                    .Select(a => new
                    {
                        id = a.Id.ToString(), // FullCalendar expects string ID
                        title = $"{a.Patient.FullName} - {a.HealthConcern}",
                        start = a.StartTime.ToString("yyyy-MM-ddTHH:mm:ss"), // ISO 8601 format
                        end = a.EndTime.ToString("yyyy-MM-ddTHH:mm:ss"), // ISO 8601 format
                        extendedProps = new
                        {
                            patientName = a.Patient.FullName,
                            healthConcern = a.HealthConcern.ToString(),
                            symptoms = a.Symptoms ?? "None",
                            status = a.Status.ToString(),
                            note = a.Note != null ? a.Note.Content : null
                        }
                    })
                    .ToListAsync();
                _logger.LogInformation("Fetched {Count} calendar appointments for DoctorId: {DoctorId}", appointments.Count, doctorId);
                return appointments;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching calendar appointments for DoctorId: {DoctorId}", doctorId);
                throw;
            }
        }

        public async Task<List<PatientAppointmentViewModel>> GetPatientAppointmentsAsync(string patientId)
        {
            return await _context.Appointments
                .Where(a => a.PatientId == patientId)
                .Include(a => a.Doctor)
                .Select(a => new PatientAppointmentViewModel
                {
                    Id = a.Id,
                    DoctorId = a.DoctorId,
                    DoctorName = a.Doctor.FullName,
                    HealthConcern = a.HealthConcern,
                    Symptoms = a.Symptoms,
                    StartTime = a.StartTime,
                    EndTime = a.EndTime,
                    Status = a.Status
                })
                .ToListAsync();
        }
    }
}