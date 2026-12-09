using System.Text;
using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LiveTrackerHovedopgave.Pages
{
    public class DetailModel : PageModel
    {
        private readonly IBundleRepository _bundleRepository;
        private readonly IWebHostEnvironment _environment;

        [BindProperty(SupportsGet = true)]
        public string SaveFolderName { get; set; } = "Lovegood_449681413";

        [BindProperty(SupportsGet = true)]
        public string? RoomName { get; set; }

        public List<GoldenScroll> Rooms { get; private set; } = new List<GoldenScroll>();

        public GoldenScroll? SelectedRoom { get; private set; }

        // Alle hardcodede saves, grupperet på brugerens navn til dropdown-menuen.
        public Dictionary<string, List<Save>> SavesByUser { get; private set; } = new Dictionary<string, List<Save>>();

        public DetailModel(IBundleRepository bundleRepository, IWebHostEnvironment environment)
        {
            _bundleRepository = bundleRepository;
            _environment = environment;
        }

        public void OnGet()
        {
            SavesByUser = GroupSavesByUser(Save.GetAll());
            Rooms = _bundleRepository.GetAll(SaveFolderName);
            SelectedRoom = FindSelectedRoom();
        }

        public bool IsSelectedSave(Save save)
        {
            return save.SaveFolderName == SaveFolderName;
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

        public bool IsSelected(GoldenScroll room)
        {
            if (SelectedRoom == null)
            {
                return false;
            }
            return room.RoomName == SelectedRoom.RoomName;
        }

        // Returnerer en sti til ikonet for en slot (til Url.Content), eller null hvis vi ikke har et billede.
        public string? GetItemImageUrl(Bundle bundle, BundleItemSlot slot)
        {
            string key = NormalizeName(slot.BundleItemName);

            // Nogle bundles har to slots med samme item (fx Large Egg). Den anden slot bruger
            // filen "Large_Egg (1).png", hvis den findes, ellers falder vi tilbage til "Large_Egg.png".
            int occurrence = CountEarlierSlotsWithSameName(bundle, slot, key);
            if (occurrence > 0)
            {
                string? variant = FindImage(key + occurrence);
                if (variant != null)
                {
                    return variant;
                }
            }

            string? image = FindImage(key);
            if (image != null)
            {
                return image;
            }

            // Vault-bundles hedder fx 2500_Bundle.png, og beløbet er antallet i slotten.
            return FindImage(slot.BundleItemQuantity + "bundle");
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

        private string? FindImage(string key)
        {
            if (key.Length == 0)
            {
                return null;
            }

            Dictionary<string, string> index = GetImageIndex();
            if (index.TryGetValue(key, out string? relativeUrl))
            {
                return "~/Asset_SDV/" + relativeUrl;
            }
            return null;
        }

        // Fælles Asset-mappe: wwwroot/Asset_SDV. Filerne beholder deres egne navne.
        // Vi læser mappen én gang og husker, hvilken fil hvert item har, så vi ikke skal
        // lede i mapperne for hver slot. Nye filer kræver en genstart af web-applikationen.
        private static readonly object _imageIndexLock = new object();
        private static Dictionary<string, string>? _imageIndex;

        private Dictionary<string, string> GetImageIndex()
        {
            lock (_imageIndexLock)
            {
                Dictionary<string, string>? index = _imageIndex;
                if (index == null)
                {
                    index = BuildImageIndex(Path.Combine(_environment.WebRootPath, "Asset_SDV"));
                    _imageIndex = index;
                }
                return index;
            }
        }

        private static Dictionary<string, string> BuildImageIndex(string assetRoot)
        {
            Dictionary<string, string> index = new Dictionary<string, string>();
            if (Directory.Exists(assetRoot) == false)
            {
                return index;
            }

            foreach (string file in Directory.EnumerateFiles(assetRoot, "*.png", SearchOption.AllDirectories))
            {
                string relativePath = Path.GetRelativePath(assetRoot, file).Replace('\\', '/');

                // Filer direkte i Asset_SDV (ramme, checkbox, baggrund) er ikke items.
                if (relativePath.Contains('/') == false)
                {
                    continue;
                }

                // Samme item kan ligge i flere bundle-mapper (fx Parsnip). Billedet er det samme,
                // så vi bruger den første, vi finder.
                string key = NormalizeName(Path.GetFileNameWithoutExtension(file));
                if (index.ContainsKey(key) == false)
                {
                    index.Add(key, EscapeUrlPath(relativePath));
                }
            }
            return index;
        }

        // Filnavne som "Dish_O'_The_Sea.png" og "Large_Egg (1).png" skal skrives sikkert i en URL.
        private static string EscapeUrlPath(string relativePath)
        {
            string[] parts = relativePath.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = Uri.EscapeDataString(parts[i]);
            }
            return string.Join("/", parts);
        }

        private static int CountEarlierSlotsWithSameName(Bundle bundle, BundleItemSlot slot, string key)
        {
            int count = 0;
            foreach (BundleItemSlot other in bundle.Slots)
            {
                if (other == slot)
                {
                    return count;
                }
                if (NormalizeName(other.BundleItemName) == key)
                {
                    count++;
                }
            }
            return count;
        }

        // "Dish O' The Sea" og "Dish_O'_The_Sea" bliver begge til "dishothesea".
        // Så er det ligegyldigt, hvordan mellemrum, apostroffer og store bogstaver er skrevet.
        private static string NormalizeName(string? name)
        {
            if (name == null)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            foreach (char character in name)
            {
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(char.ToLowerInvariant(character));
                }
            }
            return builder.ToString();
        }
    }
}