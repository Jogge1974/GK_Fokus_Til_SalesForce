using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Runtime.Intrinsics.Arm;
using System.Text;
using System.Threading.Tasks;
using static MigrateFokusToSF.Locations1;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MigrateFokusToSF
{

    public class WorkOrderData
    {
        public string Building { get; set; }
        public string Category1 { get; set; }
        public string CompanyId { get; set; }
        public string Contactpoints { get; set; }
        public string CostCenter { get; set; }
        public string CreatedAtUtc { get; set; }
        public string CreatedBy { get; set; }
        public string CustomerInformation { get; set; }
        public string Dates { get; set; }
        public string ETag { get; set; }
        public string Id { get; set; }
        public string ProductType { get; set; }
        public string ProjectId { get; set; }
        public string ProjectManagerId { get; set; }
        public string ProjectType { get; set; }
        public string SalesforceStatus { get; set; }
        public string Status { get; set; }
        public string Sva { get; set; }
        public string TimesheetCompletionDate { get; set; }
        public string UpdatedAtUtc { get; set; }
        public string UpdatedBy { get; set; }
        public string WorkorderId { get; set; }
        public string WorkorderName { get; set; }
        public string RowHash { get; set; }
        public string CustomerId { get; set; }

        public string SfWorkOrderId { get; set; }
        public string ErrorMsg { get; set; }
    }

    public class OracleProjectBuild
    {
        public string City { get; set; }
        public string Country { get; set; }
        public string ZipCode { get; set; }
        public string Addr { get; set; }
        public string RowId { get; set; }
    }

    public class WorkOrderUpdate
    {
        public string Id { get; set; }
        public string ServiceTerritoryId { get; set; }
        public string LocationId { get; set; }
        public string ImplementationModel__c { get; set; }
        public string StartDate { get; set; }
    }

    public class ProjectWithWorkOrders
    {
        public string ProjectId { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public string ParentProjectId { get; set; }
        public string CostCentreId { get; set; }
        public string Category1Id { get; set; }
        public string ProductType { get; set; }
        public string CompanyId { get; set; }
        public string ProjectManagerEmployeeNr { get; set; }
        public string SellerId { get; set; }
        public string ProjectDurationCreatedAt { get; set; }
        public string DateFrom { get; set; }
        public string DateTo { get; set; }
        public string CompletedDate { get; set; }
        public string CustomerInfoId { get; set; }
        public string CustomerReference { get; set; }
        public string Status { get; set; }
        public string Contract { get; set; }
        public string BuildingId { get; set; }
        public string dpID { get; set; }
        public string sfNr { get; set; }
        public string BuildingType { get; set; }

        public string SfProjectId { get; set; }
        public string ErrorMsg { get; set; }

        public List<WorkOrderData> WorkOrders { get; set; } = new List<WorkOrderData>();
    }

    public class SyncResult
    {
        public int Attempted { get; set; }
        public int Succeeded { get; set; }
        public int Failed { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
    }



    static class workorders
    {

        public static void UpdateProjectData(SqlConnection conn, string accessToken, string apiUrl, string ocpKey, string dep, string env, OracleConnection oracleconnection, string specielleProsjekt)
        {

            var Prosjekter = LocalProjects.GetSfProjectsByDep(conn, dep, specielleProsjekt);

            if (Prosjekter.Count == 0)
            {
                LogHelper.WriteLine($"Inga projekt finns før koststed: {dep}");
            }

            string ServiceTerritoryId = AppConfig.ServiceTerritoryId(dep, env);
            string ImpType = "";
            foreach (var pro in Prosjekter)
            {
                switch (pro.ProductType ?? "")
                {
                    case "101":
                        {
                            ImpType = "Total Enterprise";
                            break;
                        }
                    //case "102":
                    //    {
                    //        ImpType = "Entreprise flerfaglig";
                    //        break;
                    //    }
                    case "103":
                        {
                            ImpType = "Execution Enterprise";
                            break;
                        }
                    case "102":
                    case "104":
                        {
                            ImpType = "Collaborative Enterprise";
                            break;
                        }
                }
                var WorkUpdate = new WorkOrderUpdate();
                var Bygg = GetOracleProjectBuildByRowId(pro.ProjectId, oracleconnection);
                var Contract = GetDpProjectByProjectId(conn, pro.ProjectId, pro.CompanyId);
                var TotalFixed = GetTotalFromJson(Contract.Contract);
                if (Bygg is not null)
                {
                    var Bygget = GetByggRecord(conn, Bygg.RowId);
                    if (Bygget is null)
                    {
                        var accounts = localAccount.GetAccountsByIdPrefix(conn, "001");
                        var accountLookup = accounts.Where(a => !string.IsNullOrEmpty(a.CustomerID__c)).ToDictionary(a => a.CustomerID__c);
                        var createBygg = GetByggNOfromOracleById(oracleconnection, Bygg.RowId);
                        localAccount.SfAccountLocal account = null;
                        if (createBygg.Count > 0 && accountLookup.ContainsKey(pro.CustomerInfoId))
                        {
                            account = accountLookup[pro.CustomerInfoId];
                            UpdateSfByggAsync(conn, createBygg, account, accessToken, ocpKey, apiUrl);
                            Bygget = GetByggRecord(conn, Bygg.RowId);
                            WorkUpdate.Id = pro.SfProjectId;
                            WorkUpdate.LocationId = Bygget.ByggSfId;
                            WorkUpdate.ServiceTerritoryId = ServiceTerritoryId;
                            WorkUpdate.ImplementationModel__c = ImpType;
                            WorkUpdate.StartDate = ToSalesforceDateTime(pro.DateFrom);
                            string svar = EnsureWorkOrderValues(accessToken, apiUrl, ocpKey, WorkUpdate);
                        LogHelper.WriteLine($"{pro.Name} - {svar}");
                        }
                        else
                        {
                            WorkUpdate.Id = pro.SfProjectId;
                            WorkUpdate.LocationId = null;
                            WorkUpdate.ServiceTerritoryId = ServiceTerritoryId;
                            WorkUpdate.ImplementationModel__c = ImpType;
                            WorkUpdate.StartDate = ToSalesforceDateTime(pro.DateFrom);
                            string svar = EnsureWorkOrderValues(accessToken, apiUrl, ocpKey, WorkUpdate);
                        LogHelper.WriteLine($"{pro.Name} - {svar}");
                        }
                    }
                    else
                    {
                        WorkUpdate.Id = pro.SfProjectId;
                        WorkUpdate.LocationId = Bygget.ByggSfId;
                        WorkUpdate.ServiceTerritoryId = ServiceTerritoryId;
                        WorkUpdate.ImplementationModel__c = ImpType;
                        WorkUpdate.StartDate = ToSalesforceDateTime(pro.DateFrom);
                        string svar = EnsureWorkOrderValues(accessToken, apiUrl, ocpKey, WorkUpdate);
                        LogHelper.WriteLine($"{pro.Name} - {svar}");
                    }
                }
                else
                {
                    WorkUpdate.Id = pro.SfProjectId;
                    // WorkUpdate.LocationId = Bygget.ByggSfId
                    WorkUpdate.ServiceTerritoryId = ServiceTerritoryId;
                    WorkUpdate.ImplementationModel__c = ImpType;
                    WorkUpdate.StartDate = ToSalesforceDateTime(pro.DateFrom);
                    string svar = EnsureWorkOrderValues(accessToken, apiUrl, ocpKey, WorkUpdate);
                        LogHelper.WriteLine($"{pro.Name} - {svar}");
                }

            }

        }

        public static string GetLocationIdForBygg(SqlConnection conn, OracleConnection oracleConnection, string sfToken, string ocpkey, string apiurl, ProjectWithWorkOrders p)
        {
            var Bygg = GetOracleProjectBuildByRowId(p.ProjectId, oracleConnection);
            if (Bygg != null)
            {
                var Bygget = GetByggRecord(conn, Bygg.RowId);
                if (Bygget == null)
                {
                    var accounts = localAccount.GetAccountsByIdPrefix(conn, "001");
                    var accountLookup = accounts.Where(a => !string.IsNullOrEmpty(a.CustomerID__c)).ToDictionary(a => a.CustomerID__c);
                    var createBygg = GetByggNOfromOracleById(oracleConnection, Bygg.RowId);
                    localAccount.SfAccountLocal account = null;
                    if (createBygg.Count > 0 && accountLookup.ContainsKey(p.CustomerInfoId))
                    {
                        account = accountLookup[p.CustomerInfoId];
                        UpdateSfByggAsync2(conn, createBygg[0], account, sfToken, ocpkey, apiurl);
                        Bygget = GetByggRecord(conn, Bygg.RowId);
                        return Bygget.ByggSfId;
                    }
                    else
                    {
                        return null;
                    }
                }
                else
                {
                    return Bygget.ByggSfId;
                }
            }
            else
            {
                return null;
            }
        }

        public class WorkOrderLineItemUpdate
        {
            public string Id { get; set; }
            public string WorkOrderId { get; set; }
            public string Building__c { get; set; }
            public string ServiceTerritoryId { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? EndDate { get; set; }
            public double? FixedPrice__c { get; set; }
            public string Unit4MigratedID__c { get; set; }

        }

        public static string EnsureWorkOrderValues(string accessToken, string apiUrl, string ocpKey, WorkOrderUpdate @record)
        {

            string soql = $"SELECT Id,ServiceTerritoryId,LocationId,ImplementationModel__c,StartDate FROM WorkOrder WHERE Id='{@record.Id}'";

            string queryUrl = $"{apiUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

            string currentServiceTerritory = null;
            string currentLocation = null;
            string currentModel = null;
            string currentStartDate = null;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);

                if (doc["records"].Count() == 0)
                {
                    return " - Hittar inte projektet/WorkOrdern i Salesforce";
                }

                var rec = doc["records"][0];

                currentServiceTerritory = rec["ServiceTerritoryId"]?.ToString();
                currentLocation = rec["LocationId"]?.ToString();
                currentModel = rec["ImplementationModel__c"]?.ToString();
                currentStartDate = rec["StartDate"]?.ToString();

            }


            var body = new JObject();
            bool hasChanges = false;


            if ((currentServiceTerritory ?? "") != (@record.ServiceTerritoryId ?? ""))
            {
                body["ServiceTerritoryId"] = @record.ServiceTerritoryId;
                hasChanges = true;
            }

            if ((currentLocation ?? "") != (@record.LocationId ?? ""))
            {
                body["LocationId"] = @record.LocationId;
                hasChanges = true;
            }

            if ((currentModel ?? "") != (@record.ImplementationModel__c ?? ""))
            {
                body["ImplementationModel__c"] = @record.ImplementationModel__c;
                hasChanges = true;
            }
            DateTime dt;

            if (DateTime.TryParseExact(currentStartDate, "dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt))
            {

                var localDate = dt.Date;
                var utcDate = DateTime.Parse(@record.StartDate).ToLocalTime().Date;

                if (localDate != utcDate)
                {
                    // forskjellig dato
                    body["StartDate"] = @record.StartDate;
                    hasChanges = true;
                }

            }
            // Dim localDate = currentStartDate.Date
            // Dim utcDate = DateTime.Parse(record.StartDate).ToLocalTime().Date
            // If currentStartDate <> record.StartDate Then
            // If localDate <> utcDate Then

            // End If


            if (!hasChanges)
            {
                return " - Inga ändringar har indetifierats. Ingen uppdatering.";
            }


            string payload = JsonConvert.SerializeObject(new
            {
                allOrNone = false,
                compositeRequest = new[] {
            new
                    {
                @method = "PATCH",
                url = $"/services/data/v62.0/sobjects/WorkOrder/{@record.Id}",
                referenceId = "patchWorkOrder",
                body
            }
        }
            });


            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.PostAsync(apiUrl + "/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                string responseText = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (resp.IsSuccessStatusCode)
                    return " - Uppdaterad med nya värden.";

                return $" - Något gick fel vid uppdatering till Salesforce. {responseText}";

            }

        }
        private static string EnsureWorkOrderLineItemValues(string sfToken, string apiUrl, string ocpKey, WorkOrderLineItemUpdate update)
        {

            try
            {
                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);

                    // Dim isUpdate = Not String.IsNullOrWhiteSpace(update.Id)

                    // Dim url As String
                    // Dim method As HttpMethod

                    // If isUpdate Then
                    // url = $"{apiUrl}/salesforce/v1/sobjects/WorkOrderLineItem/{update.Id}"
                    // method = HttpMethod.Patch
                    // Else
                    // url = $"{apiUrl}/salesforce/v1/sobjects/WorkOrderLineItem"
                    // method = HttpMethod.Post
                    // End If

                    // Dim payload = JsonConvert.SerializeObject(New With {
                    // .Building__c = update.Building__c,
                    // .ServiceTerritoryId = update.ServiceTerritoryId,
                    // .StartDate = update.StartDate,
                    // .EndDate = update.EndDate,
                    // .FixedPrice__c = update.FixedPrice__c
                    // })

                    // Dim request As New HttpRequestMessage(method, url)
                    // request.Content = New StringContent(payload, Encoding.UTF8, "application/json")

                    // Dim response = client.SendAsync(request).GetAwaiter().GetResult()
                    // Dim responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult()

                    // If response.IsSuccessStatusCode Then
                    // Return "OK"
                    // Else
                    // Return $"ERROR: {responseText}"
                    // End If
                    bool isUpdate = !string.IsNullOrWhiteSpace(update.Id);

                    var patch = new JObject(new JProperty("Building__c", update.Building__c is null ? JValue.CreateNull() : JToken.FromObject(update.Building__c)), new JProperty("ServiceTerritoryId", update.ServiceTerritoryId is null ? JValue.CreateNull() : JToken.FromObject(update.ServiceTerritoryId)), new JProperty("StartDate", update.StartDate is null ? JValue.CreateNull() : JToken.FromObject(update.StartDate)), new JProperty("EndDate", update.EndDate is null ? JValue.CreateNull() : JToken.FromObject(update.EndDate)), new JProperty("FixedPrice__c", update.FixedPrice__c is null ? JValue.CreateNull() : JToken.FromObject(update.FixedPrice__c)));

                    string sobjectUrl = isUpdate ? $"/services/data/v62.0/sobjects/WorkOrderLineItem/{update.Id}" : "/services/data/v62.0/sobjects/WorkOrderLineItem";

                    string @method = isUpdate ? "PATCH" : "POST";

                    string referenceId = isUpdate ? "updateWOLI" : "createWOLI";

                    var compositeBody = new JObject(new JProperty("allOrNone", false), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", @method), new JProperty("url", sobjectUrl), new JProperty("referenceId", referenceId), new JProperty("body", patch)))));

                    var compositeContent = new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                    var response = client.PostAsync($"{apiUrl}/salesforce/v1/composite", compositeContent).GetAwaiter().GetResult();

                    string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!response.IsSuccessStatusCode)
                    {
                        return $"ERROR: {responseText}";
                    }

                    var root = JObject.Parse(responseText);
                    var comp = root["compositeResponse"]?[0];

                    if (comp is null)
                    {
                        return $"ERROR: Missing compositeResponse: {responseText}";
                    }

                    var status = comp["httpStatusCode"]?.Value<int>();

                    if (((status.HasValue ? status.Value >= 200 : (bool?)null) is var arg1 && arg1.HasValue && !arg1.Value ? false : !((status.HasValue ? status.Value < 300 : (bool?)null) is { } arg2) ? null : arg2 ? arg1 : false) == true)
                    {
                        return "OK";
                    }

                    return $"ERROR: {GetBodyError(comp["body"])}";

                }
            }

            catch (Exception ex)
            {
                return $"EXCEPTION: {ex.Message}";
            }

        }
        private static string GetBodyError(JToken body)
        {

            if (body is null)
                return null;

            if (body.Type == JTokenType.Array)
            {

                JArray arr = (JArray)body;

                if (arr.Count > 0)
                {

                    JObject first = arr[0] as JObject;

                    if (first is not null)
                    {

                        string errCode = first["errorCode"]?.ToString();
                        string msg = first["message"]?.ToString();

                        if (!string.IsNullOrWhiteSpace(errCode) || !string.IsNullOrWhiteSpace(msg))
                        {

                            return $"{errCode} - {msg}";
                        }

                    }

                }

                return body.ToString(Formatting.None);

            }

            if (body.Type == JTokenType.Object)
            {

                JObject obj = (JObject)body;

                string errCode = obj["errorCode"]?.ToString();
                string msg = obj["message"]?.ToString();

                if (!string.IsNullOrWhiteSpace(errCode) || !string.IsNullOrWhiteSpace(msg))
                {

                    return $"{errCode} - {msg}";
                }

                return obj.ToString(Formatting.None);

            }

            return body.ToString();

        }
        public class SfBygg
        {
            public string bygg_row_id { get; set; }
            public string externalid { get; set; }
            public string locationType { get; set; }
            public string CountryCode { get; set; }
            public string PostalCode { get; set; }
            public string City { get; set; }
            public string StreetName { get; set; }
            public double? latitude { get; set; }
            public double? longitude { get; set; }
            public string bygg_sf_id { get; set; }
            public string errmsg { get; set; }
            public string ExternalID__c { get; set; }
            public string accountid { get; set; }
        }
        public static SfBygg GetByggRecord2(SqlConnection conn, string byggRowId)
        {

            string sql = @"SELECT TOP (1) *
 FROM tbl_sf_Bygg
 WHERE bygg_row_id = @bygg_row_id";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(byggRowId) ? global::System.DBNull.Value : byggRowId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new SfBygg()
                    {
                        bygg_row_id = DbStr(reader, "bygg_row_id"),
                        externalid = DbStr(reader, "externalid"),
                        locationType = DbStr(reader, "locationType"),
                        CountryCode = DbStr(reader, "CountryCode"),
                        PostalCode = DbStr(reader, "PostalCode"),
                        City = DbStr(reader, "City"),
                        StreetName = DbStr(reader, "StreetName"),
                        latitude = DbDouble(reader, "latitude"),
                        longitude = DbDouble(reader, "longitude"),
                        bygg_sf_id = DbStr(reader, "bygg_sf_id"),
                        errmsg = DbStr(reader, "errmsg"),
                        ExternalID__c = DbStr(reader, "ExternalID__c"),
                        accountid = DbStr(reader, "accountid")
                    };

                }
            }

        }
        public static SfBygg GetByggRecordSfID(SqlConnection conn, string byggRowId)
        {

            string sql = @"SELECT TOP (1) *
 FROM tbl_sf_Bygg
 WHERE bygg_sf_id = @bygg_row_id";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(byggRowId) ? global::System.DBNull.Value : byggRowId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new SfBygg()
                    {
                        bygg_row_id = DbStr(reader, "bygg_row_id"),
                        externalid = DbStr(reader, "externalid"),
                        locationType = DbStr(reader, "locationType"),
                        CountryCode = DbStr(reader, "CountryCode"),
                        PostalCode = DbStr(reader, "PostalCode"),
                        City = DbStr(reader, "City"),
                        StreetName = DbStr(reader, "StreetName"),
                        latitude = DbDouble(reader, "latitude"),
                        longitude = DbDouble(reader, "longitude"),
                        bygg_sf_id = DbStr(reader, "bygg_sf_id"),
                        errmsg = DbStr(reader, "errmsg"),
                        ExternalID__c = DbStr(reader, "ExternalID__c"),
                        accountid = DbStr(reader, "accountid")
                    };

                }
            }

        }
        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static double? DbDouble(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return default;
            return Convert.ToDouble(r[name]);
        }
        private static string GetBuildingId(string json)
        {

            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                var token = JToken.Parse(json);

                if (token.Type == JTokenType.Object)
                {
                    string id = token["buildingId"]?.ToString();

                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        return id;
                    }
                }
            }

            catch (Exception ex)
            {
                // failsafe – ingen crash
                LogHelper.WriteLine($"⚠️ Failed to parse building JSON: {ex.Message}");
            }

            return null;

        }
        public static void UpdateWorkOrderLineItems(SqlConnection conn, string accessToken, string apiUrl, string ocpKey, string dep, string env, OracleConnection oracleconnection, string specielleProsjekt)
        {
            string ServiceTerritoryId = AppConfig.ServiceTerritoryId(dep, env);
            var prosjekter = LocalProjects.GetSfProjectsAndWorkordersByDep(conn, dep, specielleProsjekt);

            if (prosjekter.Count == 0)
            {
                LogHelper.WriteLine($"Inga projekt finns før koststed: {dep}");
            }

            foreach (var pro in prosjekter)
            {
                var lineItems = pro.WorkOrders;

                if (lineItems is null || lineItems.Count == 0)
                {
                    continue;
                }

                var Bygg = GetOracleProjectBuildByRowId(pro.ProjectId, oracleconnection);
                string ByggId = "";
                if (Bygg is not null)
                {
                    var Bygget = GetByggRecord(conn, Bygg.RowId);
                    if (Bygget is not null)
                    {
                        ByggId = Bygget.ByggSfId;
                    }
                }
                int ln = 0;
                foreach (var line in lineItems)
                {
                    ln += 1;
                    double TotalFixed = (double)default;
                    if (ln == 1)
                    {
                        var Contract = GetDpProjectByProjectId(conn, pro.ProjectId, pro.CompanyId);
                        TotalFixed = (double)GetTotalFromJson(Contract.Contract);

                    }
                    string AOBuilding = GetBuildingId(line.Building);
                    if (AOBuilding is not null)
                    {
                        if (Strings.InStr(AOBuilding, "131Sh") > 0)
                        {
                            ByggId = AOBuilding;
                        }
                        else
                        {

                        }
                    }
                    var Dates = ParseDateRange(line.Dates);
                    var update = new WorkOrderLineItemUpdate();

                    update.WorkOrderId = pro.SfProjectId;
                    update.Building__c = ByggId;
                    update.ServiceTerritoryId = ServiceTerritoryId;
                    update.StartDate = Dates.DateFrom;
                    update.EndDate = Dates.DateTo;
                    update.FixedPrice__c = TotalFixed;
                    update.Unit4MigratedID__c = line.Id;
                    // update

                    using (var http = new HttpClient())
                    {
                        // 🔹 hvis finnes fra før → sett Id (update), ellers insert
                        var existing = GetExistingLineItemsID(http, apiUrl, accessToken, line.WorkorderId, ocpKey);
                        if (existing is not null && existing.Count > 0)
                        {
                            update.Id = existing[0];
                            string svar = EnsureWorkOrderLineItemValues(accessToken, apiUrl, ocpKey, update);
                            LogHelper.WriteLine($"{pro.ProjectId} - {pro.Name} - Line update: {svar}");
                        }
                        else
                        {
                            LogHelper.WriteLine($"{pro.ProjectId} - {pro.Name} - Line update: Not Created in SF");
                        }
                    }





                }

            }

        }
        public class DateRange
        {
            public DateTime? DateFrom { get; set; }
            public DateTime? DateTo { get; set; }
        }

        private static DateRange ParseDateRange(string json)
        {

            var result = new DateRange();

            if (string.IsNullOrWhiteSpace(json))
            {
                return result;
            }

            try
            {
                var token = JToken.Parse(json);

                if (token.Type == JTokenType.Object)
                {

                    string fromStr = token["dateFrom"]?.ToString();
                    string toStr = token["dateTo"]?.ToString();

                    DateTime dtFrom;
                    DateTime dtTo;

                    if (DateTime.TryParse(fromStr, out dtFrom))
                    {
                        result.DateFrom = dtFrom;
                    }

                    if (DateTime.TryParse(toStr, out dtTo))
                    {
                        result.DateTo = dtTo;
                    }

                }
            }

            catch (Exception ex)
            {
                // failsafe - ingen crash
                LogHelper.WriteLine($"⚠️ JSON parse error: {ex.Message}");
            }

            return result;

        }
        public static OracleProjectBuild GetOracleProjectBuildByRowId(string projectId, IDbConnection oracleConnection)
        {

            if (string.IsNullOrWhiteSpace(projectId))
            {
                return null;
            }

            string oracleDate = DateTime.Today.ToString("MM/dd/yyyy 00:00:00");

            string query = @"
SELECT
    T9.CITY,
    T9.COUNTRY,
    T9.ZIPCODE,
    T9.ADDR,
    T9.ROW_ID
FROM SIEBEL.S_CONTACT T1,
     SIEBEL.S_USER T2,
     SIEBEL.S_ORG_EXT T3,
     SIEBEL.S_ADDR_PER_CUTX T4,
     SIEBEL.S_CL_PTCL_LS T5,
     SIEBEL.S_ORG_EXT T6,
     SIEBEL.S_POSTN T7,
     SIEBEL.S_PARTY T8,
     SIEBEL.S_ADDR_PER T9,
     SIEBEL.S_ORG_EXT T10,
     SIEBEL.S_EMP_PER T11,
     SIEBEL.S_ORG_EXT T12,
     SIEBEL.S_ADDR_PER T13,
     SIEBEL.S_PRI_LST T14,
     SIEBEL.S_POSTN T15,
     SIEBEL.S_PARTY T16,
     SIEBEL.S_PROJ_POSTN T17,
     SIEBEL.S_ORG_EXT T18,
     SIEBEL.S_USER T19,
     SIEBEL.S_PROJ_X T20,
     SIEBEL.S_PROJ_BU T21,
     SIEBEL.CX_CUST_AGREE T22,
     SIEBEL.S_POSTN T23,
     SIEBEL.S_ORG_EXT T24,
     SIEBEL.S_PROJ T25,
     SIEBEL.S_OPTY T26,
     SIEBEL.S_CONTACT T27,
     SIEBEL.S_PROJ T28
WHERE
     T28.PR_POSTN_ID = T7.ROW_ID
 AND T7.PR_EMP_ID = T2.PAR_ROW_ID
 AND T28.ACCNT_ID = T24.PAR_ROW_ID(+)
 AND T24.MASTER_OU_ID = T12.PAR_ROW_ID(+)
 AND T28.X_CUST_AGREE_ID = T22.ROW_ID(+)
 AND T28.INT_DEPT_OU_ID = T18.PAR_ROW_ID(+)
 AND T28.OPTY_ID = T26.ROW_ID(+)
 AND T28.PAR_PROJ_ID = T25.ROW_ID(+)
 AND T28.BL_RT_PRI_LST_ID = T14.ROW_ID(+)
 AND T28.BL_PER_ID = T27.PAR_ROW_ID(+)
 AND T28.BU_ID = T6.PAR_ROW_ID(+)
 AND T23.PR_EMP_ID = T11.ROW_ID(+)
 AND T28.CL_PTCL_ID = T5.ROW_ID(+)
 AND T28.PR_OU_ADDR_ID = T9.ROW_ID(+)
 AND T28.PR_OU_ADDR_ID = T4.ROW_ID(+)
 AND T28.PR_POSTN_ID = T23.PAR_ROW_ID(+)
 AND T23.PR_EMP_ID = T1.PAR_ROW_ID(+)
 AND T28.ROW_ID = T20.PAR_ROW_ID(+)
 AND T28.PR_POSTN_ID = T17.POSTN_ID
 AND T28.ROW_ID = T17.PROJ_ID
 AND T17.POSTN_ID = T8.ROW_ID
 AND T17.POSTN_ID = T15.PAR_ROW_ID(+)
 AND T15.PR_EMP_ID = T19.PAR_ROW_ID(+)
 AND T15.OU_ID = T10.PAR_ROW_ID(+)
 AND T28.PR_OU_ADDR_ID = T13.ROW_ID(+)
 AND T28.BU_ID = T21.BU_ID(+)
 AND T28.ROW_ID = T21.PROJ_ID(+)
 AND T21.BU_ID = T16.ROW_ID(+)
 AND T21.BU_ID = T3.PAR_ROW_ID(+)
 AND ((T28.TM_RPTG_PROJ_FLG = 'N') AND (T28.PAR_PROJ_ID IS NULL))
 AND (T28.PROJ_NUM LIKE '%' || :projectno || '%')
ORDER BY T28.PROJ_NUM
";

            try
            {

                var cmd = oracleConnection.CreateCommand();
                cmd.CommandText = query;

                var @param = cmd.CreateParameter();
                @param.ParameterName = "projectno";
                @param.Value = projectId;
                cmd.Parameters.Add(@param);

                var reader = cmd.ExecuteReader();

                if (reader.Read())
                {
                    var result = new OracleProjectBuild()
                    {
                        City = ReferenceEquals(reader["CITY"], DBNull.Value) ? null : reader["CITY"].ToString(),
                        Country = ReferenceEquals(reader["COUNTRY"], DBNull.Value) ? null : reader["COUNTRY"].ToString(),
                        ZipCode = ReferenceEquals(reader["ZIPCODE"], DBNull.Value) ? null : reader["ZIPCODE"].ToString(),
                        Addr = ReferenceEquals(reader["ADDR"], DBNull.Value) ? null : reader["ADDR"].ToString(),
                        RowId = ReferenceEquals(reader["ROW_ID"], DBNull.Value) ? null : reader["ROW_ID"].ToString()
                    };

                    reader.Close();
                    return result;
                }

                reader.Close();
                return null;
            }

            catch (Exception ex)
            {
                throw new Exception("Oracle query failed: " + ex.Message);
            }

        }


        private static string GetBuildingSegmentMapped(string contractJson)
        {

            if (string.IsNullOrWhiteSpace(contractJson))
            {
                return null;
            }

            try
            {
                var token = JToken.Parse(contractJson);

                if (token.Type == JTokenType.Object)
                {

                    string segment = token["buildingSegment"]?.ToString();

                    switch (segment?.Trim().ToUpper() ?? "")
                    {
                        case "NB":
                            {
                                return "New";
                            }
                        case "EB":
                            {
                                return "Existing";
                            }

                        default:
                            {
                                return null;
                            }
                    }

                }
            }

            catch (Exception ex)
            {
                // valgfri logging
                LogHelper.WriteLine($"⚠️ JSON parse error: {ex.Message}");
            }

            return null;

        }
        private static string GetSafeString(SqlDataReader reader, string columnName)
        {

            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            string value = reader.GetString(ordinal).Trim();

            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value;

        }
        private static double? GetTotalFromJson(string json)
        {

            if (string.IsNullOrWhiteSpace(json))
            {
                return default;
            }

            try
            {
                var token = JToken.Parse(json);

                if (token.Type == JTokenType.Object)
                {

                    var totalToken = token["total"];

                    if (totalToken is not null && totalToken.Type != JTokenType.Null)
                    {
                        double value;
                        if (double.TryParse(totalToken.ToString(), out value))
                        {
                            return value;
                        }
                    }

                }
            }

            catch (Exception ex)
            {
                // failsafe – ingen crash
                LogHelper.WriteLine($"⚠️ Failed to parse total JSON: {ex.Message}");
            }

            return 0d;

        }
        private static Avtale.DpProject GetDpProjectByProjectId(SqlConnection conn, string projectId, string companyId)
        {

            string sql = @"SELECT TOP (1) * FROM tbl_dp_projects /* tbl_dp_projects_costcenter */ 
         WHERE projectId = @projectId
         AND companyId = @companyId";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(projectId) ? global::System.DBNull.Value : projectId);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(companyId) ? global::System.DBNull.Value : companyId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    var project = new Avtale.DpProject()
                    {
                        ProjectId = GetSafeString(reader, "projectId"),
                        Name = GetSafeString(reader, "name"),
                        Type = GetSafeString(reader, "type"),
                        ParentProjectId = GetSafeString(reader, "parentProjectId"),
                        CostCentreId = GetSafeString(reader, "costCentreId"),
                        Category1Id = GetSafeString(reader, "category1Id"),
                        ProductType = GetSafeString(reader, "productType"),
                        CompanyId = GetSafeString(reader, "companyId"),
                        ProjectManagerEmployeeNr = GetSafeString(reader, "projectManagerEmployeeNr"),
                        SellerId = GetSafeString(reader, "sellerId"),
                        ProjectDurationCreatedAt = GetSafeString(reader, "projectDuration_createdAt"),
                        DateFrom = GetSafeString(reader, "dateFrom"),
                        DateTo = GetSafeString(reader, "dateTo"),
                        CompletedDate = GetSafeString(reader, "completedDate"),
                        CustomerInfoId = GetSafeString(reader, "customerInfoId"),
                        CustomerReference = GetSafeString(reader, "customerReference"),
                        Status = GetSafeString(reader, "status"),
                        BuildingId = GetSafeString(reader, "buildingId"),
                        Contract = GetSafeString(reader, "contract")
                    };

                    return project;

                }
            }

        }


        public static List<ProjectWithWorkOrders> GetProjectsWithWorkOrders(SqlConnection conn, string costCenterId, string specielleProsjekt)
        {
            string filter = string.IsNullOrWhiteSpace(specielleProsjekt) ? "" : $" AND p.projectId IN ({specielleProsjekt})";
            string costCenterFilter = string.IsNullOrWhiteSpace(costCenterId) ? "" : $" AND p.costCentreId = '{costCenterId}'";

            string sql = $@"SELECT
  p.projectId                  AS p_projectId,
  p.name                       AS p_name,
  p.type                       AS p_type,
  p.parentProjectId            AS p_parentProjectId,
  p.costCentreId               AS p_costCentreId,
  p.category1Id                AS p_category1Id,
  p.productType                AS p_productType,
  p.companyId                  AS p_companyId,
  p.projectManagerEmployeeNr   AS p_projectManagerEmployeeNr,
  p.sellerId                   AS p_sellerId,
  p.projectDuration_createdAt  AS p_projectDuration_createdAt,
  p.dateFrom                   AS p_dateFrom,
  p.dateTo                     AS p_dateTo,
  p.completedDate              AS p_completedDate,
  p.customerInfoId             AS p_customerInfoId,
  p.customerReference          AS p_customerReference,
  p.status                     AS p_status,
  p.buildingId                 AS p_buildingId,
  p.contract                   AS p_contract,
  p.id                         as p_dpid,
  ''                           as p_sfNr,

  w.id                         AS w_id,
  w.projectId                  AS w_projectId,
  w.workorderName              AS w_workorderName,
  w.workorderId                AS w_workorderId,
  w.status                     AS w_status,
  w.salesforceStatus           AS w_salesforceStatus,
  w.costCenter                 AS w_costCenter,
  w.companyId                  AS w_companyId,
  w.productType                AS w_productType,
  w.projectType                AS w_projectType,
  w.projectManagerId           AS w_projectManagerId,
  w.building                   AS w_building,
  w.category1                  AS w_category1,
  w.contactpoints              AS w_contactpoints,
  w.createdAtUtc               AS w_createdAtUtc,
  w.createdBy                  AS w_createdBy,
  w.customerInformation        AS w_customerInformation,
  w.dates                      AS w_dates,
  w.eTag                       AS w_eTag,
  w.sva                        AS w_sva,
  w.timesheetCompletionDate    AS w_timesheetCompletionDate,
  w.updatedAtUtc               AS w_updatedAtUtc,
  w.updatedBy                  AS w_updatedBy,
  w.row_hash                   AS w_row_hash,
  w.customerId                 AS w_customerId

FROM tbl_dp_projects /* tbl_dp_projects_costcenter */  p
LEFT JOIN tbl_dP_Workorders /* tbl_dP_Workorders_CostCenter */  w

  ON w.projectId = p.projectId

WHERE p.type = 'EN'
  AND p.status = 'N'
  {costCenterFilter}
  AND p.projectId NOT LIKE '5000%'
  {filter}
ORDER BY p.projectId;";

            var dict = new Dictionary<string, ProjectWithWorkOrders>();

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {

                        string pid = r["p_projectId"]?.ToString();
                        if (string.IsNullOrEmpty(pid))
                            continue;

                        if (!dict.ContainsKey(pid))
                        {
                            ProjectWithWorkOrders @init = new ProjectWithWorkOrders();
                            dict[pid] = (@init.ProjectId = pid, @init.Name = r["p_name"]?.ToString(), @init.Type = r["p_type"]?.ToString(), @init.ParentProjectId = r["p_parentProjectId"]?.ToString(), @init.CostCentreId = r["p_costCentreId"]?.ToString(), @init.Category1Id = r["p_category1Id"]?.ToString(), @init.ProductType = r["p_productType"]?.ToString(), @init.CompanyId = r["p_companyId"]?.ToString(), @init.ProjectManagerEmployeeNr = r["p_projectManagerEmployeeNr"]?.ToString(), @init.SellerId = r["p_sellerId"]?.ToString(), @init.ProjectDurationCreatedAt = r["p_projectDuration_createdAt"]?.ToString(), @init.DateFrom = r["p_dateFrom"]?.ToString(), @init.DateTo = r["p_dateTo"]?.ToString(), @init.CompletedDate = r["p_completedDate"]?.ToString(), @init.CustomerInfoId = r["p_customerInfoId"]?.ToString(), @init.CustomerReference = r["p_customerReference"]?.ToString(), @init.Status = r["p_status"]?.ToString(), @init.BuildingId = r["p_buildingId"]?.ToString(), @init.Contract = r["p_contract"]?.ToString(), @init.dpID = r["p_dpid"]?.ToString(), @init.sfNr = r["p_sfNr"]?.ToString(), @init.BuildingType = GetBuildingSegmentMapped(r["p_contract"]?.ToString()), @init).@init;
                        }

                        // Workorder kan være NULL pga LEFT JOIN
                        if (!ReferenceEquals(r["w_id"], DBNull.Value))
                        {
                            WorkOrderData @init1 = new WorkOrderData();
                            dict[pid].WorkOrders.Add((@init1.Id = r["w_id"]?.ToString(), @init1.ProjectId = r["w_projectId"]?.ToString(), @init1.WorkorderName = r["w_workorderName"]?.ToString(), @init1.WorkorderId = r["w_workorderId"]?.ToString(), @init1.Status = r["w_status"]?.ToString(), @init1.SalesforceStatus = r["w_salesforceStatus"]?.ToString(), @init1.CostCenter = r["w_costCenter"]?.ToString(), @init1.CompanyId = r["w_companyId"]?.ToString(), @init1.ProductType = r["w_productType"]?.ToString(), @init1.ProjectType = r["w_projectType"]?.ToString(), @init1.ProjectManagerId = r["w_projectManagerId"]?.ToString(), @init1.Building = r["w_building"]?.ToString(), @init1.Category1 = r["w_category1"]?.ToString(), @init1.Contactpoints = r["w_contactpoints"]?.ToString(), @init1.CreatedAtUtc = r["w_createdAtUtc"]?.ToString(), @init1.CreatedBy = r["w_createdBy"]?.ToString(), @init1.CustomerInformation = r["w_customerInformation"]?.ToString(), @init1.Dates = r["w_dates"]?.ToString(), @init1.ETag = r["w_eTag"]?.ToString(), @init1.Sva = r["w_sva"]?.ToString(), @init1.TimesheetCompletionDate = r["w_timesheetCompletionDate"]?.ToString(), @init1.UpdatedAtUtc = r["w_updatedAtUtc"]?.ToString(), @init1.UpdatedBy = r["w_updatedBy"]?.ToString(), @init1.RowHash = r["w_row_hash"]?.ToString(), @init1.CustomerId = r["w_customerId"]?.ToString(), @init1).@init1);
                        }

                    }
                }
            }

            return dict.Values.ToList();

        }

        public async static Task<JObject> PostProjectWithLineItem(string sfToken, string ocpKey, ProjectWithWorkOrders projHeader)
        {

            var client = new HttpClient();

            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);
            client.DefaultRequestHeaders.Add("Accept", "application/json");

            var compositeArray = new JArray();

            // ----------------------------
            // 1️⃣ WORKORDER HEADER
            // ----------------------------
            var headerBody = new JObject() { { "Subject", projHeader.Name }, { "Status", projHeader.BuildingType }, { "Description", projHeader.Name }, { "RecordTypeId", "012Sh0000040O6UIAU" }, { "AccountId", projHeader.CustomerInfoId }, { "StartDate", projHeader.DateFrom }, { "FixedPrice__c", projHeader.ProductType }, { "CostCenter__c", projHeader.CostCentreId }, { "CustomerReference__c", projHeader.CustomerReference }, { "Unit4MigratedID__c", projHeader.ProjectId }, { "InvoicingMethod__c", "Fixed Price" } };

            compositeArray.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrder" }, { "referenceId", "NewWorkOrder" }, { "body", headerBody } });

            // ----------------------------
            // 2️⃣ LINE ITEMS
            // ----------------------------
            int counter = 1;

            foreach (var item in projHeader.WorkOrders.OrderBy(x => x.WorkorderId))
            {

                if (Strings.InStr(item.WorkorderId, projHeader.ProjectId) > 0)
                {
                    var lineBody = new JObject() { { "WorkOrderId", "@{NewWorkOrder.id}" }, { "Subject", item.WorkorderName }, { "Description", "" }, { "CostCenter__c", item.CostCenter }, { "externalid__c", item.WorkorderId } };

                    compositeArray.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrderLineItem" }, { "referenceId", "LineItem" + counter }, { "body", lineBody } });

                    counter += 1;
                }
            }

            var payload = new JObject() { { "compositeRequest", compositeArray } };

            var content = new StringContent(payload.ToString(), Encoding.UTF8, "application/json");

            var response = await client.PostAsync("https://gk-api.azure-api.net/salesforce/v1/composite", content);

            string responseString = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(responseString);
            }

            return JObject.Parse(responseString);

        }
        public static string GetAccountIdByCustomerId(SqlConnection conn, string customerId)
        {

            if (string.IsNullOrWhiteSpace(customerId))
            {
                return null;
            }

            string sql = "SELECT TOP (1) Id FROM tbl_sf_accounts WHERE CustomerID__c = @customerId;";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@customerId", string.IsNullOrEmpty(customerId) ? global::System.DBNull.Value : customerId);

                var result = cmd.ExecuteScalar();

                if (result is not null && !ReferenceEquals(result, DBNull.Value))
                {
                    return result.ToString();
                }
            }

            return null;

        }
        public async static Task<SyncResult> SyncProjectsToSalesforce(SqlConnection conn, string costCenterId, string ocpKey, string apiurl, string bearerToken, string cc, string env, string specielleProsjekt)
        {

            var res = new SyncResult();

            var projects = GetProjectsWithWorkOrders(conn, costCenterId, specielleProsjekt);

            if (projects.Count == 0)
            {
                LogHelper.WriteLine($"Inga projekt finns før koststed: {costCenterId}");
            }

            res.Attempted = projects.Count;

            using (var http = new HttpClient())
            {

                foreach (var p in projects)
                {

                    try
                    {
                        string repoProject = LocalProjects.GetSfProjectId(conn, p.ProjectId);
                        if (string.IsNullOrEmpty(p.sfNr) & string.IsNullOrEmpty(repoProject) == false)
                        {
                            var ProNum = GetExistingProjectId(http, $"{apiurl}/salesforce/v1/", bearerToken, repoProject, ocpKey);
                            p.sfNr = ProNum[0].ToString();
                            p.SfProjectId = repoProject;
                            using (var tx = conn.BeginTransaction())
                            {
                                SaveSfProject(conn, tx, p);
                                tx.Commit();
                            }
                        }
                        if (string.IsNullOrEmpty(repoProject))
                        {
                            string AccountId = GetAccountIdByCustomerId(conn, p.CustomerInfoId);
                            var upn = GetUsers.GetDpUser(p.ProjectManagerEmployeeNr, conn);
                            string username = "";

                            if (upn is null)
                            {
                                LogHelper.WriteLine($"⚠️ Projekt {p.ParentProjectId}. Projektmanagern saknas: {p.ProjectManagerEmployeeNr}");
                            }

                            if (upn != null && !string.IsNullOrWhiteSpace(upn.UserPrincipalName))
                            {
                                int atIndex = upn.UserPrincipalName.IndexOf('@');
                                if (atIndex > 0)
                                {
                                    username = upn.UserPrincipalName.Substring(0, atIndex);
                                }
                                else
                                {
                                    username = upn.UserPrincipalName;
                                }
                            }
                            var OwnerIdData = MigrateAccount.Get_SFUser(username, conn);
                            string OwnerId;
                            if (OwnerIdData is null)
                            {
                                OwnerId = GetSfUserIdByAlias(username, bearerToken, apiurl, ocpKey, http);
                            }
                            else
                            {
                                OwnerId = OwnerIdData.Sf_UserId;
                            }
                            var payload = BuildCompositePayload(p, AccountId, OwnerId, cc, env);

                            var resp = await PostComposite(http, $"{apiurl}/salesforce/v1/composite", ocpKey, bearerToken, payload);

                            ApplyCompositeResponse(p, resp);

                            using (var tx = conn.BeginTransaction())
                            {
                                SaveSfProject(conn, tx, p);
                                foreach (var wo in p.WorkOrders)
                                    SaveSfWorkOrder(conn, tx, wo);
                                tx.Commit();
                            }

                            if (string.IsNullOrEmpty(p.ErrorMsg))
                            {
                                res.Succeeded += 1;
                            }
                            else
                            {
                                res.Failed += 1;
                                res.Errors.Add($"Project {p.ProjectId}: {p.ErrorMsg}");
                            }
                        }
                        // Verfi
                        if (!string.IsNullOrEmpty(repoProject))
                        {


                            // p.dpID 

                            var existing = GetExistingLineItems(http, $"{apiurl}/salesforce/v1/", bearerToken, repoProject, ocpKey, p.WorkOrders, conn);


                            var missing = GetMissingLineItems(p, existing);

                            if (missing.Count > 0)
                            {
                                CreateMissingLineItems(http, $"{apiurl}/salesforce/v1/", bearerToken, conn, p, repoProject, ocpKey, missing, cc);
                            }
                        }
                    }

                    catch (Exception ex)
                    {
                        res.Failed += 1;
                        res.Errors.Add($"Project {p.ProjectId}: {ex.Message}");

                        // log failure i SF-tabell også
                        p.ErrorMsg = ex.Message;
                        using (var tx = conn.BeginTransaction())
                        {
                            SaveSfProject(conn, tx, p);
                            foreach (var wo in p.WorkOrders)
                            {
                                wo.ErrorMsg = wo.ErrorMsg; // behold evt.
                                SaveSfWorkOrder(conn, tx, wo);
                            }
                            tx.Commit();
                        }
                    }

                }

            }

            return res;

        }

        public async static Task<SyncResult> SyncProjectsToSalesforce2(SqlConnection conn, OracleConnection oracleConnection, string costCenterId, string ccSalesForceId, string ocpKey, string apiurl, string sfToken, string env, string specielleProsjekt)
        {

            var res = new SyncResult();

            var projects = GetProjectsWithWorkOrders(conn, costCenterId, specielleProsjekt);

            if(projects.Count == 0)
            {
                LogHelper.WriteLine($"Inga projekt finns før koststed: {costCenterId}");
            }

            res.Attempted = projects.Count;

            int count = 0;
            using (var http = new HttpClient())
            {

                foreach (var p in projects)
                {
                    count++;
                    try
                    {
                        string repoProject = LocalProjects.GetSfProjectId(conn, p.ProjectId);
                        if (string.IsNullOrEmpty(p.sfNr) && !string.IsNullOrEmpty(repoProject))
                        {
                            var ProNum = GetExistingProjectId(http, $"{apiurl}/salesforce/v1/", sfToken, repoProject, ocpKey);
                            p.sfNr = ProNum[0].ToString();
                            p.SfProjectId = repoProject;
                            using (var tx = conn.BeginTransaction())
                            {
                                SaveSfProject(conn, tx, p);
                                tx.Commit();
                            }
                        }
                        if (string.IsNullOrEmpty(repoProject))
                        {
                            string AccountId = GetAccountIdByCustomerId(conn, p.CustomerInfoId);
                            var upn = GetUsers.GetDpUser(p.ProjectManagerEmployeeNr, conn);
                            string username = "";

                            if(upn is null)
                            {
                                LogHelper.WriteLine($"⚠️ Projekt {p.ParentProjectId}. Projektmanagern saknas: {p.ProjectManagerEmployeeNr}");
                            }

                            if (upn != null && !string.IsNullOrWhiteSpace(upn.UserPrincipalName))
                            {
                                int atIndex = upn.UserPrincipalName.IndexOf('@');
                                if (atIndex > 0)
                                {
                                    username = upn.UserPrincipalName.Substring(0, atIndex);
                                }
                                else
                                {
                                    username = upn.UserPrincipalName;
                                }
                            }
                            var OwnerIdData = MigrateAccount.Get_SFUser(username, conn);
                            string OwnerId;
                            if (OwnerIdData is null)
                            {
                                OwnerId = GetSfUserIdByAlias(username, sfToken, apiurl, ocpKey, http);
                            }
                            else
                            {
                                OwnerId = OwnerIdData.Sf_UserId;
                            }

                            //Behøver hæmta Bygg
                            string locationId = GetLocationIdForBygg(conn, oracleConnection, sfToken, ocpKey, apiurl, p);

                            string serviceTerritoryId = AppConfig.ServiceTerritoryId(costCenterId, env);
                            string implementationModel__c = "";

                            switch (p.ProductType ?? "")
                            {
                                case "101":
                                    {
                                        implementationModel__c = "Total Enterprise";
                                        break;
                                    }
                                case "103":
                                    {
                                        implementationModel__c = "Execution Enterprise";
                                        break;
                                    }
                                case "102":
                                case "104":
                                    {
                                        implementationModel__c = "Collaborative Enterprise";
                                        break;
                                    }
                            }

                            var payload = BuildCompositePayload2(p, AccountId, OwnerId, ccSalesForceId, env, implementationModel__c, serviceTerritoryId, locationId);

                            var resp = await PostComposite(http, $"{apiurl}/salesforce/v1/composite", ocpKey, sfToken, payload);

                            ApplyCompositeResponse2(p, resp);

                            using (var tx = conn.BeginTransaction())
                            {
                                SaveSfProject(conn, tx, p);
                                foreach (var wo in p.WorkOrders)
                                    SaveSfWorkOrder(conn, tx, wo);
                                tx.Commit();
                            }

                            if (string.IsNullOrEmpty(p.ErrorMsg))
                            {
                                res.Succeeded += 1;
                            }
                            else
                            {
                                res.Failed += 1;
                                res.Errors.Add($"Project {p.ProjectId}: {p.ErrorMsg}");
                            }
                        }
                        // Verfi
                        if (!string.IsNullOrEmpty(repoProject))
                        {
                            var existing = GetExistingLineItems(http, $"{apiurl}/salesforce/v1/", sfToken, repoProject, ocpKey, p.WorkOrders, conn);

                            var missing = GetMissingLineItems(p, existing);
                            if (missing.Count > 0)
                            {
                                CreateMissingLineItems(http, $"{apiurl}/salesforce/v1/", sfToken, conn, p, repoProject, ocpKey, missing, costCenterId);
                            }
                        }
                    }

                    catch (Exception ex)
                    {
                        res.Failed += 1;
                        res.Errors.Add($"Project {p.ProjectId}: {ex.Message}");

                        // log failure i SF-tabell også
                        p.ErrorMsg = ex.Message;
                        using (var tx = conn.BeginTransaction())
                        {
                            SaveSfProject(conn, tx, p);
                            foreach (var wo in p.WorkOrders)
                            {
                                wo.ErrorMsg = wo.ErrorMsg; // behold evt.
                                SaveSfWorkOrder(conn, tx, wo);
                            }
                            tx.Commit();
                        }
                    }

                }

            }

            return res;

        }
        public static string GetSfUserIdByAlias(string aliasValue, string sfToken, string apiUrl, string ocpKey, HttpClient http)
        {

            if (string.IsNullOrWhiteSpace(aliasValue))
            {
                return null;
            }

            try
            {
                string soql = $"SELECT Id FROM User WHERE Alias = '{aliasValue}' LIMIT 1";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                // Dim url = $"{apiUrl}/query?q={Uri.EscapeDataString(soql)}"

                string Token = MigrateAccount.GetSalesforceTokenProd();
                var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
                req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                var resp = http.SendAsync(req).GetAwaiter().GetResult();
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                var result = new List<string>();
                string externalId = null;
                foreach (var rec in obj["records"])
                    externalId = rec["Id"]?.ToString();

                return externalId;
            }


            // Using client As New HttpClient()



            catch (Exception ex)
            {
                LogHelper.WriteLine($"💥 GetSfUserIdByAlias error: {ex.Message}");
            }

            return null;

        }
        public static List<WorkOrderData> GetMissingLineItems(ProjectWithWorkOrders project, List<string> existingExternalIds)
        {

            var missing = new List<WorkOrderData>();

            int counter = 100;

            foreach (var wo in project.WorkOrders)
            {

                string externalId = wo.WorkorderId;
                // project.ProjectId & "-" & counter

                if (!existingExternalIds.Contains(externalId) & wo.Status == "N")
                {
                    missing.Add(wo);
                }

                counter += 1;
            }

            return missing;

        }

        public static List<string> GetExistingLineItems(HttpClient http, string baseUrl, string bearerToken, string workOrderId, string ocpkey, List<WorkOrderData> wo, SqlConnection Conn)
        {

            string soql = $"SELECT Id, Unit4MigratedID__c,externalid__c FROM WorkOrderLineItem WHERE WorkOrderId = '{workOrderId}' LIMIT 200";

            string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

            string Token = MigrateAccount.GetSalesforceTokenProd();
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var obj = JObject.Parse(json);

            var result = new List<string>();
            WorkOrderData updWo;
            foreach (var rec in obj["records"])
            {
                string externalId = rec["ExternalID__c"]?.ToString();
                string Id = rec["Id"]?.ToString();
                using (var tx = Conn.BeginTransaction())
                {
                    updWo = wo.FirstOrDefault(x => (x.WorkorderId ?? "") == (externalId ?? ""));
                    updWo.SfWorkOrderId = Id;
                    SaveSfWorkOrder(Conn, tx, updWo);
                    tx.Commit();
                }
                if (!string.IsNullOrEmpty(externalId))
                {
                    result.Add(externalId);
                }
            }

            return result;

        }
        public static List<string> GetExistingLineItemsID(HttpClient http, string baseUrl, string bearerToken, string workOrderId, string ocpkey)
        {

            string soql = $"SELECT Id, Unit4MigratedID__c,externalid__c FROM WorkOrderLineItem WHERE externalid__c = '{workOrderId}' LIMIT 200";

            string url = $"{baseUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            string Token = MigrateAccount.GetSalesforceTokenProd();
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var obj = JObject.Parse(json);

            var result = new List<string>();

            foreach (var rec in obj["records"])
            {
                string externalId = rec["Id"]?.ToString();
                if (!string.IsNullOrEmpty(externalId))
                {
                    result.Add(externalId);
                }
            }

            return result;

        }
        public static List<string> GetExistingProjectId(HttpClient http, string baseUrl, string bearerToken, string workOrderId, string ocpkey)
        {

            string soql = $"SELECT WorkOrderNumber, Unit4MigratedID__c FROM WorkOrder WHERE Id = '{workOrderId}' LIMIT 200";

            string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

            string Token = MigrateAccount.GetSalesforceTokenProd();
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var obj = JObject.Parse(json);

            var result = new List<string>();

            foreach (var rec in obj["records"])
            {
                string externalId = rec["WorkOrderNumber"]?.ToString();
                if (!string.IsNullOrEmpty(externalId))
                {
                    result.Add(externalId);
                }
            }

            return result;

        }
        public static object CreateMissingLineItems(HttpClient http, string baseUrl, string bearerToken, SqlConnection conn, ProjectWithWorkOrders project, string workOrderSfId, string ocpkey, List<WorkOrderData> missingItems, string costcenterid)
        {

            int counter = 100;
            string Token = MigrateAccount.GetSalesforceTokenProd();
            using (var tx = conn.BeginTransaction())
            {

                try
                {

                    foreach (var wo in missingItems.OrderBy(x => x.WorkorderId))
                    {

                        // If InStr(project.ProjectId, wo.WorkorderId) > 0 Then
                        string externalId = wo.WorkorderId;

                        var body = new JObject() { { "WorkOrderId", workOrderSfId }, { "Subject", wo.WorkorderName }, { "Description", "" }, { "CostCenter__c", costcenterid }, { "externalid__c", externalId } };

                        var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/sobjects/WorkOrderLineItem");

                        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
                        req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

                        req.Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");

                        var resp = http.SendAsync(req).GetAwaiter().GetResult();
                        string responseBody = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        if (resp.IsSuccessStatusCode)
                        {

                            var obj = JObject.Parse(responseBody);

                            wo.SfWorkOrderId = obj["id"]?.ToString();
                            wo.ErrorMsg = null;
                            wo.ProjectId = project.ProjectId;
                        }

                        else
                        {
                            wo.ErrorMsg = responseBody;
                        }

                        // 💾 Lagre uansett (med evt. feil)
                        SaveSfWorkOrder(conn, tx, wo);

                        counter += 100;
                        // Else
                        // wo.'ErrorMsg = "ProjectNumber is not found i WorkorderNumber"
                        // wo.ProjectId = project.ProjectId
                        // SaveSfWorkOrder(conn, tx, wo)
                        // End If
                    }

                    tx.Commit();
                }

                catch (Exception ex)
                {
                    tx.Rollback();
                    throw;
                }

            }
            return null;
        }


        public async static Task<JObject> PostComposite(HttpClient http, string compositeEndpoint, string ocpKey, string bearerToken, JObject payload)
        {
            string Token = MigrateAccount.GetSalesforceTokenProd();
            var req = new HttpRequestMessage(HttpMethod.Post, compositeEndpoint);
            req.Headers.Add("Ocp-apim-subscription-key", ocpKey);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
            req.Content = new StringContent(payload.ToString(), Encoding.UTF8, "application/json");

            var resp = await http.SendAsync(req);
            string body = await resp.Content.ReadAsStringAsync();

            if (!resp.IsSuccessStatusCode)
            {
                throw new Exception(body);
            }

            return JObject.Parse(body);

        }

        public static void UpdateProjects(SqlConnection conn, OAuthConfig CustKeys, string ocpkey, string apiurl, string dep, string env, string specielleProsjekt)
        {
            string SfToken = dpUtil.RequestToken("https://login.microsoftonline.com/2ee9dc6c-c8c5-4dc5-becd-502e17631358/oauth2/v2.0/token", CustKeys.ClientId, CustKeys.ClientSecret, CustKeys.Scope, CustKeys.OcpSubscriptionKey);
            var cc = CostCenters.GetCostCenterByCostCenterID(conn, dep);
            var result = SyncProjectsToSalesforce(conn, dep, ocpkey, apiurl, SfToken, cc.Id, env, specielleProsjekt).GetAwaiter().GetResult();
            LogHelper.WriteLine($"Attempted={result.Attempted}, OK={result.Succeeded}, Failed={result.Failed}");
            foreach (var e in result.Errors)
                LogHelper.WriteLine(e);
        }
        public static void UpdateProjects2(SqlConnection conn, OracleConnection oracleConnection, OAuthConfig CustKeys, string ocpkey, string apiurl, string sfToken, string dep, string env, string specielleProsjekt)
        {
            var cc = CostCenters.GetCostCenterByCostCenterID(conn, dep);
            var result = SyncProjectsToSalesforce2(conn, oracleConnection, dep, cc.Id, ocpkey, apiurl, sfToken, env, specielleProsjekt).GetAwaiter().GetResult();
            LogHelper.WriteLine($"Attempted={result.Attempted}, OK={result.Succeeded}, Failed={result.Failed}");
            foreach (var e in result.Errors)
                LogHelper.WriteLine(e);
        }
        public static void SaveSfProject(SqlConnection conn, SqlTransaction tx, ProjectWithWorkOrders p)
        {

            // Skip hvis projectId mangler (kan ikke inserte uten PRIMARY KEY)
            if (string.IsNullOrEmpty(p.ProjectId))
                return;

            string sql = @"MERGE tbl_sf_projects AS tgt
USING (SELECT
 @projectId AS projectId, @sf_projectId AS sf_projectId, @name AS name, @type AS type, @parentProjectId AS parentProjectId, @costCentreId AS costCentreId, @category1Id AS category1Id, @productType AS productType, @companyId AS companyId,
 @projectManagerEmployeeNr AS projectManagerEmployeeNr, @sellerId AS sellerId, @projectDuration_createdAt AS projectDuration_createdAt, @dateFrom AS dateFrom, @dateTo AS dateTo, @completedDate AS completedDate,
 @customerInfoId AS customerInfoId, @customerReference AS customerReference, @status AS status, @buildingId AS buildingId, @errorMsg AS errorMsg, @updatedAtUtc AS updatedAtUtc, @dpid AS dpId, @sfnr AS sfNr
) AS src
ON tgt.projectId = src.projectId
WHEN MATCHED THEN UPDATE SET
 tgt.sf_projectId = src.sf_projectId, tgt.name = src.name, tgt.type = src.type, tgt.parentProjectId = src.parentProjectId, tgt.costCentreId = src.costCentreId, tgt.category1Id = src.category1Id, tgt.productType = src.productType, tgt.companyId = src.companyId,
 tgt.projectManagerEmployeeNr = src.projectManagerEmployeeNr, tgt.sellerId = src.sellerId, tgt.projectDuration_createdAt = src.projectDuration_createdAt, tgt.dateFrom = src.dateFrom, tgt.dateTo = src.dateTo, tgt.completedDate = src.completedDate,
 tgt.customerInfoId = src.customerInfoId, tgt.customerReference = src.customerReference, tgt.status = src.status, tgt.buildingId = src.buildingId, tgt.errorMsg = src.errorMsg, tgt.updatedAtUtc = src.updatedAtUtc, tgt.dpId = src.dpId, tgt.sfNr = src.sfNr
WHEN NOT MATCHED THEN INSERT (
 projectId, sf_projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId,
 projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate,
 customerInfoId, customerReference, status, buildingId, errorMsg, updatedAtUtc,dpId,sfNr
) VALUES (
 src.projectId, src.sf_projectId, src.name, src.type, src.parentProjectId, src.costCentreId, src.category1Id, src.productType, src.companyId,
 src.projectManagerEmployeeNr, src.sellerId, src.projectDuration_createdAt, src.dateFrom, src.dateTo, src.completedDate,
 src.customerInfoId, src.customerReference, src.status, src.buildingId, src.errorMsg, src.updatedAtUtc,src.dpId,src.sfNr
);";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(p.ProjectId) ? global::System.DBNull.Value : p.ProjectId);
                cmd.Parameters.AddWithValue("@sf_projectId", p.SfProjectId ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(p.Name) ? global::System.DBNull.Value : p.Name);
                cmd.Parameters.AddWithValue("@type", string.IsNullOrEmpty(p.Type) ? global::System.DBNull.Value : p.Type);
                cmd.Parameters.AddWithValue("@parentProjectId", string.IsNullOrEmpty(p.ParentProjectId) ? global::System.DBNull.Value : p.ParentProjectId);
                cmd.Parameters.AddWithValue("@costCentreId", string.IsNullOrEmpty(p.CostCentreId) ? global::System.DBNull.Value : p.CostCentreId);
                cmd.Parameters.AddWithValue("@category1Id", string.IsNullOrEmpty(p.Category1Id) ? global::System.DBNull.Value : p.Category1Id);
                cmd.Parameters.AddWithValue("@productType", string.IsNullOrEmpty(p.ProductType) ? global::System.DBNull.Value : p.ProductType);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(p.CompanyId) ? global::System.DBNull.Value : p.CompanyId);
                cmd.Parameters.AddWithValue("@projectManagerEmployeeNr", string.IsNullOrEmpty(p.ProjectManagerEmployeeNr) ? global::System.DBNull.Value : p.ProjectManagerEmployeeNr);
                cmd.Parameters.AddWithValue("@sellerId", string.IsNullOrEmpty(p.SellerId) ? global::System.DBNull.Value : p.SellerId);
                cmd.Parameters.AddWithValue("@projectDuration_createdAt", string.IsNullOrEmpty(p.ProjectDurationCreatedAt) ? global::System.DBNull.Value : p.ProjectDurationCreatedAt);
                cmd.Parameters.AddWithValue("@dateFrom", string.IsNullOrEmpty(p.DateFrom) ? global::System.DBNull.Value : p.DateFrom);
                cmd.Parameters.AddWithValue("@dateTo", string.IsNullOrEmpty(p.DateTo) ? global::System.DBNull.Value : p.DateTo);
                cmd.Parameters.AddWithValue("@completedDate", string.IsNullOrEmpty(p.CompletedDate) ? global::System.DBNull.Value : p.CompletedDate);
                cmd.Parameters.AddWithValue("@customerInfoId", string.IsNullOrEmpty(p.CustomerInfoId) ? global::System.DBNull.Value : p.CustomerInfoId);
                cmd.Parameters.AddWithValue("@customerReference", string.IsNullOrEmpty(p.CustomerReference) ? global::System.DBNull.Value : p.CustomerReference);
                cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(p.Status) ? global::System.DBNull.Value : p.Status);
                cmd.Parameters.AddWithValue("@buildingId", string.IsNullOrEmpty(p.BuildingId) ? global::System.DBNull.Value : p.BuildingId);
                cmd.Parameters.AddWithValue("@dpid", string.IsNullOrEmpty(p.dpID) ? global::System.DBNull.Value : p.dpID);
                cmd.Parameters.AddWithValue("@sfnr", string.IsNullOrEmpty(p.sfNr) ? global::System.DBNull.Value : p.sfNr);
                cmd.Parameters.AddWithValue("@errorMsg", p.ErrorMsg ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@updatedAtUtc", DateTime.UtcNow.ToString("o"));
                cmd.ExecuteNonQuery();
            }

        }


        public static void SaveSfWorkOrder(SqlConnection conn, SqlTransaction tx, WorkOrderData wo)
        {

            string sql = @"MERGE tbl_sf_workorders AS tgt
USING (SELECT
 @id AS id, @projectId AS projectId, @sf_workorderid AS sf_workorderid, @building AS building, @category1 AS category1, @companyId AS companyId, @contactpoints AS contactpoints, @costCenter AS costCenter,
 @createdAtUtc AS createdAtUtc, @createdBy AS createdBy, @customerInformation AS customerInformation, @dates AS dates, @eTag AS eTag, @productType AS productType, @projectManagerId AS projectManagerId,
 @projectType AS projectType, @salesforceStatus AS salesforceStatus, @status AS status, @sva AS sva, @timesheetCompletionDate AS timesheetCompletionDate, @updatedAtUtc AS updatedAtUtc, @updatedBy AS updatedBy,
 @workorderId AS workorderId, @workorderName AS workorderName, @row_hash AS row_hash, @customerId AS customerId, @errorMsg AS errorMsg, @updatedAtUtc2 AS updatedAtUtc2
) AS src
ON tgt.id = src.id
WHEN MATCHED THEN UPDATE SET
 tgt.projectId = src.projectId, tgt.sf_workorderid = src.sf_workorderid, tgt.building = src.building, tgt.category1 = src.category1, tgt.companyId = src.companyId, tgt.contactpoints = src.contactpoints, tgt.costCenter = src.costCenter,
 tgt.createdAtUtc = src.createdAtUtc, tgt.createdBy = src.createdBy, tgt.customerInformation = src.customerInformation, tgt.dates = src.dates, tgt.eTag = src.eTag, tgt.productType = src.productType, tgt.projectManagerId = src.projectManagerId,
 tgt.projectType = src.projectType, tgt.salesforceStatus = src.salesforceStatus, tgt.status = src.status, tgt.sva = src.sva, tgt.timesheetCompletionDate = src.timesheetCompletionDate, tgt.updatedAtUtc = src.updatedAtUtc, tgt.updatedBy = src.updatedBy,
 tgt.workorderId = src.workorderId, tgt.workorderName = src.workorderName, tgt.row_hash = src.row_hash, tgt.customerId = src.customerId, tgt.errorMsg = src.errorMsg, tgt.updatedAtUtc2 = src.updatedAtUtc2
WHEN NOT MATCHED THEN INSERT (
 id, projectId, sf_workorderid, building, category1, companyId, contactpoints, costCenter,
 createdAtUtc, createdBy, customerInformation, dates, eTag, productType, projectManagerId,
 projectType, salesforceStatus, status, sva, timesheetCompletionDate, updatedAtUtc, updatedBy,
 workorderId, workorderName, row_hash, customerId, errorMsg, updatedAtUtc2
) VALUES (
 src.id, src.projectId, src.sf_workorderid, src.building, src.category1, src.companyId, src.contactpoints, src.costCenter,
 src.createdAtUtc, src.createdBy, src.customerInformation, src.dates, src.eTag, src.productType, src.projectManagerId,
 src.projectType, src.salesforceStatus, src.status, src.sva, src.timesheetCompletionDate, src.updatedAtUtc, src.updatedBy,
 src.workorderId, src.workorderName, src.row_hash, src.customerId, src.errorMsg, src.updatedAtUtc2
);";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(wo.Id) ? global::System.DBNull.Value : wo.Id);
                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(wo.ProjectId) ? global::System.DBNull.Value : wo.ProjectId);
                cmd.Parameters.AddWithValue("@sf_workorderid", wo.SfWorkOrderId ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@building", string.IsNullOrEmpty(wo.Building) ? global::System.DBNull.Value : wo.Building);
                cmd.Parameters.AddWithValue("@category1", string.IsNullOrEmpty(wo.Category1) ? global::System.DBNull.Value : wo.Category1);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(wo.CompanyId) ? global::System.DBNull.Value : wo.CompanyId);
                cmd.Parameters.AddWithValue("@contactpoints", string.IsNullOrEmpty(wo.Contactpoints) ? global::System.DBNull.Value : wo.Contactpoints);
                cmd.Parameters.AddWithValue("@costCenter", string.IsNullOrEmpty(wo.CostCenter) ? global::System.DBNull.Value : wo.CostCenter);
                cmd.Parameters.AddWithValue("@createdAtUtc", string.IsNullOrEmpty(wo.CreatedAtUtc) ? global::System.DBNull.Value : wo.CreatedAtUtc);
                cmd.Parameters.AddWithValue("@createdBy", string.IsNullOrEmpty(wo.CreatedBy) ? global::System.DBNull.Value : wo.CreatedBy);
                cmd.Parameters.AddWithValue("@customerInformation", string.IsNullOrEmpty(wo.CustomerInformation) ? global::System.DBNull.Value : wo.CustomerInformation);
                cmd.Parameters.AddWithValue("@dates", string.IsNullOrEmpty(wo.Dates) ? global::System.DBNull.Value : wo.Dates);
                cmd.Parameters.AddWithValue("@eTag", string.IsNullOrEmpty(wo.ETag) ? global::System.DBNull.Value : wo.ETag);
                cmd.Parameters.AddWithValue("@productType", string.IsNullOrEmpty(wo.ProductType) ? global::System.DBNull.Value : wo.ProductType);
                cmd.Parameters.AddWithValue("@projectManagerId", string.IsNullOrEmpty(wo.ProjectManagerId) ? global::System.DBNull.Value : wo.ProjectManagerId);
                cmd.Parameters.AddWithValue("@projectType", string.IsNullOrEmpty(wo.ProjectType) ? global::System.DBNull.Value : wo.ProjectType);
                cmd.Parameters.AddWithValue("@salesforceStatus", string.IsNullOrEmpty(wo.SalesforceStatus) ? global::System.DBNull.Value : wo.SalesforceStatus);
                cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(wo.Status) ? global::System.DBNull.Value : wo.Status);
                cmd.Parameters.AddWithValue("@sva", string.IsNullOrEmpty(wo.Sva) ? global::System.DBNull.Value : wo.Sva);
                cmd.Parameters.AddWithValue("@timesheetCompletionDate", string.IsNullOrEmpty(wo.TimesheetCompletionDate) ? global::System.DBNull.Value : wo.TimesheetCompletionDate);
                cmd.Parameters.AddWithValue("@updatedAtUtc", string.IsNullOrEmpty(wo.UpdatedAtUtc) ? global::System.DBNull.Value : wo.UpdatedAtUtc);
                cmd.Parameters.AddWithValue("@updatedBy", string.IsNullOrEmpty(wo.UpdatedBy) ? global::System.DBNull.Value : wo.UpdatedBy);
                cmd.Parameters.AddWithValue("@workorderId", string.IsNullOrEmpty(wo.WorkorderId) ? global::System.DBNull.Value : wo.WorkorderId);
                cmd.Parameters.AddWithValue("@workorderName", string.IsNullOrEmpty(wo.WorkorderName) ? global::System.DBNull.Value : wo.WorkorderName);
                cmd.Parameters.AddWithValue("@row_hash", string.IsNullOrEmpty(wo.RowHash) ? global::System.DBNull.Value : wo.RowHash);
                cmd.Parameters.AddWithValue("@customerId", string.IsNullOrEmpty(wo.CustomerId) ? global::System.DBNull.Value : wo.CustomerId);
                cmd.Parameters.AddWithValue("@errorMsg", wo.ErrorMsg ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@updatedAtUtc2", DateTime.UtcNow.ToString("o"));
                cmd.ExecuteNonQuery();
            }

        }

        public static void ApplyCompositeResponse(ProjectWithWorkOrders project, JObject resp)
        {

            project.ErrorMsg = null;
            project.SfProjectId = null;

            // reset per workorder
            foreach (var wo in project.WorkOrders)
            {
                wo.ErrorMsg = null;
                wo.SfWorkOrderId = null;
            }

            JArray arr = resp["compositeResponse"] as JArray;
            if (arr is null)
            {
                project.ErrorMsg = "Missing compositeResponse";
                return;
            }

            foreach (JObject item in arr)
            {

                string refId = item["referenceId"]?.ToString();
                var httpCode = item["httpStatusCode"]?.ToObject<int>();

                if (refId == "NewWorkOrder")
                {
                    if ((httpCode.HasValue ? httpCode.Value == 201 : (bool?)null).GetValueOrDefault() || (httpCode.HasValue ? httpCode.Value == 200 : (bool?)null).GetValueOrDefault())
                    {
                        project.SfProjectId = item["body"]?["id"]?.ToString();
                    }
                    else
                    {
                        project.ErrorMsg = item["body"]?.ToString(Formatting.None);
                    }
                }
                else if (refId is not null && refId.StartsWith("LineItem"))
                {

                    int idx;
                    if (int.TryParse(refId.Replace("LineItem", ""), out idx))
                    {
                        idx -= 1;
                        if (idx >= 0 && idx < project.WorkOrders.Count)
                        {
                            if ((httpCode.HasValue ? httpCode.Value == 201 : (bool?)null).GetValueOrDefault() || (httpCode.HasValue ? httpCode.Value == 200 : (bool?)null).GetValueOrDefault())
                            {
                                project.WorkOrders[idx].SfWorkOrderId = item["body"]?["id"]?.ToString();
                            }
                            else
                            {
                                project.WorkOrders[idx].ErrorMsg = item["body"]?.ToString(Formatting.None);
                            }
                        }
                    }

                }

            }

        }
        public static void ApplyCompositeResponse2(ProjectWithWorkOrders project, JObject resp)
        {

            project.ErrorMsg = null;
            project.SfProjectId = null;

            // reset per workorder
            foreach (var wo in project.WorkOrders)
            {
                wo.ErrorMsg = null;
                wo.SfWorkOrderId = null;
            }

            JArray arr = resp["compositeResponse"] as JArray;
            if (arr is null)
            {
                project.ErrorMsg = "Missing compositeResponse";
                return;
            }

            foreach (JObject item in arr)
            {

                string refId = item["referenceId"]?.ToString();
                var httpCode = item["httpStatusCode"]?.ToObject<int>();

                if (refId == "NewWorkOrder")
                {
                    if ((httpCode.HasValue ? httpCode.Value == 201 : (bool?)null).GetValueOrDefault() || (httpCode.HasValue ? httpCode.Value == 200 : (bool?)null).GetValueOrDefault())
                    {
                        project.SfProjectId = item["body"]?["id"]?.ToString();
                    }
                    else
                    {
                        project.ErrorMsg = item["body"]?.ToString(Formatting.None);
                    }
                }
                else if (refId is not null && refId.StartsWith("WO"))
                {

                    string workorderId = refId.Replace("WO", "").Replace("_", "-");
                    //if (int.TryParse(refId.Replace("wo-", ""), out idx))
                    //{
                    var wo = project.WorkOrders.FirstOrDefault(w => w.WorkorderId == workorderId);
                    if(wo != null)
                    {
                        if ((httpCode.HasValue ? httpCode.Value == 201 : (bool?)null).GetValueOrDefault() || (httpCode.HasValue ? httpCode.Value == 200 : (bool?)null).GetValueOrDefault())
                        {
                            wo.SfWorkOrderId = item["body"]?["id"]?.ToString();
                        }
                        else
                        {
                            wo.ErrorMsg = item["body"]?.ToString(Formatting.None);
                        }
                    }
                }
            }
        }

        private static string ToSalesforceDateTime(string input)
        {

            if (string.IsNullOrEmpty(input))
            {
                return null;
            }

            DateTime dt;
            if (DateTime.TryParse(input, out dt))
            {
                return dt.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
            }

            return null;

        }
        public class ContractInfo
        {

            public decimal? Total { get; set; }
            public string Standard { get; set; }
            public string PriceIndex { get; set; }
            public string BuildingSegment { get; set; }

        }
        public static ContractInfo ExtractContractInfo(string jsonText)
        {

            if (string.IsNullOrWhiteSpace(jsonText))
            {
                return null;
            }

            try
            {
                var obj = JObject.Parse(jsonText);

                ContractInfo @init = new ContractInfo();
                var result = (@init.Total = obj["total"] is not null ? (obj["total"]?.ToObject<decimal?>()) : default, @init.Standard = obj["standard"]?.ToString(), @init.PriceIndex = obj["priceIndex"]?.ToString(), @init.BuildingSegment = obj["buildingSegment"]?.ToString(), @init).@init;

                return result;
            }
            catch
            {
                // Hvis JSON er ugyldig
                return null;
            }

        }
        public static JObject BuildCompositePayload(ProjectWithWorkOrders project, string accountid, string Ownerid, string costCenter__C, string env)
        {

            var composite = new JArray();
            string jsonText = project.Contract;

            var contract = ExtractContractInfo(jsonText);
            string OwnerNewID = "";
            if (env == "TEST")
            {
                // OwnerNewID = "005UB00000Gz6VhYAJ"
                OwnerNewID = Ownerid;
            }
            else
            {
                OwnerNewID = Ownerid;
            }
            string Standard = "";
            if (Strings.LCase(contract.Standard) == "std" || Strings.LCase(contract.Standard) == "nu06")
            {
                Standard = null;
            }
            else
            {
                Standard = contract.Standard;
            }
            // Header: WorkOrder
            // {"CostCenterId__c", project.CostCentreId}, ' evt. map fra costcenter
            var headerBody = new JObject() { 
                { "Subject", project.Name }
                , { "Status", "New" }
                , { "Description", project.Name }
                , { "RecordTypeId", "012Sh0000040O6UIAU" }
                , { "AccountId", accountid }
                , { "StartDate", ToSalesforceDateTime(project.DateFrom) }
                , { "CostCenter__c", costCenter__C }
                , { "BuildingType__c", project.BuildingType }
                , { "CustomerReference__c", project.CustomerReference }
                , { "DeliveryTerms__c", Standard }
                , { "Unit4MigratedID__c", project.ProjectId }
                , { "Ownerid", OwnerNewID }
                , { "InvoicingMethod__c", "Fixed Price" }
                , { "FixedPrice__c", contract.Total } };

            composite.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrder" }, { "referenceId", "NewWorkOrder" }, { "body", headerBody } });

            // Line items: WorkOrderLineItem
            int i = 100;
            foreach (var wo in project.WorkOrders.OrderBy(x => x.WorkorderId))
            {
                if (Strings.InStr(wo.WorkorderId, project.ProjectId) > 0 & wo.Status == "N")
                {
                    var lineBody = new JObject() { { "WorkOrderId", "@{NewWorkOrder.id}" }, { "Subject", wo.WorkorderName }, { "Description", "" }, { "CostCenter__c", costCenter__C }, { "externalid__c", wo.WorkorderId } };

                    composite.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrderLineItem" }, { "referenceId", "LineItem" + i }, { "body", lineBody } });

                    i += 1;
                }
            }

            return new JObject() { { "compositeRequest", composite } };

        }

        public static JObject BuildCompositePayload2(ProjectWithWorkOrders project, string accountid, string Ownerid, string costCenterId, string env, string implementationModel__c, string serviceTerritoryId, string locationId)
        {

            var composite = new JArray();
            string jsonText = project.Contract;
            var contract = ExtractContractInfo(jsonText);

            string Standard = "";
            if (Strings.LCase(contract.Standard) == "std" || Strings.LCase(contract.Standard) == "nu06")
            {
                Standard = null;
            }
            else
            {
                Standard = contract.Standard;
            }
            // Header: WorkOrder
            // {"CostCenterId__c", project.CostCentreId}, ' evt. map fra costcenter
            var headerBody = new JObject() {
                { "Subject", project.Name }
                , { "Status", "New" }
                , { "Description", project.Name }
                , { "RecordTypeId", "012Sh0000040O6UIAU" }
                , { "AccountId", accountid }
                //, { "ProductType", project.ProductType }
                , { "ServiceTerritoryId", serviceTerritoryId }
                , { "LocationId", locationId }
                , { "StartDate", ToSalesforceDateTime(project.DateFrom) }
                , { "CostCenter__c", costCenterId }
                , { "BuildingType__c", project.BuildingType }
                , { "CustomerReference__c", project.CustomerReference }
                , { "DeliveryTerms__c", Standard }
                , { "Unit4MigratedID__c", project.ProjectId }
                , { "Ownerid", Ownerid }
                , { "ImplementationModel__c", implementationModel__c }
                , { "InvoicingMethod__c", "Fixed Price" }
                , { "FixedPrice__c", contract.Total } };
            //, { "TotalFixedPrice__c", contract.Total } };

            composite.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrder" }, { "referenceId", "NewWorkOrder" }, { "body", headerBody } });

            foreach (var wo in project.WorkOrders.OrderBy(x => x.WorkorderId))
            {
                string[] woSplit = wo.WorkorderId?.Split('-');
                if (woSplit?[0] == project.ProjectId && wo.Status == "N")
                {
                    var dates = ParseDateRange(wo.Dates);

                    var body = new JObject() { 
                        { "WorkOrderId", "@{NewWorkOrder.id}" }
                        , { "Subject", wo.WorkorderName }
                        , { "Description", "" }
                        , { "CostCenterId__c", costCenterId }
                        , { "Building__c", locationId } 
                        , { "ServiceTerritoryId", serviceTerritoryId } 
                        , { "StartDate", dates.DateFrom } 
                        , { "EndDate", dates.DateTo } 
                        , { "FixedPrice__c", woSplit?[1] == "100" ? contract.Total : 0 } 
                        , { "Unit4MigratedID__c", wo.WorkorderId } 
                        , { "externalid__c", wo.WorkorderId } 
                    };

                    composite.Add(new JObject() { { "method", "POST" }, { "url", "/services/data/v62.0/sobjects/WorkOrderLineItem" }, { "referenceId", $"WO{wo.WorkorderId.Replace("-", "_")}" }, { "body", body } });
                }
            }

            return new JObject() { { "compositeRequest", composite } };
        }
    }
}
