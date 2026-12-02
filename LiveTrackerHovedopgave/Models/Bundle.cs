namespace LiveTrackerHovedopgave.Models;

public class Bundle
{
    public int BundleID { get; set; }
    public int BundleIndex { get; set; }
    public string BundleInternalName { get; set; } = string.Empty;
    public string BundleName { get; set; } = string.Empty;

    // Antal slots der skal fyldes. Kan være færre end antallet af slots
    public int SlotsRequired { get; set; }

    // Komposition: slots hører til præcis ét bundle
    private List<BundleItemSlot> slots = new List<BundleItemSlot>();

    // get bruges af Razor Page, set bruges når JSON fra API'et læses ind
    public List<BundleItemSlot> Slots
    {
        get { return slots; }
        set { slots = value; }
    }

    public bool IsComplete
    {
        get { return GetIsComplete(); }
    }

    public int SlotsFilled
    {
        get { return GetSlotsFilled(); }
    }

    // Returnerer antal slots der er fyldt
    public int GetSlotsFilled()
    {
        int count = 0;

        foreach (BundleItemSlot slot in slots)
        {
            if (slot.IsFilled)
            {
                count++;
            }
        }
        return count;
    }

    // Returnerer true hvis det krævede antal slots er fyldt
    public bool GetIsComplete()
    {
        return SlotsRequired > 0 && GetSlotsFilled() >= SlotsRequired;
    }

    // Tilføjer en slot til bundlet
    public void AddSlot(BundleItemSlot slot)
    {
        slots.Add(slot);
    }
}
