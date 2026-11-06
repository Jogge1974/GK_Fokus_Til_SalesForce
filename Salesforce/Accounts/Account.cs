using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-20-A — nyeste kode; verifiser mot siste git-commit ===
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MigrateFokusToSF
{

    static class Account
    {

        public static JArray GetAccountByIds(string ids, string token, string ocpkey, string apiurl)
        {
            //string token2 = GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                string url = $"{apiurl}/salesforce/v1/query/?q=" + "SELECT Id,Name,CustomerID__c, IsPersonAccount, ExternalID__c, CompanyRegistrationNumber__c FROM Account WHERE CustomerId__c IN (" + ids + ") LIMIT 200";

                string responseJson = client.GetStringAsync(url).Result;
                var jo = JObject.Parse(responseJson);

                // PowerShell: if ($response.count -gt 0) { return $response.records }
                JArray records = jo["records"] as JArray;

                if (records is not null && records.Count > 0)
                {
                    return records;
                }
            }

            return null;

        }


        public static List<TempKunder> GetDataFrom_tbl_temp_privatkunder(SqlConnection conn)
        {
            //string query = @"SELECT * FROM tbl_temp_privatkunder where len(kundnr) > 0 and klar = 2";
            string query = @"SELECT * FROM tbl_temp_privatkunder where len(kundnr) > 0 and klar = 3 and status='N'";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            // cmd.Parameters.Add(new SqlParameter("@customerId", customerId));

            var reader = cmd.ExecuteReader();

            List<TempKunder> result = new List<TempKunder>();

            while (reader.Read())
            {
                result.Add(new TempKunder()
                {
                    Kundnr = reader["kundnr"].ToString(),
                    Kundnamn = reader["kundnamn"].ToString(),
                    paymentTermsId = reader["paymentTermsId"] is DBNull ? null : reader["paymentTermsId"].ToString(),
                    salesforce_dp_id = reader["salesforce_dp_id"] is DBNull ? null : reader["salesforce_dp_id"].ToString()
                });
            }

            reader.Close();
            return result;

        }

        public static List<TempKunder> GetDataFrom_tbl_temp_privatkunder_extra(SqlConnection conn)
        {
            const string query = @"SELECT p.kundnr, p.kundnamn, p.salesforceId
                                   FROM tbl_temp_privatkunder p WHERE p.kundnr <> '' AND (p.klar is not null and p.klar < 2) AND p.status = 'N'";

            var result = new List<TempKunder>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = query;
                cmd.CommandTimeout = 300;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new TempKunder()
                        {
                            Kundnr = reader["kundnr"].ToString(),
                            Kundnamn = reader["kundnamn"].ToString(),
                            salesforceId = reader["salesforceId"].ToString()
                        });
                    }
                }
            }

            return result;

        }

        public static List<DpUsers> GetDpUsers(SqlConnection conn)
        {
            string sql = "SELECT customerId, ownerId, salesforceIdReferences FROM tbl_dp_user";
            List<JObject> dpUsersJson = Utilities.GetDataFromSqlServer(conn, sql);

            List<DpUsers> result = new List<DpUsers>();
            foreach(JObject dpUser in dpUsersJson)
            {
                result.Add(new DpUsers()
                {
                    CustomerId = dpUser["customerId"].ToString(),
                    OwnerId = dpUser["ownerId"].ToString(),
                    SalesforceId = dpUser["salesforceIdReferences"].ToString(),

                });
            }
            return result;

        }


        private static bool PatchDataToSalesForce(string table, string id, Dictionary<string, string> body, string token, string apiUrl, string ocpKey)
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

                JObject obj = JObject.Parse(respJson);

                var errors = obj
                    .SelectTokens("$..body[*]")
                    .OfType<JObject>()
                    .Where(x => x["errorCode"] != null);

                bool errorval = false;
                foreach (var error in errors)
                {
                    string? errorCode = error["errorCode"]?.ToString();
                    string? message = error["message"]?.ToString();

                    Console.WriteLine($"ErrorCode: {errorCode}");
                    Console.WriteLine($"Message: {message}");

                    errorval = true;
                }

                if (errorval)
                    return false;

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"PATCH feilet: {resp.StatusCode} {respJson}");
                    return false;
                }
                return true;
            }
        }

        private static JObject PatchDataToSalesForceWithMiltipleRequests(string table, string id, List<object> requests, string token, string apiUrl, string ocpKey)
        {
            var payload = new
            {
                allOrNone = false,
                compositeRequest = requests
            };

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                string json = JsonConvert.SerializeObject(payload);

                var resp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                JObject obj = JObject.Parse(respJson);

                return obj;
            }
        }

        public static void SaveSfUser(SqlConnection conn, string upn, string sfUserId)
        {

            if (string.IsNullOrWhiteSpace(upn))
                return;
            if (string.IsNullOrWhiteSpace(sfUserId))
                return;

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"MERGE tbl_sf_user AS tgt
USING (SELECT @upn AS upn, @sf_userid AS sf_userid) AS src(upn, sf_userid)
ON tgt.upn = src.upn
WHEN MATCHED THEN UPDATE SET
    sf_userid = src.sf_userid
WHEN NOT MATCHED THEN INSERT (upn, sf_userid)
    VALUES (src.upn, src.sf_userid);";

                cmd.Parameters.AddWithValue("@upn", upn.Trim());
                cmd.Parameters.AddWithValue("@sf_userid", sfUserId.Trim());

                cmd.ExecuteNonQuery();

            }

        }


        public static void UpdateAccountCustomerId(string token, string apiUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<TempKunder> tempKunderList = GetDataFrom_tbl_temp_privatkunder(conn);
                int iTotal = 0;
                for (int i = 0; i < tempKunderList.Count; i += 200)
                {
                    string ids = string.Join(",", tempKunderList.Skip(i).Take(200).Select(k => $"'{k.Kundnr}'"));
                    var salesforceAccounts = GetAccountByIds(ids, token, ocpkey, apiUrl);

                    if(salesforceAccounts != null)
                    {
                        List<object> requests = new List<object>();
                        Dictionary<string, string> data = new Dictionary<string, string>();

                        foreach (var account in salesforceAccounts)
                        {
                            iTotal++;

                            //Patch PaymentTersId
                            TempKunder tempKund = tempKunderList.FirstOrDefault(k => k.Kundnr == account["CustomerID__c"]?.ToString());
                            if(tempKund != null && tempKund.paymentTermsId != null)
                            {
                                string paymentCondition = account["PaymentCondition__c"]?.ToString();
                                string id = account["Id"]?.ToString();

                                if (paymentCondition != tempKund.paymentTermsId)
                                {
                                    data["PaymentCondition__c"] = tempKund.paymentTermsId;
                                }

                                requests.Add(new
                                {
                                    @method = "PATCH",
                                    url = $"/services/data/v62.0/sobjects/Account/{id}",
                                    referenceId = $"account_{id}",
                                    body = data
                                });
                                
                                if(requests.Count == 20 || (requests.Count > 0 && iTotal == tempKunderList.Count))
                                {
                                    JObject svar = PatchDataToSalesForceWithMiltipleRequests("Account", id, requests, token, apiUrl, ocpkey);

                                    foreach (var item in svar["compositeResponse"] ?? new JArray())
                                    {
                                        int statusCode = item["httpStatusCode"]?.Value<int>() ?? 0;

                                        if (statusCode < 200 || statusCode >= 300)
                                        {
                                            LogHelper.WriteLine($"Fel för Account: {item["referenceId"]} - HTTP {statusCode} - {item["body"].ToString()}");
                                        }
                                    }

                                    requests.Clear();
                                }

                                data.Clear();

                                if (iTotal % 100 == 0)
                                    LogHelper.WriteLine($"{iTotal}/{tempKunderList.Count} processat.");
                            }

                            

                            //Dictionary<string, string> data = new Dictionary<string, string>();
                            //data["CustomerID__c"] = $"X{customerId}";

                            //bool valid = !string.IsNullOrEmpty(account["CompanyRegistrationNumber__c"]?.ToString()) && account["CompanyRegistrationNumber__c"].ToString().All(char.IsDigit) && account["CompanyRegistrationNumber__c"].ToString().Any(c => c != '0');
                            //if (!valid)
                            //{
                            //    data["CompanyRegistrationNumber__c"] = "";
                            //}


                            ////Patch CustomerID__c i Salesforce genom att lägga till X till customerID__c för att undvika dubbletter
                            //string customerId = account["CustomerID__c"]?.ToString();
                            //string id = account["Id"]?.ToString();
                            //bool isPersonAccount = account["IsPersonAccount"]?.ToObject<bool>() ?? false;   

                            //if(isPersonAccount)
                            //{
                            //    LogHelper.WriteLine($"Redan privat: {customerId}");
                            //    //LogHelper.WriteLine($"SfId: {id} med CustomerID__c: {customerId} är redan privat");
                            //    continue;
                            //}

                            //Dictionary<string, string> data = new Dictionary<string, string>();
                            //data["CustomerID__c"] = $"X{customerId}";

                            //bool valid = !string.IsNullOrEmpty(account["CompanyRegistrationNumber__c"]?.ToString()) && account["CompanyRegistrationNumber__c"].ToString().All(char.IsDigit) && account["CompanyRegistrationNumber__c"].ToString().Any(c => c != '0');
                            //if (!valid)
                            //{
                            //    data["CompanyRegistrationNumber__c"] = "";
                            //}

                            //bool svar = PatchDataToSalesForce("Account", id, data, token, apiUrl, ocpkey);
                            //if (svar)
                            //    LogHelper.WriteLine($"Uppdaterat {id} till CustomerID__c: X{customerId}");
                            //else
                            //{
                            //    LogHelper.WriteLine($"Fel. Gick inte uppdatera {id}");
                            //}

                            //if (!string.IsNullOrEmpty(customerId) && !string.IsNullOrEmpty(id))
                            //{
                            //    using (var cmd = conn.CreateCommand())
                            //    {
                            //        cmd.CommandText = $"UPDATE tbl_sf_accounts SET Id = '{id}', CustomerID__c = 'X{customerId}' WHERE CustomerID__c = '{customerId}'";
                            //        cmd.ExecuteNonQuery();
                            //        cmd.CommandText = $"UPDATE tbl_temp_privatkunder SET klar = 1 WHERE kundnr = '{customerId}'";
                            //        cmd.ExecuteNonQuery();
                            //    }
                            //}
                        }
                    }

                }

                LogHelper.WriteLine($"{iTotal}/{tempKunderList.Count}. Klar.");

            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static void InsertAccountCustomer(string token_sf, string token_dp, string apiUrl_sf, string apiUrl_dp, string ocpkey_sf, string ocpkey_dp, SqlConnection conn)
        {
            try
            {
                List<TempKunder> tempKunderList = GetDataFrom_tbl_temp_privatkunder_extra(conn);
                List<object> customers = new List<object>();

                int counter = 0;
                int foreachcounter = 0;
                List<JObject> tbl_dp_customers = Utilities.GetDataFromSqlServer(conn, "select * from tbl_dp_customers");

                foreach (var kund in tempKunderList)
                {
                    bool jumpover = false;
                    foreachcounter++;
                    // 🔄 Refresh Salesforce-token vart 500:e kund
                    if (foreachcounter % 500 == 0)
                    {
                        token_sf = MigrateAccount.GetSalesforceTokenProd();
                    }

                    string soql = $"SELECT Id, CustomerID__c, IsPersonAccount FROM Account WHERE CustomerID__c = '{kund.Kundnr}'";
                    List<JObject> salesforceAccounts = Utilities.GetDataFromSalesforce(soql, token_sf, ocpkey_sf, apiUrl_sf);

                    if (salesforceAccounts != null)
                    {
                        foreach (var account in salesforceAccounts)
                        {
                            bool isPersonAccount = account["IsPersonAccount"]?.ToObject<bool>() ?? false;

                            if (isPersonAccount)
                            {
                                LogHelper.WriteLine($"Redan privat: {kund.Kundnr}");
                                Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=2, salesforceId='{account["Id"]?.ToString()}' where kundnr='{kund.Kundnr}'", conn);
                            }
                            else
                            {
                                LogHelper.WriteLine($"Denna kund {kund.Kundnr} verkar vara en bedriftskund. Vi behöver uppdatera med X till kundnumret");
                            }
                        }
                    }
                    else
                    {
                        //List<JsonElement> dp_kUNDS = Utilities.GetCustomerFromDataplattformen(ocpkey_dp, token_dp, apiUrl_dp, kund.Kundnr);
                        //var dp_kund = dp_kUNDS.FirstOrDefault();
                        //string json = dp_kund.GetRawText();

                        JObject? dp_customer = tbl_dp_customers.FirstOrDefault(x => x["customerId"].ToString() == kund.Kundnr);

                        Dictionary<string, string> data = new Dictionary<string, string>();
                        
                        if(dp_customer == null)
                        {
                            LogHelper.WriteLine($"Ingen kund hittades i Dataplattformen för kundnummer: {kund.Kundnr}");
                            //continue;
                            jumpover = true;

                        }

                        //Get Owner (Kundeansvarlig)
                        if (apiUrl_sf.Contains("test"))
                        {
                            data["OwnerId"] = "005Sh000005LzSDIA0";  //Test: GK Koordinator
                        }
                        else
                        {
                            string ownerId = dp_customer["ownerId"].ToString();
                            if (string.IsNullOrEmpty(ownerId))
                            {
                                data["OwnerId"] = "005Sh000005LzSDIA0";  //GK Koordinator
                            }
                            //if (string.IsNullOrEmpty(kund.salesforceId))
                            //{
                            //    data["OwnerId"] = "005Sh000005LzSDIA0";  //Test: GK Koordinator
                            //}
                            else
                            {
                                //Hämta SalesForceId:t för Kundansvarig
                                List<JObject> kundansvariga = Utilities.GetDataFromSqlServer(conn, $"select sf_userId from tbl_sf_user where upn='{ownerId}'");
                                if(kundansvariga.Count == 0)
                                {
                                    LogHelper.WriteLine($"Ingen kundansvarig hittades i tbl_sf_user för upn: {ownerId}. Kolla denna och kör om. Ingen uppdatering av kunden görs.");
                                    //continue;
                                    jumpover = true;
                                }
                                else if (kundansvariga.Count > 1)
                                {
                                    LogHelper.WriteLine($"Flera kundansvariga hittades i tbl_sf_user för upn: {ownerId}. Kolla denna och kör om. Ingen uppdatering av kunden görs.");
                                    //continue;
                                    jumpover = true;
                                }
                                else
                                {
                                    JObject kundansvarig = kundansvariga.First();
                                    string sf_ownerId = kundansvarig["sf_userId"].ToString();
                                    if (string.IsNullOrEmpty(sf_ownerId))
                                    {
                                        LogHelper.WriteLine($"Kundansvarig har inget SalesForceId i tbl_sf_user. Gäller upn: {ownerId}. Kolla denna och kör om. Ingen uppdatering av kunden görs.");
                                        //continue;
                                        jumpover = true;
                                    }

                                    data["OwnerId"] = sf_ownerId;

                                }
                            }
                        }

                        var addressJson = dp_customer["address"].ToString();
                        var address = string.IsNullOrWhiteSpace(addressJson) ? null : JObject.Parse(addressJson);
                        var contactJson = dp_customer["contactInfo"].ToString();
                        var contactInfo = string.IsNullOrWhiteSpace(contactJson) ? null : JObject.Parse(contactJson);

                        data["LastName"] =  dp_customer["name"].ToString();
                        data["Type"] = "Private";
                        data["RecordTypeId"] = "012Sh000003G0dRIAS";   //RecordTypeId for Person Account
                        data["BillingStreet"] = address?["invoice"]?["streetAddress"]?.ToString() ?? "-";
                        data["BillingCity"] = address?["invoice"]?["place"]?.ToString() ?? "-";
                        data["BillingState"] = null;
                        data["BillingPostalCode"] = GetPostalCode(address);
                        data["BillingCountry"] = address?["invoice"]?["countryCode"]?.ToString() == "NO" ? "Norway" : "";
                        data["BillingStateCode"] = null;
                        data["BillingCountryCode"] = address?["invoice"]?["countryCode"]?.ToString();
                        data["CurrencyIsoCode"] = (dp_customer["currency"].ToString());
                        data["SourceSystemIdentifier"] = null;
                        data["AccountSource"] = null;
                        data["PersonEmail"] = EmailHelper.ValidEmail(contactInfo?["email"]?.ToString());
                        data["PersonMobilePhone"] = contactInfo?["phoneNumber"]?.ToString();
                        data["CustomerID__c"] = dp_customer["customerId"]?.ToString();
                        data["PaymentCondition__c"] = dp_customer["paymentTermsId"]?.ToString();
                        data["SicDesc"] = null;

                        if (string.IsNullOrEmpty(data["BillingStreet"]?.ToString()))
                        {
                            data["BillingStreet"] = "-";
                            data["BillingCity"] = string.IsNullOrEmpty(data["BillingCity"]) ? "-" : data["BillingCity"];
                            LogHelper.WriteLine($"Adress saknas för kund {dp_customer["customerId"]} {dp_customer["name"].ToString()}. Sätter '-' default.");
                            //continue;
                            //jumpover = true;
                            //data["BillingStreet"] = Utilities.GetJsonString(address, "invoice", "streetAddress");
                        }

                        if(!jumpover)
                        {
                            customers.Add(Utilities.GetSalesForceCompositeObject("Account", data));
                        }
                    }

                    if (customers.Count == 0 || foreachcounter == tempKunderList.Count)
                    {
                        var result = Utilities.PostMultipleDataToSalesForce("Account", customers, token_sf, apiUrl_sf, ocpkey_sf);

                        if (result != null)
                        {
                            foreach (var res in result)
                            {
                                LogHelper.WriteLine($"Kund {res.Value} skapad i Salesforce för kundnummer: {res.Key}");
                                Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=2, salesforceId='{res.Value}' where kundnr='{res.Key}'", conn);
                            }
                            LogHelper.WriteLine($"Uppdaterat {foreachcounter} kunder i Salesforce");
                        }
                        else
                        {
                            LogHelper.WriteLine($"Kunde inte uppdatera följande kunder:");
                            LogHelper.WriteLine($"{string.Join(", ", customers.OfType<JObject>().Select(c => c["CustomerID__c"]))}");
                        }

                        customers.Clear();
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static void UpdateTempTableWithSalesforceId(string token, string apiUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<TempKunder> tempKunderList = GetDataFrom_tbl_temp_privatkunder(conn);

                for (int i = 0; i < tempKunderList.Count; i += 200)
                {
                    string ids = string.Join(",", tempKunderList.Skip(i).Take(200).Select(k => $"'{k.Kundnr}'"));
                    var salesforceAccounts = GetAccountByIds(ids, token, ocpkey, apiUrl);

                    if (salesforceAccounts != null)
                    {
                        foreach (var account in salesforceAccounts)
                        {
                            //Patch CustomerID__c i Salesforce genom att lägga till X till customerID__c för att undvika dubbletter
                            string customerId = account["CustomerID__c"]?.ToString();
                            string id = account["Id"]?.ToString();
                            string externalId = account["ExternalID__c"]?.ToString();
                            using (var cmd = conn.CreateCommand())
                            {
                                //cmd.CommandText = $"UPDATE tbl_sf_accounts SET Id = '{id}', CustomerID__c = 'X{customerId}' WHERE CustomerID__c = '{customerId}'";
                                //cmd.ExecuteNonQuery();
                                cmd.CommandText = $"UPDATE tbl_temp_privatkunder SET salesforceId='{id}', salesforce_dp_id='{externalId}' WHERE kundnr = '{customerId}'";
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    LogHelper.WriteLine($"Uppdaterat: {i}");
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }

        public static void UpdateDpWithSalesforceId(string token, string apiUrl, string ocpkey, SqlConnection conn)
        {
            try
            {
                List<TempKunder> tempKunderList = GetDataFrom_tbl_temp_privatkunder(conn);
                int counter = 0;
                int total = tempKunderList.Count;
                Dictionary<string, string> extSystems = new Dictionary<string, string>();

                foreach (var tempCustomer in tempKunderList)
                {
                    counter++;

                    List<JObject> rec = Utilities.GetDataFromSqlServer(conn, $"select top (1) * from tbl_dp_customers where customerId = '{tempCustomer.Kundnr}'");
                    
                    if (rec.Count == 0)
                    {
                        LogHelper.WriteLine($"Ingen kund hittades i Dataplattformen för kundnummer: {tempCustomer.Kundnr}. Ingen uppdatering görs");
                        continue;
                    }

                    JObject item = rec.First();

                    if (string.IsNullOrWhiteSpace(item["name"]?.ToString()))
                    {
                        LogHelper.WriteLine($"Ingen kund med namn hittades i Dataplattformen för kundnummer: {tempCustomer.Kundnr}. Ingen uppdatering görs");
                        continue;
                    }


                    extSystems = JsonConvert.DeserializeObject<Dictionary<string, string>>(item["externalSystemIds"]?.ToString() ?? "{}") ?? new Dictionary<string, string>();
                    extSystems["Salesforce"] = tempCustomer.salesforce_dp_id;

                    // Sätt som riktigt JSON-objekt, inte som serialiserad sträng
                    item["externalSystemIds"] = JObject.FromObject(extSystems);

                    // Konvertera JSON-strängar till riktiga JSON-objekt/arrayer
                    if (item["address"]?.Type == JTokenType.String &&
                        !string.IsNullOrWhiteSpace(item["address"]?.ToString()))
                    {
                        item["address"] = JToken.Parse(item["address"]!.ToString());
                    }

                    if (item["contactInfo"]?.Type == JTokenType.String &&
                        !string.IsNullOrWhiteSpace(item["contactInfo"]?.ToString()))
                    {
                        item["contactInfo"] = JToken.Parse(item["contactInfo"]!.ToString());
                    }

                    if (item["lastUpdated"]?.Type == JTokenType.String &&
                        !string.IsNullOrWhiteSpace(item["lastUpdated"]?.ToString()))
                    {
                        item["lastUpdated"] = JToken.Parse(item["lastUpdated"]!.ToString());
                    }

                    //item["lastUpdatedSalesforce"] = new JObject
                    //{
                    //    ["updatedAt"] = new DateTime(2026, 10, 14, 16, 0, 0).ToString("yyyy-MM-dd'T'HH:mm:ss"),
                    //    ["updatedBy"] = "Migration_NoEvent"
                    //};
                    item.Remove("lastUpdatedSalesforce");

                    if (item["relatedValues"]?.Type == JTokenType.String &&
                        !string.IsNullOrWhiteSpace(item["relatedValues"]?.ToString()))
                    {
                        item["relatedValues"] = JToken.Parse(item["relatedValues"]!.ToString());
                    }

                    if (item["systemIdReferences"]?.Type == JTokenType.String)
                    {
                        string value = item["systemIdReferences"]!.ToString();

                        if (value == "null")
                            item["systemIdReferences"] = JValue.CreateNull();
                        else if (!string.IsNullOrWhiteSpace(value))
                            item["systemIdReferences"] = JToken.Parse(value);
                    }

                    // Ta bort fält som inte ska skickas
                    item.Remove("createdBy");
                    item.Remove("updatedBy");
                    item.Remove("updatedAtUtc");
                    item.Remove("createdAtUtc");

                    item["industry"] = "Residential";

                    if (string.IsNullOrWhiteSpace(item["ownerId"]?.ToString()))
                    {
                        item["ownerId"] = "dummy@gk.no";
                    }

                    item["upsertedBy"] = "Migration_NoEvent";
                    item["upsertedAtUtc"] = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss");

                    bool res = Utilities.PatchDataToDataplattformen(item, token, apiUrl, ocpkey);
                    if(res)
                    {
                        LogHelper.WriteLine($"{counter} / {tempKunderList.Count}. Uppdaterat Dataplattformen med SalesforceId {tempCustomer.salesforce_dp_id} för kundnummer: {tempCustomer.Kundnr}");
                        Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=3 where kundnr='{tempCustomer.Kundnr}'", conn);
                    }
                    else
                    {
                        LogHelper.WriteLine($"Fel. Gick inte uppdatera Dataplattformen för kundnummer: {tempCustomer.Kundnr}");
                    }

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
            }
        }


        private static string GetPostalCode(JObject address)
        {
            string countryCode = address?["invoice"]?["countryCode"]?.ToString();
            string postalCode = address?["invoice"]?["postCode"]?.ToString();

            if (!string.IsNullOrEmpty(countryCode))
            {
                if(countryCode == "NO")
                    return postalCode.Length != 4 ? "0000" : postalCode;
                if (countryCode == "SE")
                    return postalCode.Length != 5 ? "00000" : postalCode;
            }
            return postalCode;
        }

    }

    public class TempKunder
    {
        public string Kundnr { get; set; }
        public string Kundnamn { get; set; }
        public string Klar { get; set; }
        public string salesforceId { get; set; }
        public string salesforce_dp_id { get; set; }
        public string paymentTermsId { get; set; }
    }

    public class DpUsers
    {
        public string CustomerId { get; set; }
        public string OwnerId { get; set; }
        public string SalesforceId { get; set; }
    }
}
