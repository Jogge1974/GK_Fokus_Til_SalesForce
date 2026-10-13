using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
// === ServiceNext build 2026-08-13-A — nyeste kode; verifiser mot siste git-commit ===
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class PutAccount
    {

        public static JArray GetDPCustomer(string custid, string ocpkey, string token, string url)
        {

            string uri = url + "/customerdataplatform/v1/Customers?CustomerId=" + custid + "&companyId=210";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.TryAddWithoutValidation("api-version", "1");
                client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + token);

                string responseJson = client.GetStringAsync(uri).Result;

                // Samme som Invoke-RestMethod → PowerShell-object
                var result = JArray.Parse(responseJson);
                return result;
                // Dim result As JObject =
                // JObject.Parse(responseJson)

                // Return result
            }

        }
        public static string Get_CurrentUtcDateTime()
        {
            var currentDateTime = DateTime.UtcNow;
            return currentDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz");
        }
        private static string SafeString(object value)
        {

            if (value is null || ReferenceEquals(value, DBNull.Value))
            {
                return "";
            }

            return value.ToString().Trim();

        }
        public static void UpdateDP_OwnerID(string customerId, string kam, SqlConnection conn, string ocpkey, string token, string apiurl, string sourceOcpKey, string sourceToken, string sourceUrl)
        {

            // --- tilsvarer PowerShell ---
            var prodkeys = dpUtil.Main2("prod");
            string url = sourceUrl; // kunde-info (kilde-mal for PUT) hentes alltid fra dP PROD, uavhengig av skrive-mål (apiurl)

            var rp = new List<object>();
            int cnt = 0;

            var custdata = GetAccounts.Get_SFAccountByCustomerSFID(customerId, conn);

            var dpCust = GetAccounts.Get_dPCustomerByReskontro(conn, custdata.CustomerID__c);

            // If custdata IsNot Nothing AndAlso custdata.Count > 0 Then

            // If dpCust Is Nothing OrElse dpCust.Count = 0 Then
            if (dpCust is null)
            {
                throw new Exception("dpCust is empty");
            }

            // Dim custObj As JObject = CType(dpCust(0), JObject)
            var OwnerToken = MigrateAccount.Get_SFUserFromOwnerid(custdata.Ownerid, conn, token, ocpkey, apiurl);
            string existingOwner = dpCust["ownerId"] is DBNull ? null : dpCust["ownerId"].ToString();
            // Dim existingOwner As String = dpCust("ownerid")
            bool hasChanged = false;
            string kamNumeric = kam is null ? null : kam;

            if ((existingOwner ?? "") != (kamNumeric ?? ""))
            {
                // custObj("ownerId") = kamNumeric
                // dpCust("ownerid") = kamNumeric
                hasChanged = true;
            }

            JObject ext;


            // --- hent / opprett externalSystemIds ---
            // Dim custObj As JObject = CType(dpCust("externalSystemIds"), JObject)

            string industryToken;

            if (!string.IsNullOrWhiteSpace(custdata.Industry) && !string.Equals(custdata.Industry.Trim(), ReferenceEquals(dpCust["industry"], DBNull.Value) || dpCust["industry"] is null ? "" : dpCust["industry"].ToString().Trim(), StringComparison.OrdinalIgnoreCase))
            {
                industryToken = custdata.Industry;
                hasChanged = true;
            }
            else
            {
                if (dpCust.IsNull("Industry") || string.IsNullOrWhiteSpace(dpCust["Industry"].ToString()))
                {
                    dpCust["Industry"] = "";
                    hasChanged = true;
                }
                industryToken = Conversions.ToString(dpCust["industry"]);
            }



            var custObj = JObject.Parse(dpCust["externalSystemIds"].ToString());
            string existingSfId = custObj["Salesforce"] is not null && custObj["Salesforce"].Type != JTokenType.Null ? custObj["Salesforce"].ToString() : null;

            if ((existingSfId ?? "") != (custdata.ExternalID__c ?? ""))
            {
                custObj["Salesforce"] = custdata.ExternalID__c;
                hasChanged = true;
            }

            string utcNow = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ");
            if (hasChanged)
            {
                // Skriv kun til mål-miljøet (dP TEST/PROD via apiurl) hvis kunden faktisk finnes der.
                // Lokal cache (tbl_dp_customers_target, fylt én gang pr. kjøring i MigrateAccountData) i stedet
                // for live per-kunde-oppslag mot dP – langt raskere når mange kunder har endringer.
                var swCheck = Stopwatch.StartNew();
                bool existsInTarget = MigrateAccount.DPCustomerExistsInTargetLocal(conn, custdata.CompanyRegistrationNumber__c, custdata.CustomerID__c);
                swCheck.Stop();
                MigrateAccount.AddTiming("UDO-CheckExistsTarget", swCheck.ElapsedMilliseconds);
                if (!existsInTarget)
                {
                    LogHelper.WriteLine($" - Hopper over (finnes ikke i mål-miljø dP): Reskontro={custdata.CustomerID__c}");
                    return;
                }

                // Dim token As String = RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey)
                var swSource = Stopwatch.StartNew();
                var dpCust3 = GetDPCustomer(custdata.CustomerID__c, sourceOcpKey, sourceToken, url);
                swSource.Stop();
                MigrateAccount.AddTiming("UDO-FetchSourceProd", swSource.ElapsedMilliseconds);
                JObject custObj3 = (JObject)dpCust3[0];
                if (kamNumeric is null)
                {
                    kamNumeric = "dummy@gk.no";
                }

                custObj3["Industry"] = new JValue(industryToken ?? "");
                custObj3["ownerId"] = kamNumeric;
                custObj3["updatedBy"] = "FokusMigration";
                custObj3["updatedAtUtc"] = utcNow;
                custObj3["UpsertedBy"] = "FokusMigration_NoEvent";
                custObj3["UpsertedAtUtc"] = utcNow;
                // LogHelper.Write($" {custObj3("externalSystemIds").ToString()}")
                // LogHelper.WriteLine($" - Owner: {kamNumeric} : Updated : {utcNow} Reskontro: {custObj3("customerId").ToString()}")
                if (custObj3["externalSystemIds"] is null || custObj3["externalSystemIds"].Type == JTokenType.Null)
                {
                    ext = new JObject();
                    custObj3["externalSystemIds"] = ext;
                    hasChanged = true;
                }
                else
                {
                    ext = custObj3["externalSystemIds"] as JObject;
                    if (ext is null)
                    {
                        // hvis noe er galt (array/string) – overskriv kontrollert
                        ext = new JObject();
                        custObj3["externalSystemIds"] = ext;
                        hasChanged = true;
                    }
                }

                // --- sjekk Salesforce-verdi ---
                string existingSfId2 = ext["Salesforce"] is not null ? ext["Salesforce"].ToString() : null;

                if ((existingSfId2 ?? "") != (custdata.ExternalID__c ?? ""))
                {
                    ext["Salesforce"] = custdata.ExternalID__c;
                    hasChanged = true;
                }

                // If dpCust("ownerId")?.ToString() <> kam Then
                // dpCust("ownerID") = kam
                // End If



                // Dim ext = dpCust("externalSystemIds")

                // If ext Is Nothing OrElse ext.Type = JTokenType.Null Then
                // ext = New JObject()
                // dpCust("externalSystemIds") = ext
                // End If

                // If ext("Salesforce") Is Nothing Then
                // ext("Salesforce") = custdata.ExternalID__c
                // Else
                // ext("Salesforce") = custdata.ExternalID__c
                // End If

                // ' --- metadata (samme som PS) ---
                // dpCust("updatedBy") = "FokusMigration"
                // dpCust("updatedAtUtc") = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")
                // dpCust("UpsertedBy") = "FokusMigration_NoEvent"
                // dpCust("UpsertedAtUtc") = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")

                // --- send tilbake ---

                JObject custObj2 = null;

                if (dpCust3 is JArray)
                {
                    var arr = dpCust3;

                    if (arr.Count == 0)
                    {
                        throw new Exception("DP customer array is empty");
                    }

                    custObj2 = (JObject)arr[0];
                }

                else
                {
                    throw new Exception("dpCust is neither JObject nor JArray");
                }

                string body = custObj2.ToString(Newtonsoft.Json.Formatting.None);

                // Dim body As String = dpCust.ToString(Newtonsoft.Json.Formatting.None)
                var swPut = Stopwatch.StartNew();
                bool ok = Put_CustomerAsync(body, token, prodkeys, ocpkey, apiurl);
                swPut.Stop();
                MigrateAccount.AddTiming("UDO-PutTarget", swPut.ElapsedMilliseconds);
            }
            else
            {
                LogHelper.WriteLine($" {dpCust["externalSystemIds"].ToString()} Owner: {dpCust["ownerId"].ToString()} Updated: {dpCust["updatedAtUtc"].ToString()} Reskontro: {dpCust["customerid"].ToString()}");
            }

            // --- eksport CSV ---
            string timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            string rppath = System.IO.Path.Combine(LoggerFactory.ReportDirectory, "CustomerToDP_" + timestamp + ".txt");

            // ExportCsv(rp, rppath)

        }

        public static bool Put_CustomerAsync(string p_body, string p_token, IEnumerable<object> p_keys, string ocpkey, string apiurl)
        {

            try
            {
                // Finn URL fra keys (customer_put)
                var lv_url = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "customer_put", false));

                // Finn OCP key
                var ocp = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "OcpApimSubscriptionKey", false));

                if (lv_url is null || ocp is null)
                {
                    throw new Exception("Mangler required keys (customer_put / OcpApimSubscriptionKey)");
                }

                string url = $"{apiurl}/customerdataplatform/v1/customers/Upsert";
                // Dim ocpKey As String = ocp.keyvalue

                using (var client = new HttpClient())
                {

                    // Headers (1–1)
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + p_token);

                    var content = new StringContent(p_body, Encoding.UTF8, "application/json");

                    // PUT
                    var response = client.PutAsync(url, content).Result;

                    response.EnsureSuccessStatusCode();

                    // Les respons (samme som Invoke-RestMethod)
                    string responseJson = response.Content.ReadAsStringAsync().Result;

                    // Parse respons (for å hente id hvis ønskelig)
                    var json = JObject.Parse(responseJson);
                    string lv_Tag = json["id"]?.ToString();

                    return true;
                }
            }

            catch (System.Net.WebException ex)
            {
                LogHelper.WriteLine(ex.Message);
                return false;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                return false;
            }

        }

        public static bool UpdateCustomerWithSalesforceId(string p_body, string p_token, IEnumerable<object> p_keys, string ocpkey, string apiurl)
        {

            try
            {
                // Finn URL fra keys (customer_put)
                var dp_url = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "customer_put", false));

                // Finn OCP key
                var ocp = p_keys.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).keyname, "OcpApimSubscriptionKey", false));

                if (dp_url is null || ocp is null)
                {
                    throw new Exception("Mangler required keys (customer_put / OcpApimSubscriptionKey)");
                }

                string url = $"{apiurl}/customerdataplatform/v1/customers/Upsert";
                // Dim ocpKey As String = ocp.keyvalue

                using (var client = new HttpClient())
                {

                    // Headers (1–1)
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", ocpkey);
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + p_token);

                    var content = new StringContent(p_body, Encoding.UTF8, "application/json");

                    // PUT
                    var response = client.PutAsync(url, content).Result;

                    response.EnsureSuccessStatusCode();

                    // Les respons (samme som Invoke-RestMethod)
                    string responseJson = response.Content.ReadAsStringAsync().Result;

                    // Parse respons (for å hente id hvis ønskelig)
                    var json = JObject.Parse(responseJson);
                    string lv_Tag = json["id"]?.ToString();

                    return true;
                }
            }

            catch (System.Net.WebException ex)
            {
                LogHelper.WriteLine(ex.Message);
                return false;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                return false;
            }

        }
    }
}