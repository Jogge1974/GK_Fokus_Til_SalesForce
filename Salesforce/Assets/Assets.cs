using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using static MigrateFokusToSF.MaintPlanType;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MigrateFokusToSF
{

    public static class sfAssets
    {

        #region MODELS

        public class SfAssetSyncResult
        {
            public int BuildingsProcessed { get; set; }
            public int SystemsProcessed { get; set; }
            public int ComponentsProcessed { get; set; }
            public List<AssetRecord2> Created { get; set; } = new List<AssetRecord2>();
            public List<AssetRecord2> Existing { get; set; } = new List<AssetRecord2>();
            public List<AssetRecord2> Failed { get; set; } = new List<AssetRecord2>();
            public List<string> Messages { get; set; } = new List<string>();
        }

        public class AssetRecord2
        {
            public string asset_id { get; set; }
            public string asset_sf_id { get; set; }
            public string Name { get; set; }
            public string Type__c { get; set; }
            public string SerialNumber { get; set; }
            public string InstallDate { get; set; }
            public object OperatingHours__c { get; set; }
            public string OwnerId { get; set; }
            public string LocationId { get; set; }
            public string AccountId { get; set; }
            public string Description { get; set; }
            public string BusinessSegment__c { get; set; }
            public string Condition__c { get; set; }
            public string ConditionNote__c { get; set; }
            public string Manufacturer__c { get; set; }
            public string ServedArea__c { get; set; }
            public string ParentID { get; set; }
            public int level { get; set; }
            public string errmsg { get; set; }
            public string productid { get; set; }
            public string BusinessSegment { get; set; }
            public string ByggId { get; set; }
            public string Product { get; set; }
        }

        public class CompositeRequestItem
        {
            public string @method { get; set; }
            public string url { get; set; }
            public string referenceId { get; set; }
            public object body { get; set; }
        }

        public class CompositeSubResponse
        {
            public string referenceId { get; set; }
            public int httpStatusCode { get; set; }
            public JToken body { get; set; }
        }

        public class PostAssetResult
        {
            public List<CompositeSubResponse> Name { get; set; }
            public string errmsg { get; set; }
            public string row_id { get; set; }
        }

        public class SalesforceAsset
        {
            public string Id { get; set; }
            public string LocationId { get; set; }
            public string AccountId { get; set; }
        }

        public class OracleAssetLevel2
        {
            public string Assetlevel2rowid { get; set; }
            public string PROD_TYPE_CD { get; set; }
            public string ParentAssetNum { get; set; }
            public string ParentAssetID { get; set; }
            public string Bygg_Row_ID { get; set; }
            public string ProduktType { get; set; }
            public string ProduktType2 { get; set; }
            public string DESC_TEXT { get; set; }
            public object EXCH_DATE { get; set; }
            public string BU_ID { get; set; }
            public string ProduktLevel2 { get; set; }
            public string PROD_ID { get; set; }
            public string BASE_CURRENCY_CD { get; set; }
            public object ASSET_VAL_EXCH_DT { get; set; }
            public object QTY { get; set; }
            public string ASSET_NUM { get; set; }
            public string PROD_CATG_CD { get; set; }
            public string STATUS_CD { get; set; }
            public string PART_NUM { get; set; }
            public string ORDER_CST_CURCY_CD { get; set; }

        }

        public class SiebelProductBundleItem
        {
            public string ROW_ID { get; set; }
            public string navn { get; set; }
            public string PART_NUM { get; set; }
            public string PROD_TYPE_CD { get; set; }
            public string TYPE { get; set; }
            public string ORDER_CST_CURCY_CD { get; set; }
        }
        public class SfAccount
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }
            public string errormsg { get; set; }
            public DateTime? createdt { get; set; }
            public DateTime? updatedt { get; set; }
            public string dp_row_id { get; set; }
            public string fk_row_id { get; set; }
            public string ExternalID__c { get; set; }
            public string costcenterno { get; set; }
            public string dpid { get; set; }
        }
        public class DpCustomer2
        {
            public string id { get; set; }
            public string companyId { get; set; }
            public string companyRegistrationNumber { get; set; }
            public string customerId { get; set; }
            public string nnNumber { get; set; }
            public string name { get; set; }
            public string industry { get; set; }
            public string currency { get; set; }
            public string creditRating { get; set; }
            public string creditRatingDate { get; set; }
            public string paymentStatus { get; set; }
            public string paymentTermsId { get; set; }
            public string customerGroupId { get; set; }
            public string ownerId { get; set; }
            public string createdBy { get; set; }
            public string updatedBy { get; set; }
            public string createdAtUtc { get; set; }
            public string updatedAtUtc { get; set; }
            public string lastUpdated { get; set; }
            public string lastUpdatedSalesforce { get; set; }
            public string address { get; set; }
            public string contactInfo { get; set; }
            public string externalSystemIds { get; set; }
            public string relatedValues { get; set; }
            public string systemIdReferences { get; set; }
            public string eTag { get; set; }
            public string glnNumber { get; set; }
        }
        public class SfProduct2
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string ProductCode { get; set; }
            public string Description { get; set; }
            public bool IsActive { get; set; }
            public string BusinessSegment__c { get; set; }
            public string Country__c { get; set; }
            public string Family { get; set; }
            public string CreatedDate { get; set; }
            public string LastModifiedDate { get; set; }
        }
        #endregion

        #region PUBLIC MAIN
        private static object DbStr(JToken token)
        {
            if (token is null || token.Type == JTokenType.Null)
                return DBNull.Value;
            return token.ToString();
        }
        public static void SyncSfProduct2(string sf_token, SqlConnection conn, string baseUrl, string ocpkey, string apiVersion = "v62.0")
        {

            // -----------------------------
            // SQLite safety + overwrite
            // -----------------------------
            int count = 0;
            // SQL Server: PRAGMA busy_timeout ikke støttet. Timeout håndteres via cmd.CommandTimeout eller connection string.

            var tx = conn.BeginTransaction();
            try
            {
                // -----------------------------
                // HTTP setup
                // -----------------------------
                using (var client = new HttpClient())
                {


                    client.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(sf_token);
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);

                    // client.DefaultRequestHeaders.Clear()
                    // client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey)
                    // client.DefaultRequestHeaders.Add("Authorization", sf_token)
                    // client.DefaultRequestHeaders.Add("Content-Type", "application/json")

                    // -----------------------------
                    // SOQL
                    // -----------------------------
                    string soql = @"SELECT
    Id,
    Name,
    ProductCode,
    Description,
    IsActive,
    BusinessSegment__c,
    Country__c,
    Family,
    CreatedDate,
    LastModifiedDate
FROM Product2 where Family in ('System','Component')";

                    string queryUrl = $"{baseUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";



                    // -----------------------------
                    // LOOP (pagination)
                    // -----------------------------
                    while (!string.IsNullOrEmpty(queryUrl))
                    {

                        var response = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                        string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        var obj = JObject.Parse(json);

                        var records = obj["records"];

                        if (records is not null)
                        {

                            foreach (var p in records)
                            {

                                using (var cmd = conn.CreateCommand())
                                {
                                    cmd.Transaction = tx;

                                    cmd.CommandText = @"MERGE tbl_sf_Product2 AS tgt
USING (SELECT
    @Id AS Id, @Name AS Name, @ProductCode AS ProductCode, @Description AS Description, @IsActive AS IsActive,
    @BusinessSegment__c AS BusinessSegment__c, @Country__c AS Country__c, @Family AS Family,
    @CreatedDate AS CreatedDate, @LastModifiedDate AS LastModifiedDate
) AS src(Id, Name, ProductCode, Description, IsActive, BusinessSegment__c, Country__c, Family, CreatedDate, LastModifiedDate)
ON tgt.Id = src.Id
WHEN MATCHED THEN UPDATE SET
    Name = src.Name,
    ProductCode = src.ProductCode,
    Description = src.Description,
    IsActive = src.IsActive,
    BusinessSegment__c = src.BusinessSegment__c,
    Country__c = src.Country__c,
    Family = src.Family,
    CreatedDate = src.CreatedDate,
    LastModifiedDate = src.LastModifiedDate
WHEN NOT MATCHED THEN INSERT (
    Id, Name, ProductCode, Description, IsActive,
    BusinessSegment__c, Country__c, Family,
    CreatedDate, LastModifiedDate
)
VALUES (
    src.Id, src.Name, src.ProductCode, src.Description, src.IsActive,
    src.BusinessSegment__c, src.Country__c, src.Family,
    src.CreatedDate, src.LastModifiedDate
);";

                                    cmd.Parameters.AddWithValue("@Id", DbStr(p["Id"]));
                                    cmd.Parameters.AddWithValue("@Name", DbStr(p["Name"]));
                                    cmd.Parameters.AddWithValue("@ProductCode", DbStr(p["ProductCode"]));
                                    cmd.Parameters.AddWithValue("@Description", DbStr(p["Description"]));
                                    cmd.Parameters.AddWithValue("@IsActive", p["IsActive"]?.Value<bool>() == true ? 1 : 0);
                                    cmd.Parameters.AddWithValue("@BusinessSegment__c", DbStr(p["BusinessSegment__c"]));
                                    cmd.Parameters.AddWithValue("@Country__c", DbStr(p["Country__c"]));
                                    cmd.Parameters.AddWithValue("@Family", DbStr(p["Family"]));
                                    cmd.Parameters.AddWithValue("@CreatedDate", DbStr(p["CreatedDate"]));
                                    cmd.Parameters.AddWithValue("@LastModifiedDate", DbStr(p["LastModifiedDate"]));

                                    cmd.ExecuteNonQuery();
                                }

                                count += 1;
                            }

                        }

                        // -----------------------------
                        // Pagination
                        // -----------------------------
                        var done = obj["done"]?.Value<bool>();

                        if (done == false)
                        {
                            string nextUrl = obj["nextRecordsUrl"]?.ToString();
                            queryUrl = $"{baseUrl}{nextUrl}";
                        }
                        else
                        {
                            queryUrl = null;
                        }

                    }

                }

                tx.Commit();

                LogHelper.WriteLine($"✅ Product2 synced: {count} records");
            }

            catch (Exception ex)
            {

                try
                {
                    tx.Rollback();
                }
                catch
                {
                }
                throw;
            }
            finally
            {

                tx.Dispose();

            }

        }

        public static void SyncSfProduct2Warehouse(string sf_token, SqlConnection conn, string baseUrl, string ocpkey)
        {
            int count = 0;
            var syncedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var tx = conn.BeginTransaction();

            try
            {
                using (var temp = conn.CreateCommand())
                {
                    temp.Transaction = tx;
                    temp.CommandText = "CREATE TABLE #Product2WarehouseIds (Id nvarchar(255) NOT NULL PRIMARY KEY);";
                    temp.ExecuteNonQuery();
                }

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(sf_token);
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);

                    string soql = @"SELECT Id,Name,ProductCode,Description,IsActive,BusinessSegment__c,Country__c,Family,CreatedDate,LastModifiedDate FROM Product2 WHERE Family='Material'";

                    string queryUrl = $"{baseUrl.TrimEnd('/')}/salesforce/v1/query?q={soql}";
                    while (!string.IsNullOrEmpty(queryUrl))
                    {
                        var response = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                        string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        if (!response.IsSuccessStatusCode)
                            throw new InvalidOperationException($"Product2 Material-query feilet (HTTP {(int)response.StatusCode}): {json}");

                        var obj = JObject.Parse(json);
                        foreach (var product in obj["records"] ?? new JArray())
                        {
                            string id = product["Id"]?.ToString();
                            if (string.IsNullOrWhiteSpace(id))
                                continue;

                            MergeProduct2Warehouse(conn, tx, product);
                            if (syncedIds.Add(id))
                                InsertWarehouseProductId(conn, tx, id);
                            count++;
                        }

                        string nextRecordsUrl = obj["nextRecordsUrl"]?.ToString();
                        queryUrl = string.IsNullOrWhiteSpace(nextRecordsUrl) ? null : BuildNextUrl(baseUrl.TrimEnd('/'), nextRecordsUrl);
                    }
                }

                using (var delete = conn.CreateCommand())
                {
                    delete.Transaction = tx;
                    delete.CommandText = @"
DELETE target
FROM tbl_sf_Product2_warehouse AS target
LEFT JOIN #Product2WarehouseIds AS source ON source.Id = target.Id
WHERE source.Id IS NULL;";
                    delete.ExecuteNonQuery();
                }

                tx.Commit();
                LogHelper.WriteLine($"Product2 Material synced: {count} records. Saknade poster togs bort från tbl_sf_Product2_warehouse.");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        private static void MergeProduct2Warehouse(SqlConnection conn, SqlTransaction tx, JToken product)
        {
            using var command = conn.CreateCommand();
            command.Transaction = tx;
            command.CommandText = @"
MERGE tbl_sf_Product2_warehouse AS target
USING (SELECT @Id AS Id, @Name AS Name, @ProductCode AS ProductCode,
              @Description AS Description, @IsActive AS IsActive,
              @BusinessSegment__c AS BusinessSegment__c, @Country__c AS Country__c,
              @Family AS Family, @CreatedDate AS CreatedDate,
              @LastModifiedDate AS LastModifiedDate) AS source
ON target.Id = source.Id
WHEN MATCHED THEN UPDATE SET
    Name = source.Name, ProductCode = source.ProductCode, Description = source.Description,
    IsActive = source.IsActive, BusinessSegment__c = source.BusinessSegment__c,
    Country__c = source.Country__c, Family = source.Family,
    CreatedDate = source.CreatedDate, LastModifiedDate = source.LastModifiedDate
WHEN NOT MATCHED THEN INSERT
    (Id, Name, ProductCode, Description, IsActive, BusinessSegment__c,
     Country__c, Family, CreatedDate, LastModifiedDate)
VALUES
    (source.Id, source.Name, source.ProductCode, source.Description, source.IsActive,
     source.BusinessSegment__c, source.Country__c, source.Family,
     source.CreatedDate, source.LastModifiedDate);";

            command.Parameters.AddWithValue("@Id", DbStr(product["Id"]));
            command.Parameters.AddWithValue("@Name", DbStr(product["Name"]));
            command.Parameters.AddWithValue("@ProductCode", DbStr(product["ProductCode"]));
            command.Parameters.AddWithValue("@Description", DbStr(product["Description"]));
            command.Parameters.AddWithValue("@IsActive", product["IsActive"]?.Value<bool>() == true ? 1 : 0);
            command.Parameters.AddWithValue("@BusinessSegment__c", DbStr(product["BusinessSegment__c"]));
            command.Parameters.AddWithValue("@Country__c", DbStr(product["Country__c"]));
            command.Parameters.AddWithValue("@Family", DbStr(product["Family"]));
            command.Parameters.AddWithValue("@CreatedDate", DbStr(product["CreatedDate"]));
            command.Parameters.AddWithValue("@LastModifiedDate", DbStr(product["LastModifiedDate"]));
            command.ExecuteNonQuery();
        }

        private static void InsertWarehouseProductId(SqlConnection conn, SqlTransaction tx, string id)
        {
            using var command = conn.CreateCommand();
            command.Transaction = tx;
            command.CommandText = "INSERT INTO #Product2WarehouseIds (Id) VALUES (@Id);";
            command.Parameters.AddWithValue("@Id", id);
            command.ExecuteNonQuery();
        }

        public static SfProduct2 GetSfProduct2(string name, string family, SqlConnection conn)
        {
            if (family == "System")
            {
                if (name == "37 Kjøling")
                    name = "KJØLING KOMPLETT";
                else if (name == "BACKUP AV HOVEDSENTRAL")
                    name = "4320 - Systemer for hovedfordeling";
                else if (name == "Servicemeny Drift av kommunikasjon innen BA")
                    name = "BA_DRIFT AV KOMMUNIKASJON OG SERVERE INNEN BYGGAUTOMASJON";
                else if (name == "SYSTEMBESKRIVELSE 36")
                    name = "BA_TEKNISKE SYSTEMER";
            }
            else if(family == "Component")
            {
                if (name == "REGULERING AVFUKTNINGSAGGREGAT")
                    name = "REGULERING TRYKKSETTINGSAGGREGAT";
                else if (name == "SPJÆLD INDTAG")
                    name = "SPJELD INNTAK";
                else if (name == "VENTILATOR UD. DIR FREKV M/MAN REGULERING")
                    name = "VIFTE AVTREKK DIR FREKV M/MAN REGULERING";
                else if (name == "GENVINDING HEAT-PIPE")
                    name = "GJENVINNER HEAT-PIPE";
                else if (name == "AGGREGAT VENT")
                    name = "AGGREGAT (36)";
                else if (name == "LUFTUDSKILLER")
                    name = "UTSKILLER";
                else if (name == "STYRING VENT")
                    name = "STYRING (36)";
                else if (name == "REGULERING KONST. INDBLÆSNING")
                    name = "REGULERING KONST. TILLUFT";
                else if (name == "Tilluftsmengde")
                    name = "TILLUFTSPOSER";
                else if (name == "FILTER INDBLÆSNING")
                    name = "FILTER INNTAK";
                else if (name == "Frekvensomformer tilluftsvifte")
                    name = "FREKVENSOMFORMER";
            }

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"SELECT *
FROM tbl_sf_Product2
WHERE Name like @Name
  and Family = @Family";

                cmd.Parameters.AddWithValue("@Name", name);
                cmd.Parameters.AddWithValue("@Family", family);

                using (var reader = cmd.ExecuteReader())
                {

                    if (reader.Read())
                    {

                        return new SfProduct2()
                        {
                            Id = DbStr(reader, "Id"),
                            Name = DbStr(reader, "Name"),
                            ProductCode = DbStr(reader, "ProductCode"),
                            Description = DbStr(reader, "Description"),
                            IsActive = DbBool(reader, "IsActive"),
                            BusinessSegment__c = DbStr(reader, "BusinessSegment__c"),
                            Country__c = DbStr(reader, "Country__c"),
                            Family = DbStr(reader, "Family"),
                            CreatedDate = DbStr(reader, "CreatedDate"),
                            LastModifiedDate = DbStr(reader, "LastModifiedDate")
                        };
                    }

                    else
                    {
                        return null;
                    }

                }
            }

        }
        private static bool DbBool(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return false;
            return Convert.ToBoolean(r[name]);
        }
        public static DpCustomer2 GetDpCustomerV2(SqlConnection conn, string orgno, string reskontro)
        {

            orgno = NullSafe(orgno).Trim();
            reskontro = NullSafe(reskontro).Trim();

            if (orgno.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                orgno = "";
            if (reskontro.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                reskontro = "";

            if (string.IsNullOrWhiteSpace(orgno) && string.IsNullOrWhiteSpace(reskontro))
            {
                return null;
            }

            string whereClause;

            if (!string.IsNullOrEmpty(orgno) && !string.IsNullOrEmpty(reskontro))
            {
                whereClause = "(companyRegistrationNumber = @orgno AND customerId = @reskontro)";
            }
            else if (!string.IsNullOrEmpty(orgno))
            {
                whereClause = "(companyRegistrationNumber = @orgno)";
            }
            else
            {
                whereClause = "(customerId = @reskontro)";
            }

            string sql = $@"SELECT TOP (1) *  FROM tbl_dP_customers  WHERE {whereClause}";

            using (var cmd = new SqlCommand(sql, conn))
            {

                if (!string.IsNullOrEmpty(orgno))
                {
                    cmd.Parameters.AddWithValue("@orgno", orgno);
                }

                if (!string.IsNullOrEmpty(reskontro))
                {
                    cmd.Parameters.AddWithValue("@reskontro", reskontro);
                }

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new DpCustomer2()
                    {
                        id = DbStr(reader, "id"),
                        companyId = DbStr(reader, "companyId"),
                        companyRegistrationNumber = DbStr(reader, "companyRegistrationNumber"),
                        customerId = DbStr(reader, "customerId"),
                        nnNumber = DbStr(reader, "nnNumber"),
                        name = DbStr(reader, "name"),
                        industry = DbStr(reader, "industry"),
                        currency = DbStr(reader, "currency"),
                        creditRating = DbStr(reader, "creditRating"),
                        creditRatingDate = DbStr(reader, "creditRatingDate"),
                        paymentStatus = DbStr(reader, "paymentStatus"),
                        paymentTermsId = DbStr(reader, "paymentTermsId"),
                        customerGroupId = DbStr(reader, "customerGroupId"),
                        ownerId = DbStr(reader, "ownerId"),
                        createdBy = DbStr(reader, "createdBy"),
                        updatedBy = DbStr(reader, "updatedBy"),
                        createdAtUtc = DbStr(reader, "createdAtUtc"),
                        updatedAtUtc = DbStr(reader, "updatedAtUtc"),
                        lastUpdated = DbStr(reader, "lastUpdated"),
                        lastUpdatedSalesforce = DbStr(reader, "lastUpdatedSalesforce"),
                        address = DbStr(reader, "address"),
                        contactInfo = DbStr(reader, "contactInfo"),
                        externalSystemIds = DbStr(reader, "externalSystemIds"),
                        relatedValues = DbStr(reader, "relatedValues"),
                        systemIdReferences = DbStr(reader, "systemIdReferences"),
                        eTag = DbStr(reader, "eTag"),
                        glnNumber = DbStr(reader, "glnNumber")
                    };

                }
            }

        }
        public static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static DateTime? DbDate(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return default;
            return Convert.ToDateTime(r[name]);
        }
        public static List<ByggRecord> GetByggWithAccountAndSfId(SqlConnection conn)
        {

            var results = new List<ByggRecord>();

            string sql = @"SELECT bygg_row_id,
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
         FROM tbl_sf_Bygg
         WHERE accountid IS NOT NULL
           AND bygg_sf_id IS NOT NULL";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<ByggRecord> GetByggWithByggId(SqlConnection conn, string byggId)
        {

            List<ByggRecord> results = new List<ByggRecord>();

            if (string.IsNullOrEmpty(byggId))
            {
                return null;
            }

            string sql = @"select distinct bygg_row_id,externalid,locationType,CountryCode,PostalCode,
                City,StreetName,latitude,longitude,bygg_sf_id,errmsg,
                ExternalID__c,accountid
                from tbl_sf_bygg WHERE bygg_row_id='" + byggId + "'";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<ByggRecord> GetByggWithByggIds(SqlConnection conn, string byggIds)
        {

            var results = new List<ByggRecord>();

            if (string.IsNullOrEmpty(byggIds))
            {
                return results;
            }

            string sql = @"select distinct bygg_row_id,externalid,locationType,CountryCode,PostalCode,
                City,StreetName,latitude,longitude,bygg_sf_id,errmsg,
                ExternalID__c,accountid
                from tbl_sf_bygg WHERE bygg_row_id in (" + byggIds + @")";
                    //AND accountid IS NOT NULL AND bygg_sf_id IS NOT NULL";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<ByggRecord> GetByggWithAccountAndSfId2(SqlConnection conn, string dep, string speciellAvtale = "")
        {

            var results = new List<ByggRecord>();

            if (!string.IsNullOrEmpty(speciellAvtale))
            {
                speciellAvtale = $" and avtaleId in ({speciellAvtale}) ";
            }
            //string speciellAvtale = "and avtaleId in ('1-2G8PJD', '1-5G8Q6H', '1-6Y9OVW', '1-DDRS1N', '1-GREA8X')";
            //string speciellAvtale = "";

            string sql = @"select distinct b.bygg_row_id,b.externalid,b.locationType,b.CountryCode,b.PostalCode,
                b.City,b.StreetName,b.latitude,b.longitude,b.bygg_sf_id,b.errmsg,
                b.ExternalID__c,b.accountid
                from (
                    select b1.* 
                    from tbl_sf_bygg b1
                    join tbl_sf_avtale a on a.AccountId = b1.accountid 
                    where a.CostCenterId__c in (" + dep + @")
                    " + speciellAvtale + @"
                    AND b1.accountid IS NOT NULL AND b1.bygg_sf_id IS NOT NULL

                    union all

                    select b2.* 
                    from tbl_sf_bygg b2
                    join tbl_sf_avtale a on a.byggId = b2.bygg_row_id 
                    where a.CostCenterId__c in (" + dep + @")
                    " + speciellAvtale + @"
                    AND a.byggId IS NOT NULL
                ) b";

//            string sql = @"select distinct b.bygg_row_id,
//                b.externalid,
//                b.locationType,
//                b.CountryCode,
//                b.PostalCode,
//                b.City,
//                b.StreetName,
//                b.latitude,
//                b.longitude,
//                b.bygg_sf_id,
//                b.errmsg,
//                b.ExternalID__c,
//                b.accountid 
//            from tbl_sf_bygg b
//            join tbl_sf_avtale a on a.AccountId = b.accountid 
//            where a.CostCenterId__c = '" + dep + @"'
//AND avtaleid = '1-GIZOCL'
//            AND b.accountid IS NOT NULL 
//              AND b.bygg_sf_id IS NOT NULL";

            //AND avtaleid = '1-GIZOCL'

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<ByggRecord> GetByggWithAccountAndSfId3(SqlConnection conn, string dep)
        {

            var results = new List<ByggRecord>();

            string sql = @"select distinct b.bygg_row_id,
                b.externalid,
                b.locationType,
                b.CountryCode,
                b.PostalCode,
                b.City,
                b.StreetName,
                b.latitude,
                b.longitude,
                b.bygg_sf_id,
                b.errmsg,
                b.ExternalID__c,
                b.accountid from tbl_sf_bygg b 
            where b.bygg_row_id = '" + dep + @"' 
              AND b.accountid IS NOT NULL  
              AND b.bygg_sf_id IS NOT NULL";
            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        private static decimal? DbDecimal(IDataRecord reader, string columnName)
        {
            int ord = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ord))
                return default;
            return Convert.ToDecimal(reader.GetValue(ord));
        }
        private static string DbString(IDataRecord reader, string columnName)
        {

            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            return reader.GetValue(ordinal).ToString();

        }
        private static string NullSafe(string value)
        {
            return value ?? "";
        }
        public static DataRow GetDpCustomerV2old(SqlConnection conn, string orgno, string reskontro)
        {

            orgno = NullSafe(orgno).Trim();
            reskontro = NullSafe(reskontro).Trim();

            if (orgno.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                orgno = "";
            if (reskontro.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                reskontro = "";

            if (string.IsNullOrWhiteSpace(orgno) && string.IsNullOrWhiteSpace(reskontro))
            {
                return null;
            }

            string whereClause;

            if (!string.IsNullOrEmpty(orgno) && !string.IsNullOrEmpty(reskontro))
            {
                whereClause = "(companyRegistrationNumber = @orgno AND customerId = @reskontro)";
            }
            else if (!string.IsNullOrEmpty(orgno))
            {
                whereClause = "(companyRegistrationNumber = @orgno)";
            }
            else
            {
                whereClause = "(customerId = @reskontro)";
            }

            string sql = $@"SELECT TOP (1) *
  FROM tbl_dP_customers
  WHERE {whereClause}";

            using (var cmd = new SqlCommand(sql, conn))
            {

                if (!string.IsNullOrEmpty(orgno))
                {
                    cmd.Parameters.AddWithValue("@orgno", orgno);
                }

                if (!string.IsNullOrEmpty(reskontro))
                {
                    cmd.Parameters.AddWithValue("@reskontro", reskontro);
                }

                using (var adapter = new SqlDataAdapter(cmd))
                {
                    var dt = new DataTable();
                    adapter.Fill(dt);

                    if (dt.Rows.Count == 0)
                    {
                        return null;
                    }

                    return dt.Rows[0];
                }

            }

        }

        // =========================
        // SQLite: SF account by DP id
        // =========================

        public static SfAccount2 GetSFAccountByCustomerIDv3(string fkRowId, SqlConnection conn)
        {

            string sql = "SELECT * FROM tbl_sf_accounts WHERE dpid = @fk_row_id AND id <> 'n/a'";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@fk_row_id", fkRowId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (reader.Read())
                    {
                        return new SfAccount2()
                        {
                            Id = DbString(reader, "Id"),
                            Name = DbString(reader, "Name"),
                            CustomerID__c = DbString(reader, "CustomerID__c"),
                            CompanyRegistrationNumber__c = DbString(reader, "CompanyRegistrationNumber__c"),
                            ErrorMsg = DbString(reader, "errormsg"),
                            Fk_Row_Id = DbString(reader, "fk_row_id"),
                            Dp_Row_Id = DbString(reader, "dp_row_id"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            DpId = DbString(reader, "dpid")
                        };
                    }

                }
            }

            return null;

        }

        // =========================
        // Resolve account
        // =========================
        public static ContractLineItems.SfIdResult GetSFProduct2Id(string productName, string token, string ocpkey, string apiurl)
        {

            string soql = $"SELECT Id FROM Product2 WHERE Name = '{productName}' LIMIT 1";

            string url = $"{apiurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var http = new HttpClient())
            {

                http.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                http.DefaultRequestHeaders.Add("Authorization", token);

                var resp = http.GetAsync(url).Result;
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().Result;
                var obj = JObject.Parse(json);

                var rec = obj["records"]?.FirstOrDefault();

                if (rec is null)
                    return null;

                ContractLineItems.SfIdResult @init = new ContractLineItems.SfIdResult();
                return (@init.Id = rec["Id"]?.ToString(), @init).@init;

            }

        }

        public static SfAssetSyncResult UpdateSFAssets(SqlConnection conn, OracleConnection connection, string sf_token, string ocpKey, string compositeUrl, string dep, string env, string speciellAvtale = "")
        {

            var result = new SfAssetSyncResult();

            var FagMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Automatikk", "Build Automation" }, { "Energi", "Build Automation" }, { "Ventilasjon", "Ventilation" }, { "Rondering", "Ventilation" }, { "Vann", "Pipes" }, { "Varme", "Pipes" }, { "Elektro", "Electro" }, { "Kjøling", "Cooling" } };
            SyncSfProduct2(sf_token, conn, compositeUrl, ocpKey);
            string buildownerid = "005Sh000005LzSDIA0";

            List<ByggRecord> sf_bygg;
            sf_bygg = GetByggWithAccountAndSfId2(conn, dep, speciellAvtale: speciellAvtale);
            ////if (dep.Length == 5)
            ////{
            ////}
            ////else if (dep.Length > 5)
            ////{
            ////    sf_bygg = GetByggWithAccountAndSfId3(conn, dep);
            ////}
            ////else
            ////{
            ////    sf_bygg = GetByggWithAccountAndSfId(conn);
            ////}


            result.BuildingsProcessed = SafeCount(sf_bygg);

            sf_token = MigrateAccount.GetSalesforceTokenProd();
            var startUtc = DateTime.UtcNow;
            int b_cnt = 0;
            foreach (var b in sf_bygg.OrderBy(x => x.StreetName))
            {
                result.Messages.Add(b.StreetName + " - " + b.PostalCode + " " + b.City);
                b_cnt += 1;

                //if (b_cnt < 99)
                //{
                //    continue;
                //}

                //if (DateTime.UtcNow - startUtc >= TimeSpan.FromSeconds(3590d))
                //{
                //    sf_token = MigrateAccount.GetSalesforceTokenProd();
                //    startUtc = DateTime.UtcNow;
                //}
                // 🔄 Refresh Salesforce-token vart 50:e bygg
                if (b_cnt % 50 == 0)
                {
                    sf_token = MigrateAccount.GetSalesforceTokenProd();
                }

                // LogHelper.WriteLine($"{b_cnt}/{sf_bygg.Count} - Bygg: {b.StreetName}")
                //LogHelper.WriteLine($"{b_cnt}/{sf_bygg.Count} - Bygg: {b.StreetName}");
                var systems = sfAssetsOracle.GetAssetLevel1FromOracle(connection, b.ByggRowId);
                // Oracle-spørringen joiner mot avtale (S_AGREE_ITEM/S_DOC_AGREE), så samme system
                // kommer som flere identiske rader. Dedupliker på AssetRowId slik at vi ikke
                // prosesserer - eller ved feil forsøker å opprette - samme system flere ganger.
                systems = systems.Where(x => !string.IsNullOrWhiteSpace(x.AssetRowId)).GroupBy(x => x.AssetRowId, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();


                string buseg = null;
                string busreg = null;
                int s_cnt = 0;
                foreach (var a in systems)
                {
                    s_cnt += 1;

                    //if (s_cnt < 11)
                    //    continue;

                    //LogHelper.WriteLine($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}");
                    // Console.Write($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}")
                    result.SystemsProcessed += 1;

                    var account = GetDpCustomerV2(conn, a.AccountOrgNo, a.AccountReskontro);
                    var sf_system = GetSfAssetRecord(conn, a.AssetRowId);

                    if(sf_system == null)
                    {
                        LogHelper.WriteLine($"Det finns ingen tbl_sf_asset för {a.Systemnr} - {a.Produkt}. Bygg: {b.ByggRowId}, {b.StreetName}");
                    }

                    string accountid;
                    string accountOrg = null;
                    string accountNo = null;
                    string accountName = null;


                    if (SafeCount(account) > 0 && string.Equals(account.paymentStatus, "N", StringComparison.OrdinalIgnoreCase))
                    {
                        var resolvedAccount = GetSFAccountByCustomerIDv3(account.id, conn);
                        if (resolvedAccount is null)
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY"; 
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Building Asset Owner";
                            }
                            else
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Dummy kunde";
                                //accountid = "001UB00000XSQ7rYAH";
                                //accountOrg = "000000001";
                                //accountNo = "555666777";
                                //accountName = "Building Asset Owner";
                            }
                        }
                        else
                        {
                            accountid = resolvedAccount.Id;
                        }
                        accountOrg = account.companyRegistrationNumber;
                        accountNo = account.customerId;
                        accountName = account.name;
                    }
                    else
                    {
                        if (env == "PROD")
                        {
                            accountid = "001Sh00000g69YPIAY";
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }
                        else
                        {
                            accountid = "001Sh00000g69YPIAY";  //001UB00000XSQ7rYAH
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }

                        string locationid = b.ByggSfId;

                        if (accountid == "001UB00000XSbhkYAD")
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                            }
                            else
                            {
                                accountid = "001UB00000XSQ7rYAH";
                            }
                        }
                        else if (accountid == "001Sh00000g69YPIAY" & env == "TEST")
                        {
                            //accountid = "001UB00000bj79nYAA";

                        }
                    }
                    if (SafeCount(sf_system) == 0 || string.IsNullOrEmpty(sf_system.asset_sf_id))
                    {
                        buseg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);
                        var prod = GetSfProduct2(a.Produkt, "System", conn);

                        if (!string.IsNullOrWhiteSpace(prod?.Id?.ToString()))
                        {

                            var systemRecord = new AssetRecord2()
                            {
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                                productid = prod.Id,
                                BusinessSegment = prod.BusinessSegment__c,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = b.ByggSfId,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                ByggId = b.ByggRowId,
                                Product = a.Produkt
                            };

                            LogHelper.Write(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");
                            result.Messages.Add(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");

                            var systemPostResult = PostAssetComposite(sf_token, systemRecord, ocpKey, compositeUrl, "refAsset");
                            var systemResponse = GetCompositeResponseByRef(systemPostResult, "refAsset");

                            string systemErr = null;
                            string asset_sf_id = null;

                            if (systemResponse is not null)
                            {
                                if (systemResponse.httpStatusCode == 200 || systemResponse.httpStatusCode == 201)
                                {
                                    asset_sf_id = GetBodyId((JObject)systemResponse.body);
                                }
                                else
                                {
                                    systemErr = GetBodyError(systemResponse.body);
                                }
                            }
                            else
                            {
                                systemErr = systemPostResult.errmsg;
                            }

                            var systemSave = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = b.ByggSfId,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = systemErr,
                                asset_sf_id = asset_sf_id,
                                ByggId = b.ByggRowId,
                                Product = a.Produkt
                            };

                            if (!SaveSFAssetRecord(conn, systemSave))
                            {
                                LogHelper.WriteLine(" !! Lokal lagring av system feilet - hopper over komponenter");
                                result.Failed.Add(systemSave);
                                continue;
                            }

                            if (string.IsNullOrEmpty(systemErr) && !string.IsNullOrEmpty(asset_sf_id))
                            {
                                result.Created.Add(systemSave);
                                LogHelper.WriteLine(" Created");
                            }
                            // LogHelper.WriteLine(" Created")
                            else
                            {
                                result.Failed.Add(systemSave);
                                // 
                                // LogHelper.WriteLine(" Failed")
                                LogHelper.WriteLine(" Failed");
                                continue;
                            }

                            var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                            foreach (var comp in assets)
                            {
                                result.ComponentsProcessed += 1;

                                var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                                if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                                {

                                    var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                    string systemnameL2;
                                    if (findProd.Count == 2)
                                    {
                                        var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                        systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                    }
                                    else
                                    {
                                        systemnameL2 = comp.ProduktLevel2;
                                    }

                                    string systemNameL2Search;
                                    if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf("FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        systemNameL2Search = "% FANCOIL";
                                        result.Messages.Add("Hit : " + systemnameL2);
                                    }
                                    else
                                    {
                                        systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                    }

                                    var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);
                                    AssetRecord2 componentSave;
                                    string compErr = null;
                                    string compSfId = null;

                                    LogHelper.WriteLine("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                    result.Messages.Add("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                    if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                    {
                                        var componentRecord = new AssetRecord2()
                                        {
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            productid = prodComp.Id,
                                            BusinessSegment = prodComp.BusinessSegment__c,
                                            AccountId = accountid,
                                            Description = null,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            Product = a.Produkt
                                        };

                                        var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                        var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");



                                        if (compResponse is not null)
                                        {
                                            if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                            {
                                                compSfId = GetBodyId((JObject)compResponse.body);
                                            }
                                            else
                                            {
                                                compErr = GetBodyError(compResponse.body);
                                            }
                                        }
                                        else
                                        {
                                            compErr = compPostResult.errmsg;
                                        }

                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = compErr,
                                            asset_sf_id = compSfId,
                                            Product = a.Produkt
                                        };
                                    }
                                    else
                                    {
                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = "Compnent not found in products",
                                            asset_sf_id = null,
                                            Product = a.Produkt
                                        };
                                    }

                                    SaveSFAssetRecord(conn, componentSave);

                                    if (string.IsNullOrEmpty(compErr) && !string.IsNullOrEmpty(compSfId))
                                    {
                                        result.Created.Add(componentSave);
                                    }
                                    else
                                    {
                                        result.Failed.Add(componentSave);
                                    }
                                }
                                else
                                {
                                    result.Existing.Add(new AssetRecord2()
                                    {
                                        asset_id = sf_asset.asset_id,
                                        asset_sf_id = sf_asset.asset_sf_id,
                                        Name = sf_asset.Name,
                                        Type__c = sf_asset.Type__c,
                                        ParentID = sf_asset.ParentID,
                                        level = 1
                                    });
                                }
                            }
                        }

                        else
                        {
                            busreg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);

                            var failedSystem = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = b.ByggSfId,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = "Product Notfound",
                                asset_sf_id = null,
                                Product = a.Produkt
                            };

                            SaveSFAssetRecord(conn, failedSystem);
                            result.Failed.Add(failedSystem);
                        }
                    }
                    else
                    {
                        //LogHelper.WriteLine(" Exists.");

                        // Ska vi uppdatera AccountId?
                        // Kolla om Dummykunde är satt till AccountId och ändra om det finns en befintlig

                        if (!string.IsNullOrEmpty(sf_system.asset_sf_id))
                        {
                            const string dummyAccountId = "001Sh00000g69YPIAY";
                            string currentAccountId = GetSalesforceAssetAccountId(
                                sf_system.asset_sf_id, sf_token, ocpKey, compositeUrl);

                            if (string.IsNullOrEmpty(currentAccountId) ||
                                string.Equals(currentAccountId, dummyAccountId, StringComparison.OrdinalIgnoreCase))
                            {
                                string patchError = PatchSalesforceAssetAccountId(sf_system.asset_sf_id, accountid, sf_token, ocpKey, compositeUrl);

                                if (string.IsNullOrEmpty(patchError))
                                {
                                    UpdateLocalAssetAccountId(conn, sf_system.asset_id, accountid);
                                    sf_system.AccountId = accountid;
                                    LogHelper.WriteLine($"Oppdatert Asset={sf_system.asset_sf_id}: AccountId {currentAccountId ?? "null"} -> {accountid}");
                                }
                                else
                                {
                                    sf_system.errmsg = patchError;
                                    result.Failed.Add(sf_system);
                                    LogHelper.WriteLine($"Feil ved oppdatering av Asset={sf_system.asset_sf_id}: {patchError}");
                                    continue;
                                }
                            }

                            if (sf_system.Name != a.Systemnr)
                            {
                                Dictionary<string, string> updateFields = new Dictionary<string, string>
                                {
                                    { "Name", a.Systemnr }
                                };
                                Utilities.PatchDataToSalesForce("Asset", sf_system.asset_sf_id, updateFields, sf_token, env, ocpKey);
                            }
                        }

                        string asset_sf_id = sf_system.asset_sf_id;

                        //var asset = new AssetRecord2()
                        //{
                        //    asset_id = sf_system.asset_id,
                        //    asset_sf_id = asset_sf_id,
                        //    Name = sf_system.Name,
                        //    Type__c = sf_system.Type__c,
                        //    ParentID = null,
                        //    level = 0
                        //};

                        var asset = new AssetRecord2()
                        {
                            asset_id = a.Asset_Row_ID,
                            Name = a.Systemnr,
                            Type__c = "System",
                            InstallDate = a.Opprettet,
                            OwnerId = buildownerid,
                            LocationId = b.ByggSfId,
                            AccountId = accountid,
                            Description = a.Systembeskrivelse2,
                            BusinessSegment__c = buseg,
                            Condition__c = "TG0",
                            ConditionNote__c = null,
                            Manufacturer__c = null,
                            ServedArea__c = a.Betjener,
                            level = 0,
                            errmsg = sf_system.errmsg,
                            asset_sf_id = asset_sf_id,
                            ByggId = b.ByggRowId,
                            Product = a.Produkt
                        };

                        if (
                                (b.ByggSfId != null && sf_system.LocationId != b.ByggSfId)
                                || a.Systemnr != sf_system.Name
                                || (sf_system.ByggId == null && b.ByggSfId != null)
                                || (sf_system.ByggId != b.ByggSfId )
                           )
                        {
                            SaveSFAssetRecord(conn, asset);
                            LogHelper.WriteLine($"Uppdaterat Systemnamn eller ByggId for Asset={sf_system.asset_sf_id}: Name {sf_system.Name} -> {a.Systemnr}, LocationId {sf_system.LocationId} -> {b.ByggSfId}");
                        }

                        result.Existing.Add(asset);

                        //var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                        //foreach (var comp in assets)
                        //{
                        //    result.ComponentsProcessed += 1;

                        //    var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                        //    if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                        //    {

                        //        var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                        //        string systemnameL2;
                        //        if (findProd.Count == 2)
                        //        {
                        //            var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                        //            systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                        //        }
                        //        else
                        //        {
                        //            systemnameL2 = comp.ProduktLevel2;
                        //        }

                        //        string systemNameL2Search;
                        //        if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf(" FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                        //        {
                        //            systemNameL2Search = "% FANCOIL";
                        //            result.Messages.Add("Hit : " + systemnameL2);
                        //        }
                        //        else
                        //        {
                        //            systemNameL2Search = systemnameL2.Replace("  ", " ").Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                        //        }

                        //        var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);

                        //        AssetRecord2 componentSave;

                        //        if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                        //        {

                        //            LogHelper.WriteLine("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                        //            result.Messages.Add("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                        //            var componentRecord = new AssetRecord2()
                        //            {
                        //                Name = systemnameL2,
                        //                Type__c = "Component",
                        //                SerialNumber = null,
                        //                InstallDate = a.Opprettet,
                        //                OperatingHours__c = null,
                        //                OwnerId = buildownerid,
                        //                productid = prodComp.Id,
                        //                BusinessSegment = prodComp.BusinessSegment__c,
                        //                LocationId = null,
                        //                AccountId = accountid,
                        //                Description = null,
                        //                BusinessSegment__c = a.PROD_CATG_CD,
                        //                Condition__c = "TG0",
                        //                ConditionNote__c = null,
                        //                Manufacturer__c = null,
                        //                ServedArea__c = a.Betjener,
                        //                ParentID = asset_sf_id,
                        //                Product = a.Produkt
                        //            };

                        //            var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                        //            var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");

                        //            string compErr = null;
                        //            string compSfId = null;

                        //            if (compResponse is not null)
                        //            {
                        //                if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                        //                {
                        //                    compSfId = GetBodyId((JObject)compResponse.body);
                        //                }
                        //                else
                        //                {
                        //                    compErr = GetBodyError(compResponse.body);
                        //                }
                        //            }
                        //            else
                        //            {
                        //                compErr = compPostResult.errmsg;
                        //            }

                        //            componentSave = new AssetRecord2()
                        //            {
                        //                asset_id = comp.Assetlevel2rowid,
                        //                Name = systemnameL2,
                        //                Type__c = "Component",
                        //                SerialNumber = null,
                        //                InstallDate = a.Opprettet,
                        //                OperatingHours__c = null,
                        //                OwnerId = buildownerid,
                        //                LocationId = null,
                        //                AccountId = accountid,
                        //                Description = a.Systembeskrivelse2,
                        //                BusinessSegment__c = a.PROD_CATG_CD,
                        //                Condition__c = "TG0",
                        //                ConditionNote__c = null,
                        //                Manufacturer__c = null,
                        //                ServedArea__c = a.Betjener,
                        //                ParentID = asset_sf_id,
                        //                level = 1,
                        //                errmsg = compErr,
                        //                asset_sf_id = compSfId,
                        //                Product = a.Produkt
                        //            };
                        //        }
                        //        else
                        //        {
                        //            componentSave = new AssetRecord2()
                        //            {
                        //                asset_id = comp.Assetlevel2rowid,
                        //                Name = systemnameL2,
                        //                Type__c = "Component",
                        //                SerialNumber = null,
                        //                InstallDate = a.Opprettet,
                        //                OperatingHours__c = null,
                        //                OwnerId = buildownerid,
                        //                LocationId = null,
                        //                AccountId = accountid,
                        //                Description = a.Systembeskrivelse2,
                        //                BusinessSegment__c = a.PROD_CATG_CD,
                        //                Condition__c = "TG0",
                        //                ConditionNote__c = null,
                        //                Manufacturer__c = null,
                        //                ServedArea__c = a.Betjener,
                        //                ParentID = asset_sf_id,
                        //                level = 1,
                        //                errmsg = "Component not found in products",
                        //                asset_sf_id = null,
                        //                Product = a.Produkt
                        //            };
                        //        }

                        //        SaveSFAssetRecord(conn, componentSave);

                        //        if (string.IsNullOrEmpty(componentSave.errmsg) && !string.IsNullOrEmpty(componentSave.asset_sf_id))
                        //        {
                        //            result.Created.Add(componentSave);
                        //        }
                        //        else
                        //        {
                        //            result.Failed.Add(componentSave);
                        //        }
                        //    }
                        //    else
                        //    {
                        //        result.Existing.Add(new AssetRecord2()
                        //        {
                        //            asset_id = sf_asset.asset_id,
                        //            asset_sf_id = sf_asset.asset_sf_id,
                        //            Name = sf_asset.Name,
                        //            Type__c = sf_asset.Type__c,
                        //            ParentID = sf_asset.ParentID,
                        //            level = 1
                        //        });
                        //    }
                        //}
                    }
                }
            }

            return result;
        }
        public static SfAssetSyncResult UpdateSFAssetsSomInteFinnsPaBygget(SqlConnection conn, OracleConnection connection, string sf_token, string ocpKey, string compositeUrl, string dep, string env, string speciellAvtale = "")
        {

            var result = new SfAssetSyncResult();

            var FagMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Automatikk", "Build Automation" }, { "Energi", "Build Automation" }, { "Ventilasjon", "Ventilation" }, { "Rondering", "Ventilation" }, { "Vann", "Pipes" }, { "Varme", "Pipes" }, { "Elektro", "Electro" }, { "Kjøling", "Cooling" } };
            SyncSfProduct2(sf_token, conn, compositeUrl, ocpKey);
            string buildownerid = "005Sh000005LzSDIA0";

            List<ByggRecord> sf_bygg;

            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(connection, dep, speciellAvtale: speciellAvtale).OrderBy(a => a.AvtaleNavn).ToList();

            sf_token = MigrateAccount.GetSalesforceTokenProd();
            var startUtc = DateTime.UtcNow;
            foreach (var avtal in avtaler)
            {
                result.Messages.Add(avtal.AvtaleNavn + " (" + avtal.AVTALEID + ")");

                var extrasystems = sfAssetsOracle.GetAssetLevel1FromOracleByAgreement(connection, avtal.AVTALEID);
                string byggIds = string.Join(", ", extrasystems.Select(x => $"'{x.ByggRowId}'").Distinct());

                foreach (var byggId in extrasystems.Select(x => x.ByggRowId).Distinct())
                {
                    var bygg = GetByggWithByggId(conn, byggId);
                    if (bygg == null || bygg.Count == 0)
                    {
                        LogHelper.WriteLine($"Bygg med ByggRowId={byggId} finnes ikke i tbl_sf_bygg. Må opprettes først.");
                        List<SfContactModule.SfResult> res = Locations1.RunByggSync_Oppdater_Savnet_Bygg(conn, connection, sf_token, ocpKey, compositeUrl, byggId);
                    }
                }

                sf_bygg = GetByggWithByggIds(conn, byggIds);

                result.BuildingsProcessed = SafeCount(sf_bygg);

                sf_token = MigrateAccount.GetSalesforceTokenProd();
                int b_cnt = 0;
                foreach (var b in sf_bygg.OrderBy(x => x.StreetName))
                {
                    result.Messages.Add(b.StreetName + " - " + b.PostalCode + " " + b.City);
                    b_cnt += 1;

                    //if (b_cnt < 99)
                    //{
                    //    continue;
                    //}

                    //if (DateTime.UtcNow - startUtc >= TimeSpan.FromSeconds(3590d))
                    //{
                    //    sf_token = MigrateAccount.GetSalesforceTokenProd();
                    //    startUtc = DateTime.UtcNow;
                    //}
                    // 🔄 Refresh Salesforce-token vart 50:e bygg
                    if (b_cnt % 50 == 0)
                    {
                        sf_token = MigrateAccount.GetSalesforceTokenProd();
                    }

                    // LogHelper.WriteLine($"{b_cnt}/{sf_bygg.Count} - Bygg: {b.StreetName}")
                    LogHelper.Write($"{b_cnt}/{sf_bygg.Count} - Bygg: {b.StreetName}");
                    var systems = sfAssetsOracle.GetAssetLevel1FromOracle(connection, b.ByggRowId);
                    // Oracle-spørringen joiner mot avtale (S_AGREE_ITEM/S_DOC_AGREE), så samme system
                    // kommer som flere identiske rader. Dedupliker på AssetRowId slik at vi ikke
                    // prosesserer - eller ved feil forsøker å opprette - samme system flere ganger.
                    systems = systems.Where(x => !string.IsNullOrWhiteSpace(x.AssetRowId)).GroupBy(x => x.AssetRowId, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();


                    string buseg = null;
                    string busreg = null;
                    int s_cnt = 0;
                    foreach (var a in systems)
                    {
                        s_cnt += 1;

                        //if (s_cnt < 11)
                        //    continue;

                        LogHelper.Write($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}");
                        // Console.Write($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}")
                        result.SystemsProcessed += 1;

                        var account = GetDpCustomerV2(conn, a.AccountOrgNo, a.AccountReskontro);
                        var sf_system = GetSfAssetRecord(conn, a.AssetRowId);

                        if (sf_system == null)
                        {
                            LogHelper.WriteLine($"Det finns ingen tbl_sf_asset för {a.Systemnr} - {a.Produkt}. Bygg: {b.ByggRowId}, {b.StreetName}");
                        }

                        string accountid;
                        string accountOrg = null;
                        string accountNo = null;
                        string accountName = null;


                        if (SafeCount(account) > 0 && string.Equals(account.paymentStatus, "N", StringComparison.OrdinalIgnoreCase))
                        {
                            var resolvedAccount = GetSFAccountByCustomerIDv3(account.id, conn);
                            if (resolvedAccount is null)
                            {
                                if (env == "PROD")
                                {
                                    accountid = "001Sh00000g69YPIAY";
                                    accountOrg = "000000001";
                                    accountNo = "555666777";
                                    accountName = "Building Asset Owner";
                                }
                                else
                                {
                                    accountid = "001Sh00000g69YPIAY";
                                    accountOrg = "000000001";
                                    accountNo = "555666777";
                                    accountName = "Dummy kunde";
                                    //accountid = "001UB00000XSQ7rYAH";
                                    //accountOrg = "000000001";
                                    //accountNo = "555666777";
                                    //accountName = "Building Asset Owner";
                                }
                            }
                            else
                            {
                                accountid = resolvedAccount.Id;
                            }
                            accountOrg = account.companyRegistrationNumber;
                            accountNo = account.customerId;
                            accountName = account.name;
                        }
                        else
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Building Asset Owner";
                            }
                            else
                            {
                                accountid = "001Sh00000g69YPIAY";  //001UB00000XSQ7rYAH
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Building Asset Owner";
                            }

                            string locationid = b.ByggSfId;

                            if (accountid == "001UB00000XSbhkYAD")
                            {
                                if (env == "PROD")
                                {
                                    accountid = "001Sh00000g69YPIAY";
                                }
                                else
                                {
                                    accountid = "001UB00000XSQ7rYAH";
                                }
                            }
                            else if (accountid == "001Sh00000g69YPIAY" & env == "TEST")
                            {
                                //accountid = "001UB00000bj79nYAA";

                            }
                        }
                        if (SafeCount(sf_system) == 0 || string.IsNullOrEmpty(sf_system.asset_sf_id))
                        {

                            buseg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);
                            var prod = GetSfProduct2(a.Produkt, "System", conn);

                            if (!string.IsNullOrWhiteSpace(prod?.Id?.ToString()))
                            {

                                var systemRecord = new AssetRecord2()
                                {
                                    Name = a.Systemnr,
                                    Type__c = "System",
                                    SerialNumber = null,
                                    InstallDate = a.Opprettet ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                                    productid = prod.Id,
                                    BusinessSegment = prod.BusinessSegment__c,
                                    OperatingHours__c = null,
                                    OwnerId = buildownerid,
                                    LocationId = b.ByggSfId,
                                    AccountId = accountid,
                                    Description = a.Systembeskrivelse2,
                                    BusinessSegment__c = buseg,
                                    Condition__c = "TG0",
                                    ConditionNote__c = null,
                                    Manufacturer__c = null,
                                    ServedArea__c = a.Betjener,
                                    ParentID = null,
                                    Product = a.Produkt
                                };

                                LogHelper.Write(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");
                                result.Messages.Add(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");

                                var systemPostResult = PostAssetComposite(sf_token, systemRecord, ocpKey, compositeUrl, "refAsset");
                                var systemResponse = GetCompositeResponseByRef(systemPostResult, "refAsset");

                                string systemErr = null;
                                string asset_sf_id = null;

                                if (systemResponse is not null)
                                {
                                    if (systemResponse.httpStatusCode == 200 || systemResponse.httpStatusCode == 201)
                                    {
                                        asset_sf_id = GetBodyId((JObject)systemResponse.body);
                                    }
                                    else
                                    {
                                        systemErr = GetBodyError(systemResponse.body);
                                    }
                                }
                                else
                                {
                                    systemErr = systemPostResult.errmsg;
                                }

                                var systemSave = new AssetRecord2()
                                {
                                    asset_id = a.Asset_Row_ID,
                                    Name = a.Systemnr,
                                    Type__c = "System",
                                    SerialNumber = null,
                                    InstallDate = a.Opprettet,
                                    OperatingHours__c = null,
                                    OwnerId = buildownerid,
                                    LocationId = b.ByggSfId,
                                    AccountId = accountid,
                                    Description = a.Systembeskrivelse2,
                                    BusinessSegment__c = buseg,
                                    Condition__c = "TG0",
                                    ConditionNote__c = null,
                                    Manufacturer__c = null,
                                    ServedArea__c = a.Betjener,
                                    ParentID = null,
                                    level = 0,
                                    errmsg = systemErr,
                                    asset_sf_id = asset_sf_id,
                                    Product = a.Produkt
                                };

                                if (!SaveSFAssetRecord(conn, systemSave))
                                {
                                    LogHelper.WriteLine(" !! Lokal lagring av system feilet - hopper over komponenter");
                                    result.Failed.Add(systemSave);
                                    continue;
                                }

                                if (string.IsNullOrEmpty(systemErr) && !string.IsNullOrEmpty(asset_sf_id))
                                {
                                    result.Created.Add(systemSave);
                                    LogHelper.WriteLine(" Created");
                                }
                                // LogHelper.WriteLine(" Created")
                                else
                                {
                                    result.Failed.Add(systemSave);
                                    // 
                                    // LogHelper.WriteLine(" Failed")
                                    LogHelper.WriteLine(" Failed");
                                    continue;
                                }

                                var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                                foreach (var comp in assets)
                                {
                                    result.ComponentsProcessed += 1;

                                    var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                                    if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                                    {

                                        var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                        string systemnameL2;
                                        if (findProd.Count == 2)
                                        {
                                            var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                            systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                        }
                                        else
                                        {
                                            systemnameL2 = comp.ProduktLevel2;
                                        }

                                        string systemNameL2Search;
                                        if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf("FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                        {
                                            systemNameL2Search = "% FANCOIL";
                                            result.Messages.Add("Hit : " + systemnameL2);
                                        }
                                        else
                                        {
                                            systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                        }

                                        var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);
                                        AssetRecord2 componentSave;
                                        string compErr = null;
                                        string compSfId = null;

                                        LogHelper.WriteLine("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                        result.Messages.Add("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                        if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                        {
                                            var componentRecord = new AssetRecord2()
                                            {
                                                Name = systemnameL2,
                                                Type__c = "Component",
                                                SerialNumber = null,
                                                InstallDate = a.Opprettet,
                                                OperatingHours__c = null,
                                                OwnerId = buildownerid,
                                                LocationId = null,
                                                productid = prodComp.Id,
                                                BusinessSegment = prodComp.BusinessSegment__c,
                                                AccountId = accountid,
                                                Description = null,
                                                BusinessSegment__c = buseg,
                                                Condition__c = "TG0",
                                                ConditionNote__c = null,
                                                Manufacturer__c = null,
                                                ServedArea__c = a.Betjener,
                                                ParentID = asset_sf_id,
                                                Product = a.Produkt
                                            };

                                            var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                            var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");



                                            if (compResponse is not null)
                                            {
                                                if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                                {
                                                    compSfId = GetBodyId((JObject)compResponse.body);
                                                }
                                                else
                                                {
                                                    compErr = GetBodyError(compResponse.body);
                                                }
                                            }
                                            else
                                            {
                                                compErr = compPostResult.errmsg;
                                            }

                                            componentSave = new AssetRecord2()
                                            {
                                                asset_id = comp.Assetlevel2rowid,
                                                Name = systemnameL2,
                                                Type__c = "Component",
                                                SerialNumber = null,
                                                InstallDate = a.Opprettet,
                                                OperatingHours__c = null,
                                                OwnerId = buildownerid,
                                                LocationId = null,
                                                AccountId = accountid,
                                                Description = a.Systembeskrivelse2,
                                                BusinessSegment__c = buseg,
                                                Condition__c = "TG0",
                                                ConditionNote__c = null,
                                                Manufacturer__c = null,
                                                ServedArea__c = a.Betjener,
                                                ParentID = asset_sf_id,
                                                level = 1,
                                                errmsg = compErr,
                                                asset_sf_id = compSfId,
                                                Product = a.Produkt
                                            };
                                        }
                                        else
                                        {
                                            componentSave = new AssetRecord2()
                                            {
                                                asset_id = comp.Assetlevel2rowid,
                                                Name = systemnameL2,
                                                Type__c = "Component",
                                                SerialNumber = null,
                                                InstallDate = a.Opprettet,
                                                OperatingHours__c = null,
                                                OwnerId = buildownerid,
                                                LocationId = null,
                                                AccountId = accountid,
                                                Description = a.Systembeskrivelse2,
                                                BusinessSegment__c = a.PROD_CATG_CD,
                                                Condition__c = "TG0",
                                                ConditionNote__c = null,
                                                Manufacturer__c = null,
                                                ServedArea__c = a.Betjener,
                                                ParentID = asset_sf_id,
                                                level = 1,
                                                errmsg = "Compnent not found in products",
                                                asset_sf_id = null,
                                                Product = a.Produkt
                                            };
                                        }

                                        SaveSFAssetRecord(conn, componentSave);

                                        if (string.IsNullOrEmpty(compErr) && !string.IsNullOrEmpty(compSfId))
                                        {
                                            result.Created.Add(componentSave);
                                        }
                                        else
                                        {
                                            result.Failed.Add(componentSave);
                                        }
                                    }
                                    else
                                    {
                                        result.Existing.Add(new AssetRecord2()
                                        {
                                            asset_id = sf_asset.asset_id,
                                            asset_sf_id = sf_asset.asset_sf_id,
                                            Name = sf_asset.Name,
                                            Type__c = sf_asset.Type__c,
                                            ParentID = sf_asset.ParentID,
                                            level = 1
                                        });
                                    }
                                }
                            }

                            else
                            {
                                busreg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);

                                var failedSystem = new AssetRecord2()
                                {
                                    asset_id = a.Asset_Row_ID,
                                    Name = a.Systemnr,
                                    Type__c = "System",
                                    SerialNumber = null,
                                    InstallDate = a.Opprettet,
                                    OperatingHours__c = null,
                                    OwnerId = buildownerid,
                                    LocationId = b.ByggSfId,
                                    AccountId = accountid,
                                    Description = a.Systembeskrivelse2,
                                    BusinessSegment__c = buseg,
                                    Condition__c = "TG0",
                                    ConditionNote__c = null,
                                    Manufacturer__c = null,
                                    ServedArea__c = a.Betjener,
                                    ParentID = null,
                                    level = 0,
                                    errmsg = "Product Notfound",
                                    asset_sf_id = null,
                                    Product = a.Produkt
                                };

                                SaveSFAssetRecord(conn, failedSystem);
                                result.Failed.Add(failedSystem);
                            }
                        }

                        else
                        {
                            LogHelper.WriteLine(" Exists.");

                            // Ska vi uppdatera AccountId?
                            // Kolla om Dummykunde är satt till AccountId och ändra om det finns en befintlig

                            if (!string.IsNullOrEmpty(sf_system.asset_sf_id))
                            {
                                const string dummyAccountId = "001Sh00000g69YPIAY";
                                string currentAccountId = GetSalesforceAssetAccountId(
                                    sf_system.asset_sf_id, sf_token, ocpKey, compositeUrl);

                                if (string.IsNullOrEmpty(currentAccountId) ||
                                    string.Equals(currentAccountId, dummyAccountId, StringComparison.OrdinalIgnoreCase))
                                {
                                    string patchError = PatchSalesforceAssetAccountId(
                                        sf_system.asset_sf_id, accountid, sf_token, ocpKey, compositeUrl);

                                    if (string.IsNullOrEmpty(patchError))
                                    {
                                        UpdateLocalAssetAccountId(conn, sf_system.asset_id, accountid);
                                        sf_system.AccountId = accountid;
                                        LogHelper.WriteLine($"Oppdatert Asset={sf_system.asset_sf_id}: AccountId {currentAccountId ?? "null"} -> {accountid}");
                                    }
                                    else
                                    {
                                        sf_system.errmsg = patchError;
                                        result.Failed.Add(sf_system);
                                        LogHelper.WriteLine($"Feil ved oppdatering av Asset={sf_system.asset_sf_id}: {patchError}");
                                        continue;
                                    }
                                }
                            }

                            // LogHelper.WriteLine(" Exists.")
                            string asset_sf_id = sf_system.asset_sf_id;

                            var asset = new AssetRecord2()
                            {
                                asset_id = sf_system.asset_id,
                                asset_sf_id = asset_sf_id,
                                Name = sf_system.Name,
                                Type__c = sf_system.Type__c,
                                ParentID = null,
                                level = 0,
                                Product = a.Produkt,
                                ByggId = sf_system.ByggId
                            };

                            if (b.ByggSfId != null && sf_system.LocationId != b.ByggSfId)
                            {
                                asset.LocationId = b.ByggSfId;
                                SaveSFAssetRecord(conn, asset);
                            }

                            result.Existing.Add(asset);

                            var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                            foreach (var comp in assets)
                            {
                                result.ComponentsProcessed += 1;

                                var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                                if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                                {

                                    var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                    string systemnameL2;
                                    if (findProd.Count == 2)
                                    {
                                        var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                        systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                    }
                                    else
                                    {
                                        systemnameL2 = comp.ProduktLevel2;
                                    }

                                    string systemNameL2Search;
                                    if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf(" FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        systemNameL2Search = "% FANCOIL";
                                        result.Messages.Add("Hit : " + systemnameL2);
                                    }
                                    else
                                    {
                                        systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                    }

                                    var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);

                                    AssetRecord2 componentSave;

                                    if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                    {

                                        LogHelper.WriteLine("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                        result.Messages.Add("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                        var componentRecord = new AssetRecord2()
                                        {
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            productid = prodComp.Id,
                                            BusinessSegment = prodComp.BusinessSegment__c,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = null,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            Product = a.Produkt
                                        };

                                        var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                        var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");

                                        string compErr = null;
                                        string compSfId = null;

                                        if (compResponse is not null)
                                        {
                                            if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                            {
                                                compSfId = GetBodyId((JObject)compResponse.body);
                                            }
                                            else
                                            {
                                                compErr = GetBodyError(compResponse.body);
                                            }
                                        }
                                        else
                                        {
                                            compErr = compPostResult.errmsg;
                                        }

                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = compErr,
                                            asset_sf_id = compSfId,
                                            Product = a.Produkt
                                        };
                                    }
                                    else
                                    {
                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = "Compnent not found in products",
                                            asset_sf_id = null,
                                            Product = a.Produkt
                                        };
                                    }

                                    SaveSFAssetRecord(conn, componentSave);

                                    if (string.IsNullOrEmpty(componentSave.errmsg) && !string.IsNullOrEmpty(componentSave.asset_sf_id))
                                    {
                                        result.Created.Add(componentSave);
                                    }
                                    else
                                    {
                                        result.Failed.Add(componentSave);
                                    }
                                }
                                else
                                {
                                    result.Existing.Add(new AssetRecord2()
                                    {
                                        asset_id = sf_asset.asset_id,
                                        asset_sf_id = sf_asset.asset_sf_id,
                                        Name = sf_asset.Name,
                                        Type__c = sf_asset.Type__c,
                                        ParentID = sf_asset.ParentID,
                                        level = 1
                                    });
                                }
                            }
                        }
                    }
                }

            }

            return result;
        }

        public static SfAssetSyncResult UpdateSFAssetsSomSaknasEfterKvalitetskontroll(SqlConnection conn, OracleConnection connection, string sf_token, string ocpKey, string compositeUrl, string env)
        {

            var result = new SfAssetSyncResult();

            var FagMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Automatikk", "Build Automation" }, { "Energi", "Build Automation" }, { "Ventilasjon", "Ventilation" }, { "Rondering", "Ventilation" }, { "Vann", "Pipes" }, { "Varme", "Pipes" }, { "Elektro", "Electro" }, { "Kjøling", "Cooling" } };
            SyncSfProduct2(sf_token, conn, compositeUrl, ocpKey);
            string buildownerid = "005Sh000005LzSDIA0";

            List<string> assetIds = Utilities.GetDataFromSqlServerAsString(conn, "select o.Id from tbl_temp_oracleasset o left join tbl_sf_asset a on o.Id=a.asset_id where o.Level=1 and (a.asset_id is null or a.asset_sf_id is null) order by o.byggId");

            //Distinct lista av bygg
            List<string> sf_bygg = Utilities.GetDataFromSqlServerAsString(conn, "select distinct o.ByggId from tbl_temp_oracleasset o left join tbl_sf_asset a on o.Id=a.asset_id where o.Level=1 and (a.asset_id is null or a.asset_sf_id is null) order by o.byggId");

            int b_cnt = 0;
            foreach (string bygg in sf_bygg)
            {
                b_cnt += 1;

                string bygg_sf_id = Utilities.GetDataFromSqlServerAsString(conn, $"select bygg_sf_id from tbl_sf_bygg where bygg_row_id = '{bygg}'").FirstOrDefault();

                if (b_cnt % 10 == 0)
                {
                    sf_token = MigrateAccount.GetSalesforceTokenProd();
                }

                LogHelper.Write($"{b_cnt}/{sf_bygg.Count} - Bygg: {bygg}");
                var systems = sfAssetsOracle.GetAssetLevel1FromOracle(connection, bygg);
                systems = systems.Where(x => !string.IsNullOrWhiteSpace(x.AssetRowId)).GroupBy(x => x.AssetRowId, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();

                string buseg = null;
                string busreg = null;
                int s_cnt = 0;
                foreach (var a in systems)
                {
                    s_cnt += 1;

                    if (!assetIds.Contains(a.AssetRowId))
                        continue;

                    LogHelper.WriteLine($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}");
                    // Console.Write($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}")
                    result.SystemsProcessed += 1;

                    var account = GetDpCustomerV2(conn, a.AccountOrgNo, a.AccountReskontro);
                    var sf_system = GetSfAssetRecord(conn, a.AssetRowId);

                    if (string.IsNullOrEmpty(a.Systemnr))
                        a.Systemnr = a.Betjener;

                    if (sf_system == null)
                    {
                        LogHelper.WriteLine($"Det finns ingen tbl_sf_asset för {a.Systemnr} - {a.Produkt}. Bygg: {bygg}");

                    }

                    string accountid;
                    string accountOrg = null;
                    string accountNo = null;
                    string accountName = null;


                    if (SafeCount(account) > 0 && string.Equals(account.paymentStatus, "N", StringComparison.OrdinalIgnoreCase))
                    {
                        var resolvedAccount = GetSFAccountByCustomerIDv3(account.id, conn);
                        if (resolvedAccount is null)
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Building Asset Owner";
                            }
                            else
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Dummy kunde";
                                //accountid = "001UB00000XSQ7rYAH";
                                //accountOrg = "000000001";
                                //accountNo = "555666777";
                                //accountName = "Building Asset Owner";
                            }
                        }
                        else
                        {
                            accountid = resolvedAccount.Id;
                        }
                        accountOrg = account.companyRegistrationNumber;
                        accountNo = account.customerId;
                        accountName = account.name;
                    }
                    else
                    {
                        if (env == "PROD")
                        {
                            accountid = "001Sh00000g69YPIAY";
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }
                        else
                        {
                            accountid = "001Sh00000g69YPIAY";  //001UB00000XSQ7rYAH
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }

                        if (accountid == "001UB00000XSbhkYAD")
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                            }
                            else
                            {
                                accountid = "001UB00000XSQ7rYAH";
                            }
                        }
                        else if (accountid == "001Sh00000g69YPIAY" & env == "TEST")
                        {
                            //accountid = "001UB00000bj79nYAA";

                        }
                    }
                    if (SafeCount(sf_system) == 0 || string.IsNullOrEmpty(sf_system.asset_sf_id))
                    {

                        buseg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);
                        var prod = GetSfProduct2(a.Produkt.Trim(), "System", conn);

                        if(prod == null)
                        {
                            LogHelper.WriteLine("Product not found: " + a.Produkt + " [" + a.Asset_Row_ID + "]");
                        }

                        if (!string.IsNullOrWhiteSpace(prod?.Id?.ToString()))
                        {

                            var systemRecord = new AssetRecord2()
                            {
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                                productid = prod.Id,
                                BusinessSegment = prod.BusinessSegment__c,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                Product = a.Produkt
                            };

                            LogHelper.Write(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");
                            result.Messages.Add(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");

                            var systemPostResult = PostAssetComposite(sf_token, systemRecord, ocpKey, compositeUrl, "refAsset");
                            var systemResponse = GetCompositeResponseByRef(systemPostResult, "refAsset");

                            string systemErr = null;
                            string asset_sf_id = null;

                            if (systemResponse is not null)
                            {
                                if (systemResponse.httpStatusCode == 200 || systemResponse.httpStatusCode == 201)
                                {
                                    asset_sf_id = GetBodyId((JObject)systemResponse.body);
                                }
                                else
                                {
                                    systemErr = GetBodyError(systemResponse.body);
                                }
                            }
                            else
                            {
                                systemErr = systemPostResult.errmsg;
                            }

                            var systemSave = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = systemErr,
                                asset_sf_id = asset_sf_id,
                                Product = a.Produkt
                            };

                            if (!SaveSFAssetRecord(conn, systemSave))
                            {
                                LogHelper.WriteLine(" !! Lokal lagring av system feilet - hopper over komponenter");
                                result.Failed.Add(systemSave);
                                continue;
                            }

                            if (string.IsNullOrEmpty(systemErr) && !string.IsNullOrEmpty(asset_sf_id))
                            {
                                result.Created.Add(systemSave);
                                LogHelper.WriteLine(" Created");
                            }
                            // LogHelper.WriteLine(" Created")
                            else
                            {
                                result.Failed.Add(systemSave);
                                // 
                                // LogHelper.WriteLine(" Failed")
                                LogHelper.WriteLine(" Failed");
                                continue;
                            }

                            var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                            foreach (var comp in assets)
                            {
                                result.ComponentsProcessed += 1;

                                var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                                if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                                {

                                    var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                    string systemnameL2;
                                    if (findProd.Count == 2)
                                    {
                                        var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                        systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                    }
                                    else
                                    {
                                        systemnameL2 = comp.ProduktLevel2;
                                    }

                                    string systemNameL2Search;
                                    if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf("FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        systemNameL2Search = "% FANCOIL";
                                        result.Messages.Add("Hit : " + systemnameL2);
                                    }
                                    else
                                    {
                                        systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                    }

                                    var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);
                                    AssetRecord2 componentSave;
                                    string compErr = null;
                                    string compSfId = null;

                                    LogHelper.WriteLine("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                    result.Messages.Add("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                    if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                    {
                                        var componentRecord = new AssetRecord2()
                                        {
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            productid = prodComp.Id,
                                            BusinessSegment = prodComp.BusinessSegment__c,
                                            AccountId = accountid,
                                            Description = null,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            Product = a.Produkt
                                        };

                                        var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                        var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");



                                        if (compResponse is not null)
                                        {
                                            if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                            {
                                                compSfId = GetBodyId((JObject)compResponse.body);
                                            }
                                            else
                                            {
                                                compErr = GetBodyError(compResponse.body);
                                            }
                                        }
                                        else
                                        {
                                            compErr = compPostResult.errmsg;
                                        }

                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = compErr,
                                            asset_sf_id = compSfId,
                                            Product = a.Produkt
                                        };
                                    }
                                    else
                                    {
                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = "Compnent not found in products",
                                            asset_sf_id = null,
                                            Product = a.Produkt
                                        };
                                    }

                                    SaveSFAssetRecord(conn, componentSave);

                                    if (string.IsNullOrEmpty(compErr) && !string.IsNullOrEmpty(compSfId))
                                    {
                                        result.Created.Add(componentSave);
                                    }
                                    else
                                    {
                                        result.Failed.Add(componentSave);
                                    }
                                }
                                else
                                {
                                    result.Existing.Add(new AssetRecord2()
                                    {
                                        asset_id = sf_asset.asset_id,
                                        asset_sf_id = sf_asset.asset_sf_id,
                                        Name = sf_asset.Name,
                                        Type__c = sf_asset.Type__c,
                                        ParentID = sf_asset.ParentID,
                                        level = 1
                                    });
                                }
                            }
                        }

                        else
                        {
                            busreg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);

                            var failedSystem = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = "Product Notfound",
                                asset_sf_id = null,
                                Product = a.Produkt
                            };

                            SaveSFAssetRecord(conn, failedSystem);
                            result.Failed.Add(failedSystem);
                        }
                    }

                    else
                    {
                        LogHelper.WriteLine(" Exists.");
                        // Ska vi uppdatera AccountId?
                        // Kolla om Dummykunde är satt till AccountId och ändra om det finns en befintlig

                        if (!string.IsNullOrEmpty(sf_system.asset_sf_id))
                        {
                            const string dummyAccountId = "001Sh00000g69YPIAY";
                            string currentAccountId = GetSalesforceAssetAccountId(
                                sf_system.asset_sf_id, sf_token, ocpKey, compositeUrl);

                            if (string.IsNullOrEmpty(currentAccountId) ||
                                string.Equals(currentAccountId, dummyAccountId, StringComparison.OrdinalIgnoreCase))
                            {
                                string patchError = PatchSalesforceAssetAccountId(
                                    sf_system.asset_sf_id, accountid, sf_token, ocpKey, compositeUrl);

                                if (string.IsNullOrEmpty(patchError))
                                {
                                    UpdateLocalAssetAccountId(conn, sf_system.asset_id, accountid);
                                    sf_system.AccountId = accountid;
                                    LogHelper.WriteLine($"Oppdatert Asset={sf_system.asset_sf_id}: AccountId {currentAccountId ?? "null"} -> {accountid}");
                                }
                                else
                                {
                                    sf_system.errmsg = patchError;
                                    result.Failed.Add(sf_system);
                                    LogHelper.WriteLine($"Feil ved oppdatering av Asset={sf_system.asset_sf_id}: {patchError}");
                                    continue;
                                }
                            }
                        }

                        // LogHelper.WriteLine(" Exists.")
                        string asset_sf_id = sf_system.asset_sf_id;

                        var asset = new AssetRecord2()
                        {
                            asset_id = sf_system.asset_id,
                            asset_sf_id = asset_sf_id,
                            Name = sf_system.Name,
                            Type__c = sf_system.Type__c,
                            ParentID = null,
                            level = 0,
                            Product = a.Produkt,
                            ByggId = sf_system.ByggId

                        };

                        if (bygg_sf_id != null && sf_system.LocationId != bygg_sf_id)
                        {
                            asset.LocationId = bygg_sf_id;
                            SaveSFAssetRecord(conn, asset);
                        }

                        result.Existing.Add(asset);

                        var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                        foreach (var comp in assets)
                        {
                            result.ComponentsProcessed += 1;

                            var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                            if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                            {

                                var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                string systemnameL2;
                                if (findProd.Count == 2)
                                {
                                    var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                    systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                }
                                else
                                {
                                    systemnameL2 = comp.ProduktLevel2;
                                }

                                string systemNameL2Search;
                                if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf(" FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    systemNameL2Search = "% FANCOIL";
                                    result.Messages.Add("Hit : " + systemnameL2);
                                }
                                else
                                {
                                    systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                }

                                var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);

                                AssetRecord2 componentSave;

                                if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                {

                                    LogHelper.WriteLine("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                    result.Messages.Add("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                    var componentRecord = new AssetRecord2()
                                    {
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        productid = prodComp.Id,
                                        BusinessSegment = prodComp.BusinessSegment__c,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = null,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        Product = a.Produkt
                                    };

                                    var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                    var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");

                                    string compErr = null;
                                    string compSfId = null;

                                    if (compResponse is not null)
                                    {
                                        if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                        {
                                            compSfId = GetBodyId((JObject)compResponse.body);
                                        }
                                        else
                                        {
                                            compErr = GetBodyError(compResponse.body);
                                        }
                                    }
                                    else
                                    {
                                        compErr = compPostResult.errmsg;
                                    }

                                    componentSave = new AssetRecord2()
                                    {
                                        asset_id = comp.Assetlevel2rowid,
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = a.Systembeskrivelse2,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        level = 1,
                                        errmsg = compErr,
                                        asset_sf_id = compSfId,
                                        Product = a.Produkt
                                    };
                                }
                                else
                                {
                                    componentSave = new AssetRecord2()
                                    {
                                        asset_id = comp.Assetlevel2rowid,
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = a.Systembeskrivelse2,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        level = 1,
                                        errmsg = "Compnent not found in products",
                                        asset_sf_id = null,
                                        Product = a.Produkt
                                    };
                                }

                                SaveSFAssetRecord(conn, componentSave);

                                if (string.IsNullOrEmpty(componentSave.errmsg) && !string.IsNullOrEmpty(componentSave.asset_sf_id))
                                {
                                    result.Created.Add(componentSave);
                                }
                                else
                                {
                                    result.Failed.Add(componentSave);
                                }
                            }
                            else
                            {
                                result.Existing.Add(new AssetRecord2()
                                {
                                    asset_id = sf_asset.asset_id,
                                    asset_sf_id = sf_asset.asset_sf_id,
                                    Name = sf_asset.Name,
                                    Type__c = sf_asset.Type__c,
                                    ParentID = sf_asset.ParentID,
                                    level = 1
                                });
                            }
                        }
                    }
                }
            }


            return result;
        }

        public static SfAssetSyncResult UpdateSFAssetsLevel2SomSaknasEfterKvalitetskontroll(SqlConnection conn, OracleConnection connection, string sf_token, string ocpKey, string compositeUrl, string env, string costCenter)
        {

            var result = new SfAssetSyncResult();

            var FagMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Automatikk", "Build Automation" }, { "Energi", "Build Automation" }, { "Ventilasjon", "Ventilation" }, { "Rondering", "Ventilation" }, { "Vann", "Pipes" }, { "Varme", "Pipes" }, { "Elektro", "Electro" }, { "Kjøling", "Cooling" } };
            SyncSfProduct2(sf_token, conn, compositeUrl, ocpKey);
            string buildownerid = "005Sh000005LzSDIA0";

            string sqlAssets = @"select distinct o.Parent_Row_id, b.bygg_row_id
                                    from tbl_temp_oracleasset o
                                    join (
	                                    select distinct b1.bygg_row_id, b1.bygg_sf_id, b1.StreetName from tbl_sf_bygg b1
	                                    join tbl_sf_avtale av on b1.bygg_row_id=av.byggId
	                                    where av.CostCenterId__c in (" + costCenter + @")
                                    ) b on o.ByggId=b.bygg_row_id
                                    join tbl_temp_oracleasset o1 on o1.Id=o.Parent_Row_id
                                    left join tbl_sf_asset a on a.asset_id=o.Id
                                    where o.Level=2
                                    and (a.asset_id is null or (a.errmsg is not null and a.errmsg != ''))";

            List<JObject> rows = Utilities.GetDataFromSqlServer(conn, sqlAssets);

            //Distinct lista av assets
            List<string> assetIds = rows.Select(a => a["Parent_Row_id"].ToString()).Distinct().ToList();
            //Distinct lista av bygg
            List<string> sf_bygg = rows.Select(a => a["bygg_row_id"].ToString()).Distinct().ToList();

            int b_cnt = 0;
            foreach (string bygg in sf_bygg)
            {
                b_cnt += 1;

                string bygg_sf_id = Utilities.GetDataFromSqlServerAsString(conn, $"select bygg_sf_id from tbl_sf_bygg where bygg_row_id = '{bygg}'").FirstOrDefault();

                if (b_cnt % 10 == 0)
                {
                    sf_token = MigrateAccount.GetSalesforceTokenProd();
                }

                LogHelper.Write($"{b_cnt}/{sf_bygg.Count} - Bygg: {bygg}");
                var systems = sfAssetsOracle.GetAssetLevel1FromOracle(connection, bygg);
                systems = systems.Where(x => !string.IsNullOrWhiteSpace(x.AssetRowId)).GroupBy(x => x.AssetRowId, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();

                string buseg = null;
                string busreg = null;
                int s_cnt = 0;
                foreach (var a in systems)
                {
                    s_cnt += 1;

                    if (!assetIds.Contains(a.AssetRowId))
                        continue;

                    if (a.AssetRowId == "1-B6HU0A")
                        s_cnt = s_cnt;

                    LogHelper.WriteLine($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}");
                    // Console.Write($" - System: {s_cnt}/{systems.Count} | {a.Systemnr} - {a.Produkt}")
                    result.SystemsProcessed += 1;

                    var account = GetDpCustomerV2(conn, a.AccountOrgNo, a.AccountReskontro);
                    var sf_system = GetSfAssetRecord(conn, a.AssetRowId);

                    if (string.IsNullOrEmpty(a.Systemnr))
                        a.Systemnr = a.Betjener;

                    if (sf_system == null)
                    {
                        LogHelper.WriteLine($"Det finns ingen tbl_sf_asset för {a.Systemnr} - {a.Produkt}. Bygg: {bygg}");

                    }

                    string accountid;
                    string accountOrg = null;
                    string accountNo = null;
                    string accountName = null;


                    if (SafeCount(account) > 0 && string.Equals(account.paymentStatus, "N", StringComparison.OrdinalIgnoreCase))
                    {
                        var resolvedAccount = GetSFAccountByCustomerIDv3(account.id, conn);
                        if (resolvedAccount is null)
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Building Asset Owner";
                            }
                            else
                            {
                                accountid = "001Sh00000g69YPIAY";
                                accountOrg = "000000001";
                                accountNo = "555666777";
                                accountName = "Dummy kunde";
                                //accountid = "001UB00000XSQ7rYAH";
                                //accountOrg = "000000001";
                                //accountNo = "555666777";
                                //accountName = "Building Asset Owner";
                            }
                        }
                        else
                        {
                            accountid = resolvedAccount.Id;
                        }
                        accountOrg = account.companyRegistrationNumber;
                        accountNo = account.customerId;
                        accountName = account.name;
                    }
                    else
                    {
                        if (env == "PROD")
                        {
                            accountid = "001Sh00000g69YPIAY";
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }
                        else
                        {
                            accountid = "001Sh00000g69YPIAY";  //001UB00000XSQ7rYAH
                            accountOrg = "000000001";
                            accountNo = "555666777";
                            accountName = "Building Asset Owner";
                        }

                        if (accountid == "001UB00000XSbhkYAD")
                        {
                            if (env == "PROD")
                            {
                                accountid = "001Sh00000g69YPIAY";
                            }
                            else
                            {
                                accountid = "001UB00000XSQ7rYAH";
                            }
                        }
                        else if (accountid == "001Sh00000g69YPIAY" & env == "TEST")
                        {
                            //accountid = "001UB00000bj79nYAA";

                        }
                    }
                    if (SafeCount(sf_system) == 0 || string.IsNullOrEmpty(sf_system.asset_sf_id))
                    {

                        buseg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);
                        var prod = GetSfProduct2(a.Produkt.Trim(), "System", conn);

                        if (prod == null)
                        {
                            LogHelper.WriteLine("Product not found: " + a.Produkt + " [" + a.Asset_Row_ID + "]");
                        }

                        if (!string.IsNullOrWhiteSpace(prod?.Id?.ToString()))
                        {

                            var systemRecord = new AssetRecord2()
                            {
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet ?? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                                productid = prod.Id,
                                BusinessSegment = prod.BusinessSegment__c,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                Product = a.Produkt
                            };

                            LogHelper.Write(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");
                            result.Messages.Add(" Create System " + a.Systemnr + " [" + a.Asset_Row_ID + "]");

                            var systemPostResult = PostAssetComposite(sf_token, systemRecord, ocpKey, compositeUrl, "refAsset");
                            var systemResponse = GetCompositeResponseByRef(systemPostResult, "refAsset");

                            string systemErr = null;
                            string asset_sf_id = null;

                            if (systemResponse is not null)
                            {
                                if (systemResponse.httpStatusCode == 200 || systemResponse.httpStatusCode == 201)
                                {
                                    asset_sf_id = GetBodyId((JObject)systemResponse.body);
                                }
                                else
                                {
                                    systemErr = GetBodyError(systemResponse.body);
                                }
                            }
                            else
                            {
                                systemErr = systemPostResult.errmsg;
                            }

                            var systemSave = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = systemErr,
                                asset_sf_id = asset_sf_id,
                                Product = a.Produkt
                            };

                            if (!SaveSFAssetRecord(conn, systemSave))
                            {
                                LogHelper.WriteLine(" !! Lokal lagring av system feilet - hopper over komponenter");
                                result.Failed.Add(systemSave);
                                continue;
                            }

                            if (string.IsNullOrEmpty(systemErr) && !string.IsNullOrEmpty(asset_sf_id))
                            {
                                result.Created.Add(systemSave);
                                LogHelper.WriteLine(" Created");
                            }
                            // LogHelper.WriteLine(" Created")
                            else
                            {
                                result.Failed.Add(systemSave);
                                // 
                                // LogHelper.WriteLine(" Failed")
                                LogHelper.WriteLine(" Failed");
                                continue;
                            }

                            var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                            foreach (var comp in assets)
                            {
                                result.ComponentsProcessed += 1;

                                var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                                if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                                {

                                    var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                    string systemnameL2;
                                    if (findProd.Count == 2)
                                    {
                                        var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                        systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                    }
                                    else
                                    {
                                        systemnameL2 = comp.ProduktLevel2;
                                    }

                                    string systemNameL2Search;
                                    if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf("FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        systemNameL2Search = "% FANCOIL";
                                        result.Messages.Add("Hit : " + systemnameL2);
                                    }
                                    else
                                    {
                                        systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                    }

                                    var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);
                                    AssetRecord2 componentSave;
                                    string compErr = null;
                                    string compSfId = null;

                                    LogHelper.WriteLine("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                    result.Messages.Add("  --n-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                    if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                    {
                                        var componentRecord = new AssetRecord2()
                                        {
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            productid = prodComp.Id,
                                            BusinessSegment = prodComp.BusinessSegment__c,
                                            AccountId = accountid,
                                            Description = null,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            Product = a.Produkt
                                        };

                                        var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                        var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");



                                        if (compResponse is not null)
                                        {
                                            if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                            {
                                                compSfId = GetBodyId((JObject)compResponse.body);
                                            }
                                            else
                                            {
                                                compErr = GetBodyError(compResponse.body);
                                            }
                                        }
                                        else
                                        {
                                            compErr = compPostResult.errmsg;
                                        }

                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = buseg,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = compErr,
                                            asset_sf_id = compSfId,
                                            Product = a.Produkt
                                        };
                                    }
                                    else
                                    {
                                        componentSave = new AssetRecord2()
                                        {
                                            asset_id = comp.Assetlevel2rowid,
                                            Name = systemnameL2,
                                            Type__c = "Component",
                                            SerialNumber = null,
                                            InstallDate = a.Opprettet,
                                            OperatingHours__c = null,
                                            OwnerId = buildownerid,
                                            LocationId = null,
                                            AccountId = accountid,
                                            Description = a.Systembeskrivelse2,
                                            BusinessSegment__c = a.PROD_CATG_CD,
                                            Condition__c = "TG0",
                                            ConditionNote__c = null,
                                            Manufacturer__c = null,
                                            ServedArea__c = a.Betjener,
                                            ParentID = asset_sf_id,
                                            level = 1,
                                            errmsg = "Compnent not found in products",
                                            asset_sf_id = null,
                                            Product = a.Produkt
                                        };
                                    }

                                    SaveSFAssetRecord(conn, componentSave);

                                    if (string.IsNullOrEmpty(compErr) && !string.IsNullOrEmpty(compSfId))
                                    {
                                        result.Created.Add(componentSave);
                                    }
                                    else
                                    {
                                        result.Failed.Add(componentSave);
                                    }
                                }
                                else
                                {
                                    result.Existing.Add(new AssetRecord2()
                                    {
                                        asset_id = sf_asset.asset_id,
                                        asset_sf_id = sf_asset.asset_sf_id,
                                        Name = sf_asset.Name,
                                        Type__c = sf_asset.Type__c,
                                        ParentID = sf_asset.ParentID,
                                        level = 1
                                    });
                                }
                            }
                        }

                        else
                        {
                            busreg = ConvertAvtalefagTextToEnglishString(a.PROD_CATG_CD, FagMap);

                            var failedSystem = new AssetRecord2()
                            {
                                asset_id = a.Asset_Row_ID,
                                Name = a.Systemnr,
                                Type__c = "System",
                                SerialNumber = null,
                                InstallDate = a.Opprettet,
                                OperatingHours__c = null,
                                OwnerId = buildownerid,
                                LocationId = bygg_sf_id,
                                AccountId = accountid,
                                Description = a.Systembeskrivelse2,
                                BusinessSegment__c = buseg,
                                Condition__c = "TG0",
                                ConditionNote__c = null,
                                Manufacturer__c = null,
                                ServedArea__c = a.Betjener,
                                ParentID = null,
                                level = 0,
                                errmsg = "Product Notfound",
                                asset_sf_id = null,
                                Product = a.Produkt
                            };

                            SaveSFAssetRecord(conn, failedSystem);
                            result.Failed.Add(failedSystem);
                        }
                    }

                    else
                    {
                        LogHelper.WriteLine(" Exists.");
                        // Ska vi uppdatera AccountId?
                        // Kolla om Dummykunde är satt till AccountId och ändra om det finns en befintlig

                        if (!string.IsNullOrEmpty(sf_system.asset_sf_id))
                        {
                            const string dummyAccountId = "001Sh00000g69YPIAY";
                            string currentAccountId = GetSalesforceAssetAccountId(
                                sf_system.asset_sf_id, sf_token, ocpKey, compositeUrl);

                            if (string.IsNullOrEmpty(currentAccountId) ||
                                string.Equals(currentAccountId, dummyAccountId, StringComparison.OrdinalIgnoreCase))
                            {
                                string patchError = PatchSalesforceAssetAccountId(
                                    sf_system.asset_sf_id, accountid, sf_token, ocpKey, compositeUrl);

                                if (string.IsNullOrEmpty(patchError))
                                {
                                    UpdateLocalAssetAccountId(conn, sf_system.asset_id, accountid);
                                    sf_system.AccountId = accountid;
                                    LogHelper.WriteLine($"Oppdatert Asset={sf_system.asset_sf_id}: AccountId {currentAccountId ?? "null"} -> {accountid}");
                                }
                                else
                                {
                                    sf_system.errmsg = patchError;
                                    result.Failed.Add(sf_system);
                                    LogHelper.WriteLine($"Feil ved oppdatering av Asset={sf_system.asset_sf_id}: {patchError}");
                                    continue;
                                }
                            }
                        }

                        // LogHelper.WriteLine(" Exists.")
                        string asset_sf_id = sf_system.asset_sf_id;

                        var asset = new AssetRecord2()
                        {
                            asset_id = sf_system.asset_id,
                            asset_sf_id = asset_sf_id,
                            Name = sf_system.Name,
                            Type__c = sf_system.Type__c,
                            ParentID = null,
                            level = 0,
                            Product = a.Produkt,
                            ByggId = sf_system.ByggId
                        };

                        if (bygg_sf_id != null && sf_system.LocationId != bygg_sf_id)
                        {
                            asset.LocationId = bygg_sf_id;
                            SaveSFAssetRecord(conn, asset);
                        }

                        result.Existing.Add(asset);

                        var assets = GetAssetLevel2FromOracle(connection, a.Asset_Row_ID);

                        foreach (var comp in assets)
                        {
                            result.ComponentsProcessed += 1;

                            var sf_asset = GetSfAssetRecord(conn, comp.Assetlevel2rowid);

                            if (SafeCount(sf_asset) == 0 || string.IsNullOrEmpty(sf_asset.asset_sf_id) || sf_asset.asset_sf_id == "System.Object[]")
                            {

                                var findProd = GetSiebelProductBundle(connection, comp.PART_NUM);

                                string systemnameL2;
                                if (findProd.Count == 2)
                                {
                                    var match = findProd.FirstOrDefault(x => string.Equals(x.ROW_ID, comp.PROD_ID, StringComparison.OrdinalIgnoreCase));
                                    systemnameL2 = match is not null && !string.IsNullOrEmpty(match.navn) ? match.navn : comp.ProduktLevel2;
                                }
                                else
                                {
                                    systemnameL2 = comp.ProduktLevel2;
                                }

                                string systemNameL2Search;
                                if (!string.IsNullOrEmpty(systemnameL2) && systemnameL2.Trim().IndexOf(" FANCOIL", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    systemNameL2Search = "% FANCOIL";
                                    result.Messages.Add("Hit : " + systemnameL2);
                                }
                                else
                                {
                                    systemNameL2Search = systemnameL2.Replace("AGGREGAT  (36)", "AGGREGAT (36)").Replace("STYRING  (36)", "STYRING (36)");
                                }

                                var prodComp = GetSfProduct2(systemNameL2Search, "Component", conn);

                                AssetRecord2 componentSave;

                                if (prodComp is not null && !string.IsNullOrWhiteSpace(prodComp.Id))
                                {

                                    LogHelper.WriteLine("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");
                                    result.Messages.Add("   --e-- Creating level 2 - " + systemnameL2 + "[" + comp.Assetlevel2rowid + "]");

                                    var componentRecord = new AssetRecord2()
                                    {
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        productid = prodComp.Id,
                                        BusinessSegment = prodComp.BusinessSegment__c,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = null,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        Product = a.Produkt
                                    };

                                    var compPostResult = PostAssetComposite(sf_token, componentRecord, ocpKey, compositeUrl, "refAsset");
                                    var compResponse = GetCompositeResponseByRef(compPostResult, "refAsset");

                                    string compErr = null;
                                    string compSfId = null;

                                    if (compResponse is not null)
                                    {
                                        if (compResponse.httpStatusCode == 200 || compResponse.httpStatusCode == 201)
                                        {
                                            compSfId = GetBodyId((JObject)compResponse.body);
                                        }
                                        else
                                        {
                                            compErr = GetBodyError(compResponse.body);
                                        }
                                    }
                                    else
                                    {
                                        compErr = compPostResult.errmsg;
                                    }

                                    componentSave = new AssetRecord2()
                                    {
                                        asset_id = comp.Assetlevel2rowid,
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = a.Systembeskrivelse2,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        level = 1,
                                        errmsg = compErr,
                                        asset_sf_id = compSfId,
                                        Product = a.Produkt
                                    };
                                }
                                else
                                {
                                    componentSave = new AssetRecord2()
                                    {
                                        asset_id = comp.Assetlevel2rowid,
                                        Name = systemnameL2,
                                        Type__c = "Component",
                                        SerialNumber = null,
                                        InstallDate = a.Opprettet,
                                        OperatingHours__c = null,
                                        OwnerId = buildownerid,
                                        LocationId = null,
                                        AccountId = accountid,
                                        Description = a.Systembeskrivelse2,
                                        BusinessSegment__c = a.PROD_CATG_CD,
                                        Condition__c = "TG0",
                                        ConditionNote__c = null,
                                        Manufacturer__c = null,
                                        ServedArea__c = a.Betjener,
                                        ParentID = asset_sf_id,
                                        level = 1,
                                        errmsg = "Compnent not found in products",
                                        asset_sf_id = null,
                                        Product = a.Produkt
                                    };
                                }

                                SaveSFAssetRecord(conn, componentSave);

                                if (string.IsNullOrEmpty(componentSave.errmsg) && !string.IsNullOrEmpty(componentSave.asset_sf_id))
                                {
                                    result.Created.Add(componentSave);
                                }
                                else
                                {
                                    result.Failed.Add(componentSave);
                                }
                            }
                            else
                            {
                                result.Existing.Add(new AssetRecord2()
                                {
                                    asset_id = sf_asset.asset_id,
                                    asset_sf_id = sf_asset.asset_sf_id,
                                    Name = sf_asset.Name,
                                    Type__c = sf_asset.Type__c,
                                    ParentID = sf_asset.ParentID,
                                    level = 1
                                });
                            }
                        }
                    }
                }
            }


            return result;
        }

        public static void UppdateraAssetsMedLocationIdFromSalesForce(SqlConnection conn, string sf_token, string ocpKey, string compositeUrl)
        {
            string sql = @"select asset_sf_id from tbl_sf_asset where Type__c='System' and asset_sf_id is not null and LocationId is not null and LocationId not in (
                                SELECT Id FROM tbl_temp_salesforcelocations WHERE t.Type != 'ConsignmentStock'
                            )";

            List<JObject> rows = Utilities.GetDataFromSqlServer(conn, sql);

            var assetIds = rows.Select(x => x["asset_sf_id"]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            for (int i = 0; i < assetIds.Count; i += 200)
            {
                var batch = assetIds.Skip(i).Take(200);
                string assetIdString = string.Join(",", batch.Select(x => $"'{x}'"));

                string soql = $"SELECT Id, LocationId FROM Asset WHERE Id IN ({assetIdString})";
                var sfRows = Utilities.GetDataFromSalesforce(soql, sf_token, ocpKey, compositeUrl);

                string update_sql = "";
                foreach (var sfRow in sfRows)
                {
                    string assetid = sfRow["Id"]?.ToString();
                    string locationId = sfRow["LocationId"]?.ToString();

                    if (!string.IsNullOrWhiteSpace(locationId))
                        update_sql += $"update tbl_sf_asset set LocationId='{locationId}', ConditionNote__c='upd location' where asset_sf_id='{assetid}';";
                }
                Utilities.PostDataToSqlServer(conn, update_sql);
                LogHelper.WriteLine($"Uppdaterat {batch.Count() + i} / {assetIds.Count}.");
            }
        }



        public static void KollaAttAssetsVerkligenFinnsISF(SqlConnection conn, OracleConnection connection, string sf_token, string ocpKey, string compositeUrl, string dep, string env, string speciellAvtale = "")
        {
            string sql = @"select a1.asset_sf_id sf_id_system, a2.asset_sf_id sf_id_component
                            from tbl_sf_techinfo t
                            join tbl_sf_asset a2 on t.parent_id=a2.asset_id
                            join tbl_sf_asset a1 on a2.ParentID=a1.asset_sf_id
                            where --b.StreetName like 'Mørkvedbadet' 
                            t.errormsg is not null 
                            and t.errormsg like 'INSUFFICIENT_ACCESS_OR_READONLY - You %'
                            and a1.asset_sf_id is not null
                            and a2.asset_sf_id is not null
                            order by a1.asset_sf_id, a2.asset_sf_id";

            List<JObject> rows = Utilities.GetDataFromSqlServer(conn, sql);

            var allSfIds = new HashSet<string>();

            var systemIds = rows.Select(x => x["sf_id_system"]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            for (int i = 0; i < systemIds.Count; i += 200)
            {
                var batch = systemIds.Skip(i).Take(200);
                string systemIdString = string.Join(",",batch.Select(x => $"'{x}'"));

                string soql = $"SELECT Id FROM Asset WHERE Id IN ({systemIdString})";
                var sfRows = Utilities.GetDataFromSalesforce(soql, sf_token, ocpKey, compositeUrl);

                foreach (var sfRow in sfRows)
                {
                    string? id = sfRow["Id"]?.ToString();

                    if (!string.IsNullOrWhiteSpace(id))
                        allSfIds.Add(id);
                }

            }
            var missingSystemIds = systemIds.Where(id => !allSfIds.Contains(id)).ToList();
            foreach (var missingId in missingSystemIds)
            {
                Utilities.PostDataToSqlServer(conn, $"update tbl_sf_asset set Manufacturer__c='Saknas i SF' where asset_sf_id='{missingId}'");
            }
            LogHelper.WriteLine($"Saknas i SF: {missingSystemIds.Count} systemer. Se Manufacturer__c='Saknas i SF'");
            allSfIds.Clear();


            var componentIds = rows.Select(x => x["sf_id_component"]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            for (int i = 0; i < componentIds.Count; i += 200)
            {
                var batch = componentIds.Skip(i).Take(200);
                string componentIdString = string.Join(",", batch.Select(x => $"'{x}'"));

                string soql = $"SELECT Id FROM Asset WHERE Id IN ({componentIdString})";
                var sfRows = Utilities.GetDataFromSalesforce(soql, sf_token, ocpKey, compositeUrl);

                foreach (var sfRow in sfRows)
                {
                    string? id = sfRow["Id"]?.ToString();

                    if (!string.IsNullOrWhiteSpace(id))
                        allSfIds.Add(id);
                }

            }
            var missingComponentIds = componentIds.Where(id => !allSfIds.Contains(id)).ToList();
            foreach (var missingId in missingComponentIds)
            {
                Utilities.PostDataToSqlServer(conn, $"update tbl_sf_asset set Manufacturer__c='Saknas i SF' where asset_sf_id='{missingId}'");
            }
            LogHelper.WriteLine($"Saknas i SF: {missingComponentIds.Count} systemer. Se Manufacturer__c='Saknas i SF'");
        }

        private static string GetString(IDataRecord reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;
            return reader.GetValue(ordinal).ToString();
        }
        public static AssetRecord2 GetSfAssetRecord(SqlConnection conn, string assetId)
        {
            if (string.IsNullOrEmpty(assetId))
            {
                LogHelper.WriteLine($"AssetId = null");
                return null;
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT * FROM tbl_sf_asset WHERE asset_id = @asset_id";
                cmd.Parameters.AddWithValue("@asset_id", assetId);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new AssetRecord2()
                        {
                            Name = GetString(reader, "Name"),
                            asset_id = GetString(reader, "asset_id"),
                            asset_sf_id = GetString(reader, "asset_sf_id"),
                            LocationId = GetString(reader, "LocationId"),
                            ByggId = GetString(reader, "ByggId")
                        };
                    }
                }
            }

            return null;
        }

        private static string GetSalesforceAssetAccountId(string salesforceAssetId, string token, string ocpKey, string apiUrl)
        {
            string escapedId = salesforceAssetId.Replace("'", "\\'");
            string soql = $"SELECT Id, AccountId FROM Asset WHERE Id = '{escapedId}' LIMIT 1";
            string url = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                var response = client.GetAsync(url).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                var root = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                var record = root["records"]?.FirstOrDefault();
                if (record is null)
                    throw new InvalidOperationException($"Asset {salesforceAssetId} finnes ikke i Salesforce.");

                return record["AccountId"]?.Type == JTokenType.Null
                    ? null
                    : record["AccountId"]?.ToString();
            }
        }

        public static List<SalesforceAsset> GetSalesforceAsset(string name, string locationId, string token, string ocpKey, string apiUrl)
        {
            string soql = $"SELECT Id, LocationId, AccountId FROM Asset WHERE Name = '{name}' AND LocationId = '{locationId}'";
            string url = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                var response = client.GetAsync(url).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
                var root = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                var records = root["records"]?.ToList();

                if (records is null || records.Count == 0)
                    return new List<SalesforceAsset>();

                var assets = new List<SalesforceAsset>();
                foreach (var record in records)
                {
                    assets.Add(new SalesforceAsset
                    {
                        Id = record["Id"]?.ToString(),
                        LocationId = record["LocationId"]?.Type == JTokenType.Null ? null : record["LocationId"]?.ToString(),
                        AccountId = record["AccountId"]?.Type == JTokenType.Null ? null : record["AccountId"]?.ToString()
                    });
                }

                return assets;
            }
        }

        private static string PatchSalesforceAssetAccountId(string salesforceAssetId, string accountId, string token, string ocpKey, string apiUrl)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return "Nytt AccountId er tomt.";

            var request = new
            {
                allOrNone = true,
                compositeRequest = new[]
                {
                    new
                    {
                        method = "PATCH",
                        url = $"/services/data/v62.0/sobjects/Asset/{salesforceAssetId}",
                        referenceId = "patchAssetAccount",
                        body = new { AccountId = accountId }
                    }
                }
            };

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                var content = new StringContent(JsonConvert.SerializeObject(request), Encoding.UTF8, "application/json");
                var response = client.PostAsync($"{apiUrl.TrimEnd('/')}/salesforce/v1/composite", content).GetAwaiter().GetResult();
                string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!response.IsSuccessStatusCode)
                    return $"HTTP {(int)response.StatusCode}: {responseText}";

                var parsed = ParseCompositeResponse(responseText);
                var item = parsed?.FirstOrDefault();
                if (item is not null && item.httpStatusCode >= 200 && item.httpStatusCode < 300)
                    return null;

                return item is null
                    ? "Salesforce returnerte ingen compositeResponse. " + responseText
                    : GetBodyError(item.body) ?? $"HTTP {item.httpStatusCode}: {item.body}";
            }
        }

        private static void UpdateLocalAssetAccountId(SqlConnection conn, string assetId, string accountId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE tbl_sf_asset SET AccountId = @AccountId WHERE asset_id = @asset_id";
                cmd.Parameters.AddWithValue("@AccountId", accountId);
                cmd.Parameters.AddWithValue("@asset_id", assetId);
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException($"Kunne ikke oppdatere lokal Asset med asset_id={assetId}.");
            }
        }

        public static void UpdateLocalAssetSalesForceId(SqlConnection conn, string assetId, string sf_asset_id)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"UPDATE tbl_sf_asset SET asset_sf_id = '{sf_asset_id}' WHERE asset_id = '{assetId}'";
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException($"Kunne ikke oppdatere lokal Asset med asset_id={assetId}.");
            }
        }
        #endregion

        #region TEXT / MAPPING

        public static string ConvertAvtalefagTextToEnglishString(string text, Dictionary<string, string> mapping)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return "";
            }

            var items = new List<string>();
            string[] lines = System.Text.RegularExpressions.Regex.Split(text, @"\r?\n");

            foreach (var ln in lines)
            {
                string t = ln.Trim();
                if (string.IsNullOrWhiteSpace(t))
                    continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(t, "^(AVTALEFAG|[-]+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    continue;
                items.Add(t);
            }

            var mapped = items.Select(f => mapping.ContainsKey(f) ? mapping[f] : f).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x);

            return string.Join(";", mapped).Trim();
        }

        #endregion

        #region POST TO SF
        private static string FormatDateForSf(object value)
        {
            if (value is null || value is DBNull)
            {
                return null;
            }

            if (value is DateTime)
            {
                return ((DateTime)value).ToString("yyyy-MM-dd");
            }

            DateTime dt;
            if (DateTime.TryParse(value.ToString(), out dt))
            {
                return dt.ToString("yyyy-MM-dd");
            }

            return null;
        }
        public static PostAssetResult PostAssetComposite(string sf_token, AssetRecord2 @record, string ocpKey, string compositeUrl, string referenceId)
        {

            var compositeRequest = new List<CompositeRequestItem>()
            {
            new CompositeRequestItem()
                {
                @method = "POST",
                url = "/services/data/v62.0/sobjects/Asset",
                referenceId = referenceId,
                body = new
                    {
                    @record.Name,
                    @record.Type__c,
                    Product2Id = @record.productid,
                    @record.SerialNumber,
                    InstallDate = FormatDateForSf(@record.InstallDate),
                    @record.OperatingHours__c,
                    IsActive__c = true,
                    @record.OwnerId,
                    @record.LocationId,
                    @record.AccountId,
                    @record.Description,
                    BusinessSegment__c = @record.BusinessSegment,
                    @record.Condition__c,
                    @record.ConditionNote__c,
                    @record.Manufacturer__c,
                    @record.ServedArea__c,
                    ParentId = @record.ParentID
                }
            }
        };

            string payload = JsonConvert.SerializeObject(new { compositeRequest }, new JsonSerializerSettings() { NullValueHandling = NullValueHandling.Include });

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = AuthenticationHeaderValue.Parse(sf_token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                var content = new StringContent(payload, Encoding.UTF8, "application/json");

                // Try
                // Dim url As String = $"{compositeUrl}/salesforce/v1/composite"
                // Dim response = client.PostAsync(url, content).GetAwaiter().GetResult()
                // Dim responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult()

                // If response.IsSuccessStatusCode Then
                // Dim parsed = ParseCompositeResponse(responseText)
                // Dim errText = ExtractErrorFromRawBody(responseText)
                // Return New PostAssetResult With {
                // .Name = parsed,
                // .errmsg = errText,
                // .row_id = Nothing
                // }
                // Else
                // Dim parsed = ParseCompositeResponse(responseText)
                // Dim errText = ExtractErrorFromRawBody(responseText)

                // Return New PostAssetResult With {
                // .Name = parsed,
                // .errmsg = errText,
                // .row_id = Nothing
                // }
                // End If

                // Catch ex As Exception
                // Return New PostAssetResult With {
                // .Name = New List(Of CompositeSubResponse),
                // .errmsg = ex.Message,
                // .row_id = Nothing
                // }
                // End Try
                try
                {
                    string url = $"{compositeUrl}/salesforce/v1/composite";
                    var response = client.PostAsync(url, content).GetAwaiter().GetResult();
                    string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    var parsed = ParseCompositeResponse(responseText);

                    if (parsed is null || parsed.Count == 0)
                    {
                        return new PostAssetResult()
                        {
                            Name = new List<CompositeSubResponse>(),
                            errmsg = "Unable to parse compositeResponse. Raw: " + responseText,
                            row_id = null
                        };
                    }

                    var errors = new List<string>();
                    string firstId = null;

                    foreach (var item in parsed)
                    {
                        // If item.httpStatusCode = 200 OrElse item.httpStatusCode = 201 Then
                        // If item.body IsNot Nothing AndAlso
                        // item.body.Type = JTokenType.Object AndAlso
                        // item.body("id") IsNot Nothing Then

                        // If String.IsNullOrWhiteSpace(firstId) Then
                        // firstId = item.body("id").ToString()
                        // End If
                        // End If
                        if (item.httpStatusCode == 200 || item.httpStatusCode == 201)
                        {
                            if (item.body is not null && item.body.Type == JTokenType.Object)
                            {
                                var idToken = item.body.SelectToken("id");
                                if (idToken is not null && idToken.Type != JTokenType.Null)
                                {
                                    if (string.IsNullOrWhiteSpace(firstId))
                                    {
                                        firstId = idToken.ToString();
                                    }
                                }
                            }
                        }
                        else
                        {
                            string errMsg = null;

                            if (item.body is not null)
                            {
                                // =========================
                                // CASE 1: body = ARRAY
                                // =========================
                                if (item.body.Type == JTokenType.Array)
                                {
                                    var arr = item.body;
                                    if (arr.HasValues)
                                    {
                                        var firstErr = arr[0];
                                        string code = firstErr["errorCode"]?.ToString();
                                        string msg = firstErr["message"]?.ToString();
                                        errMsg = $"{code}: {msg}";
                                    }
                                }
                                // =========================
                                // CASE 2: body = OBJECT
                                // =========================
                                else if (item.body.Type == JTokenType.Object)
                                {
                                    // Noen ganger ligger error inni object → array
                                    if (item.body["errors"] is not null && item.body["errors"].Type == JTokenType.Array)
                                    {
                                        var arr = item.body["errors"];
                                        if (arr.HasValues)
                                        {
                                            var firstErr = arr[0];
                                            string code = firstErr["errorCode"]?.ToString();
                                            string msg = firstErr["message"]?.ToString();
                                            errMsg = $"{code}: {msg}";
                                        }
                                    }
                                    else
                                    {
                                        // vanlig object-feil
                                        string code = item.body["errorCode"]?.ToString();
                                        string msg = item.body["message"]?.ToString();
                                        if (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(msg))
                                        {
                                            errMsg = $"{code}: {msg}";
                                        }
                                        else
                                        {
                                            errMsg = item.body.ToString(Formatting.None);
                                        }
                                    }
                                }
                                else
                                {
                                    errMsg = item.body.ToString(Formatting.None);
                                }
                            }

                            if (string.IsNullOrWhiteSpace(errMsg))
                            {
                                errMsg = $"Unknown Salesforce error, status {item.httpStatusCode}";
                            }

                            errors.Add($"[{item.referenceId}] {errMsg}");
                        }
                    }

                    if (errors.Count > 0)
                    {
                        return new PostAssetResult()
                        {
                            Name = parsed,
                            errmsg = string.Join(" | ", errors),
                            row_id = firstId
                        };
                    }

                    return new PostAssetResult()
                    {
                        Name = parsed,
                        errmsg = null,
                        row_id = firstId
                    };
                }

                catch (Exception ex)
                {
                    return new PostAssetResult()
                    {
                        Name = new List<CompositeSubResponse>(),
                        errmsg = ex.Message,
                        row_id = null
                    };
                }
            }
        }
        public static List<CompositeSubResponse> ParseCompositeResponse(string responseText)
        {

            var results = new List<CompositeSubResponse>();

            if (string.IsNullOrWhiteSpace(responseText))
            {
                return results;
            }

            JObject root;

            try
            {
                root = JObject.Parse(responseText);
            }
            catch (Exception ex)
            {
                return results;
            }

            var arr = root["compositeResponse"];

            if (arr is null || arr.Type != JTokenType.Array)
            {
                return results;
            }

            foreach (var item in arr)
            {

                CompositeSubResponse @init = new CompositeSubResponse();
                results.Add((@init.referenceId = item["referenceId"]?.ToString(), @init.httpStatusCode = item["httpStatusCode"] is not null ? (int)item["httpStatusCode"] : 0, @init.body = item["body"], @init).@init); // 🔥 IKKE cast til JObject!

            }

            return results;

        }
        private static List<CompositeSubResponse> ParseCompositeResponse3(string responseText)
        {
            var results = new List<CompositeSubResponse>();

            if (string.IsNullOrWhiteSpace(responseText))
            {
                return results;
            }

            JObject root;
            try
            {
                root = JObject.Parse(responseText);
            }
            catch
            {
                return results;
            }

            var arr = root["compositeResponse"];
            if (arr is null || arr.Type != JTokenType.Array)
            {
                return results;
            }

            foreach (var item in arr)
            {
                CompositeSubResponse @init = new CompositeSubResponse();
                results.Add((@init.referenceId = item["referenceId"]?.ToString(), @init.httpStatusCode = item["httpStatusCode"] is not null ? (int)item["httpStatusCode"] : 0, @init.body = item["body"], @init).@init);
            }

            return results;
        }
        private static List<CompositeSubResponse> ParseCompositeResponse2(string responseText)
        {
            var results = new List<CompositeSubResponse>();

            if (string.IsNullOrWhiteSpace(responseText))
            {
                return results;
            }

            try
            {
                var root = JObject.Parse(responseText);
                var arr = root["compositeResponse"];

                if (arr is not null && arr.Type == JTokenType.Array)
                {
                    foreach (var item in arr)
                    {
                        CompositeSubResponse @init = new CompositeSubResponse();
                        results.Add((@init.referenceId = item["referenceId"]?.ToString(), @init.httpStatusCode = SafeInt(item["httpStatusCode"]), @init.body = item["body"] as JObject, @init).@init);
                    }
                }
            }
            catch
            {
            }

            return results;
        }

        private static string ExtractErrorFromRawBody(string responseText)
        {
            if (string.IsNullOrWhiteSpace(responseText))
                return null;

            try
            {
                var token = JToken.Parse(responseText);

                if (token.Type == JTokenType.Array)
                {
                    JArray arr = (JArray)token;
                    if (arr.Count > 0)
                    {
                        string msg = arr[0]["message"]?.ToString();
                        string code = arr[0]["errorCode"]?.ToString();
                        var fields = arr[0]["fields"];
                        string fieldText = "";

                        if (fields is not null && fields.Type == JTokenType.Array)
                        {
                            fieldText = string.Join(", ", fields.Select(f => f.ToString()));
                        }

                        return msg + " [" + code + "] : (" + fieldText + ")";
                    }
                }
                else
                {
                    return "";
                }

                return token.ToString(Formatting.None);
            }
            catch
            {
                return responseText;
            }
        }

        private static CompositeSubResponse GetCompositeResponseByRef(PostAssetResult result, string referenceId)
        {
            if (result is null || result.Name is null)
                return null;
            return result.Name.FirstOrDefault(x => string.Equals(x.referenceId, referenceId, StringComparison.OrdinalIgnoreCase));
        }

        private static string GetBodyId(JObject body)
        {
            if (body is null)
                return null;
            return body["id"]?.ToString();
        }
        private static string GetBodyError(JToken body)
        {

            if (body is null)
                return null;

            // =========================
            // CASE 1: body = ARRAY (vanlig SF error)
            // =========================
            if (body.Type == JTokenType.Array)
            {

                var arr = body;

                if (arr.HasValues)
                {
                    var firstErr = arr[0];

                    string code = firstErr["errorCode"]?.ToString();
                    string msg = firstErr["message"]?.ToString();

                    return $"{code}: {msg}";
                }

                return "Unknown array error";

            }

            // =========================
            // CASE 2: body = OBJECT
            // =========================
            if (body.Type == JTokenType.Object)
            {

                string code = body["errorCode"]?.ToString();
                string msg = body["message"]?.ToString();

                if (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(msg))
                {
                    return $"{code}: {msg}";
                }

                // fallback
                return body.ToString(Formatting.None);

            }

            // =========================
            // FALLBACK
            // =========================
            return body.ToString(Formatting.None);

        }
        private static string GetBodyError2(JObject body)
        {
            if (body is null)
                return null;

            if (body["errorCode"] is not null || body["message"] is not null)
            {
                return body["errorCode"]?.ToString() + " - " + body["message"]?.ToString();
            }

            return body.ToString(Formatting.None);
        }

        #endregion

        #region ORACLE EXACT 1:1

        public static List<OracleAssetLevel2> GetAssetLevel2FromOracle(OracleConnection connection, string parentAssetID = null)
        {

            string query = @"SELECT 
         T21.ROW_ID as AssetLevel2RowID,
         T16.PROD_TYPE_CD,
         T21.OWNER_ASSET_NUM as ParentAssetNum,
         T21.PAR_ASSET_ID as ParentAssetID,
         T21.PER_ADDR_ID as Bygg_row_id,
         T21.TYPE_CD as ProduktType,
         T16.TYPE as ProduktType2,
         T21.DESC_TEXT,
         T21.EXCH_DATE,	        
         T21.BU_ID,
         T16.NAME as ProduktLevel2,
         T21.PROD_ID,
         T21.BASE_CURRENCY_CD,
         T21.ASSET_VAL_EXCH_DT,
         T21.QTY,
         T21.ASSET_NUM,
         T16.PROD_CATG_CD,
         T21.STATUS_CD,
         T16.PART_NUM,
         T16.ORDER_CST_CURCY_CD
    FROM SIEBEL.S_PROD_INT T1,
         SIEBEL.S_ORG_EXT_X T2,
         SIEBEL.S_ASSET_OM T3,
         SIEBEL.S_VOD_VER  T4,
         SIEBEL.S_ASSET_BU T5,
         SIEBEL.S_CTLG_CAT T6,
         SIEBEL.S_ASSET_OM T7,
         SIEBEL.S_ASSET    T8,
         SIEBEL.S_ORG_EXT  T9,
         SIEBEL.S_VOD      T10,
         SIEBEL.S_PROD_INT T11,
         SIEBEL.S_PROD_LN  T12,
         SIEBEL.S_PARTY    T13,
         SIEBEL.S_PROJ     T14,
         SIEBEL.S_CTLG_CAT T15,
         SIEBEL.S_PROD_INT T16,
         SIEBEL.S_ORG_EXT  T17,
         SIEBEL.S_PARTY    T18,
         SIEBEL.S_ASSET    T19,
         SIEBEL.S_DOC_AGREE T20,
         SIEBEL.S_ASSET    T21
   WHERE     T21.PAR_ASSET_ID = T8.ROW_ID(+)
         AND T21.CUR_AGREE_ID = T20.ROW_ID(+)
         AND T16.CG_PR_CTLG_CAT_ID = T6.ROW_ID(+)
         AND T6.PAR_CAT_ID = T15.ROW_ID(+)
         AND T10.ROW_ID = T4.VOD_ID
         AND T16.CFG_MODEL_ID = T10.OBJECT_NUM
         AND T21.ROOT_ASSET_ID = T7.PAR_ROW_ID(+)
         AND T8.PROD_ID = T11.ROW_ID(+)
         AND T21.PR_DRVR_ID = T14.ROW_ID(+)
         AND T9.ROW_ID = T2.ROW_ID(+)
         AND T21.OWNER_ACCNT_ID = T9.PAR_ROW_ID(+)
         AND T21.PROD_ID = T16.ROW_ID
         AND T16.PR_PROD_LN_ID = T12.ROW_ID(+)
         AND T21.ROOT_ASSET_ID = T19.ROW_ID(+)
         AND T19.PROD_ID = T1.ROW_ID(+)
         AND T21.ROW_ID = T3.PAR_ROW_ID(+)
         AND T21.PR_CON_ID = T18.ROW_ID(+)
         AND T21.BU_ID = T5.BU_ID(+)
         AND T21.ROW_ID = T5.ASSET_ID(+)
         AND T5.BU_ID = T13.ROW_ID(+)
         AND T5.BU_ID = T17.PAR_ROW_ID(+)
         AND ((T21.PAR_ASSET_ID IS NOT NULL) AND (T4.VER_NUM = 1))
         AND (T21.PAR_ASSET_ID = :parentAssetID)
ORDER BY T19.OWNER_ASSET_NUM,
         T11.NAME,
         T21.PAR_ASSET_ID,
         T16.NAME";

            if (connection.State != ConnectionState.Open)
            {
                connection.Open();
            }

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = query;

                var @param = cmd.Parameters.Add("parentAssetID", OracleDbType.Varchar2);
                @param.Value = parentAssetID;

                var results = new List<OracleAssetLevel2>();

                try
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            results.Add(new OracleAssetLevel2()
                            {
                                Assetlevel2rowid = DbToString(reader["Assetlevel2rowid"]),
                                PROD_TYPE_CD = DbToString(reader["PROD_TYPE_CD"]),
                                ParentAssetNum = DbToString(reader["ParentAssetNum"]),
                                ParentAssetID = DbToString(reader["ParentAssetID"]),
                                Bygg_Row_ID = DbToString(reader["Bygg_Row_ID"]),
                                ProduktType = DbToString(reader["ProduktType"]),
                                ProduktType2 = DbToString(reader["ProduktType2"]),
                                DESC_TEXT = DbToString(reader["DESC_TEXT"]),
                                EXCH_DATE = DbToObject(reader["EXCH_DATE"]),
                                BU_ID = DbToString(reader["BU_ID"]),
                                ProduktLevel2 = DbToString(reader["ProduktLevel2"]),
                                PROD_ID = DbToString(reader["PROD_ID"]),
                                BASE_CURRENCY_CD = DbToString(reader["BASE_CURRENCY_CD"]),
                                ASSET_VAL_EXCH_DT = DbToObject(reader["ASSET_VAL_EXCH_DT"]),
                                QTY = DbToObject(reader["QTY"]),
                                ASSET_NUM = DbToString(reader["ASSET_NUM"]),
                                PROD_CATG_CD = DbToString(reader["PROD_CATG_CD"]),
                                STATUS_CD = DbToString(reader["STATUS_CD"]),
                                PART_NUM = DbToString(reader["PART_NUM"]),
                                ORDER_CST_CURCY_CD = DbToString(reader["ORDER_CST_CURCY_CD"])
                            });
                    }

                    return results;
                }
                catch (Exception ex)
                {
                    throw new Exception("Error executing query: " + ex.Message, ex);
                }
            }
        }

        public static List<SiebelProductBundleItem> GetSiebelProductBundle(OracleConnection connection, string part_num)
        {

            string query = @"SELECT d.ROW_ID,
       d.NAME AS navn,
       d.PART_NUM,
       d.PROD_TYPE_CD,
       d.TYPE,
       d.ORDER_CST_CURCY_CD
  FROM siebel.s_prod_int d
 WHERE d.PROD_TYPE_CD = 'Bundle'
   AND d.PRODUCT_LEVEL = 2
   AND d.PART_NUM = :part_num
 ORDER BY d.PART_NUM";

            var results = new List<SiebelProductBundleItem>();

            try
            {
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = query;

                    var @param = command.CreateParameter();
                    @param.ParameterName = ":part_num";
                    @param.Value = part_num;
                    command.Parameters.Add(@param);

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                            results.Add(new SiebelProductBundleItem()
                            {
                                ROW_ID = DbToString(reader["ROW_ID"]),
                                navn = DbToString(reader["navn"]),
                                PART_NUM = DbToString(reader["PART_NUM"]),
                                PROD_TYPE_CD = DbToString(reader["PROD_TYPE_CD"]),
                                TYPE = DbToString(reader["TYPE"]),
                                ORDER_CST_CURCY_CD = DbToString(reader["ORDER_CST_CURCY_CD"])
                            });
                    }
                }

                return results;
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to execute query: " + ex.Message, ex);
            }
        }

        #endregion

        #region SQLITE SAVE

        public static bool SaveSFAssetRecord(SqlConnection conn, AssetRecord2 @record)
        {

            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_sf_asset AS tgt
USING (SELECT
    @asset_id AS asset_id, @asset_sf_id AS asset_sf_id, @Name AS Name, @Type__c AS Type__c, @SerialNumber AS SerialNumber, @InstallDate AS InstallDate, @OperatingHours__c AS OperatingHours__c,
    @OwnerId AS OwnerId, @LocationId AS LocationId, @AccountId AS AccountId, @Description AS Description, @BusinessSegment__c AS BusinessSegment__c, @Condition__c AS Condition__c,
    @ConditionNote__c AS ConditionNote__c, @Manufacturer__c AS Manufacturer__c, @ServedArea__c AS ServedArea__c, @ParentID AS ParentID, @level AS [level], @errmsg AS errmsg, @byggid AS byggid, @produkt AS produkt
) AS src(asset_id, asset_sf_id, Name, Type__c, SerialNumber, InstallDate, OperatingHours__c, OwnerId, LocationId, AccountId, Description, BusinessSegment__c, Condition__c, ConditionNote__c, Manufacturer__c, ServedArea__c, ParentID, [level], errmsg, byggid, produkt)
ON tgt.asset_id = src.asset_id
WHEN MATCHED THEN UPDATE SET
    asset_sf_id = src.asset_sf_id,
    Name = src.Name,
    Type__c = src.Type__c,
    SerialNumber = src.SerialNumber,
    InstallDate = src.InstallDate,
    OperatingHours__c = src.OperatingHours__c,
    OwnerId = src.OwnerId,
    LocationId = src.LocationId,
    AccountId = src.AccountId,
    Description = src.Description,
    BusinessSegment__c = src.BusinessSegment__c,
    Condition__c = src.Condition__c,
    ConditionNote__c = src.ConditionNote__c,
    Manufacturer__c = src.Manufacturer__c,
    ServedArea__c = src.ServedArea__c,
    ParentID = src.ParentID,
    errmsg = src.errmsg,
    [level] = src.[level],
    byggid = src.byggid,
    produkt = src.produkt
WHEN NOT MATCHED THEN INSERT (
    asset_id, asset_sf_id, Name, Type__c, SerialNumber, InstallDate, OperatingHours__c,
    OwnerId, LocationId, AccountId, Description, BusinessSegment__c, Condition__c,
    ConditionNote__c, Manufacturer__c, ServedArea__c, ParentID, [level], errmsg, byggid, produkt
) VALUES (
    src.asset_id, src.asset_sf_id, src.Name, src.Type__c, src.SerialNumber, src.InstallDate, src.OperatingHours__c,
    src.OwnerId, src.LocationId, src.AccountId, src.Description, src.BusinessSegment__c, src.Condition__c,
    src.ConditionNote__c, src.Manufacturer__c, src.ServedArea__c, src.ParentID, src.[level], src.errmsg, src.byggid, src.produkt
);";

                    AddParameter(cmd, "@asset_id", @record.asset_id);
                    AddParameter(cmd, "@asset_sf_id", @record.asset_sf_id);
                    AddParameter(cmd, "@Name", @record.Name);
                    AddParameter(cmd, "@Type__c", @record.Type__c);
                    AddParameter(cmd, "@SerialNumber", @record.SerialNumber);
                    AddParameter(cmd, "@InstallDate", @record.InstallDate);
                    AddParameter(cmd, "@OperatingHours__c", @record.OperatingHours__c);
                    AddParameter(cmd, "@OwnerId", @record.OwnerId);
                    AddParameter(cmd, "@LocationId", @record.LocationId);
                    AddParameter(cmd, "@AccountId", @record.AccountId);
                    AddParameter(cmd, "@Description", @record.Description);
                    AddParameter(cmd, "@BusinessSegment__c", @record.BusinessSegment__c);
                    AddParameter(cmd, "@Condition__c", @record.Condition__c);
                    AddParameter(cmd, "@ConditionNote__c", @record.ConditionNote__c);
                    AddParameter(cmd, "@Manufacturer__c", @record.Manufacturer__c);
                    AddParameter(cmd, "@ServedArea__c", @record.ServedArea__c);
                    AddParameter(cmd, "@ParentID", @record.ParentID);
                    AddParameter(cmd, "@level", @record.level);
                    AddParameter(cmd, "@errmsg", @record.errmsg);
                    AddParameter(cmd, "@byggid", @record.ByggId);
                    AddParameter(cmd, "@produkt", @record.Product);

                    cmd.ExecuteNonQuery();
                }

                return true;
            }

            catch (Exception ex)
            {
                // Én låst/feilende rad skal ikke drepe hele jobben.
                LogHelper.WriteLine($" !! SaveSFAssetRecord feilet for asset_id={@record.asset_id} ({@record.Name}): {ex.Message}");
                return false;
            }
        }

        #endregion

        #region HELPERS

        private static void AddParameter(SqlCommand cmd, string name, object value)
        {
            cmd.Parameters.AddWithValue(name, value is null ? DBNull.Value : value);
        }

        private static string DbToString(object value)
        {
            if (value is null || ReferenceEquals(value, DBNull.Value))
                return null;
            return Convert.ToString(value);
        }

        private static object DbToObject(object value)
        {
            if (value is null || ReferenceEquals(value, DBNull.Value))
                return null;
            return value;
        }

        private static int SafeInt(JToken token)
        {
            if (token is null)
                return 0;
            int n;
            if (int.TryParse(token.ToString(), out n))
                return n;
            return 0;
        }

        private static int SafeCount(object obj)
        {
            if (obj is null)
                return 0;

            if (obj is string)
            {
                return string.IsNullOrEmpty(Conversions.ToString(obj)) ? 0 : 1;
            }

            if (obj is IEnumerable<object>)
            {
                return ((IEnumerable<object>)obj).Count();
            }

            var prop = obj.GetType().GetProperty("Count");
            if (prop is not null)
            {
                var val = prop.GetValue(obj);
                if (val is not null)
                    return Convert.ToInt32(val);
            }

            return 1;
        }

        private static string BuildNextUrl(string apiUrl, string nextRecordsUrl)
        {
            if (Uri.IsWellFormedUriString(nextRecordsUrl, UriKind.Absolute)) return nextRecordsUrl;
            int queryIndex = nextRecordsUrl.IndexOf("/query/", StringComparison.OrdinalIgnoreCase);
            string relative = queryIndex >= 0
                ? "/salesforce/v1" + nextRecordsUrl.Substring(queryIndex)
                : nextRecordsUrl;
            return apiUrl.TrimEnd('/') + "/" + relative.TrimStart('/');
        }

        #endregion

        #region EXTERNAL FUNCTIONS EXPECTED TO EXIST

        // Disse bruker du allerede i prosjektet ditt:
        // 
        // GetAssetLevel1FromOracle(connection As OracleConnection, perAddrId As String)
        // GetSFAssetRecord(conn As SqlConnection, asset_id As String)
        // GetByggWithAccountAndSfId(conn As SqlConnection)
        // GetDpCustomerV2(conn As SqlConnection, orgno As String, reskontro As String)
        // GetSFAccountByCustomerIDv3(fk_row_id As String, conn As SqlConnection)
        // GetSfProduct2(name As String, conn As SqlConnection, family As String)
        // getSalesforceToken()

        #endregion

    }
}
