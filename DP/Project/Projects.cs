using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{


    static class Projects
    {
        public class ProjectRecord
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
            public DateTime? ProjectDurationCreatedAt { get; set; }
            public DateTime? DateFrom { get; set; }
            public DateTime? DateTo { get; set; }
            public DateTime? CompletedDate { get; set; }
            public string CustomerInfoId { get; set; }
            public string CustomerReference { get; set; }
            public string Status { get; set; }
            public string BuildingId { get; set; }
            public string Contract { get; set; }
            public string Id { get; set; }

        }


        public async static Task<int> GetDpProjectsToLocalAsync(SqlConnection conn, string token, string baseUrl, string projectId = null)
        {

            var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", "6a375ff4e6fa4a6483275c44bfbdf04b");
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            // Dim uri = $"{baseUrl.TrimEnd("/")}/projectdataplatform/v1/Projects"
            // If Not String.IsNullOrEmpty(projectId) Then
            // uri &= $"?ProjectId={projectId}"
            // End If

            // Dim response = Await client.GetAsync(uri)
            // response.EnsureSuccessStatusCode()

            // Dim json = Await response.Content.ReadAsStringAsync()
            // Dim data = JArray.Parse(json)

            // Dim saved As Integer = 0
            // Using tx = conn.BeginTransaction()
            // For Each p In data
            // Dim rec As New ProjectRecord With {
            // .ProjectId = p("projectId")?.ToString(),
            // .Name = p("name")?.ToString(),
            // .CompanyId = p("companyId")?.ToString(),
            // .Status = p("status")?.ToString()
            // }

            // SaveDpProject(conn, rec, tx)
            // saved += 1
            // Next
            // tx.Commit()
            // End Using
            string baseUri = $"{baseUrl.TrimEnd('/')}/projectdataplatform/v1/Projects";
            string uri = baseUri;

            if (!string.IsNullOrEmpty(projectId))
            {
                uri += $"?ProjectId={projectId}";
            }

            string[] cols = new[] { "projectId", "name", "type", "parentProjectId", "costCentreId", "category1Id", "productType", "companyId", "projectManagerEmployeeNr", "sellerId", "projectDuration_createdAt", "dateFrom", "dateTo", "completedDate", "customerInfoId", "customerReference", "status", "buildingId", "contract", "id", "externalSystems", "relatedValues", "building" };
            //string[] cols = new[] { "projectId", "name", "type", "parentProjectId", "costCentreId", "category1Id", "productType", "companyId", "projectManagerEmployeeNr", "sellerId", "projectDuration_createdAt", "dateFrom", "dateTo", "completedDate", "customerInfoId", "customerReference", "status", "buildingId", "contract", "id" };
            var dt = new DataTable("dp_projects_staging");
            foreach (var col in cols)
                dt.Columns.Add(col, typeof(string));
            object fmtDate(DateTime? d) => d.HasValue ? d.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value;

            long msFetch = 0L;
            var sw = Stopwatch.StartNew();
            int page = 0;

            LogHelper.WriteLine("GetDpProjectsToLocalAsync: Starter henting av alle prosjekter...");

            var response = await client.GetAsync(uri);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();

            var data = JArray.Parse(json);
            msFetch += sw.ElapsedMilliseconds;
            sw.Restart();

            do
            {
                page += 1;

                foreach (JObject p in data)
                {
                    var row = dt.NewRow();
                    row["projectId"] = (p["projectId"]?.ToString()) ?? (object)DBNull.Value;
                    row["name"] = (p["name"]?.ToString()) ?? (object)DBNull.Value;
                    row["type"] = (p["type"]?.ToString()) ?? (object)DBNull.Value;
                    row["parentProjectId"] = (p["parentProjectId"]?.ToString()) ?? (object)DBNull.Value;
                    row["costCentreId"] = (p["costCentreId"]?.ToString()) ?? (object)DBNull.Value;
                    row["category1Id"] = (p["category1Id"]?.ToString()) ?? (object)DBNull.Value;
                    row["productType"] = (p["productType"]?.ToString()) ?? (object)DBNull.Value;
                    row["companyId"] = (p["companyId"]?.ToString()) ?? (object)DBNull.Value;
                    row["projectManagerEmployeeNr"] = (p["projectManagerEmployeeNr"]?.ToString()) ?? (object)DBNull.Value;
                    row["sellerId"] = (p["sellerId"]?.ToString()) ?? (object)DBNull.Value;
                    row["projectDuration_createdAt"] = fmtDate(ParseNullableDate(p["projectDuration"]?["createdAt"]));
                    row["dateFrom"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateFrom"]));
                    row["dateTo"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateTo"]));
                    row["completedDate"] = fmtDate(ParseNullableDate(p["projectDuration"]?["completed"]));
                    row["customerInfoId"] = (p["customerInfo"]?["id"]?.ToString()) ?? (object)DBNull.Value;
                    row["customerReference"] = (p["customerInfo"]?["reference"]?.ToString()) ?? (object)DBNull.Value;
                    row["status"] = (p["status"]?.ToString()) ?? (object)DBNull.Value;
                    row["buildingId"] = (p["building"]?["buildingId"]?.ToString()) ?? (object)DBNull.Value;
                    row["contract"] = (p["contract"]?.ToString()) ?? (object)DBNull.Value;
                    row["externalSystems"] = p["externalSystems"]?.ToString();
                    row["relatedValues"] = p["relatedValues"]?.ToString();
                    row["building"] = p["building"]?.ToString();
                    row["id"] = (p["id"]?.ToString()) ?? (object)DBNull.Value;
                    dt.Rows.Add(row);
                }
                if (page == 1 || page % 10 == 0)
                {
                    LogHelper.WriteLine($"GetDpProjectsToLocalAsync: side {page}, {dt.Rows.Count} prosjekter hentet så langt...");
                }
                sw.Restart();

                // --- Sjekk continuationToken
                string continuationToken = null;
                if (response.Headers.Contains("continuationToken"))
                {
                    continuationToken = response.Headers.GetValues("continuationToken").FirstOrDefault();
                }

                if (string.IsNullOrEmpty(continuationToken))
                    break;

                string nextUri = $"{baseUri}?continuationToken={continuationToken}";

                response = await client.GetAsync(nextUri);
                response.EnsureSuccessStatusCode();

                json = await response.Content.ReadAsStringAsync();
                data = JArray.Parse(json);
                msFetch += sw.ElapsedMilliseconds;
                sw.Restart();
            }

            while (true);

            // Bulk-kopi hele settet til staging + én set-basert MERGE.
            var swSave = Stopwatch.StartNew();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID('tempdb..#dp_projects_staging') IS NOT NULL DROP TABLE #dp_projects_staging;
CREATE TABLE #dp_projects_staging (
    projectId NVARCHAR(450), name NVARCHAR(MAX), type NVARCHAR(MAX), parentProjectId NVARCHAR(MAX), costCentreId NVARCHAR(MAX), category1Id NVARCHAR(MAX), productType NVARCHAR(MAX), companyId NVARCHAR(450),
    projectManagerEmployeeNr NVARCHAR(MAX), sellerId NVARCHAR(MAX), projectDuration_createdAt NVARCHAR(MAX), dateFrom NVARCHAR(MAX), dateTo NVARCHAR(MAX), completedDate NVARCHAR(MAX),
    customerInfoId NVARCHAR(MAX), customerReference NVARCHAR(MAX), status NVARCHAR(MAX), buildingId NVARCHAR(MAX), contract NVARCHAR(MAX), id NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
            }

            using (var bulk = new SqlBulkCopy(conn))
            {
                bulk.DestinationTableName = "#dp_projects_staging";
                bulk.BulkCopyTimeout = 300;
                foreach (var col in cols)
                    bulk.ColumnMappings.Add(col, col);
                bulk.WriteToServer(dt);
            }

            string mergeSql = @"MERGE tbl_dp_projects AS tgt
USING #dp_projects_staging AS src
ON tgt.projectId = src.projectId AND tgt.companyId = src.companyId
WHEN MATCHED THEN UPDATE SET
    name = src.name, type = src.type, parentProjectId = src.parentProjectId, costCentreId = src.costCentreId, category1Id = src.category1Id, productType = src.productType,
    projectManagerEmployeeNr = src.projectManagerEmployeeNr, sellerId = src.sellerId, projectDuration_createdAt = src.projectDuration_createdAt,
    dateFrom = src.dateFrom, dateTo = src.dateTo, completedDate = src.completedDate,
    customerInfoId = src.customerInfoId, customerReference = src.customerReference, status = src.status, contract = src.contract, id = src.id, buildingId = src.buildingId
WHEN NOT MATCHED BY TARGET THEN INSERT (
    projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId,
    projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate,
    customerInfoId, customerReference, status, buildingId, contract, id
) VALUES (
    src.projectId, src.name, src.type, src.parentProjectId, src.costCentreId, src.category1Id, src.productType, src.companyId,
    src.projectManagerEmployeeNr, src.sellerId, src.projectDuration_createdAt, src.dateFrom, src.dateTo, src.completedDate,
    src.customerInfoId, src.customerReference, src.status, src.buildingId, src.contract, src.id
);
SELECT @@ROWCOUNT;";

            int saved = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandTimeout = 300;
                cmd.CommandText = mergeSql;
                saved = Conversions.ToInteger(cmd.ExecuteScalar());
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "IF OBJECT_ID('tempdb..#dp_projects_staging') IS NOT NULL DROP TABLE #dp_projects_staging;";
                cmd.ExecuteNonQuery();
            }

            LogHelper.WriteLine($"prosjekt: {saved} rader — HTTP {msFetch}ms, lagring+MERGE {swSave.ElapsedMilliseconds}ms");

            return saved;
        }

        public async static Task<int> GetDpProjectsToLocalAsync_CostCenter(SqlConnection conn, string token, string baseUrl, string ocpkey, string specielltProsjekt, string costCenterId = null)
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            string baseUri = $"{baseUrl.TrimEnd('/')}/projectdataplatform/v1/Projects";
            string uri = baseUri;
            if (!string.IsNullOrEmpty(specielltProsjekt))
                uri += $"?ProjectId={specielltProsjekt}";

            string[] cols = new[] { "projectId", "name", "type", "parentProjectId", "costCentreId", "category1Id", "productType", "companyId", "projectManagerEmployeeNr", "sellerId", "projectDuration_createdAt", "dateFrom", "dateTo", "completedDate", "customerInfoId", "customerReference", "status", "buildingId", "contract", "id", "externalSystems", "relatedValues", "building" };
            var projects = new List<Dictionary<string, object>>();
            object fmtDate(DateTime? d) => d.HasValue ? d.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value;

            long msFetch = 0L;
            var sw = Stopwatch.StartNew();
            int page = 0;

            Utilities.PostDataToSqlServer(conn, $"DELETE FROM tbl_dp_projects /* tbl_dp_projects_costcenter */  WHERE {(string.IsNullOrEmpty(costCenterId) ? "1=1" : $"costCentreId = '{costCenterId}'")}");

            LogHelper.WriteLine($"GetDpProjectsToLocalAsync_CostCenter: Starter henting av prosjekter for {costCenterId ?? "alle koststeder" }...");

            var response = await client.GetAsync(uri);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            var data = JArray.Parse(json);
            msFetch += sw.ElapsedMilliseconds;
            sw.Restart();

            do
            {
                page += 1;
                foreach (JObject p in data)
                {
                    if (!string.IsNullOrEmpty(costCenterId) && p["costCentreId"]?.ToString() != costCenterId)
                        continue;

                    projects.Add(new Dictionary<string, object>
                    {
                        ["projectId"] = p["projectId"]?.ToString(),
                        ["name"] = p["name"]?.ToString(),
                        ["type"] = p["type"]?.ToString(),
                        ["parentProjectId"] = p["parentProjectId"]?.ToString(),
                        ["costCentreId"] = p["costCentreId"]?.ToString(),
                        ["category1Id"] = p["category1Id"]?.ToString(),
                        ["productType"] = p["productType"]?.ToString(),
                        ["companyId"] = p["companyId"]?.ToString(),
                        ["projectManagerEmployeeNr"] = p["projectManagerEmployeeNr"]?.ToString(),
                        ["sellerId"] = p["sellerId"]?.ToString(),
                        ["projectDuration_createdAt"] = fmtDate(ParseNullableDate(p["projectDuration"]?["createdAt"])),
                        ["dateFrom"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateFrom"])),
                        ["dateTo"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateTo"])),
                        ["completedDate"] = fmtDate(ParseNullableDate(p["projectDuration"]?["completed"])),
                        ["customerInfoId"] = p["customerInfo"]?["id"]?.ToString(),
                        ["customerReference"] = p["customerInfo"]?["reference"]?.ToString(),
                        ["status"] = p["status"]?.ToString(),
                        ["buildingId"] = p["building"]?["buildingId"]?.ToString(),
                        ["contract"] = p["contract"]?.ToString(),
                        ["externalSystems"] = p["externalSystems"]?.ToString(),
                        ["relatedValues"] = p["relatedValues"]?.ToString(),
                        ["building"] = p["building"]?.ToString(),
                        ["id"] = p["id"]?.ToString()
                    });
                }

                if (page == 1 || page % 10 == 0)
                    LogHelper.WriteLine($"GetDpProjectsToLocalAsync_CostCenter: side {page}, {projects.Count} prosjekter hentet så langt...");

                string continuationToken = response.Headers.Contains("continuationToken")
                    ? response.Headers.GetValues("continuationToken").FirstOrDefault()
                    : null;
                if (string.IsNullOrEmpty(continuationToken))
                    break;

                string nextUri = $"{baseUri}?continuationToken={continuationToken}";
                response = await client.GetAsync(nextUri);
                response.EnsureSuccessStatusCode();
                json = await response.Content.ReadAsStringAsync();
                data = JArray.Parse(json);
                msFetch += sw.ElapsedMilliseconds;
                sw.Restart();
            }
            while (true);

            var swSave = Stopwatch.StartNew();
            using var transaction = conn.BeginTransaction();

            using (var deleteCommand = conn.CreateCommand())
            {
                string sql = costCenterId != null
                    ? $"DELETE FROM tbl_dp_projects /* tbl_dp_projects_costcenter */  WHERE costCentreId = '{costCenterId}'"
                    : "DELETE FROM tbl_dp_projects /* tbl_dp_projects_costcenter */ ";
                deleteCommand.Transaction = transaction;
                deleteCommand.CommandText = sql;
                deleteCommand.ExecuteNonQuery();
            }

            string tbl = costCenterId != null ? "tbl_dp_projects /* tbl_dp_projects_costcenter */ " : "tbl_dp_projects";
            string insertSql = @"INSERT INTO " + tbl + @" (
                                    projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId,
                                    projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate,
                                    customerInfoId, customerReference, status, buildingId, contract, id,
                                    externalSystems, relatedValues, building)
                                VALUES (
                                    @projectId, @name, @type, @parentProjectId, @costCentreId, @category1Id, @productType, @companyId,
                                    @projectManagerEmployeeNr, @sellerId, @projectDuration_createdAt, @dateFrom, @dateTo, @completedDate,
                                    @customerInfoId, @customerReference, @status, @buildingId, @contract, @id,
                                    @externalSystems, @relatedValues, @building);";

            using (var insertCommand = conn.CreateCommand())
            {
                insertCommand.Transaction = transaction;
                insertCommand.CommandText = insertSql;
                insertCommand.CommandTimeout = 300;

                foreach (var project in projects)
                {
                    insertCommand.Parameters.Clear();
                    foreach (string column in cols)
                    {   
                        insertCommand.Parameters.AddWithValue("@" + column, project[column] ?? DBNull.Value);
                    }
                    try{
                        insertCommand.ExecuteNonQuery();
                    }
                    catch (Exception ex)
                    {
                        LogHelper.WriteLine($"Error inserting project {project["projectId"]}: {ex.Message}");
                    }
                }
            }

            transaction.Commit();
            LogHelper.WriteLine($"prosjekt kostnadssenter: {projects.Count} rader — HTTP {msFetch}ms, lagring+commit {swSave.ElapsedMilliseconds}ms");
            return projects.Count;
        }

        /// <summary>
        /// Optimerad parallell version av GetDpProjectsToLocalAsync. Hämtar upp till 5 sidor samtidigt
        /// istället för sekventiellt. Ger exakt samma slutresultat men mycket snabbare.
        /// </summary>
        public async static Task<int> GetDpProjectsToLocalAsyncParallel(SqlConnection conn, string token, string ocpkey, string baseUrl, string projectId = null, string costCentreId = null, int maxParallelRequests = 5)
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            string baseUri = $"{baseUrl.TrimEnd('/')}/projectdataplatform/v1/Projects";
            string uri = baseUri;

            var queryParams = new List<string>();
            if (!string.IsNullOrEmpty(projectId))
            {
                queryParams.Add($"ProjectId={projectId}");
            }
            if (!string.IsNullOrEmpty(costCentreId))
            {
                queryParams.Add($"CostCentreId={costCentreId}");
            }

            if (queryParams.Count > 0)
            {
                uri += "?" + string.Join("&", queryParams);
            }

            string[] cols = new[] { "projectId", "name", "type", "parentProjectId", "costCentreId", "category1Id", "productType", "companyId", "projectManagerEmployeeNr", "sellerId", "projectDuration_createdAt", "dateFrom", "dateTo", "completedDate", "customerInfoId", "customerReference", "status", "buildingId", "contract", "id" };
            var dt = new DataTable("dp_projects_staging");
            foreach (var col in cols)
                dt.Columns.Add(col, typeof(string));
            object fmtDate(DateTime? d) => d.HasValue ? d.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value;

            long msFetch = 0L;
            var swTotal = Stopwatch.StartNew();
            var swFetch = Stopwatch.StartNew();

            LogHelper.WriteLine("GetDpProjectsToLocalAsyncParallel: Starter parallell henting av alle prosjekter...");

            // Hämta första sida för att få continuationToken
            var response = await client.GetAsync(uri);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();
            var data = JArray.Parse(json);
            msFetch += swFetch.ElapsedMilliseconds;
            swFetch.Restart();

            // Samla alle continuationTokens i en kø
            var tokenQueue = new Queue<string>();
            if (response.Headers.Contains("continuationToken"))
            {
                tokenQueue.Enqueue(response.Headers.GetValues("continuationToken").FirstOrDefault());
            }

            int totalPages = 1;
            int processedPages = 0;

            // Prosesser första side
            foreach (JObject p in data)
            {
                // Filtrera på costCentreId om det är specificerat
                if (!string.IsNullOrEmpty(costCentreId))
                {
                    string projectCostCentreId = p["costCentreId"]?.ToString();
                    if (projectCostCentreId != costCentreId)
                        continue;
                }

                var row = dt.NewRow();
                row["projectId"] = (p["projectId"]?.ToString()) ?? (object)DBNull.Value;
                row["name"] = (p["name"]?.ToString()) ?? (object)DBNull.Value;
                row["type"] = (p["type"]?.ToString()) ?? (object)DBNull.Value;
                row["parentProjectId"] = (p["parentProjectId"]?.ToString()) ?? (object)DBNull.Value;
                row["costCentreId"] = (p["costCentreId"]?.ToString()) ?? (object)DBNull.Value;
                row["category1Id"] = (p["category1Id"]?.ToString()) ?? (object)DBNull.Value;
                row["productType"] = (p["productType"]?.ToString()) ?? (object)DBNull.Value;
                row["companyId"] = (p["companyId"]?.ToString()) ?? (object)DBNull.Value;
                row["projectManagerEmployeeNr"] = (p["projectManagerEmployeeNr"]?.ToString()) ?? (object)DBNull.Value;
                row["sellerId"] = (p["sellerId"]?.ToString()) ?? (object)DBNull.Value;
                row["projectDuration_createdAt"] = fmtDate(ParseNullableDate(p["projectDuration"]?["createdAt"]));
                row["dateFrom"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateFrom"]));
                row["dateTo"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateTo"]));
                row["completedDate"] = fmtDate(ParseNullableDate(p["projectDuration"]?["completed"]));
                row["customerInfoId"] = (p["customerInfo"]?["id"]?.ToString()) ?? (object)DBNull.Value;
                row["customerReference"] = (p["customerInfo"]?["reference"]?.ToString()) ?? (object)DBNull.Value;
                row["status"] = (p["status"]?.ToString()) ?? (object)DBNull.Value;
                row["buildingId"] = (p["building"]?["buildingId"]?.ToString()) ?? (object)DBNull.Value;
                row["contract"] = (p["contract"]?.ToString()) ?? (object)DBNull.Value;
                row["id"] = (p["id"]?.ToString()) ?? (object)DBNull.Value;
                dt.Rows.Add(row);
            }
            processedPages = 1;

            // Parallell loop: Hämta upp till maxParallelRequests sidor samtidigt
            while (tokenQueue.Count > 0)
            {
                var tasks = new List<Task<(string token, JArray data, string nextToken)>>();

                // Starta upp till maxParallelRequests parallella requests
                int taskCount = Math.Min(maxParallelRequests, tokenQueue.Count);
                for (int i = 0; i < taskCount; i++)
                {
                    var token_i = tokenQueue.Dequeue();
                    tasks.Add(FetchProjectPageAsync(client, baseUri, token_i, msFetch => { }));
                }

                // Vänta på alla tasks att slutföras
                var results = await Task.WhenAll(tasks);

                // Prosesser resultaten i ordning
                foreach (var (token_item, pageData, nextToken) in results)
                {
                    foreach (JObject p in pageData)
                    {
                        // Filtrera på costCentreId om det är specificerat
                        if (!string.IsNullOrEmpty(costCentreId))
                        {
                            string projectCostCentreId = p["costCentreId"]?.ToString();
                            if (projectCostCentreId != costCentreId)
                                continue;
                        }

                        var row = dt.NewRow();
                        row["projectId"] = (p["projectId"]?.ToString()) ?? (object)DBNull.Value;
                        row["name"] = (p["name"]?.ToString()) ?? (object)DBNull.Value;
                        row["type"] = (p["type"]?.ToString()) ?? (object)DBNull.Value;
                        row["parentProjectId"] = (p["parentProjectId"]?.ToString()) ?? (object)DBNull.Value;
                        row["costCentreId"] = (p["costCentreId"]?.ToString()) ?? (object)DBNull.Value;
                        row["category1Id"] = (p["category1Id"]?.ToString()) ?? (object)DBNull.Value;
                        row["productType"] = (p["productType"]?.ToString()) ?? (object)DBNull.Value;
                        row["companyId"] = (p["companyId"]?.ToString()) ?? (object)DBNull.Value;
                        row["projectManagerEmployeeNr"] = (p["projectManagerEmployeeNr"]?.ToString()) ?? (object)DBNull.Value;
                        row["sellerId"] = (p["sellerId"]?.ToString()) ?? (object)DBNull.Value;
                        row["projectDuration_createdAt"] = fmtDate(ParseNullableDate(p["projectDuration"]?["createdAt"]));
                        row["dateFrom"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateFrom"]));
                        row["dateTo"] = fmtDate(ParseNullableDate(p["projectDuration"]?["dateTo"]));
                        row["completedDate"] = fmtDate(ParseNullableDate(p["projectDuration"]?["completed"]));
                        row["customerInfoId"] = (p["customerInfo"]?["id"]?.ToString()) ?? (object)DBNull.Value;
                        row["customerReference"] = (p["customerInfo"]?["reference"]?.ToString()) ?? (object)DBNull.Value;
                        row["status"] = (p["status"]?.ToString()) ?? (object)DBNull.Value;
                        row["buildingId"] = (p["building"]?["buildingId"]?.ToString()) ?? (object)DBNull.Value;
                        row["contract"] = (p["contract"]?.ToString()) ?? (object)DBNull.Value;
                        row["id"] = (p["id"]?.ToString()) ?? (object)DBNull.Value;
                        dt.Rows.Add(row);
                    }

                    processedPages++;
                    if (processedPages % 10 == 0)
                    {
                        LogHelper.WriteLine($"GetDpProjectsToLocalAsyncParallel: side {processedPages}, {dt.Rows.Count} prosjekter hentet så langt...");
                    }

                    // Lägg till nästa token i kön om den finns
                    if (!string.IsNullOrEmpty(nextToken))
                    {
                        tokenQueue.Enqueue(nextToken);
                    }
                }
            }

            // Bulk-kopi hele settet til staging + én set-basert MERGE
            var swSave = Stopwatch.StartNew();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID('tempdb..#dp_projects_staging') IS NOT NULL DROP TABLE #dp_projects_staging;
CREATE TABLE #dp_projects_staging (
    projectId NVARCHAR(450), name NVARCHAR(MAX), type NVARCHAR(MAX), parentProjectId NVARCHAR(MAX), costCentreId NVARCHAR(MAX), category1Id NVARCHAR(MAX), productType NVARCHAR(MAX), companyId NVARCHAR(450),
    projectManagerEmployeeNr NVARCHAR(MAX), sellerId NVARCHAR(MAX), projectDuration_createdAt NVARCHAR(MAX), dateFrom NVARCHAR(MAX), dateTo NVARCHAR(MAX), completedDate NVARCHAR(MAX),
    customerInfoId NVARCHAR(MAX), customerReference NVARCHAR(MAX), status NVARCHAR(MAX), buildingId NVARCHAR(MAX), contract NVARCHAR(MAX), id NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
            }

            using (var bulkCopy = new SqlBulkCopy(conn))
            {
                bulkCopy.DestinationTableName = "#dp_projects_staging";
                bulkCopy.BatchSize = 10000;
                bulkCopy.BulkCopyTimeout = 300;
                bulkCopy.WriteToServer(dt);
            }

            string mergeSql = @"MERGE tbl_dp_projects AS tgt
USING #dp_projects_staging AS src
ON tgt.projectId = src.projectId AND tgt.companyId = src.companyId
WHEN MATCHED THEN UPDATE SET
    name = src.name, type = src.type, parentProjectId = src.parentProjectId, costCentreId = src.costCentreId, category1Id = src.category1Id, productType = src.productType,
    projectManagerEmployeeNr = src.projectManagerEmployeeNr, sellerId = src.sellerId, projectDuration_createdAt = src.projectDuration_createdAt,
    dateFrom = src.dateFrom, dateTo = src.dateTo, completedDate = src.completedDate,
    customerInfoId = src.customerInfoId, customerReference = src.customerReference, status = src.status, contract = src.contract, id = src.id, buildingId = src.buildingId
WHEN NOT MATCHED BY TARGET THEN INSERT (
    projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId,
    projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate,
    customerInfoId, customerReference, status, buildingId, contract, id
) VALUES (
    src.projectId, src.name, src.type, src.parentProjectId, src.costCentreId, src.category1Id, src.productType, src.companyId,
    src.projectManagerEmployeeNr, src.sellerId, src.projectDuration_createdAt, src.dateFrom, src.dateTo, src.completedDate,
    src.customerInfoId, src.customerReference, src.status, src.buildingId, src.contract, src.id
);
SELECT @@ROWCOUNT;";

            int saved = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandTimeout = 300;
                cmd.CommandText = mergeSql;
                saved = Conversions.ToInteger(cmd.ExecuteScalar());
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "IF OBJECT_ID('tempdb..#dp_projects_staging') IS NOT NULL DROP TABLE #dp_projects_staging;";
                cmd.ExecuteNonQuery();
            }

            LogHelper.WriteLine($"prosjekt (PARALLELL): {saved} rader — {processedPages} sidor — lagring+MERGE {swSave.ElapsedMilliseconds}ms — total {swTotal.ElapsedMilliseconds}ms");

            return saved;
        }

        /// <summary>
        /// Hämtar en sida med projektdata från API:t med parallell version.
        /// </summary>
        private async static Task<(string token, JArray data, string nextToken)> FetchProjectPageAsync(HttpClient client, string baseUri, string continuationToken, Action<long> onMsElapsed)
        {
            var sw = Stopwatch.StartNew();
            string nextUri = $"{baseUri}?continuationToken={continuationToken}";

            var response = await client.GetAsync(nextUri);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();
            var data = JArray.Parse(json);

            string nextToken = null;
            if (response.Headers.Contains("continuationToken"))
            {
                nextToken = response.Headers.GetValues("continuationToken").FirstOrDefault();
            }

            onMsElapsed?.Invoke(sw.ElapsedMilliseconds);
            return (continuationToken, data, nextToken);
        }

        private readonly static string[] DpWorkorderCols = new[] { "building", "category1", "companyId", "customerId", "contactpoints", "costCenter", "createdAtUtc", "createdBy", "customerInformation", "dates", "eTag", "id", "productType", "projectId", "projectManagerId", "projectType", "salesforceStatus", "status", "sva", "timesheetCompletionDate", "updatedAtUtc", "updatedBy", "workorderId", "workorderName", "row_hash", "externalSystems" };

        /// <summary>
    /// Henter ALLE workorders fra dP (paginert) og skriver til tbl_dP_Workorders. Samler hele settet
    /// i minnet og gjør én bulk-kopi til en midlertidig stagingtabell + én set-basert MERGE til slutt
    /// (i stedet for én rundtur pr. rad for hash-sjekk og én til for MERGE). row_hash brukes fortsatt
    /// til å hoppe over uendrede rader, nå som del av MERGE-betingelsen.
    /// </summary>
        public static string GetAllDPWorkOrders(string ocpkey2, string token2, string url2, SqlConnection sqliteConnection, int companyid2 = 210)
        {
            try
            {

                var client = new HttpClient();

                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpkey2);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                string baseUri = $"{url2}/workorderdataplatform/v1/Workorders?maxPageSize=3000&CompanyId={companyid2}";
                string uri = baseUri;

                int page = 1;
                long msFetch = 0L;
                var sw = Stopwatch.StartNew();

                var dt = new DataTable("dp_workorders_staging");
                foreach (var col in DpWorkorderCols)
                    dt.Columns.Add(col, typeof(string));

                LogHelper.WriteLine("GetAllDPWorkOrders: Starter henting av alle workorders...");

                while (!string.IsNullOrEmpty(uri))
                {

                    if (page == 1 || page % 10 == 0)
                    {
                        LogHelper.WriteLine($"GetAllDPWorkOrders: side {page}, {dt.Rows.Count} workorders hentet så langt...");
                    }
                    sw.Restart();
                    var response = client.GetAsync(uri).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();

                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var items = JArray.Parse(json);
                    msFetch += sw.ElapsedMilliseconds;
                    sw.Restart();

                    foreach (JObject wo in items)
                    {

                        string customerId = null;

                        if (wo["customerInformation"] is not null)
                        {
                            try
                            {
                                if (wo["customerInformation"].Type == JTokenType.Object)
                                {
                                    customerId = wo["customerInformation"]["customerId"]?.ToString();
                                }
                                else if (wo["customerInformation"].Type == JTokenType.String)
                                {
                                    var ciObj = JObject.Parse(wo["customerInformation"].ToString());
                                    customerId = ciObj["customerId"]?.ToString();
                                }
                            }
                            catch
                            {
                                customerId = null;
                            }
                        }

                        string rowHash = ComputeRowHash(wo, customerId);

                        var row = dt.NewRow();
                        row["building"] = Normalize(wo["building"]);
                        row["category1"] = Normalize(wo["category1"]);
                        row["companyId"] = Normalize(wo["companyId"]);
                        row["customerId"] = customerId ?? (object)DBNull.Value;
                        row["contactpoints"] = Normalize(wo["contactpoints"]);
                        row["costCenter"] = Normalize(wo["costCenter"]);
                        row["createdAtUtc"] = Normalize(wo["createdAtUtc"]);
                        row["createdBy"] = Normalize(wo["createdBy"]);
                        row["customerInformation"] = Normalize(wo["customerInformation"]);
                        row["dates"] = Normalize(wo["dates"]);
                        row["eTag"] = Normalize(wo["eTag"]);
                        row["id"] = (wo["id"]?.ToString()) ?? (object)DBNull.Value;
                        row["productType"] = Normalize(wo["productType"]);
                        row["projectId"] = Normalize(wo["projectId"]);
                        row["projectManagerId"] = Normalize(wo["projectManagerId"]);
                        row["projectType"] = Normalize(wo["projectType"]);
                        row["salesforceStatus"] = Normalize(wo["salesforceStatus"]);
                        row["status"] = Normalize(wo["status"]);
                        row["sva"] = Normalize(wo["sva"]);
                        row["timesheetCompletionDate"] = Normalize(wo["timesheetCompletionDate"]);
                        row["updatedAtUtc"] = Normalize(wo["updatedAtUtc"]);
                        row["updatedBy"] = Normalize(wo["updatedBy"]);
                        row["workorderId"] = Normalize(wo["workorderId"]);
                        row["workorderName"] = Normalize(wo["workorderName"]);
                        row["row_hash"] = rowHash;
                        dt.Rows.Add(row);

                    }

                    // Paging
                    string continuationToken = null;
                    if (response.Headers.Contains("continuationToken"))
                    {
                        continuationToken = response.Headers.GetValues("continuationToken").FirstOrDefault();
                    }

                    if (!string.IsNullOrEmpty(continuationToken))
                    {
                        uri = $"{baseUri}&continuationToken={continuationToken}";
                        page += 1;
                    }
                    else
                    {
                        uri = null;
                    }

                }

                var swSave = Stopwatch.StartNew();

                using (var cmd = sqliteConnection.CreateCommand())
                {
                    cmd.CommandText = @"IF OBJECT_ID('tempdb..#dp_workorders_staging') IS NOT NULL DROP TABLE #dp_workorders_staging;
CREATE TABLE #dp_workorders_staging (
    building NVARCHAR(MAX), category1 NVARCHAR(MAX), companyId NVARCHAR(MAX), customerId NVARCHAR(MAX), contactpoints NVARCHAR(MAX), costCenter NVARCHAR(MAX),
    createdAtUtc NVARCHAR(MAX), createdBy NVARCHAR(MAX), customerInformation NVARCHAR(MAX), dates NVARCHAR(MAX), eTag NVARCHAR(MAX),
    id NVARCHAR(450) PRIMARY KEY, productType NVARCHAR(MAX), projectId NVARCHAR(MAX), projectManagerId NVARCHAR(MAX), projectType NVARCHAR(MAX),
    salesforceStatus NVARCHAR(MAX), status NVARCHAR(MAX), sva NVARCHAR(MAX), timesheetCompletionDate NVARCHAR(MAX),
    updatedAtUtc NVARCHAR(MAX), updatedBy NVARCHAR(MAX), workorderId NVARCHAR(MAX), workorderName NVARCHAR(MAX), row_hash NVARCHAR(450)
);";
                    cmd.ExecuteNonQuery();
                }

                using (var bulk = new SqlBulkCopy(sqliteConnection))
                {
                    bulk.DestinationTableName = "#dp_workorders_staging";
                    bulk.BulkCopyTimeout = 300;
                    foreach (var col in DpWorkorderCols)
                        bulk.ColumnMappings.Add(col, col);
                    bulk.WriteToServer(dt);
                }

                string mergeSql = @"MERGE tbl_dP_Workorders AS tgt
USING #dp_workorders_staging AS src
ON tgt.id = src.id
WHEN MATCHED AND tgt.row_hash <> src.row_hash THEN UPDATE SET
    building = src.building, category1 = src.category1, companyId = src.companyId, customerId = src.customerId, contactpoints = src.contactpoints, costCenter = src.costCenter,
    createdAtUtc = src.createdAtUtc, createdBy = src.createdBy, customerInformation = src.customerInformation, dates = src.dates, eTag = src.eTag,
    productType = src.productType, projectId = src.projectId, projectManagerId = src.projectManagerId, projectType = src.projectType,
    salesforceStatus = src.salesforceStatus, status = src.status, sva = src.sva, timesheetCompletionDate = src.timesheetCompletionDate,
    updatedAtUtc = src.updatedAtUtc, updatedBy = src.updatedBy, workorderId = src.workorderId, workorderName = src.workorderName, row_hash = src.row_hash
WHEN NOT MATCHED BY TARGET THEN INSERT (
    building, category1, companyId, customerId, contactpoints, costCenter,
    createdAtUtc, createdBy, customerInformation, dates, eTag,
    id, productType, projectId, projectManagerId, projectType,
    salesforceStatus, status, sva, timesheetCompletionDate,
    updatedAtUtc, updatedBy, workorderId, workorderName, row_hash
) VALUES (
    src.building, src.category1, src.companyId, src.customerId, src.contactpoints, src.costCenter,
    src.createdAtUtc, src.createdBy, src.customerInformation, src.dates, src.eTag,
    src.id, src.productType, src.projectId, src.projectManagerId, src.projectType,
    src.salesforceStatus, src.status, src.sva, src.timesheetCompletionDate,
    src.updatedAtUtc, src.updatedBy, src.workorderId, src.workorderName, src.row_hash
);
SELECT @@ROWCOUNT;";

                int total = 0;
                using (var cmd = sqliteConnection.CreateCommand())
                {
                    cmd.CommandTimeout = 300;
                    cmd.CommandText = mergeSql;
                    total = Conversions.ToInteger(cmd.ExecuteScalar());
                }

                using (var cmd = sqliteConnection.CreateCommand())
                {
                    cmd.CommandText = "IF OBJECT_ID('tempdb..#dp_workorders_staging') IS NOT NULL DROP TABLE #dp_workorders_staging;";
                    cmd.ExecuteNonQuery();
                }

                long msSave = swSave.ElapsedMilliseconds;
                LogHelper.WriteLine($"Ferdig – {total} workorders oppdatert/innsatt — HTTP {msFetch}ms, lagring+commit {msSave}ms");
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return "Ok";

        }
        public static string GetDPWorkOrdersForCostCenter(string ocpkey2, string token2, string url2, string ocpkey_dp, SqlConnection conn, string costCenterId, string specielltProsjekt, int companyid2 = 210)
        {
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpkey2);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                string baseUri = $"{url2}/workorderdataplatform/v1/Workorders?maxPageSize=3000&CompanyId={companyid2}";
                if (!string.IsNullOrEmpty(costCenterId))
                {
                    baseUri += $"&CostCenterId={costCenterId}";
                }
                if (!string.IsNullOrEmpty(specielltProsjekt))
                {
                    baseUri += $"&ProjectId={specielltProsjekt}";
                }
                string uri = baseUri;
                int page = 1;
                long msFetch = 0L;
                var sw = Stopwatch.StartNew();
                var workorders = new List<Dictionary<string, object>>();

                Utilities.PostDataToSqlServer(conn, $"DELETE FROM tbl_dP_Workorders /* tbl_dP_Workorders_CostCenter */  WHERE {(string.IsNullOrEmpty(costCenterId) ? "1=1" : $"costCenter = '{costCenterId}'")}");

                LogHelper.WriteLine($"GetDPWorkOrdersForCostCenter: Starter henting av alle workorders for {costCenterId}...");

                while (!string.IsNullOrEmpty(uri))
                {
                    if (page == 1 || page % 10 == 0)
                        LogHelper.WriteLine($"GetDPWorkOrdersForCostCenter: side {page}, {workorders.Count} workorders hentet så langt...");

                    sw.Restart();
                    using var response = client.GetAsync(uri).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var items = JArray.Parse(json);
                    msFetch += sw.ElapsedMilliseconds;

                    foreach (JObject wo in items)
                    {
                        string workOrderCostCenter = wo["costCenter"]?.ToString();
                        if (!string.IsNullOrEmpty(costCenterId) && workOrderCostCenter != costCenterId)
                            continue;

                        string customerId = null;
                        if (wo["customerInformation"] is not null)
                        {
                            try
                            {
                                if (wo["customerInformation"].Type == JTokenType.Object)
                                    customerId = wo["customerInformation"]["customerId"]?.ToString();
                                else if (wo["customerInformation"].Type == JTokenType.String)
                                    customerId = JObject.Parse(wo["customerInformation"].ToString())["customerId"]?.ToString();
                            }
                            catch
                            {
                                customerId = null;
                            }
                        }

                        workorders.Add(new Dictionary<string, object>
                        {
                            ["building"] = Normalize(wo["building"]),
                            ["category1"] = Normalize(wo["category1"]),
                            ["companyId"] = Normalize(wo["companyId"]),
                            ["customerId"] = customerId,
                            ["contactpoints"] = Normalize(wo["contactpoints"]),
                            ["costCenter"] = Normalize(wo["costCenter"]),
                            ["createdAtUtc"] = Normalize(wo["createdAtUtc"]),
                            ["createdBy"] = Normalize(wo["createdBy"]),
                            ["customerInformation"] = Normalize(wo["customerInformation"]),
                            ["dates"] = Normalize(wo["dates"]),
                            ["eTag"] = Normalize(wo["eTag"]),
                            ["externalSystems"] = Normalize(wo["externalSystems"]),
                            ["id"] = wo["id"]?.ToString(),
                            ["productType"] = Normalize(wo["productType"]),
                            ["projectId"] = Normalize(wo["projectId"]),
                            ["projectManagerId"] = Normalize(wo["projectManagerId"]),
                            ["projectType"] = Normalize(wo["projectType"]),
                            ["salesforceStatus"] = Normalize(wo["salesforceStatus"]),
                            ["status"] = Normalize(wo["status"]),
                            ["sva"] = Normalize(wo["sva"]),
                            ["timesheetCompletionDate"] = Normalize(wo["timesheetCompletionDate"]),
                            ["updatedAtUtc"] = Normalize(wo["updatedAtUtc"]),
                            ["updatedBy"] = Normalize(wo["updatedBy"]),
                            ["workorderId"] = Normalize(wo["workorderId"]),
                            ["workorderName"] = Normalize(wo["workorderName"]),
                            ["row_hash"] = ComputeRowHash(wo, customerId)
                        });
                    }

                    string continuationToken = response.Headers.Contains("continuationToken")
                        ? response.Headers.GetValues("continuationToken").FirstOrDefault()
                        : null;
                    uri = string.IsNullOrEmpty(continuationToken) ? null : $"{baseUri}&continuationToken={continuationToken}";
                    page++;
                }

                LogHelper.WriteLine($"GetDPWorkOrdersForCostCenter: Henting ferdig. {workorders.Count} workorders skal lagres.");
                var swSave = Stopwatch.StartNew();

                using var transaction = conn.BeginTransaction();

                const string insertSql = @"INSERT INTO tbl_dP_Workorders /* tbl_dP_Workorders_CostCenter */  (
                                            building, category1, companyId, customerId, contactpoints, costCenter,
                                            createdAtUtc, createdBy, customerInformation, dates, eTag, externalSystems, id,
                                            productType, projectId, projectManagerId, projectType, salesforceStatus,
                                            status, sva, timesheetCompletionDate, updatedAtUtc, updatedBy, workorderId,
                                            workorderName, row_hash)
                                        VALUES (
                                            @building, @category1, @companyId, @customerId, @contactpoints, @costCenter,
                                            @createdAtUtc, @createdBy, @customerInformation, @dates, @eTag, @externalSystems, @id,
                                            @productType, @projectId, @projectManagerId, @projectType, @salesforceStatus,
                                            @status, @sva, @timesheetCompletionDate, @updatedAtUtc, @updatedBy, @workorderId,
                                            @workorderName, @row_hash);";

                using (var insertCommand = conn.CreateCommand())
                {
                    insertCommand.Transaction = transaction;
                    insertCommand.CommandText = insertSql;
                    insertCommand.CommandTimeout = 300;

                    foreach (var workorder in workorders)
                    {
                        insertCommand.Parameters.Clear();
                        foreach (string column in DpWorkorderCols)
                        {
                            insertCommand.Parameters.AddWithValue("@" + column, workorder[column] ?? DBNull.Value);
                        }
                        insertCommand.ExecuteNonQuery();
                    }
                }

                transaction.Commit();
                LogHelper.WriteLine($"Ferdig – {workorders.Count} workorders lagret — HTTP {msFetch}ms, lagring+commit {swSave.ElapsedMilliseconds}ms");
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
            return "Ok";
        }
        private static string Normalize(JToken token)
        {
            if (token is null || token.Type == JTokenType.Null)
            {
                return "";
            }

            if (token.Type == JTokenType.String || token.Type == JTokenType.Integer || token.Type == JTokenType.Float || token.Type == JTokenType.Boolean)
            {
                return token.ToString();
            }

            return token.ToString(Newtonsoft.Json.Formatting.None);
        }


        private static string ComputeRowHash(JObject wo, string customerId)
        {

            var parts = new List<string>() { Normalize(wo["building"]), Normalize(wo["category1"]), Normalize(wo["companyId"]), customerId ?? "", Normalize(wo["contactpoints"]), Normalize(wo["costCenter"]), Normalize(wo["createdAtUtc"]), Normalize(wo["createdBy"]), Normalize(wo["customerInformation"]), Normalize(wo["dates"]), Normalize(wo["eTag"]), Normalize(wo["productType"]), Normalize(wo["projectId"]), Normalize(wo["projectManagerId"]), Normalize(wo["projectType"]), Normalize(wo["salesforceStatus"]), Normalize(wo["status"]), Normalize(wo["sva"]), Normalize(wo["timesheetCompletionDate"]), Normalize(wo["updatedAtUtc"]), Normalize(wo["updatedBy"]), Normalize(wo["workorderId"]), Normalize(wo["workorderName"]) };

            string concat = string.Join("|", parts);
            byte[] bytes = Encoding.UTF8.GetBytes(concat);

            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                return BitConverter.ToString(hash).Replace("-", "");
            }

        }


        private static void AddParam(SqlCommand cmd, string name, object value)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        private static DateTime? ParseNullableDate(JToken token)
        {
            if (token is null || token.Type == JTokenType.Null)
            {
                return default;
            }

            DateTime dt;
            if (DateTime.TryParse(token.ToString(), out dt))
            {
                return dt;
            }

            return default;
        }

        public static List<ProjectRecord> GetDpProjects(SqlConnection conn, string projectId = null, string customerInfoId = null, string companyId = null)
        {

            if (conn.State != ConnectionState.Open)
            {
                throw new InvalidOperationException("Conn must be OPEN.");
            }

            string sql = @"SELECT projectId, name, type, parentProjectId, costCentreId, category1Id, productType,
 companyId, projectManagerEmployeeNr, sellerId, projectDuration_createdAt,
 dateFrom, dateTo, completedDate, customerInfoId, customerReference, status, buildingId
 FROM tbl_dp_projects";

            var whereClauses = new List<string>();

            using (var cmd = new SqlCommand(string.Empty, conn))
            {
                if (!string.IsNullOrEmpty(projectId))
                {
                    whereClauses.Add("projectId = @projectId");
                    cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(projectId) ? global::System.DBNull.Value : projectId);
                }

                if (!string.IsNullOrEmpty(customerInfoId))
                {
                    whereClauses.Add("customerInfoId = @customerInfoId");
                    cmd.Parameters.AddWithValue("@customerInfoId", string.IsNullOrEmpty(customerInfoId) ? global::System.DBNull.Value : customerInfoId);
                }

                if (!string.IsNullOrEmpty(companyId))
                {
                    whereClauses.Add("companyId = @companyId");
                    cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(companyId) ? global::System.DBNull.Value : companyId);
                }

                if (whereClauses.Any())
                {
                    sql += " WHERE " + string.Join(" AND ", whereClauses);
                }

                cmd.CommandText = sql;

                var result = new List<ProjectRecord>();

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(new ProjectRecord()
                        {
                            ProjectId = reader["projectId"].ToString(),
                            Name = reader["name"].ToString(),
                            Type = reader["type"].ToString(),
                            CompanyId = reader["companyId"].ToString(),
                            Status = reader["status"].ToString()
                        });
                }

                return result;
            }
        }

        public static void SaveDpProject(SqlConnection conn, ProjectRecord @record, SqlTransaction transaction = null)
        {

            if (conn.State != ConnectionState.Open)
            {
                throw new InvalidOperationException("Conn must be OPEN.");
            }

            if (string.IsNullOrWhiteSpace(@record.ProjectId))
            {
                throw new ArgumentException("ProjectId is required.");
            }

            string sql = @"MERGE tbl_dp_projects AS tgt
USING (SELECT
 @projectId AS projectId, @name AS name, @type AS type, @parentProjectId AS parentProjectId, @costCentreId AS costCentreId, @category1Id AS category1Id, @productType AS productType, @companyId AS companyId,
 @projectManagerEmployeeNr AS projectManagerEmployeeNr, @sellerId AS sellerId, @projectDuration_createdAt AS projectDuration_createdAt, @dateFrom AS dateFrom, @dateTo AS dateTo, @completedDate AS completedDate,
 @customerInfoId AS customerInfoId, @customerReference AS customerReference, @status AS status, @buildingId AS buildingId, @contract AS contract, @id AS id
) AS src
ON tgt.projectId = src.projectId AND tgt.companyId = src.companyId
WHEN MATCHED THEN UPDATE SET
 tgt.name = src.name,
 tgt.type = src.type,
 tgt.parentProjectId = src.parentProjectId,
 tgt.costCentreId = src.costCentreId,
 tgt.category1Id = src.category1Id,
 tgt.productType = src.productType,
 tgt.projectManagerEmployeeNr = src.projectManagerEmployeeNr,
 tgt.sellerId = src.sellerId,
 tgt.projectDuration_createdAt = src.projectDuration_createdAt,
 tgt.dateFrom = src.dateFrom,
 tgt.dateTo = src.dateTo,
 tgt.completedDate = src.completedDate,
 tgt.customerInfoId = src.customerInfoId,
 tgt.customerReference = src.customerReference,
 tgt.status = src.status,
 tgt.contract = src.contract,
 tgt.id      = src.id,
 tgt.buildingId = src.buildingId
WHEN NOT MATCHED THEN INSERT
(projectId, name, type, parentProjectId, costCentreId, category1Id, productType, companyId,
 projectManagerEmployeeNr, sellerId, projectDuration_createdAt, dateFrom, dateTo, completedDate,
 customerInfoId, customerReference, status, buildingId,contract,id)
VALUES
(src.projectId, src.name, src.type, src.parentProjectId, src.costCentreId, src.category1Id, src.productType, src.companyId,
 src.projectManagerEmployeeNr, src.sellerId, src.projectDuration_createdAt, src.dateFrom, src.dateTo, src.completedDate,
 src.customerInfoId, src.customerReference, src.status, src.buildingId,src.contract,src.id);";

            SqlTransaction ownTx = null;
            var tx = transaction;

            if (tx is null)
            {
                ownTx = conn.BeginTransaction();
                tx = ownTx;
            }

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(@record.ProjectId) ? global::System.DBNull.Value : @record.ProjectId);
                cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(@record.Name) ? global::System.DBNull.Value : @record.Name);
                cmd.Parameters.AddWithValue("@type", string.IsNullOrEmpty(@record.Type) ? global::System.DBNull.Value : @record.Type);
                cmd.Parameters.AddWithValue("@parentProjectId", string.IsNullOrEmpty(@record.ParentProjectId) ? global::System.DBNull.Value : @record.ParentProjectId);
                cmd.Parameters.AddWithValue("@costCentreId", string.IsNullOrEmpty(@record.CostCentreId) ? global::System.DBNull.Value : @record.CostCentreId);
                cmd.Parameters.AddWithValue("@category1Id", string.IsNullOrEmpty(@record.Category1Id) ? global::System.DBNull.Value : @record.Category1Id);
                cmd.Parameters.AddWithValue("@productType", string.IsNullOrEmpty(@record.ProductType) ? global::System.DBNull.Value : @record.ProductType);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(@record.CompanyId) ? global::System.DBNull.Value : @record.CompanyId);
                cmd.Parameters.AddWithValue("@projectManagerEmployeeNr", string.IsNullOrEmpty(@record.ProjectManagerEmployeeNr) ? global::System.DBNull.Value : @record.ProjectManagerEmployeeNr);
                cmd.Parameters.AddWithValue("@sellerId", string.IsNullOrEmpty(@record.SellerId) ? global::System.DBNull.Value : @record.SellerId);
                cmd.Parameters.AddWithValue("@projectDuration_createdAt", string.IsNullOrEmpty(Conversions.ToString(@record.ProjectDurationCreatedAt.Value)) ? global::System.DBNull.Value : @record.ProjectDurationCreatedAt);
                cmd.Parameters.AddWithValue("@dateFrom", string.IsNullOrEmpty(Conversions.ToString(@record.DateFrom.Value)) ? global::System.DBNull.Value : @record.DateFrom);
                cmd.Parameters.AddWithValue("@dateTo", string.IsNullOrEmpty(Conversions.ToString(@record.DateTo.Value)) ? global::System.DBNull.Value : @record.DateTo);
                cmd.Parameters.AddWithValue("@completedDate", string.IsNullOrEmpty(Conversions.ToString(@record.CompletedDate.Value)) ? global::System.DBNull.Value : @record.CompletedDate);
                cmd.Parameters.AddWithValue("@customerInfoId", string.IsNullOrEmpty(@record.CustomerInfoId) ? global::System.DBNull.Value : @record.CustomerInfoId);
                cmd.Parameters.AddWithValue("@customerReference", string.IsNullOrEmpty(@record.CustomerReference) ? global::System.DBNull.Value : @record.CustomerReference);
                cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(@record.Status) ? global::System.DBNull.Value : @record.Status);
                cmd.Parameters.AddWithValue("@buildingId", string.IsNullOrEmpty(@record.BuildingId) ? global::System.DBNull.Value : @record.BuildingId);
                cmd.Parameters.AddWithValue("@contract", string.IsNullOrEmpty(@record.Contract) ? global::System.DBNull.Value : @record.Contract);
                cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(@record.Id) ? global::System.DBNull.Value : @record.Id);
                cmd.ExecuteNonQuery();
            }

            if (ownTx is not null)
                ownTx.Commit();
        }
        public static void SaveSfProject(SqlConnection conn, ProjectWithWorkOrders project)
        {

            string sql = @"MERGE tbl_sf_projects AS tgt
USING (SELECT
@projectId AS projectId, @sf_projectId AS sf_projectId, @name AS name, @type AS type, @parentProjectId AS parentProjectId,
@costCentreId AS costCentreId, @category1Id AS category1Id, @productType AS productType, @companyId AS companyId,
@projectManagerEmployeeNr AS projectManagerEmployeeNr, @sellerId AS sellerId, @projectDuration_createdAt AS projectDuration_createdAt,
@dateFrom AS dateFrom, @dateTo AS dateTo, @completedDate AS completedDate, @customerInfoId AS customerInfoId,
@customerReference AS customerReference, @status AS status, @buildingId AS buildingId, @errorMsg AS errorMsg
) AS src
ON tgt.projectId = src.projectId
WHEN MATCHED THEN UPDATE SET
tgt.sf_projectId = src.sf_projectId, tgt.name = src.name, tgt.type = src.type, tgt.parentProjectId = src.parentProjectId,
tgt.costCentreId = src.costCentreId, tgt.category1Id = src.category1Id, tgt.productType = src.productType, tgt.companyId = src.companyId,
tgt.projectManagerEmployeeNr = src.projectManagerEmployeeNr, tgt.sellerId = src.sellerId, tgt.projectDuration_createdAt = src.projectDuration_createdAt,
tgt.dateFrom = src.dateFrom, tgt.dateTo = src.dateTo, tgt.completedDate = src.completedDate, tgt.customerInfoId = src.customerInfoId,
tgt.customerReference = src.customerReference, tgt.status = src.status, tgt.buildingId = src.buildingId, tgt.errorMsg = src.errorMsg
WHEN NOT MATCHED THEN INSERT (
projectId, sf_projectId, name, type, parentProjectId,
costCentreId, category1Id, productType, companyId,
projectManagerEmployeeNr, sellerId, projectDuration_createdAt,
dateFrom, dateTo, completedDate, customerInfoId,
customerReference, status, buildingId, errorMsg
)
VALUES (
src.projectId, src.sf_projectId, src.name, src.type, src.parentProjectId,
src.costCentreId, src.category1Id, src.productType, src.companyId,
src.projectManagerEmployeeNr, src.sellerId, src.projectDuration_createdAt,
src.dateFrom, src.dateTo, src.completedDate, src.customerInfoId,
src.customerReference, src.status, src.buildingId, src.errorMsg
);";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(project.ProjectId) ? global::System.DBNull.Value : project.ProjectId);
                cmd.Parameters.AddWithValue("@sf_projectId", string.IsNullOrEmpty(project.SfProjectId) ? global::System.DBNull.Value : project.SfProjectId);
                cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(project.Name) ? global::System.DBNull.Value : project.Name);
                cmd.Parameters.AddWithValue("@type", string.IsNullOrEmpty(project.Type) ? global::System.DBNull.Value : project.Type);
                cmd.Parameters.AddWithValue("@parentProjectId", string.IsNullOrEmpty(project.ParentProjectId) ? global::System.DBNull.Value : project.ParentProjectId);
                cmd.Parameters.AddWithValue("@costCentreId", string.IsNullOrEmpty(project.CostCentreId) ? global::System.DBNull.Value : project.CostCentreId);
                cmd.Parameters.AddWithValue("@category1Id", string.IsNullOrEmpty(project.Category1Id) ? global::System.DBNull.Value : project.Category1Id);
                cmd.Parameters.AddWithValue("@productType", string.IsNullOrEmpty(project.ProductType) ? global::System.DBNull.Value : project.ProductType);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(project.CompanyId) ? global::System.DBNull.Value : project.CompanyId);
                cmd.Parameters.AddWithValue("@projectManagerEmployeeNr", string.IsNullOrEmpty(project.ProjectManagerEmployeeNr) ? global::System.DBNull.Value : project.ProjectManagerEmployeeNr);
                cmd.Parameters.AddWithValue("@sellerId", string.IsNullOrEmpty(project.SellerId) ? global::System.DBNull.Value : project.SellerId);
                cmd.Parameters.AddWithValue("@projectDuration_createdAt", string.IsNullOrEmpty(project.ProjectDurationCreatedAt) ? global::System.DBNull.Value : project.ProjectDurationCreatedAt);
                cmd.Parameters.AddWithValue("@dateFrom", string.IsNullOrEmpty(project.DateFrom) ? global::System.DBNull.Value : project.DateFrom);
                cmd.Parameters.AddWithValue("@dateTo", string.IsNullOrEmpty(project.DateTo) ? global::System.DBNull.Value : project.DateTo);
                cmd.Parameters.AddWithValue("@completedDate", string.IsNullOrEmpty(project.CompletedDate) ? global::System.DBNull.Value : project.CompletedDate);
                cmd.Parameters.AddWithValue("@customerInfoId", string.IsNullOrEmpty(project.CustomerInfoId) ? global::System.DBNull.Value : project.CustomerInfoId);
                cmd.Parameters.AddWithValue("@customerReference", string.IsNullOrEmpty(project.CustomerReference) ? global::System.DBNull.Value : project.CustomerReference);
                cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(project.Status) ? global::System.DBNull.Value : project.Status);
                cmd.Parameters.AddWithValue("@buildingId", string.IsNullOrEmpty(project.BuildingId) ? global::System.DBNull.Value : project.BuildingId);
                cmd.Parameters.AddWithValue("@errorMsg", string.IsNullOrEmpty(project.ErrorMsg) ? global::System.DBNull.Value : project.ErrorMsg);

                cmd.ExecuteNonQuery();

            }

        }

    }
}