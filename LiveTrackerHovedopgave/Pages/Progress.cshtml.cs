using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LiveTrackerHovedopgave.Pages;

public class ProgressModel : PageModel
{
    private readonly IBundleRepository bundleRepository;

    public ProgressModel(IBundleRepository bundleRepository)
    {
        this.bundleRepository = bundleRepository;
    }

    // Den valgte save. Læses fra adressen, fx /Progress?SaveFolderName=Farm_123456789
    [BindProperty(SupportsGet = true)]
    public string SaveFolderName { get; set; } = "Lovegood_449681413";

    public List<Save> Saves { get; set; } = new List<Save>();

    public List<GoldenScroll> Rooms { get; set; } = new List<GoldenScroll>();

    public void OnGet()
    {
        Saves = Save.GetAll();
        Rooms = bundleRepository.GetAll(SaveFolderName);
    }
}
