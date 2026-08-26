using System;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Diagnostics;
using System.Net.Http;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class SyncLocationsTestSqlServer
    {
        // SQL Server connection string
        private static string GetConnectionString()
        {
            return AppConfig.SqlServerConnectionString("TEST");
        }

        public static SqlConnection GetConnection()
        {
            var conn = new SqlConnection(GetConnectionString());
            conn.Open();
            return conn;
        }

        public static int SyncSfAssetFromAttachedDb(SqlConnection conn)
        {

            int changedCount = 0;

            try
            {
                using (var versionCmd = conn.CreateCommand())
                {

                    versionCmd.CommandText = "SELECT @@VERSION";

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
    FROM tbl_sf_asset
) AS source
ON target.asset_id = source.asset_id
WHEN MATCHED THEN
    UPDATE SET
        Name = source.Name,
        Type__c = source.Type__c,
        SerialNumber = source.SerialNumber,
        InstallDate = source.InstallDate,
        OperatingHours__c = source.OperatingHours__c,
        OwnerId = source.OwnerId,
        LocationId = source.LocationId,
        AccountId = source.AccountId,
        Description = source.Description,
        BusinessSegment__c = source.BusinessSegment__c,
        Condition__c = source.Condition__c,
        ConditionNote__c = source.ConditionNote__c,
        Manufacturer__c = source.Manufacturer__c,
        ServedArea__c = source.ServedArea__c,
        ParentID = source.ParentID,
        level = source.level,
        asset_sf_id = source.asset_sf_id,
        errmsg = source.errmsg
WHEN NOT MATCHED THEN
    INSERT (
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
    )
    VALUES (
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
            catch (Exception ex)
            {
                LogHelper.WriteLine("SyncSfAssetFromAttachedDb failed: " + ex.Message);
            }

            return changedCount;

        }

        public static int SyncSfUsersFromAttachedDb(SqlConnection conn)
        {

            int changedCount = 0;

            try
            {
                string sql = $@"MERGE INTO tbl_sf_user AS target
USING (
    SELECT
        upn,
        sf_userid
    FROM tbl_sf_user
) AS source
ON target.upn = source.upn
WHEN MATCHED AND ISNULL(target.sf_userid, '') <> ISNULL(source.sf_userid, '') THEN
    UPDATE SET
        sf_userid = source.sf_userid
WHEN NOT MATCHED THEN
    INSERT (upn, sf_userid)
    VALUES (source.upn, source.sf_userid);";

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

            return changedCount;

        }

        public static int SyncSfLocationsToBygg(SqlConnection conn, string sfToken, string apiUrl, string ocpKey, string apiVersion = "v62.0")
        {

            int changedCount = 0;

            try
            {
                // Get locations from tbl_sf_Bygg
                using (var cmd = conn.CreateCommand())
                {

                    cmd.CommandText = @"SELECT 
        bygg_row_id,
        bygg_sf_id,
        StreetName,
        PostalCode,
        City,
        ExternalID__c,
        externalid
    FROM tbl_sf_Bygg
    WHERE bygg_sf_id IS NOT NULL AND bygg_sf_id <> ''
    ORDER BY bygg_sf_id";

                    using (var reader = cmd.ExecuteReader())
                    {

                        int nr = 0;

                        while (reader.Read())
                        {

                            string bygg_row_id = DbStr(reader, "bygg_row_id");
                            string bygg_sf_id = DbStr(reader, "bygg_sf_id");
                            string street = DbStr(reader, "StreetName");
                            string postalCode = DbStr(reader, "PostalCode");
                            string city = DbStr(reader, "City");
                            string externalid = DbStr(reader, "ExternalID__c");
                            string externalid2 = DbStr(reader, "externalid");

                            if (string.IsNullOrWhiteSpace(bygg_sf_id) || string.IsNullOrWhiteSpace(street) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(postalCode))
                            {
                                continue;
                            }

                            nr += 1;
                            LogHelper.Write($"{nr} : {street} {postalCode} {city} ");

                            // Check if row needs update
                            bool hasChanged = false;
                            string newExternalId = externalid ?? "";
                            string newExternalId2 = externalid2 ?? "";

                            // Your business logic here for change detection
                            // For now, just log

                            LogHelper.WriteLine(" processed.");
                            changedCount += 1;

                        }

                    }

                }

            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("SyncSfLocationsToBygg failed: " + ex.Message);
            }

            return changedCount;

        }

        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static object DbVal(object val)
        {
            return val is null ? DBNull.Value : val;
        }

    }
}
