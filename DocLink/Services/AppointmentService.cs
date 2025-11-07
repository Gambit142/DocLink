using System;
using System.Linq;
using System.Threading.Tasks;
using DocLink.Models;
using DocLink.Hubs;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DocLink.ViewModels;

namespace DocLink.Services
{
    // Service for managing appointment-related operations
    public class AppointmentService : IAppointmentService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;
        private readonly IHubContext<AppointmentHub> _hubContext;
        private readonly ILogger<AppointmentService> _logger;

        // Constructor to initialize dependencies
        public AppointmentService(
            ApplicationDbContext context,
            UserManager<User> userManager,
            IHubContext<AppointmentHub> hubContext,
            ILogger<AppointmentService> logger)
        {
            _context = context;
            _userManager = userManager;
            _hubContext = hubContext;
            _logger = logger;
        }

        // Books a new appointment for a patient
        public async Task<object> BookAppointmentAsync(PatientAppointmentViewModel model, string patientId)
        {
            _logger.LogDebug("Booking appointment for PatientId: {PatientId}, DoctorId: {DoctorId}", patientId, model.DoctorId);

            // Validate doctor
            var doctor = await _context.Users.FindAsync(model.DoctorId);
            if (doctor == null || !await _userManager.IsInRoleAsync(doctor, "Doctor"))
            {
                _logger.LogWarning("Invalid doctor selected: {DoctorId}", model.DoctorId);
                return new { success = false, message = "Invalid doctor selected." };
            }

            // Check slot availability
            if (!await IsSlotAvailable(model.DoctorId, model.StartTime, model.EndTime))
            {
                _logger.LogWarning("Selected time slot unavailable for DoctorId: {DoctorId}, StartTime: {StartTime}", model.DoctorId, model.StartTime);
                return new { success = false, message = "Selected time slot is unavailable." };
            }

            // Create new appointment
            var appointment = new Appointment
            {
                DoctorId = model.DoctorId,
                PatientId = patientId,
                HealthConcern = model.HealthConcern,
                Symptoms = model.Symptoms,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                Status = AppointmentStatus.Pending,
                IsRecurring = model.IsRecurring,
                RecurrenceIntervalDays = model.RecurrenceIntervalDays,
                RecurrenceCount = model.RecurrenceCount
            };

            _context.Appointments.Add(appointment);

            // Handle recurring appointments
            if (model.IsRecurring && model.RecurrenceCount > 0)
            {
                for (int i = 1; i <= model.RecurrenceCount; i++)
                {
                    var recurring = new Appointment
                    {
                        DoctorId = model.DoctorId,
                        PatientId = patientId,
                        HealthConcern = model.HealthConcern,
                        Symptoms = model.Symptoms,
                        StartTime = model.StartTime.AddDays(i * model.RecurrenceIntervalDays.Value),
                        EndTime = model.EndTime.AddDays(i * model.RecurrenceIntervalDays.Value),
                        Status = AppointmentStatus.Pending,
                        IsRecurring = true
                    };
                    if (await IsSlotAvailable(model.DoctorId, recurring.StartTime, recurring.EndTime))
                    {
                        _context.Appointments.Add(recurring);
                    }
                    else
                    {
                        _logger.LogWarning("Recurring slot unavailable for DoctorId: {DoctorId}, StartTime: {StartTime}", model.DoctorId, recurring.StartTime);
                        return new { success = false, message = $"Recurring slot at {recurring.StartTime} is unavailable." };
                    }
                }
            }

            try
            {
                // Save changes and notify clients
                await _context.SaveChangesAsync();
                await _hubContext.Clients.All.SendAsync("SlotLocked", model.DoctorId, model.StartTime);
                _logger.LogInformation("Appointment booked successfully for PatientId: {PatientId}, AppointmentId: {AppointmentId}", patientId, appointment.Id);
                return new { success = true, message = "Appointment booked successfully!" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving appointment for PatientId: {PatientId}, DoctorId: {DoctorId}", patientId, model.DoctorId);
                return new { success = false, message = "An error occurred while booking the appointment: " + ex.Message };
            }
        }

        // Adds or updates a note for an appointment
        public async Task<object> AddNoteAsync(int appointmentId, string content, string doctorId)
        {
            _logger.LogDebug("Adding note for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}, Content: {Content}", appointmentId, doctorId, content);

            // Validate note content
            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("Note content is empty for AppointmentId: {AppointmentId}", appointmentId);
                return new { success = false, message = "Note content cannot be empty." };
            }

            // Retrieve appointment
            var appointment = await _context.Appointments
                .Include(a => a.Note)
                .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId);

            if (appointment == null)
            {
                _logger.LogWarning("Appointment not found or unauthorized for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}", appointmentId, doctorId);
                return new { success = false, message = "Appointment not found or you are not authorized to modify it." };
            }

            try
            {
                // Add or update note
                if (appointment.Note == null)
                {
                    appointment.Note = new AppointmentNote
                    {
                        AppointmentId = appointmentId,
                        Content = content,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.AppointmentNotes.Add(appointment.Note);
                }
                else
                {
                    appointment.Note.Content = content;
                    appointment.Note.CreatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Note added successfully for AppointmentId: {AppointmentId}", appointmentId);
                return new { success = true, message = "Note saved successfully!", note = content };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving note for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}", appointmentId, doctorId);
                return new { success = false, message = "Failed to save note: " + ex.Message };
            }
        }

        // Updates the status of an appointment
        public async Task<object> UpdateStatusAsync(int appointmentId, AppointmentStatus status, string doctorId, string cancelNote = null)
        {
            _logger.LogDebug("Updating status for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}, Status: {Status}, CancelNote: {CancelNote}", appointmentId, doctorId, status, cancelNote);

            // Retrieve appointment
            var appointment = await _context.Appointments
                .Include(a => a.Note)
                .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId);

            if (appointment == null)
            {
                _logger.LogWarning("Appointment not found or unauthorized: {AppointmentId}, DoctorId: {DoctorId}", appointmentId, doctorId);
                return new { success = false, message = "Appointment not found or you are not authorized to modify it." };
            }

            // Validate cancellation note
            if (status == AppointmentStatus.Cancelled && string.IsNullOrWhiteSpace(cancelNote))
            {
                _logger.LogWarning("Cancellation note is required for AppointmentId: {AppointmentId}", appointmentId);
                return new { success = false, message = "A cancellation note is required when cancelling an appointment." };
            }

            try
            {
                // Update status and handle cancellation note
                appointment.Status = status;
                if (status == AppointmentStatus.Cancelled)
                {
                    if (appointment.Note == null)
                    {
                        appointment.Note = new AppointmentNote
                        {
                            AppointmentId = appointmentId,
                            Content = cancelNote,
                            CreatedAt = DateTime.UtcNow
                        };
                        _context.AppointmentNotes.Add(appointment.Note);
                    }
                    else
                    {
                        appointment.Note.Content = cancelNote;
                        appointment.Note.CreatedAt = DateTime.UtcNow;
                    }
                    await _hubContext.Clients.All.SendAsync("SlotReleased", appointment.DoctorId, appointment.StartTime);
                    _logger.LogInformation("Slot released for DoctorId: {DoctorId}, StartTime: {StartTime}", appointment.DoctorId, appointment.StartTime);
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Status updated successfully for AppointmentId: {AppointmentId}", appointmentId);
                return new { success = true, message = "Status updated successfully!", status = status.ToString(), note = cancelNote ?? appointment.Note?.Content };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating status for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}", appointmentId, doctorId);
                return new { success = false, message = "An error occurred while updating the appointment status: " + ex.Message };
            }
        }

        // Cancels an appointment for a patient
        public async Task<object> CancelAppointmentAsync(int appointmentId, string patientId)
        {
            _logger.LogDebug("Cancelling appointment for AppointmentId: {AppointmentId}, PatientId: {PatientId}", appointmentId, patientId);

            // Retrieve appointment
            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId);

            if (appointment == null)
            {
                _logger.LogWarning("Appointment not found or unauthorized: {AppointmentId}, PatientId: {PatientId}", appointmentId, patientId);
                return new { success = false, message = "Appointment not found or you are not authorized to cancel it." };
            }

            // Check if appointment can be cancelled
            if (appointment.Status != AppointmentStatus.Pending && appointment.Status != AppointmentStatus.Confirmed)
            {
                _logger.LogWarning("Cannot cancel appointment with status {Status} for AppointmentId: {AppointmentId}", appointment.Status, appointmentId);
                return new { success = false, message = "Only pending or confirmed appointments can be cancelled." };
            }

            try
            {
                // Update status and notify clients
                appointment.Status = AppointmentStatus.Cancelled;
                await _context.SaveChangesAsync();
                await _hubContext.Clients.All.SendAsync("SlotReleased", appointment.DoctorId, appointment.StartTime);
                _logger.LogInformation("Appointment cancelled successfully for AppointmentId: {AppointmentId}", appointmentId);
                return new { success = true, message = "Appointment cancelled successfully!" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelling appointment for AppointmentId: {AppointmentId}, PatientId: {PatientId}", appointmentId, patientId);
                return new { success = false, message = "An error occurred while cancelling the appointment: " + ex.Message };
            }
        }

        // Retrieves appointment details for rescheduling
        public async Task<PatientAppointmentViewModel> GetAppointmentForRescheduleAsync(int appointmentId, string patientId)
        {
            _logger.LogDebug("Fetching appointment for reschedule: AppointmentId: {AppointmentId}, PatientId: {PatientId}", appointmentId, patientId);

            // Retrieve appointment
            var appointment = await _context.Appointments
                .Include(a => a.Doctor)
                .FirstOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId);

            if (appointment == null)
            {
                _logger.LogWarning("Appointment not found or unauthorized: {AppointmentId}, PatientId: {PatientId}", appointmentId, patientId);
                return null;
            }

            // Return view model with appointment details
            return new PatientAppointmentViewModel
            {
                Id = appointment.Id,
                DoctorId = appointment.DoctorId,
                HealthConcern = appointment.HealthConcern,
                Symptoms = appointment.Symptoms,
                StartTime = appointment.StartTime,
                EndTime = appointment.EndTime,
                IsRecurring = appointment.IsRecurring,
                RecurrenceIntervalDays = appointment.RecurrenceIntervalDays,
                RecurrenceCount = appointment.RecurrenceCount
            };
        }

        // Reschedules an existing appointment
        public async Task<object> RescheduleAppointmentAsync(PatientAppointmentViewModel model, string patientId)
        {
            _logger.LogDebug("Rescheduling appointment for AppointmentId: {AppointmentId}, PatientId: {PatientId}", model.Id, patientId);

            // Retrieve appointment
            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == model.Id && a.PatientId == patientId);

            if (appointment == null)
            {
                _logger.LogWarning("Appointment not found or unauthorized: {AppointmentId}, PatientId: {PatientId}", model.Id, patientId);
                return new { success = false, message = "Appointment not found or you are not authorized to modify it." };
            }

            // Check slot availability
            if (!await IsSlotAvailable(model.DoctorId, model.StartTime, model.EndTime, model.Id))
            {
                _logger.LogWarning("Selected time slot unavailable for DoctorId: {DoctorId}, StartTime: {StartTime}", model.DoctorId, model.StartTime);
                return new { success = false, message = "Selected time slot is unavailable." };
            }

            try
            {
                // Notify clients of released slot
                await _hubContext.Clients.All.SendAsync("SlotReleased", appointment.DoctorId, appointment.StartTime);
                // Update appointment details
                appointment.DoctorId = model.DoctorId;
                appointment.HealthConcern = model.HealthConcern;
                appointment.Symptoms = model.Symptoms;
                appointment.StartTime = model.StartTime;
                appointment.EndTime = model.EndTime;
                appointment.Status = AppointmentStatus.Pending;

                await _context.SaveChangesAsync();
                await _hubContext.Clients.All.SendAsync("SlotLocked", model.DoctorId, model.StartTime);
                _logger.LogInformation("Appointment rescheduled successfully for AppointmentId: {AppointmentId}", model.Id);
                return new { success = true, message = "Appointment rescheduled successfully!" };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error rescheduling appointment for AppointmentId: {AppointmentId}, PatientId: {PatientId}", model.Id, patientId);
                return new { success = false, message = "An error occurred while rescheduling the appointment: " + ex.Message };
            }
        }

        // Checks if a time slot is available for booking
        private async Task<bool> IsSlotAvailable(string doctorId, DateTime startTime, DateTime endTime, int? excludeAppointmentId = null)
        {
            _logger.LogDebug("Checking slot availability for DoctorId: {DoctorId}, StartTime: {StartTime}, EndTime: {EndTime}, ExcludeAppointmentId: {ExcludeAppointmentId}", doctorId, startTime, endTime, excludeAppointmentId);

            // Retrieve doctor's schedule
            var schedule = await _context.DoctorSchedules
                .Where(ds => ds.DoctorId == doctorId && ds.DayOfWeek == startTime.DayOfWeek && !ds.IsHoliday)
                .FirstOrDefaultAsync();

            // Check against default hours if no schedule exists
            if (schedule == null)
            {
                _logger.LogWarning("No schedule found for DoctorId: {DoctorId}, using default hours 9:00-17:00", doctorId);
                if (startTime.TimeOfDay < new TimeSpan(9, 0, 0) || endTime.TimeOfDay > new TimeSpan(17, 0, 0))
                {
                    return false;
                }
            }
            else if (startTime.TimeOfDay < schedule.StartTime || endTime.TimeOfDay > schedule.EndTime ||
                (schedule.LunchStart.HasValue && schedule.LunchEnd.HasValue &&
                 startTime.TimeOfDay >= schedule.LunchStart.Value && endTime.TimeOfDay <= schedule.LunchEnd.Value))
            {
                _logger.LogWarning("Slot outside schedule or during lunch for DoctorId: {DoctorId}", doctorId);
                return false;
            }

            // Check for overlapping appointments
            var existingAppointments = await _context.Appointments
                .Where(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled &&
                            a.StartTime.Date == startTime.Date &&
                            (excludeAppointmentId == null || a.Id != excludeAppointmentId))
                .ToListAsync();

            if (existingAppointments.Any(a => (startTime < a.EndTime && endTime > a.StartTime)))
            {
                _logger.LogWarning("Slot unavailable due to overlapping appointment for DoctorId: {DoctorId}", doctorId);
                return false;
            }

            // Check daily appointment limit
            var dailyAppointments = existingAppointments.Count(a => a.StartTime.Date == startTime.Date);
            if (dailyAppointments >= 8)
            {
                _logger.LogWarning("Slot unavailable due to daily appointment limit reached for DoctorId: {DoctorId}", doctorId);
                return false;
            }

            _logger.LogDebug("Slot is available for DoctorId: {DoctorId}, StartTime: {StartTime}", doctorId, startTime);
            return true;
        }
    }
}