using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MigrateFokusToSF
{
    public class SfBygg
    {

        public string Id { get; set; }
        public string Bygg_Row_id { get; set; }
        public string Name { get; set; }
        public string Externalid__c { get; set; }

        public string locationType { get; set; }
        public string Sf_bygg_id { get; set; }
        public string CountryCode { get; set; }

    }

    static class UpdateBuilding
    {
        public static List<SfBygg> Get_SFBuildings(SqlConnection conn)
        {

            string query = "SELECT * FROM tbl_sf_Bygg WHERE bygg_sf_id is not null order by streetName";
            //string query = "SELECT * FROM tbl_sf_Bygg WHERE bygg_sf_id is not null and StreetName like 'Kamomillgatan%' order by streetName";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;

            var reader = cmd.ExecuteReader();

            var result = new List<SfBygg>();
            // Dim rad As SfBygg


            while (reader.Read())
                result.Add(new SfBygg()
                {
                    Id = reader["bygg_sf_id"].ToString(),
                    Name = reader["StreetName"].ToString(),
                    Bygg_Row_id = reader["bygg_row_id"].ToString(),
                    locationType = reader["locationType"].ToString(),
                    Externalid__c = reader["ExternalID__c"] is DBNull ? null : reader["ExternalID__c"].ToString(),
                    Sf_bygg_id = reader["bygg_sf_id"].ToString(),
                    CountryCode = reader["CountryCode"].ToString()

                });
            reader.Close();
            return result;

        }

        public static void ExtractFieldNames(JsonElement element, string prefix, HashSet<string> fields)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in element.EnumerateObject())
                {
                    string fullName = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}_{prop.Name}";

                    ExtractFieldNames(prop.Value, fullName, fields);
                }
            }

            else if (element.ValueKind != JsonValueKind.Array)
            {
                fields.Add(prefix);
            }
        }
        public static void CreateBuildingsTable(SqlConnection conn)
        {
            string sql = @"IF OBJECT_ID('tbl_dP_Bygg','U') IS NULL CREATE TABLE tbl_dP_Bygg (
  id NVARCHAR(255) PRIMARY KEY,
  partitionKey NVARCHAR(MAX),
  companyId NVARCHAR(MAX),
  buildingId NVARCHAR(MAX),
  streetAddress NVARCHAR(MAX),
  postCode NVARCHAR(MAX),
  place NVARCHAR(MAX),
  country NVARCHAR(MAX),
  countryCode NVARCHAR(MAX),
  category NVARCHAR(MAX),
  systemIdReferences NVARCHAR(MAX),
  correlationId NVARCHAR(MAX),
  apimSubscription NVARCHAR(MAX),
  cosmosEntityName NVARCHAR(MAX),
  createdBy NVARCHAR(MAX),
  updatedBy NVARCHAR(MAX),
  createdAtUtc NVARCHAR(MAX),
  updatedAtUtc NVARCHAR(MAX),
  deletedAtUtc NVARCHAR(MAX),
  deletedBy NVARCHAR(MAX)
);";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }
        }
        public static void UpsertBuildingRows(SqlConnection conn, IEnumerable<JsonElement> buildings)
        {

            string sql = @"MERGE tbl_dP_Bygg AS tgt
USING (SELECT
  @id AS id,
  @partitionKey AS partitionKey,
  @companyId AS companyId,
  @buildingId AS buildingId,
  @streetAddress AS streetAddress,
  @postCode AS postCode,
  @place AS place,
  @country AS country,
  @countryCode AS countryCode,
  @category AS category,
  @systemIdReferences AS systemIdReferences,
  @correlationId AS correlationId,
  @apimSubscription AS apimSubscription,
  @cosmosEntityName AS cosmosEntityName,
  @createdBy AS createdBy,
  @updatedBy AS updatedBy,
  @createdAtUtc AS createdAtUtc,
  @updatedAtUtc AS updatedAtUtc,
  @deletedAtUtc AS deletedAtUtc,
  @deletedBy AS deletedBy,
  @isActive AS isActive
) AS src
ON tgt.id = src.id
WHEN MATCHED THEN UPDATE SET
  tgt.partitionKey       = src.partitionKey,
  tgt.companyId          = src.companyId,
  tgt.buildingId         = src.buildingId,
  tgt.streetAddress      = src.streetAddress,
  tgt.postCode           = src.postCode,
  tgt.place              = src.place,
  tgt.country            = src.country,
  tgt.countryCode        = src.countryCode,
  tgt.category           = src.category,
  tgt.systemIdReferences = src.systemIdReferences,
  tgt.correlationId      = src.correlationId,
  tgt.apimSubscription   = src.apimSubscription,
  tgt.cosmosEntityName   = src.cosmosEntityName,
  tgt.updatedBy          = src.updatedBy,
  tgt.updatedAtUtc       = src.updatedAtUtc,
  tgt.deletedAtUtc       = src.deletedAtUtc,
  tgt.isActive           = src.isActive,
  tgt.deletedBy          = src.deletedBy
WHEN NOT MATCHED THEN INSERT (
  id,
  partitionKey,
  companyId,
  buildingId,
  streetAddress,
  postCode,
  place,
  country,
  countryCode,
  category,
  systemIdReferences,
  correlationId,
  apimSubscription,
  cosmosEntityName,
  createdBy,
  updatedBy,
  createdAtUtc,
  updatedAtUtc,
  deletedAtUtc,
  deletedBy,
  isActive
)
VALUES (
  src.id,
  src.partitionKey,
  src.companyId,
  src.buildingId,
  src.streetAddress,
  src.postCode,
  src.place,
  src.country,
  src.countryCode,
  src.category,
  src.systemIdReferences,
  src.correlationId,
  src.apimSubscription,
  src.cosmosEntityName,
  src.createdBy,
  src.updatedBy,
  src.createdAtUtc,
  src.updatedAtUtc,
  src.deletedAtUtc,
  src.deletedBy,
  src.isActive
);";

            using (var tran = conn.BeginTransaction())
            {
                using (var cmd = new SqlCommand(sql, conn, tran))
                {

                    foreach (var b in buildings)
                    {

                        // id er obligatorisk
                        JsonElement argvalue = default;
                        if (!b.TryGetProperty("id", out argvalue))
                            continue;

                        cmd.Parameters.Clear();

                        // Hjelpefunksjon lokalt
                        object getValue(string name)
                        {
                            JsonElement argvalue = default;
                            if (b.TryGetProperty(name, out argvalue))
                            {
                                var p = b.GetProperty(name);
                                if (p.ValueKind == JsonValueKind.Null)
                                {
                                    return DBNull.Value;
                                }
                                else
                                {
                                    return p.ToString();
                                }
                            }
                            return DBNull.Value;
                        };

                        // systemIdReferences som RAW JSON
                        object systemRefs = DBNull.Value;
                        JsonElement argvalue1 = default;
                        if (b.TryGetProperty("systemIdReferences", out argvalue1))
                        {
                            systemRefs = b.GetProperty("systemIdReferences").GetRawText();
                        }

                        cmd.Parameters.AddWithValue("@id", b.GetProperty("id").ToString());
                        cmd.Parameters.AddWithValue("@partitionKey", getValue("partitionKey"));
                        cmd.Parameters.AddWithValue("@companyId", getValue("companyId"));
                        cmd.Parameters.AddWithValue("@buildingId", getValue("buildingId"));
                        cmd.Parameters.AddWithValue("@streetAddress", getValue("streetAddress"));
                        cmd.Parameters.AddWithValue("@postCode", getValue("postCode"));
                        cmd.Parameters.AddWithValue("@place", getValue("place"));
                        cmd.Parameters.AddWithValue("@country", getValue("country"));
                        cmd.Parameters.AddWithValue("@countryCode", getValue("countryCode"));
                        cmd.Parameters.AddWithValue("@category", getValue("category"));
                        cmd.Parameters.AddWithValue("@systemIdReferences", systemRefs);
                        cmd.Parameters.AddWithValue("@correlationId", getValue("correlationId"));
                        cmd.Parameters.AddWithValue("@apimSubscription", getValue("apimSubscription"));
                        cmd.Parameters.AddWithValue("@cosmosEntityName", getValue("cosmosEntityName"));
                        cmd.Parameters.AddWithValue("@createdBy", getValue("createdBy"));
                        cmd.Parameters.AddWithValue("@updatedBy", getValue("updatedBy"));
                        cmd.Parameters.AddWithValue("@createdAtUtc", getValue("createdAtUtc"));
                        cmd.Parameters.AddWithValue("@updatedAtUtc", getValue("updatedAtUtc"));
                        cmd.Parameters.AddWithValue("@deletedAtUtc", getValue("deletedAtUtc"));
                        cmd.Parameters.AddWithValue("@deletedBy", getValue("deletedBy"));
                        cmd.Parameters.AddWithValue("@isActive", getValue("isActive"));

                        cmd.ExecuteNonQuery();
                    }
                }

                tran.Commit();
            }
        }
        public static void InsertRows(string dbPath, string tableName, IEnumerable<JsonElement> rows, IEnumerable<string> fields)
        {
            using (var conn = Database.NewConnection())
            {
                conn.Open();

                using (var tran = conn.BeginTransaction())
                {

                    string columns = string.Join(", ", fields);
                    string parameters = string.Join(", ", fields.Select(f => "@" + f));

                    if (!fields.Contains("id", StringComparer.OrdinalIgnoreCase))
                        throw new InvalidOperationException($"Tabellen {tableName} saknar nyckelfältet 'id'.");
                    string updates = string.Join(", ", fields.Where(f => !f.Equals("id", StringComparison.OrdinalIgnoreCase)).Select(f => $"target.[{f}] = source.[{f}]"));
                    string sourceColumns = string.Join(", ", fields.Select(f => $"@{f} AS [{f}]"));
                    string insertColumns = string.Join(", ", fields.Select(f => $"[{f}]"));
                    string sourceValues = string.Join(", ", fields.Select(f => $"source.[{f}]"));
                    string sql = $@"MERGE [{tableName}] AS target
USING (SELECT {sourceColumns}) AS source ON target.[id] = source.[id]
WHEN MATCHED THEN UPDATE SET {updates}
WHEN NOT MATCHED THEN INSERT ({insertColumns}) VALUES ({sourceValues});";

                    using (var cmd = new SqlCommand(sql, conn, tran))
                    {

                        foreach (var row in rows)
                        {
                            cmd.Parameters.Clear();

                            var values = new Dictionary<string, string>();
                            FlattenJson(row, "", values);

                            foreach (var @field in fields)
                            {
                                object value = values.ContainsKey(@field) ? values[@field] : DBNull.Value;

                                cmd.Parameters.AddWithValue("@" + @field, value);
                            }

                            cmd.ExecuteNonQuery();
                        }
                    }

                    tran.Commit();
                }
            }
        }
        public static void FlattenJson(JsonElement element, string prefix, Dictionary<string, string> result)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    {
                        foreach (var prop in element.EnumerateObject())
                        {
                            string name = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}_{prop.Name}";

                            FlattenJson(prop.Value, name, result);
                        }

                        break;
                    }

                case JsonValueKind.Array:
                    {
                        result[prefix] = element.ToString();
                        break;
                    }

                default:
                    {
                        result[prefix] = element.ToString();
                        break;
                    }
            }
        }
        public static List<JsonElement> GetAllDPBuildings(string ocpKey, string token, string url, SqlConnection conn, string companyId = "210")
        {

            CreateBuildingsTable(conn);
            var result = new List<JsonElement>();

            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                string baseUri = $"{url}/buildingdataplatform/v1/Buildings?maxPageSize=3000";

                string requestUri = baseUri;
                int cnt = 0;

                do
                {
                    var response = client.GetAsync(requestUri).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    
                    // Read JSON body
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var doc = JsonDocument.Parse(json);
                     
                    // PowerShell: $data += ConvertFrom-Json
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        var result2 = new List<JsonElement>();
                        var fields = new HashSet<string>();
                        foreach (var element in doc.RootElement.EnumerateArray())
                        {
                            result2.Add(element.Clone());
                            //ExtractFieldNames(element, "", fields);
                            cnt += 1;
                        }

                        // CreateTable(dbpath, "tbl_dP_Bygg", fields)
                        // InsertRows(dbpath, "tbl_dP_Bygg", result2, fields)
                        UpsertBuildingRows(conn, result2);
                    }
                    // Read continuationToken from headers
                    IEnumerable<string> argvalues = null;
                    if (response.Headers.TryGetValues("continuationToken", out argvalues))
                    {
                        string tokenHeader = response.Headers.GetValues("continuationToken").FirstOrDefault();
                        requestUri = $"{baseUri}&continuationToken={tokenHeader}";

                        LogHelper.WriteLine($"{cnt}");
                    }
                    else
                    {
                        break;
                    }
                }

                while (true);
                LogHelper.WriteLine($"{cnt}");
            }
            return result;

        }
        public static DataRow Get_dPByggByID(SqlConnection connection, string id)
        {

            string sql = @"
SELECT TOP (1) *
FROM tbl_dP_Bygg
WHERE
    (buildingId = @id);
";

            var cmd = connection.CreateCommand();
            cmd.CommandText = sql;


            cmd.Parameters.AddWithValue("@id", id);

            var adapter = new SqlDataAdapter(cmd);
            var dt = new DataTable();

            adapter.Fill(dt);

            if (dt.Rows.Count == 0)
            {
                return null;
            }

            return dt.Rows[0];

        }
        public static JObject GetDPBygg(string byggid, string ocpkey, string token, string url)
        {

            string uri = url + "/buildingdataplatform/v1/Buildings/" + byggid;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.TryAddWithoutValidation("api-version", "1");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + token);

                string responseJson = client.GetStringAsync(uri).Result;

                // Samme som Invoke-RestMethod → PowerShell-object
                var result = JObject.Parse(responseJson);
                return result;
                // Dim result As JObject =
                // JObject.Parse(responseJson)

                // Return result
            }

        }
        public static async Task<JObject> GetDPByggAsync(string byggid, string ocpkey, string token, string url)
        {
            // Validering
            if (string.IsNullOrWhiteSpace(byggid) || byggid == "")
                throw new ArgumentException("byggid kan inte vara tom", nameof(byggid));

            string uri = url + "/buildingdataplatform/v1/Buildings/" + byggid;

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.TryAddWithoutValidation("api-version", "1");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + token);

                try
                {
                    string responseJson = await client.GetStringAsync(uri);
                    return JObject.Parse(responseJson);
                }
                catch (HttpRequestException ex)
                {
                    // Logga eller hantera specifikt
                    LogHelper.WriteLine($"Misslyckades att hämta byggning {byggid} från API. {ex.Message}");
                    return null;
                }
            }
        }
        private static string GetBuildingType(string buildingType)
        {

            switch (buildingType ?? "")
            {
                case "Residential":
                    {
                        return "0";
                    }

                case "Office":
                    {
                        return "1";
                    }

                case "Commercial":
                    {
                        return "2";
                    }

                case "Education":
                    {
                        return "3";
                    }

                case "Health":
                    {
                        return "4";
                    }

                case "HotelRestaurant":
                    {
                        return "5";
                    }

                case "Industry":
                    {
                        return "6";
                    }

                case "SportsFacility":
                    {
                        return "7";
                    }

                case "MountainFacility":
                    {
                        return "8";
                    }

                case "Other":
                case "Unknown":
                    {
                        return "9";
                    }

                case "Offshore":
                    {
                        return "10";
                    }

                default:
                    {
                        return "";
                    }
            }

        }
        public static void SyncBygg(SqlConnection conn, string ocpkey, string token, string url, string env)
        {
            // Uppdaterar tbl_dP_Bygg med nya Bygg som kommit in till Dataplattformen
            GetAllDPBuildings(ocpkey, token, url, conn);

            //// Uppdaterar SystemIdReferenser i Dataplattformen
            //UpdateDP_ByggSystemID(ocpkey, token, url, conn, env);
        }

        public static void GetDataplattformBygg(SqlConnection conn, string ocpkey, string token, string url, string env)
        {
            // Uppdaterar tbl_dP_Bygg med nya Bygg som kommit in till Dataplattformen
            GetAllDPBuildings(ocpkey, token, url, conn);
        }

        public static void UpdateDP_ByggSystemID(string ocpKey, string token, string url, SqlConnection conn, string env, string companyId = "210")
        {

            // --- tilsvarer PowerShell ---
            var prodkeys = dpUtil.Main2(env);
            //string url = "https://gk-api.azure-api.net";

            string ocpkey = prodkeys.FirstOrDefault(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
            var customerConfig = new OAuthConfig()
            {
                ClientId = prodkeys.First(k => k.KeyName == "customer_clientid").KeyValue,
                ClientSecret = prodkeys.First(k => k.KeyName == "customer_clientSecret").KeyValue,
                Scope = prodkeys.First(k => k.KeyName == "customer_api_scope_url").KeyValue,
                TokenUrl = prodkeys.First(k => k.KeyName == "customer_token_url").KeyValue,
                TenantId = "2ee9dc6c-c8c5-4dc5-becd-502e17631358",
                OcpSubscriptionKey = prodkeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue
            };


            var rp = new List<object>();
            int cnt = 0;
            string sfToken = MigrateAccount.GetSalesforceTokenProd();


            var Byggdata = Get_SFBuildings(conn);

            int counter = 0;

            foreach (var bygg in Byggdata)
            {
                var dPBygg = Get_dPByggByID(conn, bygg.Bygg_Row_id);

                if (dPBygg is not null)
                {


                    //var Bygget = new List<string>();
                    //var ByggDt = Locations1.GetByggRecord(conn, bygg.Bygg_Row_id);
                    //Bygget.Add(ByggDt.ByggSfId.ToString());
                    // ByggRes.SfId = ByggDt.ByggSfId
                    // byggeneRes.Add(ByggRes)
                    var Svar = Locations1.SyncByggAsync(conn, bygg.Sf_bygg_id, sfToken, ocpkey, url);

                    if (string.IsNullOrEmpty(Svar))
                    {
                        LogHelper.WriteLine($"Bygget {bygg.Sf_bygg_id}, {bygg.Name} saknas i SalesForce");
                        continue;
                    }

                    cnt += 1;
                    Console.Write($" {cnt.ToString("0000")} Bygg : " + bygg.Name);
                    bool hasChanged = false;

                    // ==============================
                    // 1. Parse systemIdReferences fra DataRow
                    // ==============================

                    JArray systemRefs = null;
                    string rawJson = null;

                    if (!(dPBygg["systemIdReferences"] is DBNull))
                    {
                        rawJson = dPBygg["systemIdReferences"].ToString();
                    }

                    if (string.IsNullOrWhiteSpace(rawJson))
                    {
                        systemRefs = new JArray();
                        hasChanged = true;
                    }
                    else
                    {
                        try
                        {
                            systemRefs = JArray.Parse(rawJson);
                        }
                        catch (Exception ex)
                        {
                            // Hvis feil format – start på nytt kontrollert
                            systemRefs = new JArray();
                            hasChanged = true;
                        }
                    }

                    string newCountry = bygg.CountryCode;
                    bool newIsActive = true;

                    string currentCountry = dPBygg["countryCode"] is DBNull ? null : dPBygg["countryCode"].ToString();

                    if ((currentCountry ?? "") != (newCountry ?? ""))
                    {
                        hasChanged = true;
                    }

                    bool currentActive = dPBygg["isActive"] is DBNull ? false : Convert.ToBoolean(dPBygg["isActive"]);

                    if (currentActive != newIsActive)
                    {
                        hasChanged = true;
                    }


                    // ==============================
                    // 2. Oppdater / legg til SalesForce
                    // ==============================

                    JObject sfEntry = (JObject)systemRefs.FirstOrDefault(x => x["system"] is not null && x["system"].ToString() == "Salesforce");


                    if (sfEntry is not null)
                    {

                        if (sfEntry["id"] is null || (sfEntry["id"].ToString() ?? "") != (bygg.Externalid__c ?? ""))
                        {

                            sfEntry["id"] = bygg.Externalid__c;
                            hasChanged = true;
                        }
                    }

                    else
                    {
                        // Legg til nytt system
                        var newEntry = new JObject();
                        newEntry["system"] = "Salesforce";
                        string eid = "";
                        if (Conversions.ToBoolean(Strings.InStr(bygg.Externalid__c, "A-")))
                        {
                            eid = Locations1.GetLocationExternalID(sfToken, url, ocpkey, bygg.Id);
                        }
                        else
                        {
                            eid = bygg.Externalid__c;
                        }
                        newEntry["id"] = eid;

                        systemRefs.Add(newEntry);
                        hasChanged = true;
                    }

                    var toRemove = systemRefs.FirstOrDefault(x => x["system"] is not null && x["system"].ToString() == "SalesForce");

                    if (toRemove is not null)
                    {
                        systemRefs.Remove(toRemove);
                        hasChanged = true;
                    }

                    if (hasChanged)
                    {

                        // Hent token
                        // Dim token As String = RequestToken(
                        // customerConfig.TokenUrl,
                        // customerConfig.ClientId,
                        // customerConfig.ClientSecret,
                        // 'customerConfig.Scope,
                        // customerConfig.OcpSubscriptionKey
                        // )

                        // Hent eksisterende objekt fra API
                        if(dPBygg["id"].ToString() == "0070badb-4366-4914-b251-963f7a946e95")
                        {
                            var x = GetDPByggAsync(Conversions.ToString(dPBygg["id"]), ocpkey, token, url).Result;
                        }
                        var dpBygg3 = GetDPByggAsync(Conversions.ToString(dPBygg["id"]), ocpkey, token, url).Result;

                        JObject ByggObj = null;

                        if (dpBygg3 is null)
                        {
                            continue;
                        }
                        else if (dpBygg3 is JObject)
                        {
                            ByggObj = dpBygg3;
                        }

                        // If arr.Count = 0 Then
                        // Throw New Exception("DP Bygg array is empty")
                        // End If
                        // 
                        // ByggObj = CType(arr(0), JObject)
                        else
                        {
                            throw new Exception("dpBygg3 is not a JArray");
                        }


                        // =====================================
                        // 4. Sett systemIdReferences i API-objekt
                        // =====================================

                        ByggObj["systemIdReferences"] = systemRefs;

                        if ((currentCountry ?? "") != (newCountry ?? ""))
                        {
                            ByggObj["countryCode"] = newCountry;
                        }
                        if (currentActive != newIsActive)
                        {
                            ByggObj["isActive"] = newIsActive;
                        }

                        // =====================================
                        // 5. Sett metadata
                        // =====================================

                        string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");

                        ByggObj["updatedBy"] = "FokusMigration";
                        ByggObj["updatedAtUtc"] = utcNow;
                        ByggObj["UpsertedBy"] = "FokusMigration_NoEvent";
                        ByggObj["UpsertedAtUtc"] = utcNow;


                        // =====================================
                        // 6. Send PUT
                        // =====================================

                        string body = ByggObj.ToString(Newtonsoft.Json.Formatting.None);

                        bool ok = Put_ByggAsync(body, token, prodkeys);
                        if (ok)
                        {
                            LogHelper.WriteLine(" Update is ok " + bygg.Externalid__c);
                        }

                        // (Valgfritt) oppdater også DataRow lokalt
                        dPBygg["systemIdReferences"] = systemRefs.ToString(Newtonsoft.Json.Formatting.None);
                    }
                    else
                    {
                        LogHelper.WriteLine($" Salesforce id already set to {sfEntry["id"]}.");
                    }
                }

                // --- hent / opprett externalSystemIds ---
                // Dim ByggObj As JObject = CType(dPBygg("systemIdReferences"), JObject)
                // Dim ByggObj As JObject = JObject.Parse(dPBygg("systemIdReferences").ToString())
                // Dim existingSfId As String =
                // If(ByggObj("Salesforce") IsNot Nothing AndAlso ByggObj("Salesforce").Type <> JTokenType.Null, ByggObj("Salesforce").ToString(), Nothing)

                // If existingSfId <> bygg.Externalid__c Then
                // ByggObj("Salesforce") = bygg.Externalid__c
                // hasChanged = True
                // End If
                // If ByggObj("systemIdReferences") Is Nothing OrElse ByggObj("systemIdReferences").Type = JTokenType.Null Then
                // ext = New JObject()
                // ByggObj("systemIdReferences") = ext
                // hasChanged = True
                // Else
                // ext = TryCast(ByggObj("systemIdReferences"), JObject)
                // If ext Is Nothing Then
                // hvis noe er galt (array/string) – overskriv kontrollert
                // ext = New JObject()
                // ByggObj("systemIdReferences") = ext
                // hasChanged = True
                // End If
                // End If

                // ' --- sjekk Salesforce-verdi ---
                // Dim existingSfId As String = If(ext("Salesforce") IsNot Nothing, ext("Salesforce").ToString(), Nothing)

                // If existingSfId <> custdata.ExternalID__c Then
                // ext("Salesforce") = custdata.ExternalID__c
                // hasChanged = True
                // End If

                // Dim ext As JObject

                // If custObj("externalSystemIds") Is Nothing OrElse custObj("externalSystemIds").Type = JTokenType.Null Then
                // ext = New JObject()
                // custObj("externalSystemIds") = ext
                // Else
                // ext = CType(custObj("externalSystemIds"), JObject)
                // End If

                // ext("Salesforce") = custdata.ExternalID__c

                // Dim utcNow As String = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")
                // If hasChanged Then
                // Dim token As String = RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey)
                // Dim dpBygg3 = GetDPBygg(bygg.Id, ocpkey, token, url)
                // Dim ByggObj3 As JObject = CType(dPBygg(0), JObject)
                // 'custObj3("ownerId") = kamNumeric
                // ByggObj3("updatedBy") = "FokusMigration"
                // ByggObj3("updatedAtUtc") = utcNow
                // ByggObj3("UpsertedBy") = "FokusMigration_NoEvent"
                // ByggObj3("UpsertedAtUtc") = utcNow
                // If ByggObj3("systemIdReferences") Is Nothing OrElse ByggObj3("systemIdReferences").Type = JTokenType.Null Then
                // ext = New JObject()
                // ByggObj3("systemIdReferences") = ext
                // hasChanged = True
                // Else
                // ext = TryCast(ByggObj3("systemIdReferences"), JObject)
                // If ext Is Nothing Then
                // ' hvis noe er galt (array/string) – overskriv kontrollert
                // ext = New JObject()
                // ByggObj3("systemIdReferences") = ext
                // hasChanged = True
                // End If
                // End If

                // ' --- sjekk Salesforce-verdi ---
                // Dim existingSfId2 As String = If(ext("Salesforce") IsNot Nothing, ext("Salesforce").ToString(), Nothing)

                // If existingSfId2 <> bygg.Externalid__c Then
                // ext("Salesforce") = bygg.Externalid__c
                // hasChanged = True
                // End If

                // If dpCust("ownerId")?.ToString() <> kam Then
                // dpCust("ownerID") = kam
                // End If



                // Dim ext = dpCust("externalSystemIds")

                // If ext Is Nothing OrElse ext.Type = JTokenType.Null Then
                // ext = New JObject()
                // dpCust("externalSystemIds") = ext
                // End If

                // If ext("Salesforce") Is Nothing Then
                // ext("Salesforce") = custdata.ExternalID__c
                // Else
                // ext("Salesforce") = custdata.ExternalID__c
                // End If

                // ' --- metadata (samme som PS) ---
                // dpCust("updatedBy") = "FokusMigration"
                // dpCust("updatedAtUtc") = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")
                // dpCust("UpsertedBy") = "FokusMigration_NoEvent"
                // dpCust("UpsertedAtUtc") = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")

                // --- send tilbake ---

                // Dim ByggObj2 As JObject = Nothing

                // If TypeOf dpBygg3 Is JArray Then
                // Dim arr = CType(dpBygg3, JArray)

                // If arr.Count = 0 Then
                // Throw New Exception("DP Bygg array is empty")
                // End If

                // ByggObj2 = CType(arr(0), JObject)

                // Else
                // Throw New Exception("dpBygg is neither JObject nor JArray")
                // End If

                // Dim body As String = ByggObj2.ToString(Newtonsoft.Json.Formatting.None)

                // 'Dim body As String = dpCust.ToString(Newtonsoft.Json.Formatting.None)
                // Dim ok As Boolean = Put_ByggAsync(body, token, prodkeys)
                // Else

                // End If
                else
                {
                    LogHelper.WriteLine($"{bygg.Name} Bygget finnes ikke?");
                }
            }

            // --- eksport CSV ---
            string timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            string rppath = System.IO.Path.Combine(LoggerFactory.ReportDirectory, "ByggToDP_" + timestamp + ".txt");

            // ExportCsv(rp, rppath)

        }
        public static bool Put_ByggAsync(string p_body, string p_token, IEnumerable<object> p_keys)
        {

            try
            {
                // Finn URL fra keys (customer_put)
                //var lv_url = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "customer_put", false));
                var lv_url = p_keys.FirstOrDefault(x => ((dynamic)x).KeyName == "customer_put");

                // Finn OCP key
                //var ocp = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "OcpApimSubscriptionKey", false));
                var opc = p_keys.FirstOrDefault(x => ((dynamic)x).KeyName == "OcpApimSubscriptionKey");

                // Finn URL fra keys (building_put)
                var building_url = p_keys.FirstOrDefault(x => ((dynamic)x).KeyName == "building_put");

                if (lv_url is null || opc is null || building_url is null)
                {
                    throw new Exception("Mangler required keys (customer_put / OcpApimSubscriptionKey / building_put)");
                }

                string ocpKey = Conversions.ToString(((dynamic)opc).KeyValue);
                string url = Conversions.ToString(((dynamic)building_url).KeyValue);

                using (var client = new HttpClient())
                {

                    // Headers (1–1)
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpKey);
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + p_token);

                    var content = new StringContent(p_body, Encoding.UTF8, "application/json");

                    // PUT
                    var response = client.PutAsync(url, content).Result;

                    response.EnsureSuccessStatusCode();

                    // Les respons (samme som Invoke-RestMethod)
                    string responseJson = response.Content.ReadAsStringAsync().Result;

                    // Parse respons (for å hente id hvis ønskelig)
                    var json = JObject.Parse(responseJson);
                    string lv_Tag = json["id"]?.ToString();

                    return true;
                }
            }

            catch (System.Net.WebException ex)
            {
                LogHelper.WriteLine(ex.Message);
                return false;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                return false;
            }

        }

    }
}
