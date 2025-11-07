using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DocLink.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocLink.Services
{
    // Service for managing doctor-related operations
    public class DoctorService : IDoctorService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DoctorService> _logger;

        // Constructor to initialize dependencies
        public DoctorService(ApplicationDbContext context, ILogger<DoctorService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Retrieves list of doctors, optionally filtered by health concern
        public async Task<List<object>> GetDoctorsAsync(HealthConcern? healthConcern = null)
        {
            _logger.LogInformation("Fetching doctors with HealthConcern: {HealthConcern}", healthConcern);
            try
            {
                // Query to join Users, UserRoles, and Roles to find doctors
                var query = _context.Users
                    .Join(_context.UserRoles, u => u.Id, ur => ur.UserId, (u, ur) => new { User = u, UserRole = ur })
                    .Join(_context.Roles, ur => ur.UserRole.RoleId, r => r.Id, (ur, r) => new { ur.User, RoleName = r.Name })
                    .Where(ur => ur.RoleName == "Doctor");

                // Apply health concern filter
                if (healthConcern.HasValue)
                {
                    string speciality = healthConcern.Value switch
                    {
                        HealthConcern.GeneralHealth => "General Practitioner",
                        HealthConcern.Cardiology => "Cardiologist",
                        HealthConcern.Neurology => "Neurologist",
                        HealthConcern.Pulmonology => "Pulmonologist",
                        HealthConcern.OrthopedicSurgery => "Orthopedic Surgeon",
                        HealthConcern.Pediatrics => "Pediatrician",
                        HealthConcern.Dermatology => "Dermatologist",
                        HealthConcern.Gastroenterology => "Gastroenterologist",
                        HealthConcern.Gynaecology => "Gynaecologist",
                        _ => throw new ArgumentException("Invalid HealthConcern value")
                    };
                    query = query.Where(ur => ur.User.Speciality == speciality);
                }

                // Select doctor details
                var doctors = await query
                    .Select(ur => new { ur.User.Id, ur.User.FullName, ur.User.Speciality })
                    .ToListAsync<object>();
                _logger.LogInformation("Fetched {Count} doctors", doctors.Count);
                return doctors;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching doctors for HealthConcern: {HealthConcern}", healthConcern);
                throw;
            }
        }
    }
}