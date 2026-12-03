using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-20-A — nyeste kode; verifiser mot siste git-commit ===
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace MigrateFokusToSF
{

    static class Bygg
    {

        public static void UpdateDpWithSalesforceId(string dep, string token, string apiUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<ByggRecord> bygg = GetByggFromTblSfByggForKoststed(conn, dep);
                int counter = 0;
                int total = bygg.Count;
                
                Dictionary<string, string> extSystems = new Dictionary<string, string>();

                foreach (ByggRecord b in bygg)
                {
                    counter++;

                    List<JObject> rec = Utilities.GetDataFromSqlServer(conn, $"select top 1 * from tbl_dp_bygg where buildingId = '{b.ByggRowId}'");

                    string json = rec.FirstOrDefault()?["systemIdReferences"]?.ToString();

                    var systemIdReferences =
                        JsonConvert.DeserializeObject<List<SystemIdReference>>(json ?? "[]")
                        ?? new List<SystemIdReference>();

                    var salesforce = systemIdReferences.FirstOrDefault(x => x.System == "Salesforce");
                    if (salesforce != null)
                    {
                        salesforce.Id = b.ExternalId;
                    }
                    else
                    {
                        systemIdReferences.Add(new SystemIdReference
                        {
                            System = "Salesforce",
                            Id = b.ExternalId
                        });
                    }

                    //Skapa upp ett Json-object med externalSystemIds för att uppdatera Dataplattformen
                    var data = new Dictionary<string, object>
                    {
                        ["companyId"] = rec.FirstOrDefault()?["companyId"]?.ToString(),
                        ["buildingId"] = rec.FirstOrDefault()?["buildingId"]?.ToString(),
                        ["streetAddress"] = rec.FirstOrDefault()?["streetAddress"]?.ToString(),
                        ["postCode"] = rec.FirstOrDefault()?["postCode"]?.ToString(),
                        ["place"] = rec.FirstOrDefault()?["place"]?.ToString(),
                        ["country"] = rec.FirstOrDefault()?["country"]?.ToString(),
                        ["countryCode"] = rec.FirstOrDefault()?["countryCode"]?.ToString(),
                        ["category"] = rec.FirstOrDefault()?["category"]?.ToString(),
                        ["isActive"] = rec.FirstOrDefault()?["isActive"]?.ToString(),
                        ["systemIdReferences"] = JsonConvert.SerializeObject(systemIdReferences),
                        ["id"] = rec.FirstOrDefault()?["id"]?.ToString(),
                        ["updatedBy"] = "Jörgen Granefelt",
                        ["updatedAtUtc"] = DateTime.UtcNow.ToString("o")
                    };

                    bool res = Utilities.PatchDataToDataplattformen(data, token, apiUrl, ocpkey);
                    if(res)
                    {
                        LogHelper.WriteLine($"{counter} / {bygg.Count}. Uppdaterat Dataplattformen med SalesforceId {b.ExternalId} för bygg.buildingId: {b.ByggRowId}");
                    }
                    else
                    {
                        LogHelper.WriteLine($"Fel. Gick inte uppdatera Dataplattformen för bygg.buildingId: {b.ByggRowId}");
                    }

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static void GetAndUpdateDpWithSalesforceId(string token, string apiUrl, string putUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<ByggRecord> bygg = GetByggFromTblSfByggForKoststed(conn, null);

                List<JObject> dp_bygg = Utilities.GetDataFromSqlServer(conn, "select buildingId, systemIdReferences, isActive, countryCode, category from tbl_dP_Bygg");

                //Dictionary<string, string> dpByggDict = new Dictionary<string, string>();
                //foreach (var row in dp_bygg)
                //{
                //    dpByggDict[row["buildingId"].ToString()] = $"{row["systemIdReferences"].ToString()}";
                //}

                int counter = 0;
                int total = bygg.Count;

                foreach (ByggRecord b in bygg)
                {
                    counter++;

                    //Get Dp_Bygget
                    JObject dpBygg = dp_bygg.FirstOrDefault(x => x["buildingId"].ToString() == b.ByggRowId);

                    if(dpBygg == null)
                    {
                        LogHelper.WriteLine($"Byggnad {b.ByggRowId} saknas i Dataplattformen. Ingen uppdatering. Behøver ju skapas upp dær først.");
                        continue;
                    }

                    // Undersøk om DP-bygget behøver uppdateras
                    string dp_systemIdReferences = dpBygg["systemIdReferences"]?.ToString();
                    string dp_salesforceId = null;
                    if (!string.IsNullOrWhiteSpace(dp_systemIdReferences))
                    {
                        dp_salesforceId = JArray.Parse(dp_systemIdReferences).FirstOrDefault(x => x["system"]?.ToString() == "Salesforce")?["id"]?.ToString();
                    }
                    string dp_isActive = dpBygg["isActive"]?.ToString();
                    string dp_countryCode = dpBygg["countryCode"]?.ToString();
                    string dp_category = dpBygg["category"]?.ToString();

                    //Kontrollera om någon har ændrats
                    if(
                        (!string.IsNullOrEmpty(b.IsActive) && b.IsActive != dp_isActive)
                        || (!string.IsNullOrEmpty(b.CountryCode) && b.CountryCode != dp_countryCode)
                        || (!string.IsNullOrEmpty(b.Category) && b.Category != dp_category)
                        || (!string.IsNullOrEmpty(b.ExternalID__c) && b.ExternalID__c != dp_salesforceId)
                        || string.IsNullOrEmpty(dp_salesforceId)
                        )
                    {
                        List<JsonElement> building = Utilities.GetBuildingFromDataplattformenByBuildingId(ocpkey, token, apiUrl, "buildingId", b.ByggRowId);
                        JObject buildingObject = SetSalesforceId(building[0], b.ExternalID__c, b.CountryCode, b.IsActive, b.Category);

                        if (buildingObject == null)
                        {
                            LogHelper.WriteLine($"{counter} / {bygg.Count}. Uppdateras ej. Inga ændringar hittades bygg.buildingId: {b.ByggRowId}");
                        }
                        else
                        {
                            // PUT/POST till Dataplattformen
                            bool res = Utilities.PatchDataToDataplattformen(buildingObject, token, putUrl, ocpkey);
                            if (res)
                            {
                                LogHelper.WriteLine($"{counter} / {bygg.Count}. Uppdaterat Dataplattformen med SalesforceId {b.ExternalID__c} för bygg.buildingId: {b.ByggRowId}");
                            }
                            else
                            {
                                LogHelper.WriteLine($"Fel. Gick inte uppdatera Dataplattformen för bygg.buildingId: {b.ByggRowId}");
                            }
                        }
                    }
                    else
                    {
                        //Alles gut, gå vidare
                        if(counter % 1000 == 0)
                            LogHelper.WriteLine($"{counter} / {bygg.Count} genomgånget.");
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static void GetAndUpdateDpWithSalesforceIdSpecial(string token, string apiUrl, string putUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                string sql = @"select d.Id, d.streetAddress, d.postCode, d.place, d.systemIdReferences, d.isActive, d.countryCode, d.category, b.bygg_row_id, s.Id sf_id, s.byggAdress, s.postalCode sf_postalCode, s.city sf_city, s.ExternalId, s.IsActive sf_isActive, s.locationType
                                from tbl_dp_bygg d
                                left join tbl_sf_bygg b on d.buildingId=b.bygg_row_id
                                left join tbl_temp_salesforcebygg s on d.streetAddress=s.byggAdress and d.place=s.city and d.postCode=s.postalCode
                                where d.systemIdReferences not like '%Salesforce%'
                                and (s.Id is not null)
                                ";

                List<JObject> dp_bygg = Utilities.GetDataFromSqlServer(conn, sql);

                int counter = 0;
                int total = dp_bygg.Count;

                foreach (JObject dp in dp_bygg)
                {
                    counter++;

                    // Undersøk om DP-bygget behøver uppdateras
                    string dp_systemIdReferences = dp["systemIdReferences"]?.ToString();
                    string dp_salesforceId = null;
                    if (!string.IsNullOrWhiteSpace(dp_systemIdReferences))
                    {
                        dp_salesforceId = JArray.Parse(dp_systemIdReferences).FirstOrDefault(x => x["system"]?.ToString() == "Salesforce")?["id"]?.ToString();
                    }
                    string dp_id = dp["Id"]?.ToString();
                    string dp_isActive = dp["isActive"]?.ToString();
                    string dp_countryCode = dp["countryCode"]?.ToString();
                    string dp_category = dp["category"]?.ToString();

                    string sf_isActive = dp["sf_isActive"]?.ToString();
                    string sf_countryCode = "NO";
                    string sf_category = GetCategory(dp["locationType"]?.ToString());
                    string externalId = dp["ExternalId"]?.ToString();
                    //Kontrollera om någon har ændrats
                    if (
                        (!string.IsNullOrEmpty(sf_isActive) && sf_isActive != dp_isActive)
                        || (!string.IsNullOrEmpty(sf_countryCode) && sf_countryCode != dp_countryCode)
                        || (!string.IsNullOrEmpty(sf_category) && sf_category != dp_category)
                        || (!string.IsNullOrEmpty(externalId) && externalId != dp_salesforceId)
                        || string.IsNullOrEmpty(dp_salesforceId)
                        )
                    {
                        JObject building = Utilities.GetBuildingFromDataplattformenById(ocpkey, token, apiUrl, dp_id);
                        building = SetSalesforceIdWithJObject(building, externalId, sf_countryCode, sf_isActive, sf_category);

                        if (building == null)
                        {
                            LogHelper.WriteLine($"{counter} / {dp_bygg.Count}. Uppdateras ej.");
                        }
                        else
                        {
                            // PUT/POST till Dataplattformen
                            bool res = Utilities.PatchDataToDataplattformen(building, token, putUrl, ocpkey);
                            if (res)
                            {
                                LogHelper.WriteLine($"{counter} / {dp_bygg.Count}. Uppdaterat Dataplattformen med SalesforceId {externalId} för bygg: {dp["id"]?.ToString()}");
                            }
                            else
                            {
                                LogHelper.WriteLine($"Fel. Gick inte uppdatera Dataplattformen för bygg: {dp["id"]?.ToString()}");
                            }
                        }
                    }
                    else
                    {
                        //Alles gut, gå vidare
                        if (counter % 1000 == 0)
                            LogHelper.WriteLine($"{counter} / {dp_bygg.Count} genomgånget.");
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static JObject SetSalesforceId(JsonElement building, string salesforceId, string countryCode, string isActive, string category)
        {
            bool isDirty = false;

            JObject obj = JObject.Parse(building.GetRawText());

            JArray refs;
            JToken existingRefs = obj["systemIdReferences"];

            if (existingRefs is JArray existingArray)
            {
                refs = existingArray;
            }
            else if (existingRefs?.Type == JTokenType.String &&
                     !string.IsNullOrWhiteSpace(existingRefs.ToString()))
            {
                refs = JArray.Parse(existingRefs.ToString());
            }
            else
            {
                refs = new JArray();
            }

            var salesforceRef = refs
                .OfType<JObject>()
                .FirstOrDefault(x =>
                    string.Equals(x["system"]?.ToString(), "Salesforce", StringComparison.OrdinalIgnoreCase));

            if (salesforceRef != null)
            {
                if (salesforceRef["id"].ToString() != salesforceId)
                {
                    salesforceRef["id"] = salesforceId;
                    isDirty = true;
                }
            }
            else
            {
                refs.Add(new JObject
                {
                    ["system"] = "Salesforce",
                    ["id"] = salesforceId
                });
                isDirty = true;
            }

            obj["systemIdReferences"] = refs;

            bool addEvent = false;

            //Kontrollera CountryCode
            if (obj["countryCode"]?.ToString() != countryCode)
            {
                obj["countryCode"] = countryCode;
                isDirty = true;
            }
            //Kontrollera LocationType/Category
            if (obj["category"]?.ToString() != category)
            {
                obj["category"] = category;
                addEvent = true;
                isDirty = true;
            }
            //Kontrollera isActive
            if (bool.TryParse(isActive, out bool isActiveBool))
            {
                if (obj["isActive"]?.Value<bool>() != isActiveBool)
                {
                    obj["isActive"] = isActiveBool;
                    isDirty = true;
                }
            }

            if (!isDirty)
                return null;

            string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");
            obj["UpsertedBy"] = addEvent ? "FokusMigration" : "FokusMigration_NoEvent";
            obj["UpsertedAtUtc"] = utcNow;

            return obj;
        }

        public static JObject SetSalesforceIdWithJObject(JObject obj, string salesforceId, string countryCode, string isActive, string category)
        {
            bool isDirty = false;

            JArray refs;
            JToken existingRefs = obj["systemIdReferences"];

            if (existingRefs is JArray existingArray)
            {
                refs = existingArray;
            }
            else if (existingRefs?.Type == JTokenType.String &&
                     !string.IsNullOrWhiteSpace(existingRefs.ToString()))
            {
                refs = JArray.Parse(existingRefs.ToString());
            }
            else
            {
                refs = new JArray();
            }

            var salesforceRef = refs
                .OfType<JObject>()
                .FirstOrDefault(x =>
                    string.Equals(x["system"]?.ToString(), "Salesforce", StringComparison.OrdinalIgnoreCase));

            if (salesforceRef != null)
            {
                if (salesforceRef["id"].ToString() != salesforceId)
                {
                    salesforceRef["id"] = salesforceId;
                    isDirty = true;
                }
            }
            else
            {
                refs.Add(new JObject
                {
                    ["system"] = "Salesforce",
                    ["id"] = salesforceId
                });
                isDirty = true;
            }

            obj["systemIdReferences"] = refs;

            bool addEvent = false;

            //Kontrollera CountryCode
            if (obj["countryCode"]?.ToString() != countryCode)
            {
                obj["countryCode"] = countryCode;
                isDirty = true;
            }
            //Kontrollera LocationType/Category
            if (obj["category"]?.ToString() != category)
            {
                obj["category"] = category;
                addEvent = true;
                isDirty = true;
            }
            //Kontrollera isActive
            if (bool.TryParse(isActive, out bool isActiveBool))
            {
                if (obj["isActive"]?.Value<bool>() != isActiveBool)
                {
                    obj["isActive"] = isActiveBool;
                    isDirty = true;
                }
            }

            if (!isDirty)
                return null;

            string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");
            obj["UpsertedBy"] = addEvent ? "FokusMigration" : "FokusMigration_NoEvent";
            obj["UpsertedAtUtc"] = utcNow;

            return obj;
        }

        public static List<ByggRecord> GetByggFromTblSfByggForKoststed(SqlConnection conn, string dep)
        {

            var results = new List<ByggRecord>();

            string filter = string.IsNullOrEmpty(dep) ? "" : $" AND a.CostCenterId__c = '{dep}' ";

            //string sql = @"select distinct b.bygg_row_id,
            //b.externalid,
            //b.ExternalID__c,
            //b.Bygg_Sf_Id,
            //b.CountryCode, b.isActive, b.category
            //from tbl_dp_bygg d
            //join tbl_sf_bygg b on b.bygg_row_id=d.buildingId
            //where d.systemIdReferences not like '%Salesforce%'
            //and b.bygg_sf_id is not null";

            string sql = @"select distinct b.bygg_row_id,
                            b.externalid,
                            b.ExternalID__c,
                            b.Bygg_Sf_Id,
                            b.CountryCode, b.isActive, b.category
                        from tbl_temp_oraclebygg o
                        join tbl_sf_bygg b on o.byggId = b.bygg_row_id
                        where b.bygg_sf_id is not null and ExternalID__c is not null and locationType != 'ConsignmentStock'
                        order by b.bygg_row_id";

            //join tbl_sf_avtale a on a.AccountId = b.accountid";

            //AND avtaleid = '1-75NH0K'
            //AND avtaleid in ('1-5U4AYX','1 - 9I35PX','1 - GGR640')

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
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            ByggSfId = DbString(reader, "Bygg_Sf_Id"),
                            CountryCode = DbString(reader, "CountryCode"),
                            IsActive = DbString(reader, "isActive"),
                            Category = DbString(reader, "category")
                        };

                        results.Add(item);
                    }

                }
            }

            return results;

        }

        public static void UpdateTblSfByggWithSalesforceId(string dep, string token, string apiUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<ByggRecord> bygg = GetByggFromTblSfByggForKoststed(conn, dep);
                
                if(bygg.Count == 0)
                {
                    LogHelper.WriteLine($"Inga byggnader att uppdatera för koststed {dep}");
                    return;
                }

                int counter = 0;
                for (int i = 0; i < bygg.Count; i += 200)
                {
                    string ids = string.Join(",", bygg.Skip(i).Take(200).Select(k => $"'{k.ByggSfId}'"));
                    var salesforceLocations = GetLocationsByIds(ids, token, ocpkey, apiUrl);

                    if (salesforceLocations != null)
                    {
                        foreach (var location in salesforceLocations)
                        {
                            counter++;
                            string id = location["Id"]?.ToString();
                            string externalId = location["ExternalID__c"]?.ToString();
                            string countryCode = location["Address__CountryCode__s"]?.ToString();
                            string isActive = location["IsActive__c"]?.ToString();
                            string locationType = GetCategory(location["LocationType"]?.ToString());
                            using (var cmd = conn.CreateCommand())
                            {
                                //cmd.CommandText = $"UPDATE tbl_sf_accounts SET Id = '{id}', CustomerID__c = 'X{customerId}' WHERE CustomerID__c = '{customerId}'";
                                //cmd.ExecuteNonQuery();
                                cmd.CommandText = $"UPDATE tbl_sf_bygg SET ExternalId__c='{externalId}', CountryCode='{countryCode}', isActive='{isActive}', category='{locationType}' WHERE Bygg_Sf_Id = '{id}'";
                                cmd.ExecuteNonQuery();
                                LogHelper.WriteLine($"{counter} / {bygg.Count}. Uppdaterat SF-id: {id} till {externalId}");
                            }
                        }
                    }
                    LogHelper.WriteLine($"Uppdaterat: {counter}");
                }
                LogHelper.WriteLine($"Klar med koststed {dep}");
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        private static string GetCategory(string v)
        {
            switch(v)
            {
                case "Residential": return "0 - Bolig";
                case "Office": return "1 - Kontorbygg";
                case "Commercial": return "2 - Forretningsbygg";
                case "Education": return "3 - Undervisning";
                case "Health": return "4 - Helse";
                case "HotelRestaurant": return "5 - Hotell/Restaurant";
                case "Industry": return "6 - Industri";
                case "SportsFacility": return "7 - Idrettsanlegg";
                case "MountainFacility": return "8 - Fjellanlegg";
                case "Other": return "9 - Annet";
                case "Offshore": return "10 - Offshore";
                default: return "Unknown";
            }
        }

        public static JArray GetLocationsByIds(string ids, string token, string ocpkey, string apiurl)
        {
            //string token2 = GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                string url = $"{apiurl}/salesforce/v1/query/?q=" + "SELECT Id,ExternalID__c, IsActive__c, Address__CountryCode__s, LocationType FROM Location WHERE Id IN (" + ids + ") LIMIT 200";

                string responseJson = client.GetStringAsync(url).Result;
                var jo = JObject.Parse(responseJson);

                // PowerShell: if ($response.count -gt 0) { return $response.records }
                JArray records = jo["records"] as JArray;

                if (records is not null && records.Count > 0)
                {
                    return records;
                }
            }

            return null;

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

    }

    public class SystemIdReference
    {
        public string System { get; set; }
        public string Id { get; set; }
    }
}
