using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    static class Warehouse
    {
        public sealed class StockLevel
        {
            [JsonPropertyName("amount")]
            public decimal Amount { get; set; }

            [JsonPropertyName("articleId")]
            public int ArticleId { get; set; }

            [JsonPropertyName("available")]
            public decimal Available { get; set; }

            [JsonPropertyName("batchId")]
            public string BatchId { get; set; }

            [JsonPropertyName("companyId")]
            public string CompanyId { get; set; }

            [JsonPropertyName("created")]
            public DateTime? Created { get; set; }

            [JsonPropertyName("dateFrom")]
            public DateTime? DateFrom { get; set; }

            [JsonPropertyName("dateTo")]
            public DateTime? DateTo { get; set; }

            [JsonPropertyName("location")]
            public string Location { get; set; }

            [JsonPropertyName("product")]
            public string Product { get; set; }

            [JsonPropertyName("productDescription")]
            public string ProductDescription { get; set; }

            [JsonPropertyName("reserved")]
            public decimal Reserved { get; set; }

            [JsonPropertyName("serialNumber")]
            public string SerialNumber { get; set; }

            [JsonPropertyName("stockQuantity")]
            public decimal StockQuantity { get; set; }

            [JsonPropertyName("unit")]
            public string Unit { get; set; }

            [JsonPropertyName("volume")]
            public decimal Volume { get; set; }

            [JsonPropertyName("warehouse")]
            public string WarehouseId { get; set; }

            [JsonPropertyName("weight")]
            public decimal Weight { get; set; }

            [JsonPropertyName("lastUpdated")]
            public LastUpdatedInfo LastUpdated { get; set; }
        }

        public sealed class LastUpdatedInfo
        {
            [JsonPropertyName("updatedAt")]
            public DateTime? UpdatedAt { get; set; }

            [JsonPropertyName("updatedBy")]
            public string UpdatedBy { get; set; }
        }

        public static void Run(string warehouseId, IUnit4Service unit4Service, SqlConnection sqlConnection, string salesforceToken, string salesforceApiUrl, string salesforceSubscriptionKey)
        {
            List<StockLevel> stockLevels = unit4Service.GetStockLevelsAsync(warehouseId).GetAwaiter().GetResult().OrderBy(x => x.ArticleId).ToList();

            LogHelper.WriteLine($"Hämtade {stockLevels.Count} lagerposter för lager {warehouseId}");

            List<sfAssets.SfProduct2> products = LoadProducts(sqlConnection);
            LogHelper.WriteLine($"Läste in {products.Count} produkter från tbl_sf_Product2_warehouse");

            string soql = $"SELECT Id, Name, Unit4InventoryNumber__c from Location where Unit4InventoryNumber__c='{warehouseId}' limit 10";
            List<JObject> locations;
            try
            {
                locations = Utilities.GetDataFromSalesforce(soql, salesforceToken, salesforceSubscriptionKey, salesforceApiUrl);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"Kunde inte hämta Salesforce Location för lager {warehouseId}: {ex.Message}");
                return;
            }

            JObject location = locations.FirstOrDefault();
            string salesforceLocationId = location?["Id"]?.ToString();
            if (string.IsNullOrWhiteSpace(salesforceLocationId))
            {
                LogHelper.WriteLine($"Hittade ingen Salesforce Location för lager {warehouseId}. Avbryter.");
                return;
            }

            var compositeRequests = new List<object>();
            int requestNumber = 0;
            foreach (StockLevel stockLevel in stockLevels)
            {
                sfAssets.SfProduct2 product = FindProduct(stockLevel, products);
                if (product == null)
                {
                    continue;
                }

                LogHelper.WriteLine($"Artikel {stockLevel.ArticleId}, produkt {stockLevel.Product}, lagerbehållning {stockLevel.StockQuantity}, Product2={product.Id} ({product.Name})");

                requestNumber++;
                compositeRequests.Add(new
                {
                    @method = "POST",
                    url = "/services/data/v62.0/sobjects/ProductItem/",
                    referenceId = $"productItem_{requestNumber}",
                    body = new
                    {
                        LocationId = salesforceLocationId,
                        Product2Id = product.Id,
                        QuantityOnHand = stockLevel.StockQuantity
                    }
                });

                if (compositeRequests.Count == 20)
                {
                    PostProductItemBatch(compositeRequests, salesforceToken, salesforceApiUrl, salesforceSubscriptionKey);
                    compositeRequests.Clear();
                }
            }

            if (compositeRequests.Count > 0)
                PostProductItemBatch(compositeRequests, salesforceToken, salesforceApiUrl, salesforceSubscriptionKey);
        }

        private static void PostProductItemBatch(List<object> compositeRequests, string salesforceToken, string salesforceApiUrl, string salesforceSubscriptionKey)
        {
            string responseJson = Utilities.PostDataToSalesForce(compositeRequests, salesforceToken, salesforceApiUrl, salesforceSubscriptionKey);

            if (string.IsNullOrWhiteSpace(responseJson))
                return;

            var response = JObject.Parse(responseJson);
            foreach (JObject itemResponse in response["compositeResponse"] ?? new JArray())
            {
                int statusCode = itemResponse["httpStatusCode"]?.Value<int>() ?? 0;
                string referenceId = itemResponse["referenceId"]?.ToString();
                JToken body = itemResponse["body"];
                string errorCode = body is JArray bodyArray
                    ? bodyArray.OfType<JObject>().FirstOrDefault()?["errorCode"]?.ToString()
                    : body is JObject bodyObject
                        ? bodyObject["errorCode"]?.ToString()
                        : null;

                if (statusCode >= 200 && statusCode < 300)
                    LogHelper.WriteLine($"ProductItem skapad ({referenceId}).");
                else if (string.Equals(errorCode, "DUPLICATE_VALUE", StringComparison.OrdinalIgnoreCase))
                    LogHelper.WriteLine($"ProductItem finns redan ({referenceId}), hoppar över.");
                else
                    LogHelper.WriteLine($"ProductItem misslyckades ({referenceId}): {itemResponse["body"]}");
            }
        }

        private static List<sfAssets.SfProduct2> LoadProducts(SqlConnection connection)
        {
            var products = new List<sfAssets.SfProduct2>();
            using var command = connection.CreateCommand();
            command.CommandText = @"
SELECT Id, Name, ProductCode, Description, IsActive,
       BusinessSegment__c, Country__c, Family, CreatedDate, LastModifiedDate
FROM tbl_sf_Product2_warehouse";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                products.Add(new sfAssets.SfProduct2
                {
                    Id = GetString(reader, "Id"),
                    Name = GetString(reader, "Name"),
                    ProductCode = GetString(reader, "ProductCode"),
                    Description = GetString(reader, "Description"),
                    IsActive = !reader.IsDBNull(reader.GetOrdinal("IsActive")) &&
                               Convert.ToBoolean(reader["IsActive"]),
                    BusinessSegment__c = GetString(reader, "BusinessSegment__c"),
                    Country__c = GetString(reader, "Country__c"),
                    Family = GetString(reader, "Family"),
                    CreatedDate = GetString(reader, "CreatedDate"),
                    LastModifiedDate = GetString(reader, "LastModifiedDate")
                });
            }

            return products;
        }

        private static sfAssets.SfProduct2 FindProduct(StockLevel stockLevel, List<sfAssets.SfProduct2> sf_products)
        {
            string productCodeUnit4 = stockLevel.Product.ToString();
            
            if(string.IsNullOrWhiteSpace(productCodeUnit4))
            {
                LogHelper.WriteLine($"Lagerposten för artikel {stockLevel.ArticleId} har ingen produktkod. Lagerposten hoppas över.");
                return null;
            }

            return sf_products.FirstOrDefault(p => p.ProductCode == productCodeUnit4);
        }

        private static string GetString(SqlDataReader reader, string columnName)
        {
            object value = reader[columnName];
            return value is DBNull ? null : value.ToString();
        }
    }
}
