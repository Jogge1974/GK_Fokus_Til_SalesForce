using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    public class SfAccountLocal2
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string CustomerID__c { get; set; }
        public string CompanyRegistrationNumber__c { get; set; }
        public string errormsg { get; set; }
        public object createdt { get; set; }
        public object updatedt { get; set; }
        public string dp_row_id { get; set; }
        public string fk_row_id { get; set; }
        public string ExternalID__c { get; set; }
        public string costcenterno { get; set; }
        public string dpid { get; set; }
    }

    public static class FixTestAccounts
    {
        public static List<SfAccountLocal2> FindAndUpdateSfAccountIdByCustomerId(SqlConnection conn, OAuthConfig custoAuth, string apiUrl, string ocpKey)
        {

            var results = new List<SfAccountLocal2>();

            // ===== RASK variant (bulk): hent HELE SF-snapshotet én gang (som MigrateAccountData) og
            // reconciler lokalt med SET-baserte UPDATE-er, i stedet for én SOQL-spørring per kunde
            // (N+1 over HTTP, ~30k sekvensielle kall). Den gamle per-kunde-koden under er beholdt urørt. =====
            var swFast = Stopwatch.StartNew();
            try
            {
                MigrateAccount.PrestageSfCustomers(conn, apiUrl, ocpKey, MigrateAccount.GetSalesforceTokenProd());
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("PrestageSfCustomers feilet: " + ex.Message);
                return results;
            }

            int nMatched;
            int nNotFound;

            // 1) Konti som finnes i SF: sett Id/Name/ExternalID__c fra snapshotet, nullstill errormsg (kun endrede).
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE a SET a.Id = c.Id, a.Name = c.Name, a.ExternalID__c = c.ExternalID__c, a.errormsg = NULL, a.updatedt = SYSUTCDATETIME()
 FROM tbl_sf_accounts a
 INNER JOIN tbl_sf_customers c ON a.CustomerID__c = c.CustomerID__c COLLATE DATABASE_DEFAULT
 WHERE ISNULL(a.Id,'') COLLATE DATABASE_DEFAULT <> ISNULL(c.Id,'') COLLATE DATABASE_DEFAULT
    OR ISNULL(a.Name,'') COLLATE DATABASE_DEFAULT <> ISNULL(c.Name,'') COLLATE DATABASE_DEFAULT
    OR ISNULL(a.ExternalID__c,'') COLLATE DATABASE_DEFAULT <> ISNULL(c.ExternalID__c,'') COLLATE DATABASE_DEFAULT
    OR a.errormsg IS NOT NULL;";
                nMatched = cmd.ExecuteNonQuery();
            }

            // 2) Aktive kunder (paymentStatus=N) med lokal konto som IKKE finnes i SF: marker 'Private or Employee'.
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE a SET a.errormsg = 'Private or Employee', a.updatedt = SYSUTCDATETIME()
 FROM tbl_sf_accounts a
 WHERE NOT EXISTS (SELECT 1 FROM tbl_sf_customers c WHERE c.CustomerID__c = a.CustomerID__c)
   AND EXISTS (SELECT 1 FROM tbl_dP_customers d WHERE d.customerId = a.CustomerID__c AND d.paymentStatus = 'N')
   AND ISNULL(a.errormsg,'') <> 'Private or Employee';";
                nNotFound = cmd.ExecuteNonQuery();
            }

            swFast.Stop();
            LogHelper.WriteLine($"FindAndUpdateSfAccountId (bulk): {nMatched} oppdatert, {nNotFound} 'Private or Employee' — {swFast.Elapsed:hh\\:mm\\:ss}");
            return results;
            // ===== SLUTT rask variant. Gammel per-kunde-kode under er ureachable (beholdt for referanse). =====

            var customers = MigrateAccount.GetDPCustomersWithPaymentStatusN(conn);

            // Dim sfToken As String = GetSalesforceToken(custoAuth)
            string Sftoken = MigrateAccount.GetSalesforceTokenProd();
            var startTime2 = DateTime.Now;

            if (customers is null || customers.Count == 0)
            {
                return results;
            }

            // For Each cust In customers
            foreach (var cust in customers.OrderByDescending(c => c.Name))
            {

                if (cust.CustomerId == "2050929")
                {
                    Debug.Print("Kundematch");
                }

                if (DateTime.UtcNow - startTime2 >= TimeSpan.FromSeconds(3590d))
                {
                    Sftoken = MigrateAccount.GetSalesforceTokenProd();
                    startTime2 = DateTime.UtcNow;
                    LogHelper.WriteLine("New Token created");
                }
                // Sftoken = RefreshSalesforceTokenIfNeeded2(Sftoken, startTime2)
                string customerId = cust.CustomerId;

                if (string.IsNullOrWhiteSpace(customerId))
                {
                    continue;
                }

                SfAccountLocal2 localRow = null;

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"SELECT TOP (1) *
 FROM tbl_sf_accounts
 WHERE CustomerID__c = @customerId";

                    cmd.Parameters.AddWithValue("@customerId", customerId);

                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            localRow = new SfAccountLocal2()
                            {
                                Id = DbStr(r, "Id"),
                                Name = DbStr(r, "Name"),
                                CustomerID__c = DbStr(r, "CustomerID__c"),
                                CompanyRegistrationNumber__c = DbStr(r, "CompanyRegistrationNumber__c"),
                                errormsg = DbStr(r, "errormsg"),
                                createdt = DbObj(r, "createdt"),
                                updatedt = DbObj(r, "updatedt"),
                                dp_row_id = DbStr(r, "dp_row_id"),
                                fk_row_id = DbStr(r, "fk_row_id"),
                                ExternalID__c = DbStr(r, "ExternalID__c"),
                                costcenterno = DbStr(r, "costcenterno"),
                                dpid = DbStr(r, "dpid")
                            };
                        }
                    }
                }

                if (localRow is null)
                {
                    continue;
                }

                // If localRow Is Nothing OrElse
                // String.IsNullOrWhiteSpace(localRow.Id) OrElse
                // Not localRow.Id.StartsWith("001", StringComparison.OrdinalIgnoreCase) Then
                // LogHelper.WriteLine($"{localRow.CompanyRegistrationNumber__c}-{localRow.CustomerID__c} {localRow.Name} ikke i Salesforce.")
                // Continue For

                // End If

                try
                {
                    using (var client = new HttpClient())
                    {

                        client.DefaultRequestHeaders.Clear();
                        client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                        client.DefaultRequestHeaders.Add("Authorization", Sftoken);

                        string safeCustomerId = customerId.Replace("'", @"\'");
                        string soql = $"SELECT Id, ExternalID__c, Name, CustomerID__c FROM Account WHERE CustomerID__c = '{safeCustomerId}' LIMIT 1";

                        string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                        var response = client.GetAsync(url).GetAwaiter().GetResult();
                        string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        if (!response.IsSuccessStatusCode)
                        {
                            localRow.errormsg = responseText;
                            UpdateSfAccountIdResult(conn, localRow);
                            results.Add(localRow);
                            continue;
                        }

                        var root = JObject.Parse(responseText);
                        var records = root["records"];

                        if (records is null || records.Type != JTokenType.Array || !records.HasValues)
                        {

                            localRow.errormsg = "Private or Employee";
                            LogHelper.WriteLine($"{localRow.CompanyRegistrationNumber__c}-{localRow.CustomerID__c} {localRow.Name} Account not found in Salesforce.");
                            UpdateSfAccountIdResult(conn, localRow);
                            results.Add(localRow);
                            continue;
                        }

                        var rec = records[0];

                        string sfId = rec["Id"]?.ToString();
                        string sfExternalId = rec["ExternalID__c"]?.ToString();
                        string sfName = rec["Name"]?.ToString();
                        string sfCustomerId = rec["CustomerID__c"]?.ToString();

                        bool hasChanged = false;

                        if (!string.Equals(localRow.Id, sfId, StringComparison.OrdinalIgnoreCase))
                        {
                            localRow.Id = sfId;
                            hasChanged = true;
                        }

                        if (!string.Equals(localRow.ExternalID__c, sfExternalId, StringComparison.OrdinalIgnoreCase))
                        {
                            localRow.ExternalID__c = sfExternalId;
                            hasChanged = true;
                        }

                        if (!string.Equals(localRow.Name, sfName, StringComparison.Ordinal))
                        {
                            localRow.Name = sfName;
                            hasChanged = true;
                        }

                        if (!string.Equals(localRow.CustomerID__c, sfCustomerId, StringComparison.OrdinalIgnoreCase))
                        {
                            localRow.CustomerID__c = sfCustomerId;
                            hasChanged = true;
                        }

                        if (!string.IsNullOrWhiteSpace(localRow.errormsg))
                        {
                            localRow.errormsg = null;
                            hasChanged = true;
                        }

                        if (hasChanged)
                        {
                            LogHelper.WriteLine($"{localRow.CompanyRegistrationNumber__c}-{localRow.CustomerID__c} {localRow.Name} oppdatert.");
                            UpdateSfAccountIdResult(conn, localRow);
                        }
                        else
                        {
                            LogHelper.WriteLine($"{localRow.CompanyRegistrationNumber__c}-{localRow.CustomerID__c} {localRow.Name} Ok.");
                        }

                        results.Add(localRow);

                    }
                }

                catch (Exception ex)
                {
                    localRow.errormsg = ex.Message;
                    UpdateSfAccountIdResult(conn, localRow);
                    results.Add(localRow);
                }

            }

            return results;

        }
        private static void UpdateSfAccountIdResult(SqlConnection conn, SfAccountLocal2 row)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_accounts
 SET Id = @Id,
     Name = @Name,
     CustomerID__c = @CustomerID__c,
     ExternalID__c = @ExternalID__c,
     errormsg = @errormsg,
     updatedt = SYSUTCDATETIME()
 WHERE dpid = @dpid";

                cmd.Parameters.AddWithValue("@Id", DbVal(row.Id));
                cmd.Parameters.AddWithValue("@Name", DbVal(row.Name));
                cmd.Parameters.AddWithValue("@CustomerID__c", DbVal(row.CustomerID__c));
                cmd.Parameters.AddWithValue("@ExternalID__c", DbVal(row.ExternalID__c));
                cmd.Parameters.AddWithValue("@errormsg", DbVal(row.errormsg));
                cmd.Parameters.AddWithValue("@dpid", DbVal(row.dpid));

                cmd.ExecuteNonQuery();
            }

        }
        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static object DbObj(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name];
        }

        private static object DbVal(object value)
        {
            if (value is null)
                return DBNull.Value;
            return value;
        }
    }
}