using LiveTrackerHovedopgave.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LiveTrackerTest
{
    [TestClass]
    public sealed class Test1
    {
        [TestMethod] // A bundle is complete when all required slots are filled
        public void GetIsComplete_ReturnsTrue_WhenAllRequiredSlotsAreFilled()
        {
            // Arrange
            Bundle bundle = new Bundle();
            bundle.SlotsRequired = 2;
            bundle.Slots.Add(CreateSlot(true));
            bundle.Slots.Add(CreateSlot(true));

            // Act
            bool result = bundle.GetIsComplete();

            // Assert
            Assert.AreEqual(true, result);
        }



        [TestMethod] // A bundle is not complete when a required slot is missing
        public void GetIsComplete_ReturnsFalse_WhenOneRequiredSlotIsNotFilled()
        {
            // Arrange
            Bundle bundle = new Bundle();
            bundle.SlotsRequired = 2;
            bundle.Slots.Add(CreateSlot(true));
            bundle.Slots.Add(CreateSlot(false));

            // Act
            bool result = bundle.GetIsComplete();

            // Assert
            Assert.AreEqual(false, result);
        }



        [TestMethod] // A bundle with optional items is complete when enough slots are filled
        public void GetIsComplete_ReturnsTrue_WhenOptionalSlotsAndEnoughAreFilled()
        {
            // Arrange: 3 slots are shown, but only 2 are required
            Bundle bundle = new Bundle();
            bundle.SlotsRequired = 2;
            bundle.Slots.Add(CreateSlot(true));
            bundle.Slots.Add(CreateSlot(true));
            bundle.Slots.Add(CreateSlot(false));

            // Act
            bool result = bundle.GetIsComplete();

            // Assert
            Assert.AreEqual(true, result);
        }

        // Small helper that creates a slot, so the tests stay short
        private BundleItemSlot CreateSlot(bool isFilled)
        {
            BundleItemSlot slot = new BundleItemSlot();
            slot.IsFilled = isFilled;
            return slot;
        }



    }

}