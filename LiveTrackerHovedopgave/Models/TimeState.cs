using System.Collections.Concurrent;

namespace LiveTrackerHovedopgave.Models
{
    public class TimeState
    {
        public static ConcurrentDictionary<string, bool> IsNight = new();
    }
}
