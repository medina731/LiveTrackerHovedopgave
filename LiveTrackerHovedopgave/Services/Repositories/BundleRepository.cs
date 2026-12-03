using System.Data;
using System.Text;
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
                       b.InternalName AS BundleInternalName, b.Name AS BundleName, b.SlotsRequired,
                       s.BundleItemSlotID, s.BundleItemSlotIndex, s.ItemID AS BundleItemID,
                       s.ItemName AS BundleItemName, s.Quantity AS BundleItemQuantity,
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
                            BundleName = (string)reader["BundleName"],
                            SlotsRequired = (int)reader["SlotsRequired"]
                        };
                        currentRoom?.AddBundle(currentBundle);
                        currentBundleID = bundleID;
                    }

                    currentBundle?.AddSlot(new BundleItemSlot
                    {
                        BundleItemSlotID = (int)reader["BundleItemSlotID"],
                        BundleItemSlotIndex = (int)reader["BundleItemSlotIndex"],
                        BundleItemID = (string)reader["BundleItemID"],
                        BundleItemName = (string)reader["BundleItemName"],
                        BundleItemQuantity = (int)reader["BundleItemQuantity"],
                        IsFilled = Convert.ToBoolean(reader["IsFilled"])
                    });
                }
            }
        }

        return rooms;
    }

    // Gemmer fremskridtet for en save i én transaktion og ét databasekald.
    // Mange små kald i en transaktion holder rækkerne låst længe, så siden ikke kan læse imens.
    public bool SaveProgress(string saveFolderName, List<GoldenScroll> rooms)
    {
        string findSaveSql = "SELECT ID FROM [Save] WHERE SaveFolderName = @saveFolderName";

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

                    using (SqlCommand command = new SqlCommand("", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@saveID", saveID);
                        command.CommandText = BuildSaveSql(command, rooms);

                        // Intet at gemme
                        if (command.CommandText.Length > 0)
                        {
                            command.ExecuteNonQuery();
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

    // Bygger ét SQL-script for alle bundles og slots og tilføjer parametrene til kommandoen.
    // Hver bundle og slot får sit eget nummer i parameternavnet, fx @bundleIndex3 og @isFilled17.
    // En kommando kan højst have 2100 parametre. Der bruges 5 pr. bundle og 5 pr. slot.
    private string BuildSaveSql(SqlCommand command, List<GoldenScroll> rooms)
    {
        StringBuilder sql = new StringBuilder();
        int bundleNumber = 0;
        int slotNumber = 0;

        foreach (GoldenScroll room in rooms)
        {
            foreach (Bundle bundle in room.Bundles)
            {
                if (sql.Length == 0)
                {
                    sql.AppendLine("DECLARE @roomID INT, @bundleID INT, @slotID INT;");
                }

                command.Parameters.Add("@bundleIndex" + bundleNumber, SqlDbType.Int).Value = bundle.BundleIndex;
                command.Parameters.Add("@roomName" + bundleNumber, SqlDbType.NVarChar, 50).Value = room.RoomName ?? string.Empty;
                command.Parameters.Add("@internalName" + bundleNumber, SqlDbType.NVarChar, 100).Value = bundle.BundleInternalName ?? string.Empty;
                command.Parameters.Add("@bundleName" + bundleNumber, SqlDbType.NVarChar, 50).Value = bundle.BundleName ?? string.Empty;
                command.Parameters.Add("@slotsRequired" + bundleNumber, SqlDbType.Int).Value = bundle.SlotsRequired;

                // Opretter rum og bundle, hvis de mangler
                sql.AppendLine($@"
SET @roomID = NULL;
SET @bundleID = NULL;
SELECT @bundleID = BundleID FROM Bundle WHERE BundleIndex = @bundleIndex{bundleNumber};

IF @bundleID IS NULL
BEGIN
    IF @roomName{bundleNumber} = '' OR @internalName{bundleNumber} = '' OR @bundleName{bundleNumber} = '' OR @slotsRequired{bundleNumber} < 1
        THROW 50001, 'Bundlet findes ikke, og definitionen mangler', 1;

    SELECT @roomID = GoldenScrollID FROM GoldenScroll WHERE RoomName = @roomName{bundleNumber};

    IF @roomID IS NULL
    BEGIN
        INSERT INTO GoldenScroll (RoomName) VALUES (@roomName{bundleNumber});
        SET @roomID = SCOPE_IDENTITY();
    END;

    INSERT INTO Bundle (BundleIndex, InternalName, Name, SlotsRequired, GoldenScroll_GoldenScrollID)
    VALUES (@bundleIndex{bundleNumber}, @internalName{bundleNumber}, @bundleName{bundleNumber}, @slotsRequired{bundleNumber}, @roomID);
    SET @bundleID = SCOPE_IDENTITY();
END;");

                foreach (BundleItemSlot slot in bundle.Slots)
                {
                    command.Parameters.Add("@slotIndex" + slotNumber, SqlDbType.Int).Value = slot.BundleItemSlotIndex;
                    command.Parameters.Add("@itemID" + slotNumber, SqlDbType.NVarChar, 50).Value = slot.BundleItemID ?? string.Empty;
                    command.Parameters.Add("@itemName" + slotNumber, SqlDbType.NVarChar, 100).Value = slot.BundleItemName ?? string.Empty;
                    command.Parameters.Add("@quantity" + slotNumber, SqlDbType.Int).Value = slot.BundleItemQuantity;
                    command.Parameters.Add("@isFilled" + slotNumber, SqlDbType.Bit).Value = slot.IsFilled;

                    // Opretter slotten hvis den mangler, og gemmer derefter status
                    sql.AppendLine($@"
SET @slotID = NULL;
SELECT @slotID = BundleItemSlotID FROM BundleItemSlot
WHERE Bundle_BundleID = @bundleID AND BundleItemSlotIndex = @slotIndex{slotNumber};

IF @slotID IS NULL
BEGIN
    IF @itemID{slotNumber} = ''
        THROW 50001, 'Slotten findes ikke, og item-ID mangler', 1;

    INSERT INTO BundleItemSlot (BundleItemSlotIndex, ItemID, ItemName, Quantity, Bundle_BundleID)
    VALUES (@slotIndex{slotNumber}, @itemID{slotNumber}, @itemName{slotNumber}, @quantity{slotNumber}, @bundleID);
    SET @slotID = SCOPE_IDENTITY();
END;

UPDATE SaveSlotProgress SET IsFilled = @isFilled{slotNumber}
WHERE Save_ID = @saveID AND BundleItemSlot_BundleItemSlotID = @slotID;

IF @@ROWCOUNT = 0
    INSERT INTO SaveSlotProgress (Save_ID, BundleItemSlot_BundleItemSlotID, IsFilled)
    VALUES (@saveID, @slotID, @isFilled{slotNumber});");

                    slotNumber++;
                }

                bundleNumber++;
            }
        }

        return sql.ToString();
    }
}
