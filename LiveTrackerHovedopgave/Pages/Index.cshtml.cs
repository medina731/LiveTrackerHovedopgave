using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LiveTrackerHovedopgave.Pages
{
    public class IndexModel : PageModel
    {
        private readonly IBundleRepository _repository;

        [BindProperty(SupportsGet = true)]
        public string SaveFolderName { get; set; } = "SQL_456489686";

        // All hardcoded saves, grouped by the user's name for the dropdown menu.
        public Dictionary<string, List<Save>> SavesByUser { get; private set; } = new Dictionary<string, List<Save>>();
        public bool IsNight => TimeState.IsNight.GetValueOrDefault(SaveFolderName ?? "");

        private static readonly List<string> GoldenScrollNames = new List<string>
        {
            "Pantry", "Crafts Room", "Fish Tank", "Boiler Room", "Vault", "Bulletin Board"
        };

        public List<GoldenScroll> Rooms { get; set; } = new List<GoldenScroll>();

        public IndexModel(IBundleRepository repository)
        {
            _repository = repository;
        }

        public void OnGet()
        {
            SavesByUser = GroupSavesByUser(Save.GetAll());

            List<GoldenScroll> allRooms = _repository.GetAll(SaveFolderName);
            Rooms = allRooms.Where(r => GoldenScrollNames.Contains(r.RoomName)).ToList();
        }

        private static Dictionary<string, List<Save>> GroupSavesByUser(List<Save> saves)
        {
            Dictionary<string, List<Save>> grouped = new Dictionary<string, List<Save>>();
            foreach (Save save in saves)
            {
                string userName = save.User.UserName;
                if (grouped.ContainsKey(userName) == false)
                {
                    grouped.Add(userName, new List<Save>());
                }
                grouped[userName].Add(save);
            }
            return grouped;
        }
    }
}