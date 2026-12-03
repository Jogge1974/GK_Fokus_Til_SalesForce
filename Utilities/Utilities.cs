using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Transactions;
using System.Xml.Linq;

namespace MigrateFokusToSF
{

    static class Utilities
    {
        //1.  Hämta data från SQL Server
        //Funktionen ska returnera en lista av object. Beroende på SQL-frågan som man tar emot i parameter så kan ju objektet se lite olika ut.
        public static List<JObject> GetDataFromSqlServer(SqlConnection conn, string sql)
        {
            var result = new List<JObject>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var row = new JObject();

                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            string columnName = reader.GetName(i);
                            object value = reader.GetValue(i);

                            row[columnName] = value is DBNull
                                ? JValue.CreateNull()
                                : JToken.FromObject(value);
                        }

                        result.Add(row);
                    }
                }
            }
            return result;
        }

        public static List<string> GetDataFromSqlServerAsString(SqlConnection conn, string sql)
        {
            var result = new List<string>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        for (int i = 0; i < reader.FieldCount; i++)
                        {
                            result.Add(reader.GetValue(i).ToString());
                        }
                    }
                }
            }
            return result;
        }

        public static void PostDataToSqlServer(SqlConnection conn, string sql)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.ExecuteScalar();
            }
        }


        public static List<JObject> GetDataFromSalesforce(string soql, string token, string ocpkey, string apiurl)
        {
            List<JObject> allRecords = new List<JObject>();

            using (var client = new HttpClient())
            {
                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                string url = $"{apiurl}/salesforce/v1/query/?q=" + soql;


                while (!string.IsNullOrWhiteSpace(url))
                {
                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    string responseJson = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new Exception($"Kunne ikke hente Salesforce-brukere: {responseJson}");
                    }

                    var jo = JObject.Parse(responseJson);

                    if (jo["records"] is JArray records)
                    {
                        allRecords.AddRange(records.OfType<JObject>());
                    }

                    bool done = (bool)jo["done"]?.Value<bool>();

                    if (done)
                    {
                        url = null;
                    }
                    else
                    {
                        url = jo["nextRecordsUrl"]?.ToString();

                        if (string.IsNullOrWhiteSpace(url))
                        {
                            url = null;
                        }
                        else
                        {
                            url = MigrateAccount.BuildNextSalesforceUrl($"{apiurl}/salesforce/v1", url);
                        }
                    }


                }
                return allRecords;

            }
        }

        public static JObject GetDataFromSalesforceById(string table, string id, string token, string ocpkey, string apiurl)
        {
            using (var client = new HttpClient())
            {
                // === HEADERS ===
                try
                {
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                    // 👇 VIKTIG: Authorization SKAL settes slik
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                    string url = $"{apiurl}/salesforce/v1/sobjects/{table}/{id}";

                    string responseJson = client.GetStringAsync(url).Result;
                    var jo = JObject.Parse(responseJson);

                    return jo;
                }
                catch(Exception ex)
                {
                    return null;
                }
            }
        }

        public static bool PatchDataToSalesForce(string table, string id, Dictionary<string, string> body, string token, string apiUrl, string ocpKey)
        {

            if (body is null || body.Count == 0)
            {
                return false;
            }

            var requests = new List<object>();

            requests.Add(new
            {
                @method = "PATCH",
                url = $"/services/data/v62.0/sobjects/{table}/{id}",
                referenceId = $"{table.ToLower()}_{id}",
                body
            });

            var payload = new
            {
                allOrNone = true,
                compositeRequest = requests
            };

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(payload);

                var resp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"PATCH feilet: {resp.StatusCode} {respJson}");
                    return false;
                }

                return true;
            }
        }


        public static bool PatchDataToDataplattformen(object body, string token, string url, string ocpKey)
        {

            if (body is null)
            {
                return false;
            }

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(body);

                var resp = client.PutAsync($"{url}", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"Uppdatering feilet: {resp.StatusCode} {respJson}");
                    return false;
                }

                return true;
            }
        }

        public static string PostDataToSalesForce(string table, Dictionary<string, string> body, string token, string apiUrl, string ocpKey)
        {

            if (body is null || body.Count == 0)
            {
                return null;
            }

            var requests = new List<object>();


            requests.Add(new
            {
                @method = "POST",
                url = $"/services/data/v62.0/sobjects/{table}/",
                referenceId = $"{table.ToLower()}_{Guid.NewGuid().ToString().Substring(0, 8)}",
                body
            });

            var payload = new
            {
                allOrNone = true,
                compositeRequest = requests
            };

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(payload);

                var resp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"POST feilet: {resp.StatusCode} {respJson}");
                    return null;
                }

                using var doc = JsonDocument.Parse(respJson);

                string? id = doc.RootElement
                    .GetProperty("compositeResponse")[0]
                    .GetProperty("body")
                    .GetProperty("id")
                    .GetString();

                return id;
            }
        }

        public static string PostDataToSalesForce(List<object> compositeRequests, string token, string apiUrl, string ocpKey)
        {
            if (compositeRequests is null || compositeRequests.Count == 0)
                return null;

            var payload = new
            {
                allOrNone = false,
                compositeRequest = compositeRequests
            };

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(payload);
                var response = client.PostAsync($"{apiUrl.TrimEnd('/')}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;
                string responseJson = response.Content.ReadAsStringAsync().Result;

                if (!response.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"Composite POST feilet: {response.StatusCode} {responseJson}");
                    return null;
                }

                return responseJson;
            }
        }

        public static bool DeleteDataFromSalesforce(string table, string id, string token, string apiUrl, string ocpKey)
        {

            if (string.IsNullOrEmpty(id))
            {
                LogHelper.WriteLine($"Id saknas.");
                return false;
            }

            var requests = new List<object>();


            requests.Add(new
            {
                @method = "DELETE",
                url = $"/services/data/v62.0/sobjects/{table}/{id}",
                referenceId = $"{table.ToLower()}_{id}"
            });

            var payload = new
            {
                allOrNone = true,
                compositeRequest = requests
            };

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(payload);

                var resp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"DELETE feilet: {resp.StatusCode} {respJson}");
                    return false;
                }

                return true;
            }
        }

        public static Dictionary<string, string> PostMultipleDataToSalesForce(string table, List<object> payload, string token, string apiUrl, string ocpKey)
        {
            var request = new
            {
                allOrNone = true,
                compositeRequest = payload
            };

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(request);

                var resp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"POST feilet: {resp.StatusCode} {respJson}");
                    return null;
                }

                using var doc = JsonDocument.Parse(respJson);

                Dictionary<string, string> compositeResponse = new Dictionary<string, string>();

                try
                {
                    foreach (var response in doc.RootElement.GetProperty("compositeResponse").EnumerateArray())
                    {
                        string? referenceId = response.GetProperty("referenceId").GetString().Replace("account_", "");
                        string? id = response.GetProperty("body").GetProperty("id").GetString();
                        if (referenceId != null && id != null)
                        {
                            compositeResponse[referenceId] = id;
                        }
                    }
                }
                catch(Exception ex)
                {
                    LogHelper.WriteLine(respJson);
                    return null;
                }

                return compositeResponse;
            }
        }

        public static object GetSalesForceCompositeObject(string table, Dictionary<string, string> body)
        {

            if (body is null || body.Count == 0)
            {
                return null;
            }

            return new 
            {
                @method = "POST",
                url = $"/services/data/v62.0/sobjects/{table}/",
                referenceId = $"{table.ToLower()}_{body["CustomerID__c"]}",
                body
            };
        }

        // Get data from Dataplattformen
        public static List<JsonElement> GetCustomerFromDataplattformen(string ocpKey, string token, string url, string customerId, string companyId = "210")
        {

            var result = new List<JsonElement>();

            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                string baseUri = $"{url}/customerdataplatform/v1/Customers?customerId={customerId}&companyId={companyId}";

                string requestUri = baseUri;

                var response = client.GetAsync(requestUri).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                // Read JSON body
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var doc = JsonDocument.Parse(json);

                // PowerShell: $data += ConvertFrom-Json
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var element in doc.RootElement.EnumerateArray())
                        result.Add(element.Clone());
                }

            }

            return result;

        }

        public static JObject GetBuildingFromDataplattformenById(string ocpKey, string token, string url, string id, string companyId = "210")
        {
            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                string baseUri = $"{url}/buildingdataplatform/v1/Buildings/{id}";

                string requestUri = baseUri;

                var response = client.GetAsync(requestUri).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                // Read JSON body
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var doc = JObject.Parse(json);

                return doc;
            }
        }

        public static List<JsonElement> GetBuildingFromDataplattformenByBuildingId(string ocpKey, string token, string url, string prop, string buildingId, string companyId = "210")
        {

            var result = new List<JsonElement>();

            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                string baseUri = $"{url}/buildingdataplatform/v1/Buildings?{prop}={buildingId}&companyId={companyId}";

                string requestUri = baseUri;

                var response = client.GetAsync(requestUri).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                // Read JSON body
                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var doc = JsonDocument.Parse(json);

                // PowerShell: $data += ConvertFrom-Json
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var element in doc.RootElement.EnumerateArray())
                        result.Add(element.Clone());
                }

            }

            return result;

        }

        public static string? GetJsonString(JsonElement element, params string[] properties)
        {
            JsonElement current = element;

            foreach (var property in properties)
            {
                if (current.ValueKind != JsonValueKind.Object ||
                    !current.TryGetProperty(property, out current))
                {
                    return "-";
                }

                if (current.ValueKind == JsonValueKind.Null ||
                    current.ValueKind == JsonValueKind.Undefined)
                {
                    return "-";
                }
            }

            string returnval = current.ValueKind == JsonValueKind.String ? current.GetString() : current.ToString();

            if (string.IsNullOrEmpty(returnval))
                return "-";
            return returnval;
        }

        public static string? GetJsonStringOrNull(JsonElement element, params string[] properties)
        {
            JsonElement current = element;

            foreach (var property in properties)
            {
                if (current.ValueKind != JsonValueKind.Object ||
                    !current.TryGetProperty(property, out current))
                {
                    return null;
                }

                if (current.ValueKind == JsonValueKind.Null ||
                    current.ValueKind == JsonValueKind.Undefined)
                {
                    return null;
                }
            }

            string returnval = current.ValueKind == JsonValueKind.String ? current.GetString() : current.ToString();

            if (string.IsNullOrEmpty(returnval))
                return null;
            return returnval;
        }

        #region SQL_Server

        public static void SqlServer_Command(string sql, SqlConnection conn)
        {
            var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            // cmd.Parameters.Add(new SqlParameter("@customerId", customerId));
            cmd.ExecuteNonQuery();
        }


        #endregion SQL_Server
    }



}
