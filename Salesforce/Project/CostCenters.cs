using System;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class CostCenters
    {
        public class SfCostCenter
        {
            public string Id { get; set; }
            public string CostCenterID { get; set; }
            public string Department { get; set; }
        }
        public static SfCostCenter GetCostCenterByCostCenterID(SqlConnection conn, string costCenterID)
        {

            var cmd = new SqlCommand(@"
        SELECT id,CostCenterID__c,Department__c
        FROM tbl_sf_costcenters
        WHERE CostCenterID__c = @cc", conn);

            cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenterID) ? global::System.DBNull.Value : costCenterID);

            using (var reader = cmd.ExecuteReader())
            {

                if (reader.Read())
                {

                    var cc = new SfCostCenter();

                    cc.Id = reader["id"].ToString();
                    cc.CostCenterID = reader["CostCenterID__c"].ToString();
                    cc.Department = reader["Department__c"].ToString();

                    return cc;

                }

            }

            return null;

        }
        public class SfTerritory
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public bool IsActive { get; set; }
        }
        public async static Task SyncServiceTerritories(string apiUrl, string sfToken, string ocpKey, SqlConnection conn)
        {

            string soql = "SELECT id,Name FROM ServiceTerritory";

            string queryUrl = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                bool done = false;

                while (!done)
                {

                    var resp = await client.GetAsync(queryUrl);

                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception("Salesforce query failed");
                    }

                    string json = await resp.Content.ReadAsStringAsync();
                    var obj = JObject.Parse(json);

                    foreach (var rec in obj["records"])
                    {

                        string id = rec["Id"].ToString();
                        string name = rec["Name"]?.ToString();
                        // Dim active = rec("IsActive").ToObject(Of Boolean)
                        bool active = false;
                        var cmd = new SqlCommand(@"
                    MERGE tbl_sf_territory AS tgt
                    USING (SELECT @id AS id, @name AS Name, @active AS IsActive) AS src(id, Name, IsActive)
                    ON tgt.id = src.id
                    WHEN MATCHED THEN UPDATE SET Name = src.Name, IsActive = src.IsActive
                    WHEN NOT MATCHED THEN INSERT (id, Name, IsActive) VALUES (src.id, src.Name, src.IsActive);", conn);

                        cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(id) ? global::System.DBNull.Value : id);
                        cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(name) ? global::System.DBNull.Value : name);
                        cmd.Parameters.AddWithValue("@active", active ? 1 : 0);

                        cmd.ExecuteNonQuery();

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

        }
        public static SfTerritory GetTerritoryByName(SqlConnection conn, string name)
        {

            var cmd = new SqlCommand(@"
        SELECT id,Name,IsActive
        FROM tbl_sf_territory
        WHERE Name = @name", conn);

            cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(name) ? global::System.DBNull.Value : name);

            using (var reader = cmd.ExecuteReader())
            {

                if (reader.Read())
                {

                    var t = new SfTerritory();

                    t.Id = reader["id"].ToString();
                    t.Name = reader["Name"].ToString();
                    t.IsActive = Convert.ToInt32(reader["IsActive"]) == 1;

                    return t;

                }

            }

            return null;

        }
        public async static Task SyncCostCentersFromSalesforce(string apiUrl, string sfToken, string ocpKey, SqlConnection sqliteConn)
        {

            string soql = "SELECT Id,CostCenterID__c,Department__c FROM CostCenter__c";

            string nextUrl = apiUrl + "/salesforce/v1/query?q=" + Uri.EscapeDataString(soql);

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                do
                {

                    var resp = await client.GetAsync(nextUrl);

                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception("Salesforce query failed");
                    }

                    string json = await resp.Content.ReadAsStringAsync();
                    var obj = JObject.Parse(json);

                    foreach (var rec in obj["records"])
                    {
                        string id = rec["Id"].ToString();
                        string costCenter = rec["CostCenterId__c"]?.ToString();
                        string dept = rec["Department__c"]?.ToString();

                        var cmd = new SqlCommand(@"
                    MERGE tbl_sf_costcenters AS tgt
                    USING (SELECT @id AS id, @cc AS CostCenterID__c, @dept AS Department__c) AS src(id, CostCenterID__c, Department__c)
                    ON tgt.id = src.id
                    WHEN MATCHED THEN UPDATE SET CostCenterID__c = src.CostCenterID__c, Department__c = src.Department__c
                    WHEN NOT MATCHED THEN INSERT (id, CostCenterID__c, Department__c) VALUES (src.id, src.CostCenterID__c, src.Department__c);", sqliteConn);

                        cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(id) ? global::System.DBNull.Value : id);
                        cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenter) ? global::System.DBNull.Value : costCenter);
                        cmd.Parameters.AddWithValue("@dept", string.IsNullOrEmpty(dept) ? global::System.DBNull.Value : dept);

                        cmd.ExecuteNonQuery();

                    }

                    if (obj["done"].ToObject<bool>())
                    {
                        break;
                    }

                    nextUrl = apiUrl + obj["nextRecordsUrl"].ToString();
                }

                while (true);

            }

        }


        public async static Task SyncCostCentersFromSalesforce2(string apiUrl, string sfToken, string ocpKey, SqlConnection sqliteConn)
        {

            string soql = "SELECT id,CostCenterID__c,Department__c FROM CostCenter__c";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                string url = apiUrl + "/query?q=" + Uri.EscapeDataString(soql);

                var resp = await client.GetAsync(url);

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = await resp.Content.ReadAsStringAsync();
                var obj = JObject.Parse(json);

                foreach (var rec in obj["records"])
                {

                    string id = rec["Id"].ToString();
                    string costCenter = rec["CostCenterID__c"]?.ToString();
                    string dept = rec["Department__c"]?.ToString();

                    var cmd = new SqlCommand(@"
                MERGE tbl_sf_costcenters AS tgt
                USING (SELECT @id AS id, @cc AS CostCenterID__c, @dept AS Department__c) AS src(id, CostCenterID__c, Department__c)
                ON tgt.id = src.id
                WHEN MATCHED THEN UPDATE SET CostCenterID__c = src.CostCenterID__c, Department__c = src.Department__c
                WHEN NOT MATCHED THEN INSERT (id, CostCenterID__c, Department__c) VALUES (src.id, src.CostCenterID__c, src.Department__c);", sqliteConn);

                    cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(id) ? global::System.DBNull.Value : id);
                    cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenter) ? global::System.DBNull.Value : costCenter);
                    cmd.Parameters.AddWithValue("@dept", string.IsNullOrEmpty(dept) ? global::System.DBNull.Value : dept);

                    cmd.ExecuteNonQuery();

                }

            }

        }

    }
}