using DocLink.Models;
using DocLink.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Threading.Tasks;

namespace DocLink
{
    public class DbInitializer
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ILogger<DbInitializer> _logger;

        public DbInitializer(
            ApplicationDbContext context,
            UserManager<User> userManager,
            RoleManager<IdentityRole> roleManager,
            ILogger<DbInitializer> logger)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        public async Task InitializeAsync()
        {
            await _context.Database.EnsureCreatedAsync();

            // Create the Doctor role if it doesn't exist
            if (!await _roleManager.RoleExistsAsync("Doctor"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Doctor"));
                _logger.LogInformation("Created 'Doctor' role.");
            }

            // Seed doctors from JSON
            try
            {
                var jsonPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "doctors.json");
                if (!File.Exists(jsonPath))
                {
                    _logger.LogError("doctors.json file not found at {Path}", jsonPath);
                    return;
                }

                var json = await File.ReadAllTextAsync(jsonPath);
                var doctors = JsonSerializer.Deserialize<List<DoctorSeedModel>>(json);
                if (doctors == null || !doctors.Any())
                {
                    _logger.LogWarning("No doctors found in doctors.json or deserialization failed.");
                    return;
                }

                foreach (var doctor in doctors)
                {
                    // Check if user already exists
                    var existingUser = await _userManager.FindByIdAsync(doctor.Id) ?? await _userManager.FindByEmailAsync(doctor.Email);
                    if (existingUser != null)
                    {
                        _logger.LogInformation("User with ID {Id} or Email {Email} already exists. Skipping.", doctor.Id, doctor.Email);
                        continue;
                    }

                    var user = new User
                    {
                        Id = doctor.Id,
                        UserName = doctor.UserName,
                        Email = doctor.Email,
                        NormalizedEmail = doctor.Email.ToUpperInvariant(),
                        NormalizedUserName = doctor.UserName.ToUpperInvariant(),
                        Phone = doctor.PhoneNumber,
                        FullName = doctor.FullName,
                        Speciality = doctor.Speciality,
                        ProfileImageUrl = doctor.ProfileImageUrl,
                        ProfessionalSummary = doctor.ProfessionalSummary,
                        TwoFactorEnabled = false,
                        EmailConfirmed = true,
                        HasChangedPassword = false // Set to false for default password
                    };

                    // Create user with a default password
                    var result = await _userManager.CreateAsync(user, "Doctor@123");
                    if (!result.Succeeded && result.Errors.Any(e => e.Code == "DuplicateUserName"))
                    {
                        _logger.LogWarning("Username {UserName} already exists. Skipping user creation.", doctor.UserName);
                        continue;
                    }

                    if (!result.Succeeded)
                    {
                        _logger.LogError("Failed to create user {Email}. Errors: {Errors}", doctor.Email, string.Join("; ", result.Errors.Select(e => e.Description)));
                        continue;
                    }

                    // Assign Doctor role
                    var roleResult = await _userManager.AddToRoleAsync(user, "Doctor");
                    if (!roleResult.Succeeded)
                    {
                        _logger.LogError("Failed to assign 'Doctor' role to user {Email}. Errors: {Errors}", doctor.Email, string.Join("; ", roleResult.Errors.Select(e => e.Description)));
                        continue;
                    }

                    // Generate and verify authenticator key
                    await _userManager.ResetAuthenticatorKeyAsync(user);
                    var authenticatorKey = await _userManager.GetAuthenticatorKeyAsync(user);
                    if (string.IsNullOrEmpty(authenticatorKey))
                    {
                        _logger.LogError("Failed to generate authenticator key for user {Email}", doctor.Email);
                        continue;
                    }
                    _logger.LogInformation("Generated authenticator key for user {Email}: {Key}", doctor.Email, authenticatorKey);

                    await _userManager.UpdateAsync(user);
                    _logger.LogInformation("Successfully seeded user {Email} with ID {Id}, Role: Doctor, 2FA Enabled: {TwoFactorEnabled}, AuthenticatorKey: {Key}, HasChangedPassword: {HasChangedPassword}",
                        doctor.Email, doctor.Id, user.TwoFactorEnabled, authenticatorKey, user.HasChangedPassword);
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Doctor seeding completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while seeding doctors from doctors.json.");
                throw;
            }
        }
    }
}