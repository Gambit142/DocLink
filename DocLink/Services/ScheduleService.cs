using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocLink.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DocLink.ViewModels;

namespace DocLink.Services
{
    // Service for managing doctor schedules
    public class ScheduleService : IScheduleService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ScheduleService> _logger;

        // Constructor to initialize dependencies
        public ScheduleService(ApplicationDbContext context, ILogger<ScheduleService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Retrieves available appointment slots for a doctor on a specific date
        public async Task<object> GetAvailableSlotsAsync(string doctorId, string date)
        {
            // Validate date format
            if (!DateTime.TryParse(date, out var selectedDate))
            {
                _logger.LogWarning("Invalid date format: {Date}", date);
                return new { success = false, message = "Invalid date format." };
            }

            // Retrieve doctor's schedule
            var schedule = await _context.DoctorSchedules
                .Where(ds => ds.DoctorId == doctorId && ds.DayOfWeek == selectedDate.DayOfWeek && !ds.IsHoliday)
                .FirstOrDefaultAsync();

            var slots = new List<object>();
            DateTime startTime, endTime;

            // Set default hours if no schedule exists
            if (schedule == null)
            {
                _logger.LogWarning("No schedule found for DoctorId: {DoctorId}, DayOfWeek: {DayOfWeek}. Using default schedule.", doctorId, selectedDate.DayOfWeek);
                startTime = selectedDate.Date.AddHours(9);
                endTime = selectedDate.Date.AddHours(17);
            }
            else
            {
                startTime = selectedDate.Date.Add(schedule.StartTime);
                endTime = selectedDate.Date.Add(schedule.EndTime);
            }

            // Set lunch break times if applicable
            var lunchStart = schedule?.LunchStart.HasValue == true ? selectedDate.Date.Add(schedule.LunchStart.Value) : (DateTime?)null;
            var lunchEnd = schedule?.LunchEnd.HasValue == true ? selectedDate.Date.Add(schedule.LunchEnd.Value) : (DateTime?)null;

            // Filter out past times for current date
            var now = DateTime.UtcNow;
            if (selectedDate.Date == now.Date && startTime < now)
            {
                startTime = now.AddMinutes(60 - (now.Minute % 60)); // Round up to next hour
            }

            // Generate available slots
            while (startTime < endTime)
            {
                var slotEnd = startTime.AddHours(1); // 1-hour slots
                if (lunchStart.HasValue && lunchEnd.HasValue && startTime >= lunchStart.Value && startTime < lunchEnd.Value)
                {
                    startTime = slotEnd;
                    continue;
                }

                if (await IsSlotAvailable(doctorId, startTime, slotEnd))
                {
                    slots.Add(new
                    {
                        startTime = startTime.ToString("o"),
                        endTime = slotEnd.ToString("o")
                    });
                }
                else
                {
                    _logger.LogDebug("Slot unavailable: {StartTime} - {EndTime}", startTime, slotEnd);
                }
                startTime = slotEnd;
            }

            _logger.LogInformation("Found {Count} available slots for DoctorId: {DoctorId}, Date: {Date}", slots.Count, doctorId, date);
            return slots;
        }

        // Adds or updates a doctor's schedule
        public async Task AddScheduleAsync(DoctorScheduleViewModel model, string doctorId)
        {
            _logger.LogDebug("Adding/updating schedule for DoctorId: {DoctorId}, DayOfWeek: {DayOfWeek}", model.DoctorId, model.DayOfWeek);

            // Check for existing schedule
            var existingSchedule = await _context.DoctorSchedules
                .FirstOrDefaultAsync(ds => ds.DoctorId == model.DoctorId && ds.DayOfWeek == model.DayOfWeek);

            if (existingSchedule != null)
            {
                // Update existing schedule
                existingSchedule.StartTime = model.StartTime;
                existingSchedule.EndTime = model.EndTime;
                existingSchedule.LunchStart = model.LunchStart;
                existingSchedule.LunchEnd = model.LunchEnd;
                existingSchedule.IsHoliday = model.IsHoliday;
                _logger.LogInformation("Updated existing schedule for DoctorId: {DoctorId}, DayOfWeek: {DayOfWeek}", model.DoctorId, model.DayOfWeek);
            }
            else
            {
                // Create new schedule
                var schedule = new DoctorSchedule
                {
                    DoctorId = model.DoctorId,
                    DayOfWeek = model.DayOfWeek,
                    StartTime = model.StartTime,
                    EndTime = model.EndTime,
                    LunchStart = model.LunchStart,
                    LunchEnd = model.LunchEnd,
                    IsHoliday = model.IsHoliday
                };
                _context.DoctorSchedules.Add(schedule);
                _logger.LogInformation("Added new schedule for DoctorId: {DoctorId}, DayOfWeek: {DayOfWeek}", model.DoctorId, model.DayOfWeek);
            }

            await _context.SaveChangesAsync();
        }

        // Checks if a time slot is available
        private async Task<bool> IsSlotAvailable(string doctorId, DateTime startTime, DateTime endTime)
        {
            _logger.LogDebug("Checking slot availability for DoctorId: {DoctorId}, StartTime: {StartTime}, EndTime: {EndTime}", doctorId, startTime, endTime);

            // Retrieve doctor's schedule
            var schedule = await _context.DoctorSchedules
                .Where(ds => ds.DoctorId == doctorId && ds.DayOfWeek == startTime.DayOfWeek && !ds.IsHoliday)
                .FirstOrDefaultAsync();

            // Check against default hours if no schedule exists
            if (schedule == null)
            {
                if (startTime.TimeOfDay < new TimeSpan(9, 0, 0) || endTime.TimeOfDay > new TimeSpan(17, 0, 0))
                {
                    _logger.LogWarning("Slot outside default hours for DoctorId: {DoctorId}", doctorId);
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
                            a.StartTime.Date == startTime.Date)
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