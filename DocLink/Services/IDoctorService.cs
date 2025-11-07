using System.Collections.Generic;
using System.Threading.Tasks;
using DocLink.Models;

namespace DocLink.Services
{
    public interface IDoctorService
    {
        Task<List<object>> GetDoctorsAsync(HealthConcern? healthConcern = null);
    }
}