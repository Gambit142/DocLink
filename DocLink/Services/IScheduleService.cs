using System.Threading.Tasks;
using DocLink.ViewModels;

namespace DocLink.Services
{
    public interface IScheduleService
    {
        Task<object> GetAvailableSlotsAsync(string doctorId, string date);
        Task AddScheduleAsync(DoctorScheduleViewModel model, string doctorId);
    }
}