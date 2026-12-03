namespace LiveTrackerHovedopgave.Models;

public class BundleItemSlot
{
    public string BundleItemID { get; set; } = string.Empty;
    public string BundleItemName { get; set; } = string.Empty;
    public int BundleItemQuantity { get; set; }
    public int BundleItemSlotID { get; set; }
    public int BundleItemSlotIndex { get; set; }
    public bool IsFilled { get; set; }

    // Skifter slotten mellem fyldt og ikke fyldt
    public void IsFilledToggle()
    {
        if (IsFilled)
        {
            IsFilled = false;
        }
        else
        {
            IsFilled = true;
        }
    }
}