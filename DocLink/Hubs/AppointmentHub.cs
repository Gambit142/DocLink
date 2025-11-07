using Microsoft.AspNetCore.SignalR;

namespace DocLink.Hubs
{
    public class AppointmentHub : Hub
    {
        public async Task LockSlot(string doctorId, DateTime startTime)
        {
            await Clients.All.SendAsync("SlotLocked", doctorId, startTime);
        }

        public async Task ReleaseSlot(string doctorId, DateTime startTime)
        {
            await Clients.All.SendAsync("SlotReleased", doctorId, startTime);
        }
    }
}