using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{
    public class SfParentUpdateResult
    {
        public bool Success { get; set; }
        public string AccountId { get; set; }
        public string ParentId { get; set; }
        public string Message { get; set; }
    }

    public class SfParentReport
    {

        public string CompanyName { get; set; }
        public string CompanyRegistrationNumber { get; set; }
        public string CustomerId { get; set; }
        public string RowID { get; set; }

        public bool HasParent { get; set; }          // Finnes parent i kildedata?
        public string ParentSet { get; set; }           // Yes / No
        public string Status { get; set; }              // Success / Error / Created / Skipped etc.

        public string ParentCompanyName { get; set; }
        public string ParentCompanyRegistrationNumber { get; set; }
        public string ParentCustomerId { get; set; }
        public string ParentRowId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

    }

    static class ParentChild
    {
        public static void ExportToCsv(List<SfParentReport> reports, string filePath)
        {

            using (var writer = new System.IO.StreamWriter(filePath, false, Encoding.UTF8))
            {

                writer.WriteLine("RowID,CompanyName,CompanyRegistrationNumber,CustomerId,ParentSet,Status,ParentCompanyName,ParentRowID,ParentCompanyRegistrationNumber,ParentCustomerId,CreatedAt");

                foreach (var r in reports)
                {

                    string line = $"\"{r.RowID}\"," + $"\"{r.CompanyName}\"," + $"\"{r.CompanyRegistrationNumber}\"," + $"\"{r.CustomerId}\"," + $"\"{r.ParentSet}\"," + $"\"{r.Status}\"," + $"\"{r.ParentRowId}\"," + $"\"{r.ParentCompanyName}\"," + $"\"{r.ParentCompanyRegistrationNumber}\"," + $"\"{r.ParentCustomerId}\"," + $"{r.CreatedAt:yyyy-MM-dd HH:mm:ss}";

                    writer.WriteLine(line);

                }

            }

        }
        public static void CheckParentChild(SqlConnection conn, OracleConnection connection, string ocpkey, string baseurl)
        {
            var accounts = localAccount.GetAccountsByIdPrefix(conn, "001");
            var ParentRp = new List<SfParentReport>();
            foreach (var fp in accounts)
            {
                var Parent = oraAccounts.GetCustomersFromOracleByIdAndRowID(connection, fp.fk_row_id);
                var newLn = new SfParentReport()
                {
                    CompanyName = fp.Name,
                    CompanyRegistrationNumber = fp.CompanyRegistrationNumber__c,
                    CustomerId = fp.CustomerID__c,
                    HasParent = !string.IsNullOrEmpty(fp.fk_row_id),
                    ParentSet = Conversions.ToString(false),
                    Status = "Ikke i Fokus",
                    RowID = fp.fk_row_id ?? fp.dpid
                };
                foreach (var par in Parent)
                {
                    if (par.PartOfParent == "Y")
                    {
                        string MyFokusParent = par.HovedRowID;
                        if (string.IsNullOrEmpty(MyFokusParent))
                        {
                            LogHelper.WriteLine("Denne må opprettes som parent record: " + par.Forrentningspartner);
                            newLn.Status = "Must be created in SF to be a parent";
                            newLn.ParentCustomerId = par.HovedReskontro;
                            newLn.ParentCompanyName = par.Hovedkunde;
                            newLn.ParentCompanyRegistrationNumber = par.HovedOrgNo;
                            newLn.ParentRowId = par.HovedRowID;
                        }
                        else
                        {
                            var result = accounts.Where(a => (a.fk_row_id ?? "") == (MyFokusParent ?? "")).ToList();
                            if (result.Count > 0)
                            {
                                var Antall = GetParentChild(conn, fp.Id, result[0].Id);
                                if (Antall is null)
                                {
                                    LogHelper.WriteLine(" Child: " + fp.Name + " - " + fp.fk_row_id + " - Parent: " + result[0].Name + " - " + result[0].fk_row_id);
                                    newLn.ParentCustomerId = result[0].CustomerID__c;
                                    newLn.ParentCompanyName = result[0].Name;
                                    newLn.ParentCompanyRegistrationNumber = result[0].CompanyRegistrationNumber__c;
                                    newLn.ParentRowId = par.HovedRowID;
                                    var svaret = SetSfAccountParentAsync(ocpkey, fp.Id, result[0].Id);
                                    SaveParentChild(conn, svaret);
                                    newLn.Status = "Parent set";
                                    newLn.ParentSet = Conversions.ToString(true);
                                }
                                // newLn.ParentRowId = par.K_ID
                                else
                                {
                                    newLn.Status = "Parent already set";
                                    newLn.ParentSet = Conversions.ToString(true);
                                    newLn.ParentCustomerId = result[0].CustomerID__c;
                                    newLn.ParentCompanyName = result[0].Name;
                                    newLn.ParentCompanyRegistrationNumber = result[0].CompanyRegistrationNumber__c;
                                    newLn.ParentRowId = par.HovedRowID;
                                }
                            }
                            else
                            {
                                var svar = EnsureParentAccountIds(fp.CompanyRegistrationNumber__c, fp.CustomerID__c, ocpkey, baseurl);
                                if (string.IsNullOrEmpty(svar[0]))
                                {
                                    LogHelper.WriteLine("Denne må opprettes som parent record: " + par.Forrentningspartner);
                                    newLn.Status = "Must be created in SF to be a parent";
                                    newLn.ParentCustomerId = par.HovedReskontro;
                                    newLn.ParentCompanyName = par.Hovedkunde;
                                    newLn.ParentCompanyRegistrationNumber = par.HovedOrgNo;
                                    newLn.ParentRowId = par.HovedRowID;
                                }
                                else
                                {
                                    LogHelper.WriteLine(" Child: " + fp.Name + " - " + fp.fk_row_id + " - Parent: ");
                                    var svaret = SetSfAccountParentAsync(ocpkey, fp.Id, svar[0]);
                                    SaveParentChild(conn, svaret);
                                    newLn.Status = "Parent set";
                                    newLn.ParentSet = Conversions.ToString(true);
                                    newLn.ParentCustomerId = par.HovedReskontro;
                                    newLn.ParentCompanyName = par.Hovedkunde;
                                    newLn.ParentCompanyRegistrationNumber = par.HovedOrgNo;
                                    newLn.ParentRowId = par.HovedRowID;
                                }

                            }
                        }
                    }
                    else
                    {
                        LogHelper.WriteLine(" -- No parent : " + par.Forrentningspartner);
                        newLn.Status = "No parent";
                    }
                }
                ParentRp.Add(newLn);
                // If P > 0 Then

                // Dim Resultid = EnsureParentAccountIds(fp.CompanyRegistrationNumber__c, fp.CustomerID__c, ocpkey, baseurl, localLookup)
                // SetSfAccountParentAsync(ocpkey, fp.Id, Resultid(0))
                // End If
            }
            ExportToCsv(ParentRp, System.IO.Path.Combine(LoggerFactory.ReportDirectory, "parent_report.csv"));
        }
        public static SfParentUpdateResult SetSfAccountParentAsync(string ocpKey, string accountId, string parentAccountId)
        {

            string instanceUrl = "https://gk-api.azure-api.net/salesforce/v1";
            string url = $"{instanceUrl}/sobjects/Account/{accountId}";

            using (var client = new HttpClient())
            {

                // --- Headers ---
                string Token = MigrateAccount.GetSalesforceTokenProd();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);

                // --- Payload ---
                var payloadObj = new { ParentId = parentAccountId };

                string json = JsonSerializer.Serialize(payloadObj);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                try
                {
                    var request = new HttpRequestMessage(new HttpMethod("PATCH"), url);
                    request.Content = content;

                    var response = client.SendAsync(request).GetAwaiter().GetResult();

                    if (response.IsSuccessStatusCode)
                    {
                        return new SfParentUpdateResult()
                        {
                            Success = true,
                            AccountId = accountId,
                            ParentId = parentAccountId,
                            Message = "ParentId updated successfully"
                        };
                    }

                    // --- Les Salesforce-feil ---
                    string errorContent = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    string msg = errorContent;

                    try
                    {
                        var doc = JsonDocument.Parse(errorContent);

                        if (doc.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            var firstError = doc.RootElement[0];
                            string errorCode = firstError.GetProperty("errorCode").GetString();
                            string errorMsg = firstError.GetProperty("message").GetString();

                            msg = $"Salesforce error {errorCode}: {errorMsg}";
                        }
                    }
                    catch
                    {
                        // behold original message hvis parsing feiler
                    }

                    return new SfParentUpdateResult()
                    {
                        Success = false,
                        AccountId = accountId,
                        ParentId = parentAccountId,
                        Message = msg
                    };
                }

                catch (Exception ex)
                {

                    return new SfParentUpdateResult()
                    {
                        Success = false,
                        AccountId = accountId,
                        ParentId = parentAccountId,
                        Message = ex.Message
                    };

                }

            }

        }
        public static void SaveParentChild(SqlConnection conn, SfParentUpdateResult result)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = "MERGE tbl_sf_parentChild AS tgt " + "USING (SELECT @AccountId AS AccountId, @ParentId AS ParentId, @Success AS Success, @Message AS Message) AS src(AccountId, ParentId, Success, Message) " + "ON tgt.AccountId = src.AccountId AND tgt.ParentId = src.ParentId " + "WHEN MATCHED THEN UPDATE SET " + "Success = src.Success, " + "Message = src.Message, " + "CreatedAt = GETDATE() " + "WHEN NOT MATCHED THEN INSERT (AccountId, ParentId, Success, Message) " + "VALUES (src.AccountId, src.ParentId, src.Success, src.Message);";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@AccountId", string.IsNullOrEmpty(result.AccountId) ? global::System.DBNull.Value : result.AccountId);
                cmd.Parameters.AddWithValue("@ParentId", string.IsNullOrEmpty(result.ParentId) ? global::System.DBNull.Value : result.ParentId);
                cmd.Parameters.AddWithValue("@Success", result.Success ? 1 : 0);
                cmd.Parameters.AddWithValue("@Message", string.IsNullOrEmpty(result.Message) ? global::System.DBNull.Value : result.Message);

                cmd.ExecuteNonQuery();

            }

        }
        public static SfParentUpdateResult GetParentChild(SqlConnection conn, string accountId, string parentId)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = "SELECT AccountId, ParentId, Success, Message " + "FROM tbl_sf_parentChild " + "WHERE AccountId = @AccountId AND ParentId = @ParentId";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@AccountId", string.IsNullOrEmpty(accountId) ? global::System.DBNull.Value : accountId);
                cmd.Parameters.AddWithValue("@ParentId", string.IsNullOrEmpty(parentId) ? global::System.DBNull.Value : parentId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (reader.Read())
                    {

                        return new SfParentUpdateResult()
                        {
                            AccountId = reader["AccountId"].ToString(),
                            ParentId = reader["ParentId"].ToString(),
                            Success = Convert.ToInt32(reader["Success"]) == 1,
                            Message = reader["Message"].ToString()
                        };

                    }

                }
            }

            return null;

        }
        public static List<string> EnsureParentAccountIds(string companyRegNo, string customerId, string ocpkey, string baseurl)
        {

            string key = companyRegNo + "|" + customerId;


            // 2️⃣ Sjekk Salesforce (kun Id)
            var sfIds = GetAccountByCompanyAndCustomer(companyRegNo, customerId, ocpkey, baseurl);

            if (sfIds is not null && sfIds.Count > 0)
            {
                return sfIds;
            }

            // 3️⃣ Ikke funnet → Opprett
            string newId = "";
            // SalesforceService.CreateAccountAndReturnId(companyRegNo, customerId)

            return new List<string>() { newId };

        }

        public static List<string> GetAccountByCompanyAndCustomer(string companyRegNo, string customerId, string ocpkey, string baseurl)
        {
            var http = new HttpClient();
            string soql = $"SELECT Id, Name, CompanyRegistrationNumber__c, CustomerID__c " + $"FROM Account " + $"WHERE CompanyRegistrationNumber__c = '{companyRegNo}' " + $"AND CustomerID__c = '{customerId}' " + $"LIMIT 1";

            string url = $"{baseurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            string Token = MigrateAccount.GetSalesforceTokenProd();
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var obj = JObject.Parse(json);

            var result = new List<string>();

            foreach (var rec in obj["records"])
            {
                string Id = rec["id"]?.ToString();
                if (!string.IsNullOrEmpty(Id))
                {
                    result.Add(Id);
                }
            }

            return result;
        }
    }
}