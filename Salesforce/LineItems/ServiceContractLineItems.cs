using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace MigrateFokusToSF
{
    static class ServiceContractLineItems
    {
        private sealed class ContractLineItem
        {
            public string Id { get; set; }
            public string Koststed { get; set; }
            public string CurrencyIsoCode { get; set; }
            public DateTimeOffset? CreatedDate { get; set; }
            public string CreatedById { get; set; }
            public DateTimeOffset? LastModifiedDate { get; set; }
            public string LastModifiedById { get; set; }
            public string ServiceContractId { get; set; }
            public string Product2Id { get; set; }
            public string AssetId { get; set; }
            public string Description { get; set; }
            public string PricebookEntryId { get; set; }
            public decimal? Quantity { get; set; }
            public decimal? UnitPrice { get; set; }
            public decimal? Discount { get; set; }
            public decimal? ListPrice { get; set; }
            public decimal? Subtotal { get; set; }
            public decimal? TotalPrice { get; set; }
            public string Status { get; set; }
            public string ParentContractLineItemId { get; set; }
            public string RootContractLineItemId { get; set; }
            public string LocationId { get; set; }
            public decimal? CostPrice__c { get; set; }
            public decimal? CalculatedMargin__c { get; set; }
            public decimal? TotalCostPrice__c { get; set; }
            public decimal? ActualCost__c { get; set; }
            public decimal? ActualQuantity__c { get; set; }
            public decimal? TotalChildCost__c { get; set; }
            public decimal? ActualMargin__c { get; set; }
            public decimal? ActualTotalCost__c { get; set; }
        }

        public static void GetAllContractLineItemsFromSalesForceByCostCenter(string costcenter, string sfToken, string apiUrl, string ocpKey, SqlConnection conn)
        {
            if (string.IsNullOrWhiteSpace(costcenter))
                throw new ArgumentException("Cost center must be specified.", nameof(costcenter));

            string soql = "SELECT Id, CurrencyIsoCode, CreatedDate, CreatedById, LastModifiedDate, " +
                "LastModifiedById, ServiceContractId, Product2Id, AssetId, Description, PricebookEntryId, " +
                "Quantity, UnitPrice, Discount, ListPrice, Subtotal, TotalPrice, Status, " +
                "ParentContractLineItemId, RootContractLineItemId, LocationId, CostPrice__c, " +
                "CalculatedMargin__c, TotalCostPrice__c, ActualCost__c, ActualQuantity__c, " +
                "TotalChildCost__c, ActualMargin__c, ActualTotalCost__c, ServiceContract.CostCenterId__c " +
                $"FROM ContractLineItem WHERE ServiceContract.CostCenterId__c = '{costcenter}'";

            var items = new List<ContractLineItem>();
            string url = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                while (!string.IsNullOrEmpty(url))
                {
                    using (var response = client.GetAsync(url).GetAwaiter().GetResult())
                    {
                        response.EnsureSuccessStatusCode();
                        string jsonresponse = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        var root = JObject.Parse(jsonresponse);

                        foreach (JToken record in root["records"] ?? new JArray())
                            items.Add(MapContractLineItem(record));

                        string nextRecordsUrl = root["nextRecordsUrl"]?.ToString();
                        url = string.IsNullOrWhiteSpace(nextRecordsUrl)
                            ? null
                            : BuildNextSalesforceUrl(apiUrl, nextRecordsUrl);
                    }
                }
            }

            foreach (ContractLineItem item in items)
                UpsertContractLineItem(conn, item);

            LogHelper.WriteLine($"ContractLineItems hämtade för kostställe {costcenter}: {items.Count}");
        }

        private static string BuildNextSalesforceUrl(string baseUrl, string nextRecordsUrl)
        {

            if (string.IsNullOrWhiteSpace(nextRecordsUrl))
            {
                return null;
            }

            if (Uri.IsWellFormedUriString(nextRecordsUrl, UriKind.Absolute))
            {
                return nextRecordsUrl;
            }

            string relativeUrl = nextRecordsUrl.Trim();

            // Salesforce returnerer typisk:
            // /services/data/v65.0/query/...
            // 
            // Gatewayen forventer:
            // /salesforce/v1/query/...

            relativeUrl = Regex.Replace(relativeUrl, @"^/services/data/v\d+\.\d+", "", RegexOptions.IgnoreCase);

            return $"{baseUrl.TrimEnd('/')}/salesforce/v1/{relativeUrl.TrimStart('/')}";

        }

        private static ContractLineItem MapContractLineItem(JToken record)
        {
            return new ContractLineItem
            {
                Id = StringValue(record, "Id"),
                Koststed = StringValue(record["ServiceContract"], "CostCenterId__c"),
                CurrencyIsoCode = StringValue(record, "CurrencyIsoCode"),
                CreatedDate = DateValue(record, "CreatedDate"),
                CreatedById = StringValue(record, "CreatedById"),
                LastModifiedDate = DateValue(record, "LastModifiedDate"),
                LastModifiedById = StringValue(record, "LastModifiedById"),
                ServiceContractId = StringValue(record, "ServiceContractId"),
                Product2Id = StringValue(record, "Product2Id"),
                AssetId = StringValue(record, "AssetId"),
                Description = StringValue(record, "Description"),
                PricebookEntryId = StringValue(record, "PricebookEntryId"),
                Quantity = DecimalValue(record, "Quantity"),
                UnitPrice = DecimalValue(record, "UnitPrice"),
                Discount = DecimalValue(record, "Discount"),
                ListPrice = DecimalValue(record, "ListPrice"),
                Subtotal = DecimalValue(record, "Subtotal"),
                TotalPrice = DecimalValue(record, "TotalPrice"),
                Status = StringValue(record, "Status"),
                ParentContractLineItemId = StringValue(record, "ParentContractLineItemId"),
                RootContractLineItemId = StringValue(record, "RootContractLineItemId"),
                LocationId = StringValue(record, "LocationId"),
                CostPrice__c = DecimalValue(record, "CostPrice__c"),
                CalculatedMargin__c = DecimalValue(record, "CalculatedMargin__c"),
                TotalCostPrice__c = DecimalValue(record, "TotalCostPrice__c"),
                ActualCost__c = DecimalValue(record, "ActualCost__c"),
                ActualQuantity__c = DecimalValue(record, "ActualQuantity__c"),
                TotalChildCost__c = DecimalValue(record, "TotalChildCost__c"),
                ActualMargin__c = DecimalValue(record, "ActualMargin__c"),
                ActualTotalCost__c = DecimalValue(record, "ActualTotalCost__c")
            };
        }

        private static string StringValue(JToken token, string propertyName)
        {
            return token?[propertyName]?.Type == JTokenType.Null ? null : token?[propertyName]?.ToString();
        }

        private static decimal? DecimalValue(JToken token, string propertyName)
        {
            return decimal.TryParse(token?[propertyName]?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal value)
                ? value : (decimal?)null;
        }

        private static DateTimeOffset? DateValue(JToken token, string propertyName)
        {
            return DateTimeOffset.TryParse(token?[propertyName]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset value)
                ? value : (DateTimeOffset?)null;
        }

        private static void UpsertContractLineItem(SqlConnection conn, ContractLineItem item)
        {
            const string sql = @"
MERGE dbo.tbl_salesforce_contractlineitems AS target
USING (SELECT @Id AS Id) AS source ON target.Id = source.Id
WHEN MATCHED THEN UPDATE SET
    Koststed = @Koststed, CurrencyIsoCode = @CurrencyIsoCode, CreatedDate = @CreatedDate,
    CreatedById = @CreatedById, LastModifiedDate = @LastModifiedDate, LastModifiedById = @LastModifiedById,
    ServiceContractId = @ServiceContractId, Product2Id = @Product2Id, AssetId = @AssetId,
    Description = @Description, PricebookEntryId = @PricebookEntryId, Quantity = @Quantity,
    UnitPrice = @UnitPrice, Discount = @Discount, ListPrice = @ListPrice, Subtotal = @Subtotal,
    TotalPrice = @TotalPrice, Status = @Status, ParentContractLineItemId = @ParentContractLineItemId,
    RootContractLineItemId = @RootContractLineItemId, LocationId = @LocationId, CostPrice__c = @CostPrice__c,
    CalculatedMargin__c = @CalculatedMargin__c, TotalCostPrice__c = @TotalCostPrice__c,
    ActualCost__c = @ActualCost__c, ActualQuantity__c = @ActualQuantity__c, TotalChildCost__c = @TotalChildCost__c,
    ActualMargin__c = @ActualMargin__c, ActualTotalCost__c = @ActualTotalCost__c
WHEN NOT MATCHED THEN INSERT
    (Id, Koststed, CurrencyIsoCode, CreatedDate, CreatedById, LastModifiedDate, LastModifiedById,
     ServiceContractId, Product2Id, AssetId, Description, PricebookEntryId, Quantity, UnitPrice, Discount,
     ListPrice, Subtotal, TotalPrice, Status, ParentContractLineItemId, RootContractLineItemId, LocationId,
     CostPrice__c, CalculatedMargin__c, TotalCostPrice__c, ActualCost__c, ActualQuantity__c,
     TotalChildCost__c, ActualMargin__c, ActualTotalCost__c)
VALUES
    (@Id, @Koststed, @CurrencyIsoCode, @CreatedDate, @CreatedById, @LastModifiedDate, @LastModifiedById,
     @ServiceContractId, @Product2Id, @AssetId, @Description, @PricebookEntryId, @Quantity, @UnitPrice, @Discount,
     @ListPrice, @Subtotal, @TotalPrice, @Status, @ParentContractLineItemId, @RootContractLineItemId, @LocationId,
     @CostPrice__c, @CalculatedMargin__c, @TotalCostPrice__c, @ActualCost__c, @ActualQuantity__c,
     @TotalChildCost__c, @ActualMargin__c, @ActualTotalCost__c);";

            using (var command = new SqlCommand(sql, conn))
            {
                Add(command, "@Id", item.Id, SqlDbType.VarChar, 18);
                Add(command, "@Koststed", item.Koststed, SqlDbType.VarChar, 6);
                Add(command, "@CurrencyIsoCode", item.CurrencyIsoCode, SqlDbType.VarChar, 3);
                Add(command, "@CreatedDate", item.CreatedDate, SqlDbType.DateTimeOffset);
                Add(command, "@CreatedById", item.CreatedById, SqlDbType.VarChar, 18);
                Add(command, "@LastModifiedDate", item.LastModifiedDate, SqlDbType.DateTimeOffset);
                Add(command, "@LastModifiedById", item.LastModifiedById, SqlDbType.VarChar, 18);
                Add(command, "@ServiceContractId", item.ServiceContractId, SqlDbType.VarChar, 18);
                Add(command, "@Product2Id", item.Product2Id, SqlDbType.VarChar, 18);
                Add(command, "@AssetId", item.AssetId, SqlDbType.VarChar, 18);
                Add(command, "@Description", item.Description, SqlDbType.NVarChar, -1);
                Add(command, "@PricebookEntryId", item.PricebookEntryId, SqlDbType.VarChar, 18);
                AddDecimal(command, "@Quantity", item.Quantity, 18, 4);
                AddDecimal(command, "@UnitPrice", item.UnitPrice, 18, 2);
                AddDecimal(command, "@Discount", item.Discount, 18, 4);
                AddDecimal(command, "@ListPrice", item.ListPrice, 18, 2);
                AddDecimal(command, "@Subtotal", item.Subtotal, 18, 2);
                AddDecimal(command, "@TotalPrice", item.TotalPrice, 18, 2);
                Add(command, "@Status", item.Status, SqlDbType.VarChar, 50);
                Add(command, "@ParentContractLineItemId", item.ParentContractLineItemId, SqlDbType.VarChar, 18);
                Add(command, "@RootContractLineItemId", item.RootContractLineItemId, SqlDbType.VarChar, 18);
                Add(command, "@LocationId", item.LocationId, SqlDbType.VarChar, 18);
                AddDecimal(command, "@CostPrice__c", item.CostPrice__c, 18, 2);
                AddDecimal(command, "@CalculatedMargin__c", item.CalculatedMargin__c, 18, 4);
                AddDecimal(command, "@TotalCostPrice__c", item.TotalCostPrice__c, 18, 2);
                AddDecimal(command, "@ActualCost__c", item.ActualCost__c, 18, 2);
                AddDecimal(command, "@ActualQuantity__c", item.ActualQuantity__c, 18, 4);
                AddDecimal(command, "@TotalChildCost__c", item.TotalChildCost__c, 18, 2);
                AddDecimal(command, "@ActualMargin__c", item.ActualMargin__c, 18, 4);
                AddDecimal(command, "@ActualTotalCost__c", item.ActualTotalCost__c, 18, 2);
                command.ExecuteNonQuery();
            }
        }

        private static void Add(SqlCommand command, string name, object value, SqlDbType type, int size = 0)
        {
            var parameter = command.Parameters.Add(name, type, size != 0 ? size : 0);
            parameter.Value = value ?? DBNull.Value;
        }

        private static void AddDecimal(SqlCommand command, string name, decimal? value, byte precision, byte scale)
        {
            var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
            parameter.Precision = precision;
            parameter.Scale = scale;
            parameter.Value = value ?? (object)DBNull.Value;
        }
    }
}