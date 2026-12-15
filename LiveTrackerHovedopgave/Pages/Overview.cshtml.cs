using System.Text;
using System.Text.Json;
using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace LiveTrackerHovedopgave.Pages
{
    // Viser alle bundles fra alle rum på én side, med en samlet progress-bar og én bar pr. rum.
    // Siden har sin egen kopi af koden til saves, ikoner og procent (samme som DetailModel).
    public class OverviewModel : PageModel
    {
        private readonly IBundleRepository _bundleRepository;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<OverviewModel> _logger;

        // Items vi allerede har skrevet en advarsel om, så loggen ikke fyldes op hver 5. sekund.
        private static readonly HashSet<string> _reportedMissingIcons = new HashSet<string>();

        [BindProperty(SupportsGet = true)]
        public string SaveFolderName { get; set; } = "SQL_456489686";

        public List<GoldenScroll> Rooms { get; private set; } = new List<GoldenScroll>();

        // Alle hardcodede saves, grupperet på brugerens navn til dropdown-menuen.
        public Dictionary<string, List<Save>> SavesByUser { get; private set; } = new Dictionary<string, List<Save>>();

        // Sum over alle synlige rum. Et bundle tæller højst så mange slots, som det kræver.
        public int TotalFilled { get; private set; }
        public int TotalRequired { get; private set; }
        public int TotalBundles { get; private set; }
        public int CompletedBundles { get; private set; }

        public int TotalPercent
        {
            get { return GetPercent(TotalFilled, TotalRequired); }
        }

        public OverviewModel(IBundleRepository bundleRepository, IWebHostEnvironment environment, ILogger<OverviewModel> logger)
        {
            _bundleRepository = bundleRepository;
            _environment = environment;
            _logger = logger;
        }

        public void OnGet()
        {
            LoadData();
            CalculateTotals();
        }

        // Henter saves til dropdown-menuen og rummene (uden de skjulte) for det valgte save.
        private void LoadData()
        {
            SavesByUser = GroupSavesByUser(Save.GetAll());
            Rooms = RemoveHiddenRooms(_bundleRepository.GetAll(SaveFolderName));
        }

        public int GetRoomFilled(GoldenScroll room)
        {
            int filled = 0;
            foreach (Bundle bundle in room.Bundles)
            {
                filled += GetFilledCount(bundle);
            }
            return filled;
        }

        public int GetRoomRequired(GoldenScroll room)
        {
            int required = 0;
            foreach (Bundle bundle in room.Bundles)
            {
                required += bundle.SlotsRequired;
            }
            return required;
        }

        public int GetRoomPercent(GoldenScroll room)
        {
            return GetPercent(GetRoomFilled(room), GetRoomRequired(room));
        }

        private void CalculateTotals()
        {
            TotalFilled = 0;
            TotalRequired = 0;
            TotalBundles = 0;
            CompletedBundles = 0;

            foreach (GoldenScroll room in Rooms)
            {
                TotalFilled += GetRoomFilled(room);
                TotalRequired += GetRoomRequired(room);

                foreach (Bundle bundle in room.Bundles)
                {
                    TotalBundles++;
                    if (bundle.IsComplete)
                    {
                        CompletedBundles++;
                    }
                }
            }
        }

        public bool IsSelectedSave(Save save)
        {
            return save.SaveFolderName == SaveFolderName;
        }

        // Antal afleverede slots, men aldrig mere end bundlet kræver. Spillet markerer alle slots som afleveret,
        // når et bundle med valgfrie items bliver færdigt, og så skal tælleren stadig vise fx 4 / 4 og ikke 6 / 4.
        public int GetFilledCount(Bundle bundle)
        {
            int filled = bundle.GetSlotsFilled();
            if (filled > bundle.SlotsRequired)
            {
                return bundle.SlotsRequired;
            }
            return filled;
        }

        // Hvor mange procent (0 til 100) af de krævede slots der er afleveret. Bruges til at farve progress-boksen.
        public int GetProgressPercent(Bundle bundle)
        {
            if (bundle.IsComplete)
            {
                return 100;
            }
            return GetPercent(GetFilledCount(bundle), bundle.SlotsRequired);
        }

        // Procent mellem 0 og 100. Er der intet at aflevere (0 krævede), viser vi 0 i stedet for at dividere med nul.
        private static int GetPercent(int filled, int required)
        {
            if (required <= 0)
            {
                return 0;
            }
            if (filled >= required)
            {
                return 100;
            }
            return filled * 100 / required;
        }

        // Rum der ikke skal vises på siden (hverken i sidebaren eller som valgt rum). Tilføj flere navne her, hvis der kommer flere.
        private static readonly string[] HiddenRoomNames = { "Abandoned Joja Mart" };

        private static List<GoldenScroll> RemoveHiddenRooms(List<GoldenScroll> rooms)
        {
            List<GoldenScroll> visibleRooms = new List<GoldenScroll>();
            foreach (GoldenScroll room in rooms)
            {
                if (IsHiddenRoom(room.RoomName) == false)
                {
                    visibleRooms.Add(room);
                }
            }
            return visibleRooms;
        }

        // Sammenligner uden at tage hensyn til store/små bogstaver og mellemrum, så "Abandoned JojaMart" også bliver skjult.
        private static bool IsHiddenRoom(string roomName)
        {
            string key = NormalizeName(roomName);
            foreach (string hiddenName in HiddenRoomNames)
            {
                if (NormalizeName(hiddenName) == key)
                {
                    return true;
                }
            }
            return false;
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

        // Returnerer en sti til ikonet for en slot (til Url.Content), eller null hvis vi ikke har et billede.
        public string? GetItemImageUrl(Bundle bundle, BundleItemSlot slot)
        {
            string normalizedName = NormalizeName(slot.BundleItemName);
            string key = ApplyImageAlias(normalizedName);

            // Nogle bundles har to slots med samme item (fx Large Egg). Den anden slot bruger
            // filen "Large_Egg (1).png", hvis den findes, ellers falder vi tilbage til "Large_Egg.png".
            int occurrence = CountEarlierSlotsWithSameName(bundle, slot, normalizedName);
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
            string? vaultImage = FindImage(slot.BundleItemQuantity + "bundle");
            if (vaultImage == null)
            {
                ReportMissingIcon(slot.BundleItemName);
            }
            return vaultImage;
        }

        // Skriver én advarsel pr. item uden ikon i Visual Studios Output-vindue, så vi kan se præcis hvilke der mangler.
        private void ReportMissingIcon(string? itemName)
        {
            string name = itemName ?? "(no name)";
            lock (_reportedMissingIcons)
            {
                if (_reportedMissingIcons.Add(name))
                {
                    _logger.LogWarning("No icon found in Asset_SDV for item '{ItemName}'", name);
                }
            }
        }

        // Nogle items hedder noget andet i spillet end i filnavnet. Spillet kalder fx Large Goat Milk for
        // "L. Goat Milk", men filen hedder Large_Goat_Milk.png. Navnet på siden bliver stående, som det er i spillet.
        // Nøglen er navnet uden mellemrum og tegn, og værdien er filnavnet på samme måde.
        private static readonly Dictionary<string, string> ImageAliases = new Dictionary<string, string>
        {
            { "lgoatmilk", "largegoatmilk" }
        };

        private static string ApplyImageAlias(string key)
        {
            if (ImageAliases.TryGetValue(key, out string? aliasedKey))
            {
                return aliasedKey;
            }
            return key;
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

        // ---------- Info-popup (Season, Time, Weather, Location) fra Data/ItemInfo.json ----------
        // Filen ligger i projektmappen (ikke i wwwroot), og nøglen er item-navnet. Vi læser den én gang og husker den.
        // Ændringer i filen kræver en genstart af web-applikationen.
        private static readonly string[] InfoFields = { "Season", "Time", "Weather", "Location" };
        private static readonly object _itemInfoLock = new object();
        private static Dictionary<string, Dictionary<string, string>>? _itemInfo;

        // Returnerer de linjer, der skal stå i popup'en for en slot (tom liste = ingen popup).
        public List<KeyValuePair<string, string>> GetItemInfoLines(BundleItemSlot slot)
        {
            List<KeyValuePair<string, string>> lines = new List<KeyValuePair<string, string>>();
            Dictionary<string, Dictionary<string, string>> info = GetItemInfo();

            string key = ApplyImageAlias(NormalizeName(slot.BundleItemName));
            if (info.TryGetValue(key, out Dictionary<string, string>? fields) == false)
            {
                return lines;
            }

            foreach (string field in InfoFields)
            {
                if (fields.TryGetValue(field, out string? value) && string.IsNullOrWhiteSpace(value) == false)
                {
                    lines.Add(new KeyValuePair<string, string>(field, value));
                }
            }
            return lines;
        }

        private Dictionary<string, Dictionary<string, string>> GetItemInfo()
        {
            lock (_itemInfoLock)
            {
                Dictionary<string, Dictionary<string, string>>? info = _itemInfo;
                if (info == null)
                {
                    info = LoadItemInfo(Path.Combine(_environment.ContentRootPath, "Data", "ItemInfo.json"));
                    _itemInfo = info;
                }
                return info;
            }
        }

        private Dictionary<string, Dictionary<string, string>> LoadItemInfo(string path)
        {
            Dictionary<string, Dictionary<string, string>> result = new Dictionary<string, Dictionary<string, string>>();
            if (System.IO.File.Exists(path) == false)
            {
                _logger.LogWarning("Item info file not found: {Path}. Items will have no info popup.", path);
                return result;
            }

            try
            {
                Dictionary<string, Dictionary<string, string>>? raw =
                    JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(System.IO.File.ReadAllText(path));
                if (raw != null)
                {
                    foreach (KeyValuePair<string, Dictionary<string, string>> entry in raw)
                    {
                        // Samme navne-regel som ikonerne, så "Rabbit's Foot" og "rabbits foot" er det samme.
                        result[NormalizeName(entry.Key)] = entry.Value;
                    }
                }
            }
            catch (JsonException exception)
            {
                // Typisk en glemt komma eller et citationstegn. Siden virker stadig, bare uden popups.
                _logger.LogError("ItemInfo.json is not valid JSON ({Message}). Items will have no info popup.", exception.Message);
            }
            return result;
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