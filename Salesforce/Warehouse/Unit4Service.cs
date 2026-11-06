using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MigrateFokusToSF
{
    sealed class Unit4Service : IUnit4Service
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public Unit4Service(HttpClient httpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        public async Task<List<Warehouse.StockLevel>> GetStockLevelsAsync(
            string warehouseId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(warehouseId))
                throw new ArgumentException("warehouseId saknas.", nameof(warehouseId));

            string escapedWarehouseId = warehouseId.Replace("'", "''");
            string filter = $"warehouse eq '{escapedWarehouseId}' and stockQuantity gt 0";
            string requestUri = $"v1/objects/stock-levels?companyId=210&filter={Uri.EscapeDataString(filter)}";

            using HttpResponseMessage response = await _httpClient.GetAsync(requestUri, cancellationToken);
            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"Unit4-anropet misslyckades ({(int)response.StatusCode} {response.ReasonPhrase}). " +
                    $"Svar: {responseBody}");
            }

            return JsonSerializer.Deserialize<List<Warehouse.StockLevel>>(responseBody, JsonOptions)
                ?? new List<Warehouse.StockLevel>();
        }
    }
}
