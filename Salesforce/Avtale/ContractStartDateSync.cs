using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    static class ContractStartDateSync
    {
        private sealed class SalesforceContract
        {
            public string Id { get; set; }
            public string OrderNumber { get; set; }
            public string CostCenterId { get; set; }
            public DateTime? StartDate { get; set; }
        }

        private sealed class DpContract
        {
            public string ProjectId { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? SfStartDate { get; set; }
        }

        public static void Run(SqlConnection conn, string sfToken, string apiUrl, string ocpKey, int companyId)
        {
            var contractsInSalesForce = GetSalesforceContracts(sfToken, apiUrl, ocpKey);
            var contractsInDP = GetAllDpStartDates(conn, companyId);
            int updated = 0, unchanged = 0, missingInDp = 0, failed = 0;

            List<DpContract> contracts = new List<DpContract>();

            foreach (var contract in contractsInSalesForce)
            {
                var dpContract = contractsInDP.FirstOrDefault(c => c.ProjectId == contract.OrderNumber);
                if (dpContract == null)
                {
                    missingInDp++;
                    //LogHelper.WriteLine($"Hittade inte ServiceContraktet={contract.Id} i Dataplattformen");
                    continue;
                }

                DateTime dpStartDate = dpContract.StartDate.Value;
                if (contract.StartDate?.Date == dpStartDate.Date)
                {
                    unchanged++;
                    continue;
                }

                dpContract.SfStartDate = contract.StartDate;
                contracts.Add(dpContract);

                var fields = new Dictionary<string, object>
                {
                    ["StartDate"] = dpStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                };

                var response = GetOracleContactData.UpdateSfServiceContractCompositeAsync(
                    sfToken, contract.Id, apiUrl, ocpKey, fields, allOrNone: true);

                if (response.HttpStatus >= 200 && response.HttpStatus < 300 && string.IsNullOrEmpty(response.Errors))
                {
                    updated++;
                    LogHelper.WriteLine($"Oppdatert ServiceContract={contract.Id}: {FormatDate(contract.StartDate)} -> {dpStartDate:yyyy-MM-dd}");
                }
                else
                {
                    failed++;
                    LogHelper.WriteLine($"Feil ved oppdatering av ServiceContract={contract.Id} (HTTP {response.HttpStatus}): {response.Errors}");
                }
            }

            LogHelper.WriteLine($"StartDate-synk ServiceContract ferdig. Hentet={contractsInSalesForce.Count}, Trenger endring={contracts.Count}, Oppdatert={updated}, Uendret={unchanged}, " +
                                $"IngenDpMatch={missingInDp}, Feilet={failed}");
        }

        public static void RunWorkOrders(SqlConnection conn, string sfToken, string apiUrl, string ocpKey, int companyId)
        {
            var workOrdersInSalesForce = GetSalesforceWorkOrders(sfToken, apiUrl, ocpKey);
            var projectsInDP = GetAllDpStartDates(conn, companyId);
            int updated = 0, unchanged = 0, missingInDp = 0, failed = 0;

            List<DpContract> contracts = new List<DpContract>();

            foreach (var workOrder in workOrdersInSalesForce)
            {
                var dpContract = projectsInDP.FirstOrDefault(c => c.ProjectId == workOrder.OrderNumber);
                if (dpContract == null)
                {
                    missingInDp++;
                    LogHelper.WriteLine($"Hittade inte WorkOrder={workOrder.Id} i Dataplattformen");
                    continue;
                }

                DateTime dpStartDate = dpContract.StartDate.Value;
                if (workOrder.StartDate?.Date == dpStartDate.Date)
                {
                    unchanged++;
                    continue;
                }

                dpContract.SfStartDate = workOrder.StartDate;
                contracts.Add(dpContract);

                //var fields = new Dictionary<string, object>
                //{
                //    ["StartDate"] = dpStartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                //};

                //var response = GetOracleContactData.UpdateSfWorkOrderCompositeAsync(
                //    sfToken, workOrder.Id, apiUrl, ocpKey, fields, allOrNone: true);

                //if (response.HttpStatus >= 200 && response.HttpStatus < 300 && string.IsNullOrEmpty(response.Errors))
                //{
                //    updated++;
                //    LogHelper.WriteLine($"Oppdatert WorkOrder={workOrder.Id}: {FormatDate(workOrder.StartDate)} -> {dpStartDate:yyyy-MM-dd}");
                //}
                //else
                //{
                //    failed++;
                //    LogHelper.WriteLine($"Feil ved oppdatering av WorkOrder={workOrder.Id} (HTTP {response.HttpStatus}): {response.Errors}");
                //}
            }

            LogHelper.WriteLine($"StartDate-synk ServiceContract ferdig. Hentet={workOrdersInSalesForce.Count}, Trenger endring={contracts.Count}, Oppdatert={updated}, Uendret={unchanged}, " +
                                $"IngenDpMatch={missingInDp}, Feilet={failed}");
        }

        private static List<SalesforceContract> GetSalesforceContracts(string sfToken, string apiUrl, string ocpKey)
        {
            var result = new List<SalesforceContract>();
            const string soql = "SELECT Id, OrderNumber__c, CostCenterId__c, StartDate FROM ServiceContract WHERE OrderNumber__c != null";
            string url = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                while (!string.IsNullOrEmpty(url))
                {
                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    var root = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());

                    foreach (var record in root["records"] ?? new JArray())
                    {
                        string id = record["Id"]?.ToString();
                        string orderNumber = record["OrderNumber__c"]?.ToString()?.Trim();
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(orderNumber))
                            continue;

                        result.Add(new SalesforceContract
                        {
                            Id = id,
                            OrderNumber = orderNumber,
                            CostCenterId = record["CostCenterId__c"]?.ToString()?.Trim(),
                            StartDate = ParseDate(record["StartDate"]?.ToString())
                        });
                    }

                    string nextRecordsUrl = root["nextRecordsUrl"]?.ToString();
                    url = string.IsNullOrWhiteSpace(nextRecordsUrl) ? null : BuildNextUrl(apiUrl, nextRecordsUrl);
                }
            }
            return result;
        }

        private static List<SalesforceContract> GetSalesforceWorkOrders(string sfToken, string apiUrl, string ocpKey)
        {
            var result = new List<SalesforceContract>();
            const string soql = "SELECT Id, Unit4MigratedID__c, StartDate FROM WorkOrder WHERE Unit4MigratedID__c != null";
            string url = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                while (!string.IsNullOrEmpty(url))
                {
                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    response.EnsureSuccessStatusCode();
                    var root = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());

                    foreach (var record in root["records"] ?? new JArray())
                    {
                        string id = record["Id"]?.ToString();
                        string orderNumber = record["Unit4MigratedID__c"]?.ToString()?.Trim();
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(orderNumber))
                            continue;

                        result.Add(new SalesforceContract
                        {
                            Id = id,
                            OrderNumber = orderNumber,
                            CostCenterId = "",
                            StartDate = ParseDate(record["StartDate"]?.ToString())
                        });
                    }

                    string nextRecordsUrl = root["nextRecordsUrl"]?.ToString();
                    url = string.IsNullOrWhiteSpace(nextRecordsUrl) ? null : BuildNextUrl(apiUrl, nextRecordsUrl);
                }
            }
            return result;
        }

        private static List<DateTime> GetDpStartDates(SqlConnection conn, string projectId, string costCenterId)
        {
            const string sql = @"SELECT DISTINCT TRY_CONVERT(date, dateFrom) AS StartDate
FROM tbl_dp_projects
WHERE projectId = @projectId
  AND dateFrom IS NOT NULL
  AND (@costCenterId IS NULL OR costCentreId = @costCenterId);";

            var dates = new List<DateTime>();
            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@projectId", projectId);
                cmd.Parameters.AddWithValue("@costCenterId", (object)costCenterId ?? DBNull.Value);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        if (!reader.IsDBNull(0)) dates.Add(reader.GetDateTime(0).Date);
                }
            }
            return dates.Distinct().ToList();
        }

        private static List<DpContract> GetAllDpStartDates(SqlConnection conn, int companyId)
        {
            string sql = $"SELECT DISTINCT projectId, TRY_CONVERT(date, dateFrom) AS StartDate " +
                            $"FROM tbl_dp_projects WHERE dateFrom IS NOT NULL AND companyId='{companyId}'";

            var dates = new List<DpContract>();
            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        if (!reader.IsDBNull(0)) dates.Add(new DpContract { ProjectId = reader.GetString(0), StartDate = reader.GetDateTime(1).Date });
                }
            }
            return dates.ToList();
        }

        private static DateTime? ParseDate(string value)
        {
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var date)
                ? date.Date
                : null;
        }

        private static string FormatDate(DateTime? date) => date?.ToString("yyyy-MM-dd") ?? "null";

        private static string BuildNextUrl(string apiUrl, string nextRecordsUrl)
        {
            if (Uri.IsWellFormedUriString(nextRecordsUrl, UriKind.Absolute)) return nextRecordsUrl;
            int queryIndex = nextRecordsUrl.IndexOf("/query/", StringComparison.OrdinalIgnoreCase);
            string relative = queryIndex >= 0
                ? "/salesforce/v1" + nextRecordsUrl.Substring(queryIndex)
                : nextRecordsUrl;
            return apiUrl.TrimEnd('/') + "/" + relative.TrimStart('/');
        }
    }
}
