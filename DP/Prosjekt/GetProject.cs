using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class GetProject
    {
        public class DpProject
        {
            public string projectId { get; set; }
            public string name { get; set; }
            public string @type { get; set; }
            public string parentProjectId { get; set; }
            public string costCentreId { get; set; }
            public string category1Id { get; set; }
            public string productType { get; set; }
            public string companyId { get; set; }
            public string projectManagerEmployeeNr { get; set; }
            public string sellerId { get; set; }
            public string projectDuration_createdAt { get; set; }
            public string dateFrom { get; set; }
            public string dateTo { get; set; }
            public string completedDate { get; set; }
            public string customerInfoId { get; set; }
            public string customerReference { get; set; }
            public string status { get; set; }
            public string buildingId { get; set; }
        }
        public static string GetWorkOrderNumber(string apiUrl, string sfToken, string ocpKey, string workOrderId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                string soql = $"SELECT WorkOrderNumber FROM WorkOrder WHERE Id='{workOrderId}'";

                string url = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return null;
                }

                return obj["records"][0]["WorkOrderNumber"].ToString();

            }

        }

        public static string GetWorkOrderLineItemNumber(string apiUrl, string sfToken, string ocpKey, string workOrderId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                string soql = $"SELECT Id FROM WorkOrderLineItem WHERE ExternalID__c='{workOrderId}'";

                string url = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return null;
                }

                return obj["records"][0]["Id"].ToString();

            }

        }

        public class SfLocationInfo
        {
            public string LocationId { get; set; }
            public string LocationType { get; set; }
        }
        public static SfLocationInfo GetWorkOrderLocations(string apiUrl, string sfToken, string ocpKey, string sfProjectId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                string soql = $"SELECT LocationId,Location.LocationType FROM workorder where WorkOrderNumber = '{sfProjectId}'";

                string url = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return null;
                }

                var rec = obj["records"]?.FirstOrDefault();

                if (rec is null)
                    return null;

                // Return rec("Location")?("LocationType")?.ToString()

                string locationId = null;
                string locationType = null;

                var locIdToken = rec["LocationId"];
                if (locIdToken is not null && locIdToken.Type != JTokenType.Null)
                {
                    locationId = locIdToken.ToString();
                }

                var locationToken = rec["Location"];
                if (locationToken is not null && locationToken.Type == JTokenType.Object)
                {
                    var locTypeToken = locationToken["LocationType"];

                    if (locTypeToken is not null && locTypeToken.Type != JTokenType.Null)
                    {
                        locationType = locTypeToken.ToString();
                    }
                }

                return new SfLocationInfo()
                {
                    LocationId = locationId,
                    LocationType = locationType
                };

                // Return New SfLocationInfo With {
                // .LocationId = rec("LocationId")?.ToString(),
                // .LocationType = rec("Location")?("LocationType")?.ToString()
                // }
                // Return obj("records")(0)("Location.LocationType").ToString()

            }

        }
        public static WorkOrderLocation GetWorkOrderLocation(string apiUrl, string sfToken, string ocpKey, string workOrderId)
        {

            using (var client = new HttpClient())
            {

                string soql = $"SELECT LocationId, Location.LocationType FROM WorkOrder WHERE Id='{workOrderId}'";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                string token = MigrateAccount.GetSalesforceTokenProd();

                var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                var resp = client.SendAsync(req).GetAwaiter().GetResult();
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return null;
                }

                var @record = obj["records"][0];
                string locationId = "";
                string locationType = "";
                var locationIdToken = @record["LocationId"];

                if (locationIdToken is not null && locationIdToken.Type != JTokenType.Null)
                {
                    locationId = locationIdToken.ToString();
                }

                var locationToken = @record["Location"];

                if (locationToken is not null && locationToken.Type == JTokenType.Object)
                {
                    var locationTypeToken = locationToken["LocationType"];
                    if (locationTypeToken is not null && locationTypeToken.Type != JTokenType.Null)
                    {
                        locationType = locationTypeToken.ToString();
                    }
                }

                return new WorkOrderLocation()
                {
                    LocationId = locationId,
                    LocationType = locationType
                };

            }

        }
        public class WorkOrderLocation
        {
            public string LocationId { get; set; }
            public string LocationType { get; set; }
        }

        public static string GetLocationExternalIDv2(string apiUrl, string sfToken, string ocpKey, string locationId)
        {

            using (var client = new HttpClient())
            {

                string soql = $"SELECT Id, Externalid__C FROM Location WHERE Id = '{locationId}' ";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                string token = MigrateAccount.GetSalesforceTokenProd();

                var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                var resp = client.SendAsync(req).GetAwaiter().GetResult();
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return null;
                }

                var rec = obj["records"][0];

                string sfLocationType = rec["ExternalID__c"]?.ToString();

                // sammenlign
                return sfLocationType;

            }

        }
        public static object UpdateProjectsToDp(SqlConnection conn, string sfToken, string ocpkey, string apiurl, string dep, string specielleProsjekt)
        {
            try
            {
                var Projects = LocalProjects.GetSfProjectsByDep(conn, dep, specielleProsjekt);
                foreach (var pro in Projects)
                {
                    LogHelper.WriteLine($"{pro.CostCentreId} - {pro.ProjectId} - {pro.Name}");
                    var dpProJson = GetDPProjectJson(pro.ProjectId, ocpkey, sfToken, apiurl);

                    if (string.IsNullOrWhiteSpace(pro.SfProjectId))
                    {
                        LogHelper.WriteLine($"Noupdate to dP: {pro.CostCentreId} - {pro.ProjectId} - {pro.Name}, Missing Salesforce WorkorderID");
                        continue;
                    }

                    var Locationid = GetWorkOrderLocation(apiurl, sfToken, ocpkey, pro.SfProjectId);
                    string ByggExternalid = "";
                    if (!string.IsNullOrWhiteSpace(Locationid?.LocationId))
                    {
                        ByggExternalid = GetLocationExternalIDv2(apiurl, sfToken, ocpkey, Locationid.LocationId);
                    }
                    var ByggID = workorders.GetByggRecordSfID(conn, Locationid.LocationId);
                    string LocationType = Locationid.LocationType;

                    bool hasChanged = false;
                    var root = JObject.Parse(dpProJson[0].ToString());
                    JArray extArray = null;

                    JObject buildingObj = null;

                    string newBuildingId = "";

                    if (!string.IsNullOrWhiteSpace(ByggExternalid))
                    {
                        newBuildingId = ByggExternalid;
                    }
                    else if (!string.IsNullOrWhiteSpace(ByggID?.ExternalID__c))
                    {
                        newBuildingId = ByggID.ExternalID__c;
                    }
                    string newBuildingType = "";

                    if (LocationType is not null)
                    {
                        newBuildingType = MapBuildingType(LocationType);
                    }

                    // --- hent eller opprett building ---
                    if (root["building"] is null || root["building"].Type == JTokenType.Null || root["building"].Type != JTokenType.Object)
                    {

                        if (!string.IsNullOrWhiteSpace(newBuildingId) || !string.IsNullOrWhiteSpace(newBuildingType))
                        {

                            buildingObj = new JObject();

                            if (!string.IsNullOrWhiteSpace(newBuildingId))
                            {
                                buildingObj["buildingId"] = newBuildingId;
                            }
                            else
                            {
                                buildingObj["buildingId"] = JValue.CreateNull();
                            }

                            if (!string.IsNullOrWhiteSpace(newBuildingType))
                            {
                                buildingObj["buildingType"] = newBuildingType;
                            }
                            else
                            {
                                buildingObj["buildingType"] = JValue.CreateNull();
                            }

                            root["building"] = buildingObj;
                            hasChanged = true;
                        }
                    }

                    else
                    {
                        buildingObj = (JObject)root["building"];

                        if (buildingObj["buildingId"] is null || buildingObj["buildingId"].Type == JTokenType.Null || string.IsNullOrEmpty(buildingObj["buildingId"].ToString()))
                        {

                            if (!string.IsNullOrWhiteSpace(newBuildingId))
                            {
                                buildingObj["buildingId"] = newBuildingId;
                                hasChanged = true;
                            }
                        }

                        if (buildingObj["buildingType"] is null || buildingObj["buildingType"].Type == JTokenType.Null || string.IsNullOrEmpty(buildingObj["buildingType"].ToString()))
                        {
                            if (!string.IsNullOrWhiteSpace(newBuildingType))
                            {
                                buildingObj["buildingType"] = newBuildingType;
                                hasChanged = true;
                            }
                        }
                    }


                    // --- hent eller opprett building ---
                    // If root("building") Is Nothing OrElse root("building").Type <> JTokenType.Object Then
                    // buildingObj = New JObject From {
                    // {"buildingId", Locationid},
                    // {"buildingType", MapBuildingType(LocationType.locationType)}
                    // }
                    // root("building") = buildingObj
                    // hasChanged = True
                    // Else
                    // buildingObj = CType(root("building"), JObject)

                    // If buildingObj("buildingId") Is Nothing Then
                    // buildingObj("buildingId") = Locationid
                    // hasChanged = True
                    // End If

                    // If buildingObj("buildingType") Is Nothing Then
                    // buildingObj("buildingType") = MapBuildingType(LocationType.locationType)
                    // hasChanged = True
                    // End If
                    // End If


                    if (root["externalSystems"] is null || root["externalSystems"].Type != JTokenType.Array)
                    {
                        extArray = new JArray();
                        root["externalSystems"] = extArray;
                        hasChanged = true;
                    }
                    else
                    {
                        extArray = (JArray)root["externalSystems"];
                    }


                    bool sfFound = false;
                    bool unit4Found = false;



                    foreach (JObject item in extArray)
                    {


                        // Dim building = item("building")?.ToString()

                        string sys = item["system"]?.ToString();

                        if (sys == "Salesforce")
                        {
                            sfFound = true;
                            string token2 = MigrateAccount.GetSalesforceTokenProd();
                            string sfPro = GetWorkOrderNumber(apiurl, token2, ocpkey, pro.SfProjectId);
                            if ((item["id"]?.ToString() ?? "") != (sfPro.ToString() ?? ""))
                            {
                                item["id"] = sfPro.ToString();
                                hasChanged = true;
                            }
                        }

                        else if (sys == "Unit4")
                        {
                            unit4Found = true;

                            if ((item["id"]?.ToString() ?? "") != (pro.ProjectId ?? ""))
                            {
                                item["id"] = pro.ProjectId;
                                hasChanged = true;
                            }

                        }

                    }


                    // --- opprett hvis ikke finnes ---
                    if (!sfFound && pro.SfProjectId is not null)
                    {
                        string token2 = MigrateAccount.GetSalesforceTokenProd();
                        string sfPro = GetWorkOrderNumber(apiurl, token2, ocpkey, pro.SfProjectId);
                        extArray.Add(new JObject() { { "system", "Salesforce" }, { "id", sfPro.ToString() } });
                        hasChanged = true;
                    }

                    if (!unit4Found)
                    {
                        extArray.Add(new JObject() { { "system", "Unit4" }, { "id", pro.ProjectId } });
                        hasChanged = true;
                    }

                    // f (buildingObj("buildingId") Is Nothing OrElse String.IsNullOrWhiteSpace(buildingObj("buildingId")?.ToString())) _
                    // AndAlso pro.SfProjectId IsNot Nothing Then

                    string token = MigrateAccount.GetSalesforceTokenProd();
                    var sfData = GetWorkOrderLocations(apiurl, token, ocpkey, pro.sfNr);
                    if (sfData is null)
                    {
                        LogHelper.WriteLine($"Noupdate to dP: {pro.CostCentreId} - {pro.ProjectId} - {pro.Name}, Missing WorkOrder in SF");
                        continue;
                    }
                    var ExternalID = workorders.GetByggRecordSfID(conn, sfData.LocationId);
                    if (sfData is not null)
                    {

                        string currentBuildingId = buildingObj["buildingId"]?.ToString();
                        string currentBuildingType = buildingObj["buildingType"]?.ToString();

                        if (ExternalID is null)
                        {
                            LogHelper.WriteLine($"Update to dP: {pro.CostCentreId} - {pro.ProjectId} - {pro.Name}, Missing ExternalID");
                            // Continue For
                        }
                        // Dim newBuildingId = ExternalID.ExternalID__c
                        // Dim newBuildingType = MapBuildingType(sfData.LocationType)

                        if (!string.Equals(currentBuildingId, newBuildingId, StringComparison.OrdinalIgnoreCase))
                        {
                            buildingObj["buildingId"] = string.IsNullOrWhiteSpace(newBuildingId) ? null : newBuildingId;
                            hasChanged = true;
                        }

                        if (!string.Equals(currentBuildingType, newBuildingType, StringComparison.OrdinalIgnoreCase))
                        {
                            buildingObj["buildingType"] = string.IsNullOrWhiteSpace(newBuildingType) ? null : newBuildingType;
                            hasChanged = true;
                        }

                    }




                    if (hasChanged)
                    {
                        LogHelper.WriteLine($"Update to dP: {pro.CostCentreId} - {pro.ProjectId} - {pro.Name}");
                        string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");

                        root["building"] = buildingObj;
                        root["updatedBy"] = "FokusMigration";
                        root["updatedAtUtc"] = utcNow;
                        root["UpsertedBy"] = "FokusMigration_NoEvent";
                        root["UpsertedAtUtc"] = utcNow;

                        string body = root.ToString(Newtonsoft.Json.Formatting.None);
                        bool ok = Put_ProjectAsync(body, sfToken, ocpkey, apiurl);
                    }
                    else
                    {
                        LogHelper.WriteLine($"Noupdate to dP: {pro.CostCentreId} - {pro.ProjectId} - {pro.Name}, No Changes");
                    }

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return null;
        }
        public static object UpdateWorkOrdersToDp(SqlConnection conn, string sfToken, string ocpkey, string apiurl, string dep, string specielleProsjekt)
        {
            try
            {
                var projects = LocalProjects.GetSfProjectsAndWorkordersByDep(conn, dep, specielleProsjekt);
                foreach (var pro in projects)
                {
                    //if (pro.ProjectId != "21001784")
                    //    continue;

                    foreach (var wor in pro.WorkOrders)
                    {
                        LogHelper.WriteLine($"{wor.WorkorderId} - {wor.WorkorderName} ({pro.Name})");
                        var dpWorkOrderJson = GetDPWorkOrderJson(wor.WorkorderId, ocpkey, sfToken, apiurl);

                        var root = dpWorkOrderJson?.OfType<JObject>().FirstOrDefault();
                        if (root is null)
                        {
                            LogHelper.WriteLine($"Noupdate to dP: {wor.WorkorderId} - {wor.WorkorderName}, wo not found in Dataplattformen");
                            continue;
                        }

                        bool hasChanged = ProjectdataToDataplattform.UpdateExternalSystems(root, wor.WorkorderId);

                        string token2 = MigrateAccount.GetSalesforceTokenProd();
                        string sfWorkOrderId = GetWorkOrderLineItemNumber(apiurl, token2, ocpkey, wor.WorkorderId);
                        if (!string.IsNullOrEmpty(sfWorkOrderId))
                        {
                            try
                            {
                                Utilities.PostDataToSqlServer(conn, $"UPDATE tbl_sf_workorders SET sf_workorderid = '{sfWorkOrderId}' WHERE id='{wor.Id}'");
                            }
                            catch (Exception ex)
                            {
                                LogHelper.WriteLine($"Kunde inte uppdatera tbl_sf_workorder med salesforceId {wor.WorkorderId}: {ex.Message}");
                            }
                        }

                        if (hasChanged)
                        {
                            LogHelper.WriteLine($"Update to dP: {pro.ProjectId}-{pro.Name} - {wor.WorkorderId}-{wor.WorkorderName}");
                            string utcNow = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");

                            root["updatedBy"] = "FokusMigration_NoEvent";
                            root["updatedAtUtc"] = utcNow;
                            root["UpsertedBy"] = "FokusMigration_NoEvent";
                            root["UpsertedAtUtc"] = utcNow;

                            string body = root.ToString(Newtonsoft.Json.Formatting.None);
                            bool ok = Put_WorkorderAsync(body, sfToken, ocpkey, apiurl);
                        }
                        else
                        {
                            LogHelper.WriteLine($"No changes and No update to dP: {pro.ProjectId}-{pro.Name} - {wor.WorkorderId}-{wor.WorkorderName}.");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return null;
        }

        private static string MapBuildingType(string input)
        {

            if (string.IsNullOrWhiteSpace(input))
            {
                return "";
            }

            switch (input.Trim().ToLowerInvariant() ?? "")
            {
                case "residential":
                    {
                        return "0";
                    }
                case "office":
                    {
                        return "1";
                    }
                case "commercial":
                    {
                        return "2";
                    }
                case "education":
                    {
                        return "3";
                    }
                case "health":
                    {
                        return "4";
                    }
                case "hotelrestaurant":
                    {
                        return "5";
                    }
                case "industry":
                    {
                        return "6";
                    }
                case "sportsfacility":
                    {
                        return "7";
                    }
                case "mountainfacility":
                    {
                        return "8";
                    }
                case "other":
                case "unknown":
                    {
                        return "9";
                    }
                case "offshore":
                    {
                        return "10";
                    }

                default:
                    {
                        return "";
                    }
            }

        }
        public static bool Put_ProjectAsync(string p_body, string p_token, string ocpkey, string apiurl)
        {

            try
            {
                // Finn URL fra keys (customer_put)

                string url = $"{apiurl}/projectdataplatform/v1/Projects/Upsert";

                using (var client = new HttpClient())
                {

                    // Headers (1–1)
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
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
        public static bool Put_WorkorderAsync(string w_body, string w_token, string ocpkey, string apiurl)
        {

            try
            {
                // Finn URL fra keys (customer_put)

                string url = $"{apiurl}/workorderdataplatform/v1/WorkOrders/Upsert";

                using (var client = new HttpClient())
                {

                    // Headers (1–1)
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + w_token);

                    var content = new StringContent(w_body, Encoding.UTF8, "application/json");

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
        public static JArray GetDPProjectJson(string id, string ocpkey, string token, string url)
        {
            string uri = url + "/projectdataplatform/v1/Projects?ProjectId=" + id;
            try
            {


                using (var client = new HttpClient())
                {

                    // client.DefaultRequestHeaders.Clear()
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey)
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Trace", "true")
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("api-version", "1")
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

                    string responseJson = client.GetStringAsync(uri).Result;

                    // Samme som Invoke-RestMethod → PowerShell-object
                    var result = JArray.Parse(responseJson);
                    return result;
                    // Dim result As JObject =
                    // JObject.Parse(responseJson)

                    // Return result
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return null;
        }
        public static JArray GetDPWorkOrderJson(string id, string ocpkey, string token, string url)
        {
            string uri = url + "/workorderdataplatform/v1/Workorders?WorkorderId=" + id;
            try
            {


                using (var client = new HttpClient())
                {

                    // client.DefaultRequestHeaders.Clear()
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey)
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Trace", "true")
                    // client.DefaultRequestHeaders.TryAddWithoutValidation("api-version", "1")
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

                    string responseJson = client.GetStringAsync(uri).Result;

                    // Samme som Invoke-RestMethod → PowerShell-object
                    var result = JArray.Parse(responseJson);
                    return result;
                    // Dim result As JObject =
                    // JObject.Parse(responseJson)

                    // Return result
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return null;
        }
        public static List<DpProject> GetDpProject(SqlConnection Conn, string ProjectId, string CustomerInfoId, string companyId)
        {

            if (Conn.State != ConnectionState.Open)
            {
                throw new Exception("Conn must be an OPEN SqlConnection.");
            }

            // ---- sjekk at tabell finnes ----
            using (var checkCmd = Conn.CreateCommand())
            {
                checkCmd.CommandText = "SELECT name FROM sys.tables WHERE name='tbl_dp_projects';";

                var exists = checkCmd.ExecuteScalar();
                if (exists is null || ReferenceEquals(exists, DBNull.Value))
                {
                    return new List<DpProject>();
                }
            }

            string cols = "projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId, " + "projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate, " + "customerInfoId, customerReference, status, buildingId";

            string whereClause = "";
            string sql = "";

            using (var cmd = Conn.CreateCommand())
            {

                if (!string.IsNullOrEmpty(ProjectId))
                {
                    whereClause = " WHERE projectId = @projectId and companyId = @companyId";
                    cmd.Parameters.AddWithValue("@projectId", ProjectId);
                    cmd.Parameters.AddWithValue("@companyId", companyId);
                }

                else if (!string.IsNullOrEmpty(CustomerInfoId))
                {
                    whereClause = " WHERE customerInfoId = @customerInfoId and companyId = @companyId";
                    cmd.Parameters.AddWithValue("@customerInfoId", CustomerInfoId);
                    cmd.Parameters.AddWithValue("@companyId", companyId);
                }

                sql = $"SELECT {cols} FROM tbl_dp_projects{whereClause};";
                cmd.CommandText = sql;

                var result = new List<DpProject>();

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        var row = new DpProject()
                        {
                            projectId = ReferenceEquals(reader["projectId"], DBNull.Value) ? null : reader["projectId"].ToString(),
                            name = ReferenceEquals(reader["name"], DBNull.Value) ? null : reader["name"].ToString(),
                            @type = ReferenceEquals(reader["type"], DBNull.Value) ? null : reader["type"].ToString(),
                            parentProjectId = ReferenceEquals(reader["parentProjectId"], DBNull.Value) ? null : reader["parentProjectId"].ToString(),
                            costCentreId = ReferenceEquals(reader["costCentreId"], DBNull.Value) ? null : reader["costCentreId"].ToString(),
                            category1Id = ReferenceEquals(reader["category1Id"], DBNull.Value) ? null : reader["category1Id"].ToString(),
                            productType = ReferenceEquals(reader["productType"], DBNull.Value) ? null : reader["productType"].ToString(),
                            companyId = ReferenceEquals(reader["companyId"], DBNull.Value) ? null : reader["companyId"].ToString(),
                            projectManagerEmployeeNr = ReferenceEquals(reader["projectManagerEmployeeNr"], DBNull.Value) ? null : reader["projectManagerEmployeeNr"].ToString(),
                            sellerId = ReferenceEquals(reader["sellerId"], DBNull.Value) ? null : reader["sellerId"].ToString(),
                            projectDuration_createdAt = ReferenceEquals(reader["projectDuration_createdAt"], DBNull.Value) ? null : reader["projectDuration_createdAt"].ToString(),
                            dateFrom = ReferenceEquals(reader["dateFrom"], DBNull.Value) ? null : reader["dateFrom"].ToString(),
                            dateTo = ReferenceEquals(reader["dateTo"], DBNull.Value) ? null : reader["dateTo"].ToString(),
                            completedDate = ReferenceEquals(reader["completedDate"], DBNull.Value) ? null : reader["completedDate"].ToString(),
                            customerInfoId = ReferenceEquals(reader["customerInfoId"], DBNull.Value) ? null : reader["customerInfoId"].ToString(),
                            customerReference = ReferenceEquals(reader["customerReference"], DBNull.Value) ? null : reader["customerReference"].ToString(),
                            status = ReferenceEquals(reader["status"], DBNull.Value) ? null : reader["status"].ToString(),
                            buildingId = ReferenceEquals(reader["buildingId"], DBNull.Value) ? null : reader["buildingId"].ToString()
                        };

                        result.Add(row);
                    }
                }

                return result;
            }

        }

    }
}