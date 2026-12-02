using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Repositories;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace LiveTrackerTest
{
    [TestClass]
    public sealed class SaveProgressTests
    {
        private string connectionString = string.Empty;
        private string saveFolderName = "TestSave_ForUnitTest";
        private int saveID = 0;

        [TestInitialize]
        public void Setup()
        {
            string? fromEnvironment = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION");
            if (fromEnvironment == null)
            {
                Assert.Inconclusive("Set the environment variable TEST_DB_CONNECTION first.");
            }
            connectionString = fromEnvironment ?? string.Empty;

            // Create a save that only this test uses, owned by the first user in the database
            object result = RunSql(
                "INSERT INTO [Save] (SaveFolderName, User_UserID) OUTPUT INSERTED.ID SELECT @name, MIN(UserID) FROM [User]",
                saveFolderName);
            saveID = Convert.ToInt32(result);
        }

        [TestMethod] // A filled slot sent to SaveProgress is stored in the database
        public void SaveProgress_StoresFilledSlot_InDatabase()
        {
            // Arrange
            BundleItemSlot slot = new BundleItemSlot();
            slot.BundleItemSlotIndex = 0;
            slot.BundleItemID = "999";
            slot.IsFilled = true;

            Bundle bundle = new Bundle();
            bundle.BundleIndex = 9001;
            bundle.BundleInternalName = "TestBundle";
            bundle.BundleName = "Test bundle";
            bundle.SlotsRequired = 1;
            bundle.Slots.Add(slot);

            GoldenScroll room = new GoldenScroll("TestRoom", 0);
            room.Bundles.Add(bundle);

            List<GoldenScroll> rooms = new List<GoldenScroll>();
            rooms.Add(room);

            Dictionary<string, string?> settings = new Dictionary<string, string?>();
            settings["ConnectionStrings:DefaultConnection"] = connectionString;
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

            BundleRepository repository = new BundleRepository(configuration);

            // Act
            repository.SaveProgress(saveFolderName, rooms);

            // Assert: exactly one filled slot is stored for the test save
            object count = RunSql("SELECT COUNT(*) FROM SaveSlotProgress WHERE Save_ID = @id AND IsFilled = 1", saveID);
            Assert.AreEqual(1, Convert.ToInt32(count));
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (saveID == 0)
            {
                return;
            }

            // Delete in this order, because of the foreign keys
            RunSql("DELETE FROM SaveSlotProgress WHERE Save_ID = @id", saveID);
            RunSql("DELETE FROM [Save] WHERE ID = @id", saveID);
            RunSql("DELETE FROM BundleItemSlot WHERE Bundle_BundleID IN (SELECT BundleID FROM Bundle WHERE BundleIndex = 9001)", null);
            RunSql("DELETE FROM Bundle WHERE BundleIndex = 9001", null);
            RunSql("DELETE FROM GoldenScroll WHERE RoomName = 'TestRoom'", null);
        }

        // Runs one SQL command with at most one parameter (@id or @name) and returns the first value
        private object RunSql(string sql, object? parameter)
        {
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand(sql, connection))
                {
                    if (parameter is int)
                    {
                        command.Parameters.AddWithValue("@id", parameter);
                    }
                    if (parameter is string)
                    {
                        command.Parameters.AddWithValue("@name", parameter);
                    }
                    return command.ExecuteScalar() ?? 0;
                }
            }
        }
    }
}