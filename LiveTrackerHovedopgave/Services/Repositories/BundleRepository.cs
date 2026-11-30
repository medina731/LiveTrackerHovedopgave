using System.Data;
using LiveTrackerHovedopgave.Models;
using LiveTrackerHovedopgave.Services.Interfaces;
using Microsoft.Data.SqlClient;

namespace LiveTrackerHovedopgave.Services.Repositories;

public class BundleRepository : IBundleRepository
{
    private readonly string connectionString;
    public BundleRepository(IConfiguration configuration)
    {
        connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Mangler connection string 'DefaultConnection'");
    }

    // Henter rum, bundles og slots for en save i ét SELECT med JOIN
    public List<GoldenScroll> GetAll(string saveFolderName)
    {
        string sql = @"
                SELECT g.GoldenScrollID, g.RoomName,
                       b.BundleID, b.BundleIndex,
                       b.InternalName AS BundleInternalName, b.Name AS BundleName,
                       s.BundleItemSlotID, s.BundleItemSlotIndex, s.ItemID AS BundleItemID,
                       CAST(COALESCE(sp.IsFilled, 0) AS BIT) AS IsFilled
                FROM GoldenScroll g
                JOIN Bundle b ON b.GoldenScroll_GoldenScrollID = g.GoldenScrollID
                JOIN BundleItemSlot s ON s.Bundle_BundleID = b.BundleID
                LEFT JOIN [Save] sv ON sv.SaveFolderName = @saveFolderName
                LEFT JOIN SaveSlotProgress sp ON sp.Save_ID = sv.ID
                                             AND sp.BundleItemSlot_BundleItemSlotID = s.BundleItemSlotID
                ORDER BY g.GoldenScrollID, b.BundleIndex, s.BundleItemSlotIndex";

        //Hjælpe Variabler.
        List<GoldenScroll> rooms = new List<GoldenScroll>();
        GoldenScroll? currentRoom = null;
        Bundle? currentBundle = null;
        int? currentGoldenScrollID = null;
        int? currentBundleID = -1;

        using (SqlConnection connection = new SqlConnection(connectionString))
        using (SqlCommand command = new SqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue("@saveFolderName", saveFolderName);
            connection.Open();

            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    int goldenScrollID = (int)reader["GoldenScrollID"];
                    int bundleID = (int)reader["BundleID"];

                    // Nyt rum, når GoldenScrollID skifter
                    bool sameRoom = goldenScrollID == currentGoldenScrollID;
                    if (sameRoom == false)
                    {
                        string roomName = (string)reader["RoomName"];
                        currentRoom = new GoldenScroll(roomName, goldenScrollID);
                        rooms.Add(currentRoom);
                        currentGoldenScrollID = goldenScrollID;
                    }

                    // Nyt bundle, når BundleID skifter ( object initializer new bundle)
                    bool sameBundle = bundleID == currentBundleID;
                    if (sameBundle == false)
                    {
                        currentBundle = new Bundle
                        {
                            BundleID = bundleID,
                            BundleIndex = (int)reader["BundleIndex"],
                            BundleInternalName = (string)reader["BundleInternalName"],
                            BundleName = (string)reader["BundleName"]
                        };
                        currentRoom?.AddBundle(currentBundle);
                        currentBundleID = bundleID;
                    }

                    currentBundle?.AddSlot(new BundleItemSlot
                    {
                        BundleItemSlotID = (int)reader["BundleItemSlotID"],
                        BundleItemSlotIndex = (int)reader["BundleItemSlotIndex"],
                        BundleItemID = (string)reader["BundleItemID"],
                        IsFilled = Convert.ToBoolean(reader["IsFilled"])
                    });
                }
            }
        }

        return rooms;
    }

    // Gemmer fremskridtet for en save i én transaktion
    public bool SaveProgress(string saveFolderName, List<GoldenScroll> rooms)
    {
        string findSaveSql = "SELECT ID FROM [Save] WHERE SaveFolderName = @saveFolderName";

        // Finder slotten ud fra spillets indeks, opdaterer rækken og opretter den hvis den ikke findes endnu
        string upsertSql = @"
            DECLARE @slotID INT;

            SELECT @slotID = s.BundleItemSlotID
            FROM BundleItemSlot s
            JOIN Bundle b ON b.BundleID = s.Bundle_BundleID
            WHERE b.BundleIndex = @bundleIndex
              AND s.BundleItemSlotIndex = @slotIndex;

            IF @slotID IS NULL
                THROW 50001, 'Slotten findes ikke i databasen', 1;

            UPDATE SaveSlotProgress
            SET IsFilled = @isFilled
            WHERE Save_ID = @saveID AND BundleItemSlot_BundleItemSlotID = @slotID;

            IF @@ROWCOUNT = 0
                INSERT INTO SaveSlotProgress (Save_ID, BundleItemSlot_BundleItemSlotID, IsFilled)
                VALUES (@saveID, @slotID, @isFilled);";

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            using (SqlTransaction transaction = connection.BeginTransaction())
            {
                try
                {
                    object result;
                    using (SqlCommand findCommand = new SqlCommand(findSaveSql, connection, transaction))
                    {
                        findCommand.Parameters.AddWithValue("@saveFolderName", saveFolderName);
                        result = findCommand.ExecuteScalar();
                    }

                    // Ukendt save: der gemmes ingenting
                    if (result == null)
                    {
                        return false;
                    }

                    int saveID = (int)result;

                    using (SqlCommand command = new SqlCommand(upsertSql, connection, transaction))
                    {
                        command.Parameters.AddWithValue("@saveID", saveID);
                        SqlParameter bundleParameter = command.Parameters.Add("@bundleIndex", SqlDbType.Int);
                        SqlParameter slotParameter = command.Parameters.Add("@slotIndex", SqlDbType.Int);
                        SqlParameter filledParameter = command.Parameters.Add("@isFilled", SqlDbType.Bit);

                        foreach (GoldenScroll room in rooms)
                        {
                            foreach (Bundle bundle in room.Bundles)
                            {
                                foreach (BundleItemSlot slot in bundle.Slots)
                                {
                                    bundleParameter.Value = bundle.BundleIndex;
                                    slotParameter.Value = slot.BundleItemSlotIndex;
                                    filledParameter.Value = slot.IsFilled;
                                    command.ExecuteNonQuery();
                                }
                            }
                        }
                    }

                    transaction.Commit();
                    return true;
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }
    }
}