using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    static class Validate
    {
        public class SfContractLineItem
        {

            public string Id { get; set; }
            public string ServiceContractId { get; set; }
            public string Product2Id { get; set; }
            public string PricebookEntryId { get; set; }

            public decimal? Quantity { get; set; }
            public decimal? UnitPrice { get; set; }
            public decimal? CostPrice__c { get; set; }

            public string Description { get; set; }
            public string AssetId { get; set; }
            public string LocationId { get; set; }
            public string Product2Name { get; set; }

        }
        public class SfAvtale
        {

            public string Id { get; set; }
            public string CostCenterId__c { get; set; }
            public string Name { get; set; }
            public string ServiceContractId { get; set; }

        }
        public class SqliteContractLineItem
        {

            public string LN_ROW_ID { get; set; }
            public string PROD_INT_ID { get; set; }
            public string OWNER_ASSET_NUM { get; set; }
            public string PART_NUM { get; set; }
            public string T13NAME { get; set; }
            public decimal? COST { get; set; }
            public decimal? QTY { get; set; }
            public string contractid { get; set; }
            public string assetid { get; set; }
            public string locationid { get; set; }
            public string pricebookentryId { get; set; }

        }
        public class ContractLineDiff
        {

            public string ContractId { get; set; }
            public string LineItemId { get; set; }
            public string FieldName { get; set; }
            public string LocalValue { get; set; }
            public string SalesforceValue { get; set; }
            public string DiffType { get; set; }
            public string ProductName { get; set; }

            public DateTime CreatedAt { get; set; } = DateTime.Now;

        }
        public static object CheckContractDiffAsync(SqlConnection conn, string sfToken, string instanceUrl, string costCenterId)
        {
            var avtaler = GetAvtalerByCostCenter(conn, costCenterId);

            foreach (var avtale in avtaler)
            {
                LogHelper.WriteLine("Avtale: " + avtale.Name);
                var sfItems = GetContractLineItemsFromSfAsync(sfToken, avtale.ServiceContractId, instanceUrl);

                var localItems = GetContractLineItemsFromSqlite(conn, avtale.ServiceContractId);

                var localLookup = localItems.ToDictionary(x => x.LN_ROW_ID);

                var sfLookup = sfItems.ToDictionary(x => x.Id);

                // 🔹 1️⃣ Sjekk mangler lokalt
                foreach (var sfItem in sfItems)
                {

                    if (!localLookup.ContainsKey(sfItem.Id))
                    {

                        SaveContractDiff(conn, new ContractLineDiff()
                        {
                            ContractId = avtale.ServiceContractId,
                            LineItemId = sfItem.Id,
                            FieldName = "LineItem",
                            LocalValue = "MISSING",
                            SalesforceValue = "EXISTS",
                            DiffType = "MissingLocal",
                            ProductName = sfItem.Product2Name
                        });

                        continue;
                    }

                    var local = localLookup[sfItem.Id];

                    // 🔹 2️⃣ Sjekk verdi-diff
                    if (sfItem.Quantity is var arg1 && local.QTY is { } arg2 && arg1.HasValue && arg2 != arg1.Value)
                    {

                        ContractLineDiff @init = new ContractLineDiff();
                        SaveContractDiff(conn, (@init.ContractId = avtale.ServiceContractId, @init.LineItemId = sfItem.Id, @init.FieldName = "Quantity", @init.LocalValue = local.QTY?.ToString(), @init.SalesforceValue = sfItem.Quantity?.ToString(), @init.DiffType = "ValueMismatch", @init).@init);

                    }

                    if (sfItem.CostPrice__c is var arg3 && local.COST is { } arg4 && arg3.HasValue && arg4 != arg3.Value)
                    {

                        ContractLineDiff @init1 = new ContractLineDiff();
                        SaveContractDiff(conn, (@init1.ContractId = avtale.ServiceContractId, @init1.LineItemId = sfItem.Id, @init1.FieldName = "CostPrice__c", @init1.LocalValue = local.COST?.ToString(), @init1.SalesforceValue = sfItem.CostPrice__c?.ToString(), @init1.DiffType = "ValueMismatch", @init1).@init1);

                    }

                }

                // 🔹 3️⃣ Sjekk mangler i Salesforce
                foreach (var local in localItems)
                {

                    if (!sfLookup.ContainsKey(local.LN_ROW_ID))
                    {

                        SaveContractDiff(conn, new ContractLineDiff()
                        {
                            ContractId = avtale.ServiceContractId,
                            LineItemId = local.LN_ROW_ID,
                            FieldName = "LineItem",
                            LocalValue = "EXISTS",
                            SalesforceValue = "MISSING",
                            DiffType = "MissingSF"
                        });

                    }

                }

            }

            return default;

        }

        public static void SaveContractDiff(SqlConnection conn, ContractLineDiff diff)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = "INSERT INTO tbl_sf_contract_diff " + "(ContractId, LineItemId, FieldName, LocalValue, SalesforceValue, DiffType,ProductName) " + "VALUES (@ContractId, @LineItemId, @FieldName, @LocalValue, @SalesforceValue, @DiffType,@ProductName)";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@ContractId", string.IsNullOrEmpty(diff.ContractId) ? global::System.DBNull.Value : diff.ContractId);
                cmd.Parameters.AddWithValue("@LineItemId", string.IsNullOrEmpty(diff.LineItemId) ? global::System.DBNull.Value : diff.LineItemId);
                cmd.Parameters.AddWithValue("@FieldName", string.IsNullOrEmpty(diff.FieldName) ? global::System.DBNull.Value : diff.FieldName);
                cmd.Parameters.AddWithValue("@LocalValue", string.IsNullOrEmpty(diff.LocalValue) ? global::System.DBNull.Value : diff.LocalValue);
                cmd.Parameters.AddWithValue("@SalesforceValue", string.IsNullOrEmpty(diff.SalesforceValue) ? global::System.DBNull.Value : diff.SalesforceValue);
                cmd.Parameters.AddWithValue("@DiffType", string.IsNullOrEmpty(diff.DiffType) ? global::System.DBNull.Value : diff.DiffType);
                cmd.Parameters.AddWithValue("@ProductName", string.IsNullOrEmpty(diff.ProductName) ? global::System.DBNull.Value : diff.ProductName);

                cmd.ExecuteNonQuery();

            }

        }
        public static List<SqliteContractLineItem> GetContractLineItemsFromSqlite(SqlConnection conn, string contractId)
        {

            var result = new List<SqliteContractLineItem>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = "SELECT * FROM tbl_sf_ContractLineItems WHERE contractid = @cid";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@cid", string.IsNullOrEmpty(contractId) ? global::System.DBNull.Value : contractId);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new SqliteContractLineItem()
                        {
                            LN_ROW_ID = reader["LineItemID"].ToString(),
                            COST = reader["COST"] is DBNull ? default : Convert.ToDecimal(reader["COST"]),
                            QTY = reader["QTY"] is DBNull ? default : Convert.ToDecimal(reader["QTY"]),
                            contractid = reader["contractid"].ToString(),
                            assetid = reader["assetid"].ToString(),
                            locationid = reader["locationid"].ToString(),
                            pricebookentryId = reader["pricebookentryId"].ToString()

                        });

                }
            }

            return result;

        }


        public static List<SfAvtale> GetAvtalerByCostCenter(SqlConnection conn, string costCenterId)
        {

            var result = new List<SfAvtale>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = "SELECT avtaleId as id, CostCenterId__c, Name, ContractID as ServiceContractid " + "FROM tbl_sf_avtale WHERE CostCenterId__c = @cc";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@cc", string.IsNullOrEmpty(costCenterId) ? global::System.DBNull.Value : costCenterId);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new SfAvtale()
                        {
                            Id = reader["Id"].ToString(),
                            CostCenterId__c = reader["CostCenterId__c"].ToString(),
                            Name = reader["Name"].ToString(),
                            ServiceContractId = reader["ServiceContractId"].ToString()

                        });

                }
            }

            return result;

        }

        public static List<SfContractLineItem> GetContractLineItemsFromSfAsync(string sfToken, string serviceContractId, string instanceUrl)
        {

            var client = new HttpClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);
            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", "6a375ff4e6fa4a6483275c44bfbdf04b");
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            string soql = "SELECT Id, ServiceContractId, Product2Id, PricebookEntryId, " + "Quantity, UnitPrice, CostPrice__c, Description, AssetId, LocationId, Subtotal,PricebookEntry.Product2.Name " + $"FROM ContractLineItem WHERE ServiceContractId = '{serviceContractId}'";


            string url = $"{instanceUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

            var response = client.GetAsync(url).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();

            string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            var result = new List<SfContractLineItem>();

            var doc = JsonDocument.Parse(json);

            foreach (var rec in doc.RootElement.GetProperty("records").EnumerateArray())
            {
                string productName = null;
                JsonElement pbe;
                JsonElement prod;
                JsonElement nameProp;

                if (rec.TryGetProperty("PricebookEntry", out pbe) && pbe.TryGetProperty("Product2", out prod) && prod.TryGetProperty("Name", out nameProp))
                {
                    productName = nameProp.GetString();
                }


                JsonElement argvalue = default;
                JsonElement argvalue1 = default;
                JsonElement argvalue2 = default;
                var item = new SfContractLineItem()
                {
                    Id = rec.GetProperty("Id").GetString(),
                    ServiceContractId = rec.GetProperty("ServiceContractId").GetString(),
                    Product2Id = rec.GetProperty("Product2Id").GetString(),
                    PricebookEntryId = rec.GetProperty("PricebookEntryId").GetString(),
                    Description = rec.TryGetProperty("Description", out argvalue) ? rec.GetProperty("Description").GetString() : null,
                    AssetId = rec.TryGetProperty("AssetId", out argvalue1) ? rec.GetProperty("AssetId").GetString() : null,
                    LocationId = rec.TryGetProperty("LocationId", out argvalue2) ? rec.GetProperty("LocationId").GetString() : null,
                    Product2Name = productName
                };

                JsonElement argvalue3 = default;
                if (rec.TryGetProperty("Quantity", out argvalue3))
                {
                    item.Quantity = rec.GetProperty("Quantity").GetDecimal();
                }

                JsonElement argvalue4 = default;
                if (rec.TryGetProperty("UnitPrice", out argvalue4))
                {
                    item.UnitPrice = rec.GetProperty("UnitPrice").GetDecimal();
                }

                JsonElement argvalue5 = default;
                if (rec.TryGetProperty("Subtotal", out argvalue5))
                {
                    item.CostPrice__c = rec.GetProperty("Subtotal").GetDecimal() / item.Quantity;
                }

                result.Add(item);

            }

            return result;

        }

    }
}