using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LiveTrackerHovedopgave.Pages
{
    public class RoomsModel : PageModel
    {
        private readonly IBundleRepository _bundleRepository;

        [BindProperty(SupportsGet = true)]
        public string SaveFolderName { get; set; } = "Lovegood_449681413";

        [BindProperty(SupportsGet = true)]
        public string? RoomName { get; set; }

        public List<GoldenScroll> Rooms { get; private set; } = new List<GoldenScroll>();

        public GoldenScroll? SelectedRoom { get; private set; }

        public RoomsModel(IBundleRepository bundleRepository)
        {
            _bundleRepository = bundleRepository;
        }

        public void OnGet()
        {
            Rooms = _bundleRepository.GetAll(SaveFolderName);
            SelectedRoom = FindSelectedRoom();
        }

        public bool IsSelected(GoldenScroll room)
        {
            if (SelectedRoom == null)
            {
                return false;
            }
            return room.RoomName == SelectedRoom.RoomName;
        }

        private GoldenScroll? FindSelectedRoom()
        {
            foreach (GoldenScroll room in Rooms)
            {
                if (room.RoomName == RoomName)
                {
                    return room;
                }
            }

            if (Rooms.Count > 0)
            {
                return Rooms[0];
            }
            return null;
        }
    }
}
