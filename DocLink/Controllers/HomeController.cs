using System.Diagnostics;
using DocLink.Models;
using DocLink.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;

namespace DocLink.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        // Constructor with dependency injection for logger, database context, and user manager
        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, UserManager<User> userManager)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
        }

        // Action to display the homepage with a limited list of doctors
        public async Task<IActionResult> Index()
        {
            // Fetch doctors with role "Doctor" from the database
            var doctors = await _context.Users
                .Join(_context.UserRoles,
                    user => user.Id,
                    userRole => userRole.UserId,
                    (user, userRole) => new { User = user, UserRole = userRole })
                .Join(_context.Roles,
                    ur => ur.UserRole.RoleId,
                    role => role.Id,
                    (ur, role) => new { ur.User, RoleName = role.Name })
                .Where(ur => ur.RoleName == "Doctor")
                .Select(ur => new DoctorViewModel
                {
                    Id = ur.User.Id,
                    FullName = ur.User.FullName,
                    Speciality = ur.User.Speciality,
                    ProfessionalSummary = ur.User.ProfessionalSummary,
                    ProfileImageUrl = ur.User.ProfileImageUrl
                })
                .Take(2)
                .ToListAsync();

            // Log the number of doctors fetched
            _logger.LogInformation("Fetched {Count} doctors for Index", doctors.Count);
            ViewBag.Doctors = doctors;
            return View();
        }

        // Action to display the full list of doctors
        public async Task<IActionResult> Doctors()
        {
            // Fetch all doctors with role "Doctor" from the database
            var doctors = await _context.Users
                .Join(_context.UserRoles,
                    user => user.Id,
                    userRole => userRole.UserId,
                    (user, userRole) => new { User = user, UserRole = userRole })
                .Join(_context.Roles,
                    ur => ur.UserRole.RoleId,
                    role => role.Id,
                    (ur, role) => new { ur.User, RoleName = role.Name })
                .Where(ur => ur.RoleName == "Doctor")
                .Select(ur => new DoctorViewModel
                {
                    Id = ur.User.Id,
                    FullName = ur.User.FullName,
                    Speciality = ur.User.Speciality,
                    ProfessionalSummary = ur.User.ProfessionalSummary,
                    ProfileImageUrl = ur.User.ProfileImageUrl
                })
                .ToListAsync();

            // Log the number of doctors fetched
            _logger.LogInformation("Fetched {Count} doctors for Doctors page", doctors.Count);
            return View(doctors);
        }

        // Action to display the Missions page
        public IActionResult Missions() => View();

        // Action to display the Services page
        public IActionResult Services() => View();

        // Action to display the Privacy page
        public IActionResult Privacy() => View();

        // Action to handle booking redirection based on user role
        [Authorize]
        public IActionResult BookAppointment()
        {
            // Redirect based on user role
            if (User.IsInRole("Patient"))
            {
                return RedirectToAction("BookAppointment", "Appointment");
            }
            else if (User.IsInRole("Doctor"))
            {
                return RedirectToAction("DoctorDashboard", "Appointment");
            }
            return RedirectToAction("Index");
        }

        // Action to handle error pages with custom messages
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error(int? statusCode = null)
        {
            // Set error message based on status code
            if (statusCode.HasValue)
            {
                ViewBag.ErrorMessage = statusCode switch
                {
                    404 => "The page you requested could not be found.",
                    500 => "An internal server error occurred.",
                    _ => "An unexpected error occurred."
                };
            }
            else
            {
                ViewBag.ErrorMessage = "An unexpected error occurred.";
            }

            return View();
        }
    }
}