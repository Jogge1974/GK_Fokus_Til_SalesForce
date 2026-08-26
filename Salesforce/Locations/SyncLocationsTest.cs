using System;
using System.Data;
using System.Diagnostics;
using System.Net.Http;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class SyncLocationsTest
    {
        public static int SyncSfAssetFromAttachedDb(SqlConnection conn, string attachedDbPath, string attachedAlias = "srcdb")
        {

            int changedCount = 0;

            try
            {
                // NOTE: SQL Server does not support ATTACH/DETACH DATABASE
                // This function expects the source database to be accessible via linked server
                // or data must already be copied to the main database.
                // 
                // Try
                // Using detachCmd = conn.CreateCommand()
                // detachCmd.CommandText = $"DETACH DATABASE {attachedAlias}"
                // detachCmd.ExecuteNonQuery()
                // End Using
                // Catch
                // End Try

                // Using attachCmd = conn.CreateCommand()
                // attachCmd.CommandText = $"ATTACH DATABASE @dbPath AS {attachedAlias}"
                // attachCmd.Parameters.AddWithValue("@dbPath", attachedDbPath)
                // attachCmd.ExecuteNonQuery()
                // End Using

                using (var versionCmd = conn.CreateCommand())
                {

                    versionCmd.CommandText = "SELECT SERVERPROPERTY('ProductVersion')";

                    string version = versionCmd.ExecuteScalar()?.ToString();

                    LogHelper.WriteLine($"SQL Server version: {version}");

                }


                using (var cmd = conn.CreateCommand())
                {

                    string sql = $@"MERGE INTO tbl_sf_asset AS target
USING (
    SELECT
        asset_id,
        Name,
        Type__c,
        SerialNumber,
        InstallDate,
        OperatingHours__c,
        OwnerId,
        LocationId,
        AccountId,
        Description,
        BusinessSegment__c,
        Condition__c,
        ConditionNote__c,
        Manufacturer__c,
        ServedArea__c,
        ParentID,
        level,
        asset_sf_id,
        errmsg
    FROM {attachedAlias}.tbl_sf_asset
) AS source
ON target.asset_id = source.asset_id
WHEN MATCHED THEN UPDATE SET
    target.Name = source.Name,
    target.Type__c = source.Type__c,
    target.SerialNumber = source.SerialNumber,
    target.InstallDate = source.InstallDate,
    target.OperatingHours__c = source.OperatingHours__c,
    target.OwnerId = source.OwnerId,
    target.LocationId = source.LocationId,
    target.AccountId = source.AccountId,
    target.Description = source.Description,
    target.BusinessSegment__c = source.BusinessSegment__c,
    target.Condition__c = source.Condition__c,
    target.ConditionNote__c = source.ConditionNote__c,
    target.Manufacturer__c = source.Manufacturer__c,
    target.ServedArea__c = source.ServedArea__c,
    target.ParentID = source.ParentID,
    target.level = source.level,
    target.asset_sf_id = source.asset_sf_id,
    target.errmsg = source.errmsg
WHEN NOT MATCHED THEN INSERT (
    asset_id,
    Name,
    Type__c,
    SerialNumber,
    InstallDate,
    OperatingHours__c,
    OwnerId,
    LocationId,
    AccountId,
    Description,
    BusinessSegment__c,
    Condition__c,
    ConditionNote__c,
    Manufacturer__c,
    ServedArea__c,
    ParentID,
    level,
    asset_sf_id,
    errmsg
) VALUES (
    source.asset_id,
    source.Name,
    source.Type__c,
    source.SerialNumber,
    source.InstallDate,
    source.OperatingHours__c,
    source.OwnerId,
    source.LocationId,
    source.AccountId,
    source.Description,
    source.BusinessSegment__c,
    source.Condition__c,
    source.ConditionNote__c,
    source.Manufacturer__c,
    source.ServedArea__c,
    source.ParentID,
    source.level,
    source.asset_sf_id,
    source.errmsg
);";

                    LogHelper.WriteLine(sql);

                    cmd.CommandText = sql;

                    changedCount = cmd.ExecuteNonQuery();

                }
            }
            finally
            {
                // NOTE: SQL Server does not support DETACH DATABASE
                // Try
                // Using detachCmd = conn.CreateCommand()
                // detachCmd.CommandText = $"DETACH DATABASE {attachedAlias}"
                // detachCmd.ExecuteNonQuery()
                // End Using
                // Catch
                // End Try
            }

            return changedCount;

        }
        public static int SyncSfUsersFromAttachedDb(SqlConnection conn, string attachedDbPath, string attachedAlias = "srcdb")
        {

            int changedCount = 0;

            try
            {
                // NOTE: SQL Server does not support ATTACH/DETACH DATABASE
                // This function expects the source database to be accessible via linked server
                // or data must already be copied to the main database.
                // 
                // Try
                // Using detachCmd = conn.CreateCommand()
                // detachCmd.CommandText = $"DETACH DATABASE {attachedAlias}"
                // detachCmd.ExecuteNonQuery()
                // End Using
                // Catch
                // End Try

                // Using attachCmd = conn.CreateCommand()
                // attachCmd.CommandText = $"ATTACH DATABASE @dbPath AS {attachedAlias}"
                // attachCmd.Parameters.AddWithValue("@dbPath", attachedDbPath)
                // attachCmd.ExecuteNonQuery()
                // End Using

                string sql = $@"MERGE INTO tbl_sf_user AS target
USING (
    SELECT
        upn,
        sf_userid
    FROM {attachedAlias}.tbl_sf_user
) AS source
ON target.upn = source.upn
WHEN MATCHED AND ISNULL(target.sf_userid, '') <> ISNULL(source.sf_userid, '') THEN UPDATE SET
    target.sf_userid = source.sf_userid
WHEN NOT MATCHED THEN INSERT (
    upn,
    sf_userid
) VALUES (
    source.upn,
    source.sf_userid
);";

                LogHelper.WriteLine(sql);

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = sql;
                    changedCount = cmd.ExecuteNonQuery();
                }

                LogHelper.WriteLine($"tbl_sf_user synced. Changed rows: {changedCount}");
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine("SyncSfUsersFromAttachedDb failed: " + ex.Message);
            }
            finally
            {
                // NOTE: SQL Server does not support DETACH DATABASE
                // Try
                // Using detachCmd = conn.CreateCommand()
                // detachCmd.CommandText = $"DETACH DATABASE {attachedAlias}"
                // detachCmd.ExecuteNonQuery()
                // End Using
                // Catch
                // End Try
            }

            return changedCount;

        }
        public static int SyncSfLocationsToBygg(SqlConnection conn, string sfToken, string apiUrl, string ocpKey, string prodDbPath, string apiVersion = "v62.0")
        {

            int changedCount = 0;

            try
            {
                // ------------------------------------------------
                // SQL Server does not support ATTACH DATABASE
                // This function expects the prod database to be accessible via linked server
                // or data must already be copied to the main database.
                // ------------------------------------------------
                // Try
                // Using detachCmd = conn.CreateCommand()
                // detachCmd.CommandText = "DETACH DATABASE proddb"
                // detachCmd.ExecuteNonQuery()
                // End Using
                // Catch
                // End Try

                // Using attachCmd = conn.CreateCommand()
                // attachCmd.CommandText = "ATTACH DATABASE @path AS proddb"
                // attachCmd.Parameters.AddWithValue("@path", prodDbPath)
                // attachCmd.ExecuteNonQuery()
                // End Using

                // ------------------------------------------------
                // Salesforce query
                // ------------------------------------------------
                string soql = @"SELECT
    Id,
    ExternalID__c,
    Address__Street__s,
    Address__City__s,
    Address__PostalCode__s
FROM Location";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";
                int nr = 0;
                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Add("Authorization", sfToken);

                    while (!string.IsNullOrWhiteSpace(url))
                    {

                        var resp = client.GetAsync(url).GetAwaiter().GetResult();
                        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        if (!resp.IsSuccessStatusCode)
                        {
                            throw new Exception(json);
                        }

                        var root = JObject.Parse(json);
                        var records = root["records"];

                        if (records is not null && records.Type == JTokenType.Array)
                        {

                            foreach (JObject rec in records)
                            {

                                string sfId = rec["Id"]?.ToString();
                                string sfExternalId = rec["ExternalID__c"]?.ToString();

                                string street = rec["Address__Street__s"]?.ToString()?.Trim();
                                string city = rec["Address__City__s"]?.ToString()?.Trim();
                                string postalCode = rec["Address__PostalCode__s"]?.ToString()?.Trim();



                                if (string.IsNullOrWhiteSpace(sfId) || string.IsNullOrWhiteSpace(street) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(postalCode))
                                {

                                    // LogHelper.WriteLine($" {sfId} skipped.")
                                    continue;
                                }
                                nr += 1;
                                if (nr == 405)
                                {
                                    Debug.Print("");
                                }
                                LogHelper.Write($"{nr} : {street} {postalCode} {city} ");
                                // ------------------------------------------------
                                // Check existing row in current/test db
                                // ------------------------------------------------
                                string existingByggRowId = null;
                                string currentSfId = null;
                                string currentExternalId = null;
                                string currentExternalId2 = null;

                                using (var findCmd = conn.CreateCommand())
                                {

                                    findCmd.CommandText = @"SELECT TOP (1) *
 FROM tbl_sf_Bygg
 WHERE TRIM(ISNULL(PostalCode,'')) = TRIM(@PostalCode)
   AND LOWER(TRIM(ISNULL(City,''))) = LOWER(TRIM(@City))
   AND LOWER(TRIM(ISNULL(StreetName,''))) = LOWER(TRIM(@StreetName))";

                                    findCmd.Parameters.AddWithValue("@PostalCode", postalCode);
                                    findCmd.Parameters.AddWithValue("@City", city);
                                    findCmd.Parameters.AddWithValue("@StreetName", street);

                                    using (var r = findCmd.ExecuteReader())
                                    {
                                        if (r.Read())
                                        {
                                            existingByggRowId = DbStr(r, "bygg_row_id");
                                            currentSfId = DbStr(r, "bygg_sf_id");
                                            currentExternalId = DbStr(r, "ExternalID__c");
                                            currentExternalId2 = DbStr(r, "externalid");
                                        }
                                    }

                                }

                                if (!string.IsNullOrWhiteSpace(existingByggRowId))
                                {

                                    // ------------------------------------------------
                                    // UPDATE existing row
                                    // ------------------------------------------------
                                    bool hasChanged = false;

                                    if (!string.Equals(currentSfId, sfId, StringComparison.OrdinalIgnoreCase))
                                    {
                                        currentSfId = sfId;
                                        hasChanged = true;
                                    }

                                    if (!string.Equals(currentExternalId, sfExternalId, StringComparison.OrdinalIgnoreCase))
                                    {
                                        currentExternalId = sfExternalId;
                                        hasChanged = true;
                                    }

                                    if (!string.Equals(currentExternalId2, sfExternalId, StringComparison.OrdinalIgnoreCase))
                                    {
                                        currentExternalId2 = sfExternalId;
                                        hasChanged = true;
                                    }

                                    if (hasChanged)
                                    {

                                        using (var updateCmd = conn.CreateCommand())
                                        {

                                            updateCmd.CommandText = @"UPDATE tbl_sf_Bygg
 SET bygg_sf_id = @bygg_sf_id,
     ExternalID__c = @ExternalID__c,
     externalid = @externalid
 WHERE bygg_row_id = @bygg_row_id";

                                            updateCmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(currentSfId));
                                            updateCmd.Parameters.AddWithValue("@ExternalID__c", DbVal(currentExternalId));
                                            updateCmd.Parameters.AddWithValue("@externalid", DbVal(currentExternalId2));
                                            updateCmd.Parameters.AddWithValue("@bygg_row_id", existingByggRowId);

                                            updateCmd.ExecuteNonQuery();

                                        }

                                        changedCount += 1;
                                        LogHelper.WriteLine(" updated.");
                                    }

                                    else
                                    {
                                        LogHelper.WriteLine(" no update.");
                                    }
                                }

                                else
                                {

                                    // ------------------------------------------------
                                    // Not found in current/test db.
                                    // Try complementing from attached prod db.
                                    // ------------------------------------------------
                                    string prodByggRowId = null;
                                    string prodExternalId = null;
                                    string prodLocationType = null;
                                    string prodCountryCode = null;
                                    object prodLatitude = null;
                                    object prodLongitude = null;

                                    using (var prodConn = new SqlConnection(AppConfig.SqlServerConnectionString("PROD")))
                                    {
                                        prodConn.Open();
                                        using var prodCmd = prodConn.CreateCommand();

                                        prodCmd.CommandText = @"SELECT TOP (1) *
 FROM tbl_sf_Bygg
 WHERE TRIM(ISNULL(PostalCode,'')) = TRIM(@PostalCode)
   AND LOWER(TRIM(ISNULL(City,''))) = LOWER(TRIM(@City))
   AND LOWER(TRIM(ISNULL(StreetName,''))) = LOWER(TRIM(@StreetName))";

                                        prodCmd.Parameters.AddWithValue("@PostalCode", postalCode);
                                        prodCmd.Parameters.AddWithValue("@City", city);
                                        prodCmd.Parameters.AddWithValue("@StreetName", street);

                                        using (var pr = prodCmd.ExecuteReader())
                                        {
                                            if (pr.Read())
                                            {
                                                prodByggRowId = DbStr(pr, "bygg_row_id");
                                                prodExternalId = DbStr(pr, "externalid");
                                                prodLocationType = DbStr(pr, "locationType");
                                                prodCountryCode = DbStr(pr, "CountryCode");
                                                prodLatitude = DbObj(pr, "latitude");
                                                prodLongitude = DbObj(pr, "longitude");
                                            }
                                        }

                                    }

                                    string newByggRowId = !string.IsNullOrWhiteSpace(prodByggRowId) ? prodByggRowId : !string.IsNullOrWhiteSpace(sfExternalId) ? sfExternalId : sfId;

                                    string newExternalId = !string.IsNullOrWhiteSpace(prodExternalId) ? prodExternalId : sfExternalId;

                                    using (var insertCmd = conn.CreateCommand())
                                    {

                                        insertCmd.CommandText = @"INSERT INTO tbl_sf_Bygg (
    bygg_row_id,
    externalid,
    locationType,
    CountryCode,
    PostalCode,
    City,
    StreetName,
    latitude,
    longitude,
    bygg_sf_id,
    errmsg,
    ExternalID__c,
    accountid
)
SELECT @bygg_row_id,@externalid,@locationType,@CountryCode,@PostalCode,@City,@StreetName,
       @latitude,@longitude,@bygg_sf_id,@errmsg,@ExternalID__c,@accountid
WHERE NOT EXISTS (SELECT 1 FROM tbl_sf_Bygg WHERE bygg_row_id=@bygg_row_id);";

                                        insertCmd.Parameters.AddWithValue("@bygg_row_id", DbVal(newByggRowId));
                                        insertCmd.Parameters.AddWithValue("@externalid", DbVal(newExternalId));
                                        insertCmd.Parameters.AddWithValue("@locationType", DbVal(prodLocationType));
                                        insertCmd.Parameters.AddWithValue("@CountryCode", DbVal(prodCountryCode));
                                        insertCmd.Parameters.AddWithValue("@PostalCode", DbVal(postalCode));
                                        insertCmd.Parameters.AddWithValue("@City", DbVal(city));
                                        insertCmd.Parameters.AddWithValue("@StreetName", DbVal(street));
                                        insertCmd.Parameters.AddWithValue("@latitude", DbVal(prodLatitude));
                                        insertCmd.Parameters.AddWithValue("@longitude", DbVal(prodLongitude));
                                        insertCmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(sfId));
                                        insertCmd.Parameters.AddWithValue("@errmsg", DBNull.Value);
                                        insertCmd.Parameters.AddWithValue("@ExternalID__c", DbVal(sfExternalId));
                                        insertCmd.Parameters.AddWithValue("@accountid", DBNull.Value);

                                        insertCmd.ExecuteNonQuery();

                                    }

                                    changedCount += 1;

                                    if (!string.IsNullOrWhiteSpace(prodByggRowId))
                                    {
                                        LogHelper.WriteLine(" inserted from prod db.");
                                    }
                                    else
                                    {
                                        LogHelper.WriteLine(" inserted from SF only.");
                                    }

                                }

                            }

                        }

                        if ((root["done"]?.Value<bool>()) is { } arg1 && arg1 == false)
                        {
                            url = apiUrl + "/salesforce/v1" + root["nextRecordsUrl"]?.ToString().Replace("/services/data/v65.0", "");
                        }
                        else
                        {
                            url = null;
                        }

                    }

                }
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            finally
            {
                // SQL Server-anslutningen kräver ingen detach-operation.
            }

            return changedCount;

        }
        public static int SyncSfLocationsToByggOld(SqlConnection conn, string sfToken, string apiUrl, string ocpKey, string apiVersion = "v62.0")
        {

            int updatedCount = 0;

            try
            {

                string soql = @"SELECT
    Id,
       ExternalID__c,
       Address__Street__s,
       Address__City__s,
       Address__PostalCode__s
FROM Location";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Add("Authorization", sfToken);

                    do
                    {

                        var resp = client.GetAsync(url).GetAwaiter().GetResult();
                        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        if (!resp.IsSuccessStatusCode)
                        {
                            throw new Exception(json);
                        }

                        var root = JObject.Parse(json);

                        var records = root["records"];

                        if (records is not null && records.Type == JTokenType.Array)
                        {

                            foreach (JObject rec in records)
                            {

                                string sfId = rec["Id"]?.ToString();
                                string sfExternalId = rec["ExternalID__c"]?.ToString();
                                // Dim sfAccountId As String = rec("AccountId")?.ToString()

                                string street = rec["Address__Street__s"]?.ToString()?.Trim();

                                string city = rec["Address__City__s"]?.ToString()?.Trim();

                                string postalCode = rec["Address__PostalCode__s"]?.ToString()?.Trim();

                                LogHelper.Write($"{street} {postalCode} {city} ");

                                if (string.IsNullOrWhiteSpace(street) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(postalCode))
                                {
                                    continue;
                                }

                                using (var cmd = conn.CreateCommand())
                                {

                                    cmd.CommandText = @"SELECT TOP (1) *
 FROM tbl_sf_Bygg
 WHERE TRIM(ISNULL(PostalCode,'')) = TRIM(@PostalCode)
   AND LOWER(TRIM(ISNULL(City,''))) = LOWER(TRIM(@City))
   AND LOWER(TRIM(ISNULL(StreetName,''))) = LOWER(TRIM(@StreetName))";

                                    cmd.Parameters.AddWithValue("@PostalCode", postalCode);
                                    cmd.Parameters.AddWithValue("@City", city);
                                    cmd.Parameters.AddWithValue("@StreetName", street);

                                    using (var r = cmd.ExecuteReader())
                                    {

                                        if (r.Read())
                                        {

                                            string byggRowId = DbStr(r, "bygg_row_id");

                                            string currentSfId = DbStr(r, "bygg_sf_id");
                                            string currentAccountId = DbStr(r, "accountid");
                                            string currentExternalId = DbStr(r, "ExternalID__c");
                                            string currentExternalId2 = DbStr(r, "externalid");

                                            bool hasChanged = false;

                                            if (!string.Equals(currentSfId, sfId, StringComparison.OrdinalIgnoreCase))
                                            {
                                                currentSfId = sfId;
                                                hasChanged = true;
                                            }

                                            // If Not String.Equals(currentAccountId, sfAccountId, StringComparison.OrdinalIgnoreCase) Then
                                            // currentAccountId = sfAccountId
                                            // hasChanged = True
                                            // End If

                                            if (!string.Equals(currentExternalId, sfExternalId, StringComparison.OrdinalIgnoreCase))
                                            {
                                                currentExternalId = sfExternalId;
                                                hasChanged = true;
                                            }

                                            if (!string.Equals(currentExternalId2, sfExternalId, StringComparison.OrdinalIgnoreCase))
                                            {
                                                currentExternalId2 = sfExternalId;
                                                hasChanged = true;
                                            }

                                            if (hasChanged)
                                            {

                                                using (var updateCmd = conn.CreateCommand())
                                                {

                                                    updateCmd.CommandText = @"UPDATE tbl_sf_Bygg
 SET bygg_sf_id = @bygg_sf_id,
     ExternalID__c = @ExternalID__c,
     externalid = @externalid
 WHERE bygg_row_id = @bygg_row_id";

                                                    updateCmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(currentSfId));
                                                    // updateCmd.Parameters.AddWithValue("@accountid", DbVal(currentAccountId))
                                                    updateCmd.Parameters.AddWithValue("@ExternalID__c", DbVal(currentExternalId));
                                                    updateCmd.Parameters.AddWithValue("@externalid", DbVal(currentExternalId2));
                                                    updateCmd.Parameters.AddWithValue("@bygg_row_id", byggRowId);

                                                    updateCmd.ExecuteNonQuery();
                                                    LogHelper.WriteLine(" updated.");
                                                }

                                                updatedCount += 1;
                                            }
                                            else
                                            {
                                                LogHelper.WriteLine(" no update.");
                                            }
                                        }
                                        else
                                        {
                                            LogHelper.WriteLine(" not found.");
                                        }

                                    }

                                }

                            }

                        }

                        if ((root["done"]?.Value<bool>()) is { } arg2 && arg2 == false)
                        {
                            url = apiUrl + "/salesforce/v1" + root["nextRecordsUrl"]?.ToString();
                        }
                        else
                        {
                            url = null;
                        }
                    }

                    while (!string.IsNullOrWhiteSpace(url));

                }
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }

            return updatedCount;

        }


        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static object DbObj(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name];
        }

        private static object DbVal(object value)
        {
            if (value is null)
                return DBNull.Value;
            return value;
        }
    }
}
