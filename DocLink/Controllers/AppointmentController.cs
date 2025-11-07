using System;
using System.Threading.Tasks;
using DocLink.Models;
using DocLink.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using DocLink.Services;

namespace DocLink.Controllers
{
    // Restrict access to authenticated users
    [Authorize]
    public class AppointmentController : Controller
    {
        // Private fields for dependency injection
        private readonly IAppointmentService _appointmentService;
        private readonly IScheduleService _scheduleService;
        private readonly IDashboardService _dashboardService;
        private readonly IDoctorService _doctorService;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<AppointmentController> _logger;

        // Constructor to initialize dependencies
        public AppointmentController(
            IAppointmentService appointmentService,
            IScheduleService scheduleService,
            IDashboardService dashboardService,
            IDoctorService doctorService,
            UserManager<User> userManager,
            ILogger<AppointmentController> logger)
        {
            _appointmentService = appointmentService;
            _scheduleService = scheduleService;
            _dashboardService = dashboardService;
            _doctorService = doctorService;
            _userManager = userManager;
            _logger = logger;
        }

        // GET: Load page for booking an appointment (Patient Only)
        [HttpGet]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> BookAppointment(HealthConcern? healthConcern = null)
        {
            // Log loading of BookAppointment page
            _logger.LogInformation("Loading BookAppointment page with HealthConcern: {HealthConcern}", healthConcern);
            // Populate ViewBag with doctors and health concerns
            ViewBag.Doctors = await _doctorService.GetDoctorsAsync(healthConcern);
            ViewBag.HealthConcerns = Enum.GetValues(typeof(HealthConcern)).Cast<HealthConcern>();
            // Return view with new view model
            return View(new PatientAppointmentViewModel());
        }

        // POST: Process appointment booking (Patient Only)
        [HttpPost]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> BookAppointment(PatientAppointmentViewModel model)
        {
            // Log booking attempt
            _logger.LogInformation("Processing BookAppointment POST for DoctorId: {DoctorId}, StartTime: {StartTime}", model.DoctorId, model.StartTime);
            try
            {
                // Remove DoctorName from model state validation
                ModelState.Remove("DoctorName");
                // Check model state validity
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).ToList();
                    _logger.LogWarning("ModelState invalid: {Errors}", string.Join("; ", errors));
                    ViewBag.Doctors = await _doctorService.GetDoctorsAsync(model.HealthConcern);
                    ViewBag.HealthConcerns = Enum.GetValues(typeof(HealthConcern)).Cast<HealthConcern>();
                    return Json(new { success = false, message = "Please correct the errors in the form: " + string.Join("; ", errors) });
                }

                // Get current patient ID
                var patientId = _userManager.GetUserId(User);
                // Book appointment using service
                var result = await _appointmentService.BookAppointmentAsync(model, patientId);
                return Json(result);
            }
            catch (Exception ex)
            {
                // Log error during booking
                _logger.LogError(ex, "Error booking appointment for DoctorId: {DoctorId}, StartTime: {StartTime}", model.DoctorId, model.StartTime);
                return Json(new { success = false, message = "An error occurred while booking the appointment: " + ex.Message });
            }
        }

        // GET: Fetch available appointment slots (Patient Only)
        [HttpGet]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> GetAvailableSlots(string doctorId, string date)
        {
            // Log fetching of available slots
            _logger.LogInformation("Fetching available slots for DoctorId: {DoctorId}, Date: {Date}", doctorId, date);
            try
            {
                // Retrieve available slots from service
                var slots = await _scheduleService.GetAvailableSlotsAsync(doctorId, date);
                return Json(slots);
            }
            catch (Exception ex)
            {
                // Log error fetching slots
                _logger.LogError(ex, "Error fetching available slots for DoctorId: {DoctorId}, Date: {Date}", doctorId, date);
                return Json(new { success = false, message = "An error occurred while fetching available slots: " + ex.Message });
            }
        }

        // GET: Load patient dashboard (Patient Only)
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> PatientDashboard()
        {
            // Get current patient ID
            var patientId = _userManager.GetUserId(User);
            // Log loading of patient dashboard
            _logger.LogInformation("Loading PatientDashboard for user {PatientId}", patientId);
            try
            {
                // Retrieve patient profile from service
                var profile = await _dashboardService.GetPatientProfileAsync(patientId);
                if (profile == null)
                {
                    _logger.LogWarning("No profile found for user {PatientId}", patientId);
                    return Json(new { success = false, message = "No profile found for user." });
                }
                return View(profile);
            }
            catch (Exception ex)
            {
                // Log error loading dashboard
                _logger.LogError(ex, "Error loading PatientDashboard for user {PatientId}", patientId);
                return Json(new { success = false, message = "An error occurred while loading your dashboard: " + ex.Message });
            }
        }

        // GET: Load doctor dashboard with optional filters (Doctor Only)
        [Authorize(Policy = "DoctorOnly")]
        public async Task<IActionResult> DoctorDashboard(string dateFilter = null, string patientName = null, string visitType = null)
        {
            // Get current doctor ID
            var doctorId = _userManager.GetUserId(User);
            // Log loading of doctor dashboard
            _logger.LogInformation("Loading DoctorDashboard for DoctorId: {DoctorId}", doctorId);
            try
            {
                // Retrieve doctor appointments with filters
                var appointments = await _dashboardService.GetDoctorAppointmentsAsync(doctorId, dateFilter, patientName, visitType);
                // Populate ViewBag with categorized appointments
                ViewBag.TodayAppointments = appointments.Where(a => a.StartTime.Date == DateTime.Today).ToList();
                ViewBag.UpcomingAppointments = appointments.Where(a => a.StartTime.Date > DateTime.Today && a.Status != AppointmentStatus.Cancelled).ToList();
                ViewBag.CancelledAppointments = appointments.Where(a => a.Status == AppointmentStatus.Cancelled).ToList();
                return View(appointments);
            }
            catch (Exception ex)
            {
                // Log error loading dashboard
                _logger.LogError(ex, "Error loading DoctorDashboard for DoctorId: {DoctorId}", doctorId);
                TempData["ErrorMessage"] = "An error occurred while loading your dashboard: " + ex.Message;
                return View(new List<DoctorAppointmentViewModel>());
            }
        }

        // POST: Add a note to an appointment (Doctor Only)
        [Authorize(Policy = "DoctorOnly")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddNote(int appointmentId, string content)
        {
            // Log note addition request
            _logger.LogInformation("Received AddNote request for AppointmentId: {AppointmentId}, DoctorId: {DoctorId}, Content: {Content}", appointmentId, _userManager.GetUserId(User), content);
            try
            {
                // Validate note content
                if (string.IsNullOrWhiteSpace(content))
                {
                    _logger.LogWarning("Note content is empty for AppointmentId: {AppointmentId}", appointmentId);
                    return Json(new { success = false, message = "Note content cannot be empty." });
                }

                // Get current doctor ID
                var doctorId = _userManager.GetUserId(User);
                // Add note using service
                var result = await _appointmentService.AddNoteAsync(appointmentId, content, doctorId);
                _logger.LogInformation("AddNote result for AppointmentId: {AppointmentId}: {Result}", appointmentId, result);
                return Json(result);
            }
            catch (Exception ex)
            {
                // Log error adding note
                _logger.LogError(ex, "Error adding note for AppointmentId: {AppointmentId}", appointmentId);
                return Json(new { success = false, message = "An error occurred while adding the note: " + ex.Message });
            }
        }

        // POST: Update appointment status (Doctor Only)
        [Authorize(Policy = "DoctorOnly")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int appointmentId, AppointmentStatus status, string cancelNote = null)
        {
            // Log status update request
            _logger.LogInformation("Updating status for AppointmentId: {AppointmentId} to {Status}, CancelNote: {CancelNote}", appointmentId, status, cancelNote);
            try
            {
                // Get current doctor ID
                var doctorId = _userManager.GetUserId(User);
                // Update status using service
                var result = await _appointmentService.UpdateStatusAsync(appointmentId, status, doctorId, cancelNote);
                return Json(result);
            }
            catch (Exception ex)
            {
                // Log error updating status
                _logger.LogError(ex, "Error updating status for AppointmentId: {AppointmentId}", appointmentId);
                return Json(new { success = false, message = "An error occurred while updating the appointment status: " + ex.Message });
            }
        }

        // POST: Cancel an appointment (Patient Only)
        [Authorize(Policy = "PatientOnly")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelAppointment(int appointmentId)
        {
            // Log cancellation request
            _logger.LogInformation("Received CancelAppointment request for AppointmentId: {AppointmentId}, PatientId: {PatientId}", appointmentId, _userManager.GetUserId(User));
            try
            {
                // Get current patient ID
                var patientId = _userManager.GetUserId(User);
                // Cancel appointment using service
                var result = await _appointmentService.CancelAppointmentAsync(appointmentId, patientId);
                return Json(result);
            }
            catch (Exception ex)
            {
                // Log error cancelling appointment
                _logger.LogError(ex, "Error cancelling appointment for AppointmentId: {AppointmentId}", appointmentId);
                return Json(new { success = false, message = "An error occurred while cancelling the appointment: " + ex.Message });
            }
        }

        // GET: Load page for rescheduling an appointment (Patient Only)
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> Reschedule(int id)
        {
            // Log reschedule page loading
            _logger.LogInformation("Loading Reschedule page for AppointmentId: {AppointmentId}", id);
            try
            {
                // Get current patient ID
                var patientId = _userManager.GetUserId(User);
                // Retrieve appointment for rescheduling
                var model = await _appointmentService.GetAppointmentForRescheduleAsync(id, patientId);
                if (model == null)
                {
                    _logger.LogWarning("Appointment not found or unauthorized: {AppointmentId}", id);
                    return Json(new { success = false, message = "Appointment not found or unauthorized." });
                }
                // Populate ViewBag with doctors and health concerns
                ViewBag.Doctors = await _doctorService.GetDoctorsAsync();
                ViewBag.HealthConcerns = Enum.GetValues(typeof(HealthConcern)).Cast<HealthConcern>();
                return View(model);
            }
            catch (Exception ex)
            {
                // Log error loading reschedule page
                _logger.LogError(ex, "Error loading Reschedule page for AppointmentId: {AppointmentId}", id);
                return Json(new { success = false, message = "An error occurred while loading the reschedule page: " + ex.Message });
            }
        }

        // POST: Process appointment rescheduling (Patient Only)
        [HttpPost]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> Reschedule(PatientAppointmentViewModel model)
        {
            // Log rescheduling attempt
            _logger.LogInformation("Processing Reschedule POST for AppointmentId: {AppointmentId}", model.Id);
            try
            {
                // Remove DoctorName from model state validation
                ModelState.Remove("DoctorName");
                // Check model state validity
                if (!ModelState.IsValid)
                {
                    _logger.LogWarning("ModelState invalid: {Errors}", string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                    ViewBag.Doctors = await _doctorService.GetDoctorsAsync();
                    ViewBag.HealthConcerns = Enum.GetValues(typeof(HealthConcern)).Cast<HealthConcern>();
                    return Json(new { success = false, message = "Please correct the errors in the form: " + string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)) });
                }

                // Get current patient ID
                var patientId = _userManager.GetUserId(User);
                // Reschedule appointment using service
                var result = await _appointmentService.RescheduleAppointmentAsync(model, patientId);
                return Json(result);
            }
            catch (Exception ex)
            {
                // Log error rescheduling appointment
                _logger.LogError(ex, "Error rescheduling appointment for AppointmentId: {AppointmentId}", model.Id);
                return Json(new { success = false, message = "An error occurred while rescheduling the appointment: " + ex.Message });
            }
        }


        [Authorize(Policy = "PatientOnly")]
        [HttpGet]
        public async Task<IActionResult> GetPatientAppointments()
        {
            try
            {
                var patientId = _userManager.GetUserId(User);
                var appointments = await _dashboardService.GetPatientAppointmentsAsync(patientId);
                var calendarEvents = appointments.Select(a => new
                {
                    id = a.Id,
                    start = a.StartTime.ToString("o"),
                    end = a.EndTime.ToString("o"),
                    title = $"{a.DoctorName} - {a.HealthConcern}",
                    extendedProps = new
                    {
                        status = a.Status.ToString(),
                        doctorName = a.DoctorName,
                        healthConcern = a.HealthConcern,
                        symptoms = a.Symptoms ?? "None"
                    }
                });
                return Json(calendarEvents);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching patient appointments for PatientId: {PatientId}", _userManager.GetUserId(User));
                return Json(new { success = false, message = "An error occurred while fetching appointments: " + ex.Message });
            }
        }


        // GET: Load doctor schedule page (Doctor Only)
        [Authorize(Policy = "DoctorOnly")]
        public IActionResult Schedule()
        {
            // Log loading of schedule page
            _logger.LogInformation("Loading Schedule page for DoctorId: {DoctorId}", _userManager.GetUserId(User));
            // Create view model with doctor ID
            var model = new DoctorScheduleViewModel
            {
                DoctorId = _userManager.GetUserId(User)
            };
            return View(model);
        }

        // POST: Process doctor schedule submission (Doctor Only)
        [HttpPost]
        [Authorize(Policy = "DoctorOnly")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Schedule(DoctorScheduleViewModel model)
        {
            // Log schedule submission
            _logger.LogInformation("Processing Schedule POST for DoctorId: {DoctorId}, DayOfWeek: {DayOfWeek}", model.DoctorId, model.DayOfWeek);
            try
            {
                // Check model state validity
                if (!ModelState.IsValid)
                {
                    _logger.LogWarning("ModelState invalid: {Errors}", string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                    TempData["ErrorMessage"] = "Please correct the errors in the form.";
                    return View(model);
                }

                // Validate time inputs
                if (model.StartTime >= model.EndTime)
                {
                    _logger.LogWarning("Invalid schedule: StartTime {StartTime} must be before EndTime {EndTime}", model.StartTime, model.EndTime);
                    TempData["ErrorMessage"] = "Start time must be before end time.";
                    return View(model);
                }

                // Validate lunch break times if provided
                if (model.LunchStart.HasValue && model.LunchEnd.HasValue)
                {
                    if (model.LunchStart >= model.LunchEnd || model.LunchStart < model.StartTime || model.LunchEnd > model.EndTime)
                    {
                        _logger.LogWarning("Invalid lunch break: LunchStart {LunchStart}, LunchEnd {LunchEnd}", model.LunchStart, model.LunchEnd);
                        TempData["ErrorMessage"] = "Lunch break must be within working hours and valid.";
                        return View(model);
                    }
                }

                // Verify doctor ID matches current user
                if (model.DoctorId != _userManager.GetUserId(User))
                {
                    _logger.LogWarning("Unauthorized DoctorId: {DoctorId}", model.DoctorId);
                    TempData["ErrorMessage"] = "Unauthorized action.";
                    return View(model);
                }

                // Add schedule using service
                await _scheduleService.AddScheduleAsync(model, model.DoctorId);
                TempData["SuccessMessage"] = $"Schedule for {model.DayOfWeek} updated successfully!";
                // Redirect to DoctorDashboard
                return RedirectToAction("DoctorDashboard");
            }
            catch (Exception ex)
            {
                // Log error updating schedule
                _logger.LogError(ex, "Error adding schedule for DoctorId: {DoctorId}", model.DoctorId);
                TempData["ErrorMessage"] = "An error occurred while updating the schedule: " + ex.Message;
                return View(model);
            }
        }

        // GET: Fetch doctor appointments for calendar (Doctor Only)
        [HttpGet]
        [Authorize(Policy = "DoctorOnly")]
        public async Task<IActionResult> GetDoctorAppointments()
        {
            // Log fetching of appointments
            _logger.LogInformation("Fetching appointments for DoctorId: {DoctorId}", _userManager.GetUserId(User));
            try
            {
                // Get current doctor ID
                var doctorId = _userManager.GetUserId(User);
                // Retrieve calendar appointments
                var appointments = await _dashboardService.GetDoctorCalendarAppointmentsAsync(doctorId);
                return Json(appointments);
            }
            catch (Exception ex)
            {
                // Log error fetching appointments
                _logger.LogError(ex, "Error fetching appointments for DoctorId: {DoctorId}", _userManager.GetUserId(User));
                return Json(new { success = false, message = "An error occurred while fetching appointments: " + ex.Message });
            }
        }

        // GET: Fetch doctors by health concern (Patient Only)
        [HttpGet]
        [Authorize(Policy = "PatientOnly")]
        public async Task<IActionResult> GetDoctorsByHealthConcern(HealthConcern healthConcern)
        {
            // Log fetching of doctors
            _logger.LogInformation("Fetching doctors for HealthConcern: {HealthConcern}", healthConcern);
            try
            {
                // Retrieve doctors based on health concern
                var doctors = await _doctorService.GetDoctorsAsync(healthConcern);
                return Json(doctors);
            }
            catch (Exception ex)
            {
                // Log error fetching doctors
                _logger.LogError(ex, "Error fetching doctors for HealthConcern: {HealthConcern}", healthConcern);
                return Json(new { success = false, message = "An error occurred while fetching doctors: " + ex.Message });
            }
        }
    }
}