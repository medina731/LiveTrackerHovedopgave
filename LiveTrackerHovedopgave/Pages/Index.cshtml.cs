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
        public string SaveFolderName { get; set; } = "Lovegood_449681413";

        private static readonly List<string> GoldenScrollNavne = new List<string>
        {
            "Pantry", "Crafts Room", "Fish Tank", "Boiler Room", "Vault", "Bulletin Board"
        };

        public List<Save> Saves { get; set; } = new List<Save>();
        public List<GoldenScroll> Rooms { get; set; } = new List<GoldenScroll>();

        public IndexModel(IBundleRepository repository)
        {
            _repository = repository;
        }

        public void OnGet()
        {
            Saves = Save.GetAll();
            List<GoldenScroll> alleRum = _repository.GetAll(SaveFolderName);
            Rooms = alleRum.Where(r => GoldenScrollNavne.Contains(r.RoomName)).ToList();
        }
    }
}