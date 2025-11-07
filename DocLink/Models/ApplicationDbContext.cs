using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace DocLink.Models
{
    public class ApplicationDbContext : IdentityDbContext<User>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<DoctorSchedule> DoctorSchedules { get; set; }
        public DbSet<Appointment> Appointments { get; set; }
        public DbSet<AppointmentNote> AppointmentNotes { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                // Get the connection string from the current configuration
                var connectionString = Database.GetDbConnection().ConnectionString;

                // Only backup if there are pending migrations
                if (Database.GetPendingMigrations().Any())
                {
                    try
                    {
                        PerformDatabaseBackup(connectionString).Wait();
                    }
                    catch (Exception ex)
                    {
                        // Log the error but don't stop the application
                        Console.WriteLine($"Database backup failed: {ex.Message}");
                    }
                }

                // Continue with normal configuration
                base.OnConfiguring(optionsBuilder);
            }
        }

        private async Task PerformDatabaseBackup(string connectionString)
        {
            // Configure backup path (consider using environment variables in production)
            var backupPath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "DatabaseBackups",
                $"DocLink_Backup_{DateTime.Now:yyyyMMddHHmmss}.bak");

            // Ensure the backup directory exists
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath));

            using (var connection = new SqlConnection(connectionString))
            {
                await connection.OpenAsync();

                // Create the backup command
                var backupCommand = $@"
                    BACKUP DATABASE [{connection.Database}] 
                    TO DISK = '{backupPath}' 
                    WITH INIT, STATS=10, 
                    NAME = '{connection.Database} Full Backup', 
                    DESCRIPTION = 'Automatic backup before migration'";

                using (var command = new SqlCommand(backupCommand, connection))
                {
                    await command.ExecuteNonQueryAsync();
                    Console.WriteLine($"Database backup completed successfully at: {backupPath}");
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Configure relationships
            builder.Entity<Appointment>()
                .HasOne(a => a.Doctor)
                .WithMany(d => d.DoctorAppointments)
                .HasForeignKey(a => a.DoctorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Appointment>()
                .HasOne(a => a.Patient)
                .WithMany(p => p.PatientAppointments)
                .HasForeignKey(a => a.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Appointment>()
                .HasOne(a => a.Note)
                .WithOne(n => n.Appointment)
                .HasForeignKey<AppointmentNote>(n => n.AppointmentId);

            // Add indexes for performance
            builder.Entity<Appointment>()
                .HasIndex(a => new { a.DoctorId, a.StartTime, a.EndTime });

            builder.Entity<DoctorSchedule>()
                .HasIndex(ds => new { ds.DoctorId, ds.DayOfWeek });

            // Configure User entity
            builder.Entity<User>()
                .Property(u => u.HasChangedPassword)
                .HasDefaultValue(false);

            builder.Entity<IdentityRole>().HasData(
                new IdentityRole { Id = "1", Name = "Admin", NormalizedName = "ADMIN" },
                new IdentityRole { Id = "2", Name = "Doctor", NormalizedName = "DOCTOR" },
                new IdentityRole { Id = "3", Name = "Patient", NormalizedName = "PATIENT" }
            );
        }
    }
}