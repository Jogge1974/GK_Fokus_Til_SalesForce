using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class deleteWO
    {

        public static void DeleteWOs(string apiUrl, string SfToken, string ocpkey, SqlConnection conn, string dep)
        {
            var projects = GetProjectsByCostCenter(conn, "20024");
            foreach (var pro in projects)
            {

                var workOrders = GetWorkOrdersByCostCenter(conn, "20024", pro.ProjectId);



                // GET ALL
                var list = GetAllWorkOrderLineItems(apiUrl, SfToken, ocpkey);
                foreach (var wo in workOrders)
                {
                    if (!string.IsNullOrEmpty(wo.SfWorkOrderId))
                    {
                        var Svar = DeleteWorkOrderLineItem(apiUrl, SfToken, ocpkey, wo.SfWorkOrderId);
                    }
                }
                int deleted = DeleteWorkOrder(apiUrl, SfToken, ocpkey, pro.SfProjectId);

            }


        }
        public async static Task<bool> DeleteWorkOrderLineItem(string apiUrl, string sfToken, string ocpKey, string workOrderLineItemId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                var compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "DELETE"), new JProperty("url", $"/services/data/v62.0/sobjects/WorkOrderLineItem/{workOrderLineItemId}"), new JProperty("referenceId", "deleteWOLI")))));

                var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

                string url = $"{apiUrl}/salesforce/v1/composite";

                var resp = await client.PostAsync(url, content);

                if (!resp.IsSuccessStatusCode)
                {
                    string err = await resp.Content.ReadAsStringAsync();
                    throw new Exception("Delete WorkOrderLineItem failed: " + err);
                }

                string json = await resp.Content.ReadAsStringAsync();
                var obj = JObject.Parse(json);

                int statusCode = obj["compositeResponse"][0]["httpStatusCode"].ToObject<int>();

                // 204 = deleted, 404 = finnes ikke (ofte OK)
                return statusCode == 204 || statusCode == 404;

            }

        }
        public static List<SfWorkOrderLineItem> GetAllWorkOrderLineItems(string apiUrl, string sfToken, string ocpKey)
        {

            var result = new List<SfWorkOrderLineItem>();

            string soql = "SELECT Id, WorkOrderId, Description, Quantity FROM WorkOrderLineItem";

            string queryUrl = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                bool done = false;

                while (!done)
                {

                    var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();

                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception("Salesforce query failed");
                    }

                    string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var obj = JObject.Parse(json);

                    foreach (var rec in obj["records"])
                    {

                        SfWorkOrderLineItem @init = new SfWorkOrderLineItem();
                        var item = (@init.Id = rec["Id"].ToString(), @init.WorkOrderId = rec["WorkOrderId"]?.ToString(), @init.Description = rec["Description"]?.ToString(), @init.Quantity = rec["Quantity"] is not null && rec["Quantity"].Type != JTokenType.Null ? rec["Quantity"].ToObject<decimal>() : 0m, @init).@init;

                        result.Add(item);

                    }

                    if (obj["done"].ToObject<bool>())
                    {
                        done = true;
                    }
                    else
                    {
                        queryUrl = apiUrl + obj["nextRecordsUrl"].ToString();
                    }

                }

            }

            return result;

        }
        public class SfWorkOrderLineItem
        {
            public string Id { get; set; }
            public string WorkOrderId { get; set; }
            public string Description { get; set; }
            public decimal Quantity { get; set; }
        }
        public static List<SfProject> GetProjectsByCostCenter(SqlConnection conn, string costCenterId)
        {

            var list = new List<SfProject>();

            var cmd = new SqlCommand(@"
        SELECT projectId, sf_projectId, name, status
        FROM tbl_sf_projects
        WHERE costCentreId = @cc", conn);

            cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenterId) ? global::System.DBNull.Value : costCenterId);

            using (var reader = cmd.ExecuteReader())
            {

                while (reader.Read())
                {

                    var p = new SfProject()
                    {
                        ProjectId = reader["projectId"].ToString(),
                        SfProjectId = reader["sf_projectId"].ToString(),
                        Name = reader["name"].ToString(),
                        Status = reader["status"].ToString()
                    };

                    list.Add(p);

                }

            }

            return list;

        }
        public static List<SfWorkOrder> GetWorkOrdersByCostCenter(SqlConnection conn, string costCenter, string projectId)
        {

            var list = new List<SfWorkOrder>();

            var cmd = new SqlCommand(@"
        SELECT id, projectId, sf_workorderid, workorderName, status,dates,building,workorderid
        FROM tbl_sf_workorders
        WHERE costCenter = @cc
          and status = 'N'
          AND projectId = @pid", conn);

            cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenter) ? global::System.DBNull.Value : costCenter);
            cmd.Parameters.AddWithValue("@pid", string.IsNullOrEmpty(projectId) ? global::System.DBNull.Value : projectId);

            using (var reader = cmd.ExecuteReader())
            {

                while (reader.Read())
                {

                    var wo = new SfWorkOrder()
                    {
                        Id = reader["id"].ToString(),
                        ProjectId = reader["projectId"].ToString(),
                        SfWorkOrderId = reader["sf_workorderid"].ToString(),
                        WorkOrderName = reader["workorderName"].ToString(),
                        Status = reader["status"].ToString(),
                        Dates = reader["dates"].ToString(),
                        building = reader["building"].ToString(),
                        workorderid = reader["workorderid"].ToString()
                    };

                    list.Add(wo);

                }

            }

            return list;

        }
        public static List<SfProject> GetAllProjects(SqlConnection conn)
        {

            var list = new List<SfProject>();

            var cmd = new SqlCommand(@"
        SELECT projectId, sf_projectId, name, status
        FROM tbl_sf_projects", conn);

            using (var reader = cmd.ExecuteReader())
            {

                while (reader.Read())
                {

                    var p = new SfProject()
                    {
                        ProjectId = reader["projectId"].ToString(),
                        SfProjectId = reader["sf_projectId"].ToString(),
                        Name = reader["name"].ToString(),
                        Status = reader["status"].ToString()
                    };

                    list.Add(p);

                }

            }

            return list;

        }
        public static List<SfWorkOrder> GetAllWorkOrders(SqlConnection conn)
        {

            var list = new List<SfWorkOrder>();

            var cmd = new SqlCommand(@"
        SELECT id, projectId, sf_workorderid, workorderName, status
        FROM tbl_sf_workorders", conn);

            using (var reader = cmd.ExecuteReader())
            {

                while (reader.Read())
                {

                    var wo = new SfWorkOrder()
                    {
                        Id = reader["id"].ToString(),
                        ProjectId = reader["projectId"].ToString(),
                        SfWorkOrderId = reader["sf_workorderid"].ToString(),
                        WorkOrderName = reader["workorderName"].ToString(),
                        Status = reader["status"].ToString()
                    };

                    list.Add(wo);

                }

            }

            return list;

        }
        public class SfProject
        {
            public string ProjectId { get; set; }
            public string SfProjectId { get; set; }
            public string Name { get; set; }
            public string Status { get; set; }
        }
        public class SfWorkOrder
        {
            public string Id { get; set; }
            public string ProjectId { get; set; }
            public string SfWorkOrderId { get; set; }
            public string WorkOrderName { get; set; }
            public string Status { get; set; }
            public string Dates { get; set; }
            public string building { get; set; }
            public string workorderid { get; set; }
        }
        public static bool DeleteWorkOrderLocalOnly(SqlConnection conn, string sfWorkOrderId)
        {

            string projectId = null;

            // --------------------------------------
            // 1. FINN RELASJON
            // --------------------------------------
            var cmd = new SqlCommand(@"
        SELECT projectId
        FROM tbl_sf_workorders
        WHERE sf_workorderid = @id", conn);

            cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(sfWorkOrderId) ? global::System.DBNull.Value : sfWorkOrderId);

            using (var reader = cmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    projectId = reader["projectId"].ToString();
                }
                else
                {
                    return false;
                } // finnes ikke
            }

            string nowUtc = DateTime.UtcNow.ToString("o");

            // --------------------------------------
            // 2. OPPDATER WORKORDER
            // --------------------------------------
            var updateWO = new SqlCommand(@"
        UPDATE tbl_sf_workorders
        SET status = 'DELETED',
            updatedAtUtc2 = @now,
            errorMsg = NULL
        WHERE sf_workorderid = @id", conn);

            updateWO.Parameters.AddWithValue("@id", sfWorkOrderId);
            updateWO.Parameters.AddWithValue("@now", nowUtc);

            updateWO.ExecuteNonQuery();

            // --------------------------------------
            // 3. OPPDATER PROJECT
            // --------------------------------------
            var updateProj = new SqlCommand(@"
        UPDATE tbl_sf_projects
        SET updatedAtUtc = @now,
            errorMsg = NULL
        WHERE projectId = @pid", conn);

            updateProj.Parameters.AddWithValue("@pid", projectId);
            updateProj.Parameters.AddWithValue("@now", nowUtc);

            updateProj.ExecuteNonQuery();

            return true;

        }
        public static int DeleteWorkOrder(string apiUrl, string sfToken, string ocpKey, string workOrderId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                // -----------------------------
                // COMPOSITE DELETE REQUEST
                // -----------------------------

                var compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "DELETE"), new JProperty("url", $"/services/data/v62.0/sobjects/WorkOrder/{workOrderId}"), new JProperty("referenceId", "deleteWO")))));

                var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

                string url = $"{apiUrl}/salesforce/v1/composite";

                var resp = client.PostAsync(url, content).GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    string err = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    throw new Exception("Salesforce delete failed: " + err);
                }

                // -----------------------------
                // CHECK RESPONSE
                // -----------------------------

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                var result = obj["compositeResponse"][0];

                int statusCode = result["httpStatusCode"].ToObject<int>();

                return statusCode; // 204 = success delete

            }

        }
    }
}