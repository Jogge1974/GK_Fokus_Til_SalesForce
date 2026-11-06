using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class FixJobs
    {

        /// <summary>
    /// Synkroniser WorkOrders og LineItems fra Salesforce som ble opprettet uten å lagre dem lokalt.
    /// Mapper via Unit4MigratedID__c → projectId fra DP, og ExternalID__c → WorkOrder LineItem ID.
    /// </summary>
        public static void FixMissingSalesforceLineItems(SqlConnection conn, string ocpKey, string apiurl, string sfToken, string specielleProsjekt, string costCenterId = "")
        {
            try
            {
                LogHelper.WriteLine("Starting FixMissingSalesforceLineItems with DP mapping...");

                // Hent DP-data først (projects med work orders)
                var dpProjects = workorders.GetProjectsWithWorkOrders(conn, costCenterId, null);
                LogHelper.WriteLine($"Found {dpProjects.Count} projects in DP");

                // Lag lookup-map: Unit4MigratedID__c → projectId
                var dpProjectMap = dpProjects.ToDictionary(p => p.ProjectId, p => p);

                // Hent workorders fra SF som matcher costCenterId
                var sfWorkOrders = GetSfWorkOrdersFromAPI(ocpKey, apiurl, sfToken, costCenterId);
                LogHelper.WriteLine($"Found {sfWorkOrders.Count} workorders in Salesforce for CostCenterId={costCenterId}");

                int inserted = 0;
                int skipped = 0;

                foreach (var wo in sfWorkOrders)
                {
                    string woId = wo["Id"]?.ToString();
                    string unit4MigratedId = wo["Unit4MigratedID__c"]?.ToString(); // Mapping-nøkkel

                    if (string.IsNullOrEmpty(woId))
                    {
                        skipped += 1;
                        continue;
                    }

                    // Finn tilsvarende DP-project via Unit4MigratedID__c
                    object dpProject = null;
                    if (!string.IsNullOrEmpty(unit4MigratedId) && dpProjectMap.ContainsKey(unit4MigratedId))
                    {
                        dpProject = dpProjectMap[unit4MigratedId];
                    }
                    else
                    {
                        LogHelper.WriteLine($"Warning: WorkOrder {woId} har Unit4MigratedID__c={unit4MigratedId}, finner ikke matching DP-project");
                        skipped += 1;
                        continue;
                    }

                    // Sjekk om denne workorder finnes lokalt
                    if (!ExistsSfWorkOrder(conn, woId))
                    {
                        InsertSfWorkOrder(conn, wo, unit4MigratedId);
                        inserted += 1;
                    }

                    // Hent line items for denne workorder (WorkOrderLineItem via WorkOrder ID)
                    var lineItems = GetSfWorkOrderLineItemsFromAPI(ocpKey, apiurl, sfToken, woId);

                    foreach (var li in lineItems)
                    {
                        string liId = li["Id"]?.ToString();
                        string externalId = li["ExternalID__c"]?.ToString(); // = WorkOrder ID

                        if (string.IsNullOrEmpty(liId))
                        {
                            continue;
                        }

                        // Sjekk om denne line item finnes lokalt
                        if (!ExistsSfLineItem(conn, liId))
                        {
                            InsertSfLineItem(conn, li, woId, externalId);
                            inserted += 1;
                        }
                    }
                }

                LogHelper.WriteLine($"FixMissingSalesforceLineItems completed: {inserted} inserted, {skipped} skipped");
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR in FixMissingSalesforceLineItems: {ex.Message}");
                throw;
            }
        }

        private static List<JObject> GetSfWorkOrdersFromAPI(string ocpKey, string apiurl, string sfToken, string costCenterId)
        {
            var result = new List<JObject>();

            try
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {sfToken}");
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                    // SOQL query for workorders - filtrer på CostCenterId__c og inkluderer Unit4MigratedID__c for mapping
                    string query = $"SELECT Id, ServiceContractId, Subject, Status, StartDate, Unit4MigratedID__c, CostCenterId__c FROM WorkOrder WHERE CostCenterId__c = '{costCenterId}' LIMIT 10000";
                    string encodedQuery = Uri.EscapeDataString(query);
                    string url = $"{apiurl}/salesforce/v1/query?q={encodedQuery}";

                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();

                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var data = JObject.Parse(json);

                    foreach (var @record in data["records"])
                        result.Add((JObject)@record);
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR in GetSfWorkOrdersFromAPI: {ex.Message}");
            }

            return result;
        }

        private static List<JObject> GetSfWorkOrderLineItemsFromAPI(string ocpKey, string apiurl, string sfToken, string workOrderId)
        {
            var result = new List<JObject>();

            try
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {sfToken}");
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                    // SOQL query for WorkOrderLineItem - matcher på ExternalID__c = WorkOrder ID
                    string query = $"SELECT Id, WorkOrderId, Description, UnitPrice, Quantity, ExternalID__c FROM WorkOrderLineItem WHERE ExternalID__c = '{workOrderId}' LIMIT 10000";
                    string encodedQuery = Uri.EscapeDataString(query);
                    string url = $"{apiurl}/salesforce/v1/query?q={encodedQuery}";

                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();

                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var data = JObject.Parse(json);

                    foreach (var @record in data["records"])
                        result.Add((JObject)@record);
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR in GetSfWorkOrderLineItemsFromAPI: {ex.Message}");
            }

            return result;
        }

        private static bool ExistsSfWorkOrder(SqlConnection conn, string sfWorkOrderId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM tbl_sf_workorders WHERE sf_workorderid = @id";
                cmd.Parameters.AddWithValue("@id", sfWorkOrderId);
                int count = Conversions.ToInteger(cmd.ExecuteScalar());
                return count > 0;
            }
        }

        private static bool ExistsSfLineItem(SqlConnection conn, string sfLineItemId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM tbl_sf_contract_lineItems WHERE sf_id = @id";
                cmd.Parameters.AddWithValue("@id", sfLineItemId);
                int count = Conversions.ToInteger(cmd.ExecuteScalar());
                return count > 0;
            }
        }

        private static void InsertSfWorkOrder(SqlConnection conn, JObject wo, string unit4MigratedId)
        {
            try
            {
                using (var tx = conn.BeginTransaction())
                {
                    WorkOrderData @init = new WorkOrderData();
                    var workOrderData = (@init.Id = wo["Id"]?.ToString(), @init.ProjectId = unit4MigratedId, @init.SfWorkOrderId = wo["Id"]?.ToString(), @init.Status = wo["Status"]?.ToString(), @init.CreatedAtUtc = DateTime.UtcNow.ToString("o"), @init.UpdatedAtUtc = DateTime.UtcNow.ToString("o"), @init).@init;
                    workorders.SaveSfWorkOrder(conn, tx, workOrderData);
                    tx.Commit();
                }
                LogHelper.WriteLine($"Inserted WorkOrder {wo["Id"]} with Unit4MigratedID={unit4MigratedId}");
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR inserting WorkOrder: {ex.Message}");
            }
        }

        private static void InsertSfLineItem(SqlConnection conn, JObject li, string workOrderId, string externalIdKey)
        {
            try
            {
                string sql = "INSERT INTO tbl_sf_workorder_lineitems (sf_id, workorder_id, description, unitPrice, quantity, externalID, createdAtUtc) VALUES (@id, @workOrderId, @description, @unitPrice, @quantity, @externalId, @createdAt)";

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = sql;
                    cmd.Parameters.AddWithValue("@id", li["Id"] is not null ? li["Id"].ToString() : global::System.DBNull.Value);
                    cmd.Parameters.AddWithValue("@workOrderId", string.IsNullOrEmpty(workOrderId) ? global::System.DBNull.Value : workOrderId);
                    cmd.Parameters.AddWithValue("@description", li["Description"] is not null ? li["Description"].ToString() : global::System.DBNull.Value);
                    cmd.Parameters.AddWithValue("@unitPrice", li["UnitPrice"] is not null ? li["UnitPrice"].Value<decimal>() : global::System.DBNull.Value);
                    cmd.Parameters.AddWithValue("@quantity", li["Quantity"] is not null ? li["Quantity"].Value<decimal>() : global::System.DBNull.Value);
                    cmd.Parameters.AddWithValue("@externalId", string.IsNullOrEmpty(externalIdKey) ? global::System.DBNull.Value : externalIdKey);
                    cmd.Parameters.AddWithValue("@createdAt", DateTime.UtcNow.ToString("o"));
                    cmd.ExecuteNonQuery();
                }

                LogHelper.WriteLine($"Inserted WorkOrderLineItem {li["Id"]} for WorkOrder={workOrderId}");
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR inserting WorkOrderLineItem: {ex.Message}");
            }
        }

        public static void GetByggContactIdAndAvtaleID(SqlConnection conn, string ocpKey, string apiurl, string sfToken)
        {
            try
            {
                LogHelper.WriteLine("Starting GetByggContactIdAndAvtaleID...");

                // Ensure table exists
                using (var createCmd = conn.CreateCommand())
                {
                    createCmd.CommandText = "IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'tbl_sf_avtale_details') " + "CREATE TABLE tbl_sf_avtale_details (" + "sf_avtale_id NVARCHAR(450) PRIMARY KEY, " + "sf_id NVARCHAR(450), " + "owner_id TEXT, " + "account_id TEXT, " + "contact_id TEXT, " + "location_id TEXT, " + "cost_center_id TEXT, " + "order_number TEXT, " + "created_at_utc TEXT, " + "updated_at_utc TEXT)";
                    createCmd.ExecuteNonQuery();
                }

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {sfToken}");
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                    // SOQL query for ServiceContract details
                    string query = "SELECT id,ownerid,accountid,contactid,Location__c,CostCenterId__c,OrderNumber__c FROM ServiceContract LIMIT 10000";
                    string encodedQuery = Uri.EscapeDataString(query);
                    string url = $"{apiurl}/salesforce/v1/query?q={encodedQuery}";

                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();

                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var data = JObject.Parse(json);

                    int inserted = 0;
                    int updated = 0;

                    foreach (var @record in data["records"])
                    {
                        string sfAvtaleId = @record["Id"]?.ToString();

                        if (string.IsNullOrEmpty(sfAvtaleId))
                        {
                            continue;
                        }

                        string ownerId = @record["OwnerId"]?.ToString();
                        string accountId = @record["AccountId"]?.ToString();
                        string contactId = @record["ContactId"]?.ToString();
                        string locationId = @record["Location__c"]?.ToString();
                        string costCenterId = @record["CostCenterId__c"]?.ToString();
                        string orderNumber = @record["OrderNumber__c"]?.ToString();

                        try
                        {
                            using (var cmd = conn.CreateCommand())
                            {
                                cmd.CommandText = "MERGE INTO tbl_sf_avtale_details AS tgt " + "USING (VALUES (@sf_avtale_id, @sf_id, @owner_id, @account_id, @contact_id, @location_id, @cost_center_id, @order_number, @created_at_utc, @updated_at_utc)) " + "AS src(sf_avtale_id, sf_id, owner_id, account_id, contact_id, location_id, cost_center_id, order_number, created_at_utc, updated_at_utc) " + "ON tgt.sf_avtale_id = src.sf_avtale_id " + "WHEN MATCHED THEN UPDATE SET tgt.owner_id = src.owner_id, tgt.account_id = src.account_id, tgt.contact_id = src.contact_id, " + "tgt.location_id = src.location_id, tgt.cost_center_id = src.cost_center_id, tgt.order_number = src.order_number, tgt.updated_at_utc = src.updated_at_utc " + "WHEN NOT MATCHED THEN INSERT (sf_avtale_id, sf_id, owner_id, account_id, contact_id, location_id, cost_center_id, order_number, created_at_utc, updated_at_utc) " + "VALUES (src.sf_avtale_id, src.sf_id, src.owner_id, src.account_id, src.contact_id, src.location_id, src.cost_center_id, src.order_number, src.created_at_utc, src.updated_at_utc);";

                                cmd.Parameters.AddWithValue("@sf_avtale_id", sfAvtaleId);
                                cmd.Parameters.AddWithValue("@sf_id", string.IsNullOrEmpty(sfAvtaleId) ? global::System.DBNull.Value : sfAvtaleId);
                                cmd.Parameters.AddWithValue("@owner_id", string.IsNullOrEmpty(ownerId) ? global::System.DBNull.Value : ownerId);
                                cmd.Parameters.AddWithValue("@account_id", string.IsNullOrEmpty(accountId) ? global::System.DBNull.Value : accountId);
                                cmd.Parameters.AddWithValue("@contact_id", string.IsNullOrEmpty(contactId) ? global::System.DBNull.Value : contactId);
                                cmd.Parameters.AddWithValue("@location_id", string.IsNullOrEmpty(locationId) ? global::System.DBNull.Value : locationId);
                                cmd.Parameters.AddWithValue("@cost_center_id", string.IsNullOrEmpty(costCenterId) ? global::System.DBNull.Value : costCenterId);
                                cmd.Parameters.AddWithValue("@order_number", string.IsNullOrEmpty(orderNumber) ? global::System.DBNull.Value : orderNumber);
                                cmd.Parameters.AddWithValue("@created_at_utc", DateTime.UtcNow.ToString("o"));
                                cmd.Parameters.AddWithValue("@updated_at_utc", DateTime.UtcNow.ToString("o"));

                                int rows = cmd.ExecuteNonQuery();
                                updated += 1;
                            }
                        }
                        catch (Exception ex)
                        {
                            LogHelper.WriteLine($"Error upserting {sfAvtaleId}: {ex.Message}");
                        }
                    }

                    LogHelper.WriteLine($"GetByggContactIdAndAvtaleID completed: {updated} upserted from {data["records"].Count()} records");
                }
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine($"ERROR in GetByggContactIdAndAvtaleID: {ex.Message}");
                throw;
            }
        }

    }
}