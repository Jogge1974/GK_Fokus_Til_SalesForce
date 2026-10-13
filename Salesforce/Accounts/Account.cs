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
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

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

                string url = $"{apiurl}/salesforce/v1/query/?q=" + "SELECT Id,Name,CustomerID__c, IsPersonAccount, ExternalID__c FROM Account WHERE CustomerId__c IN (" + ids + ") LIMIT 200";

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
            //string query = @"SELECT kundnr, kundnamn, salesforce_dp_id FROM tbl_temp_privatkunder where len(kundnr) > 0 and salesforce_dp_id is null";
            string query = @"SELECT kundnr, kundnamn, salesforce_dp_id FROM tbl_temp_privatkunder where len(kundnr) > 0 and (klar != 2 or klar is null) and salesforce_dp_id is not null";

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
                    salesforce_dp_id = reader["salesforce_dp_id"] is DBNull ? null : reader["salesforce_dp_id"].ToString()
                });
            }

            reader.Close();
            return result;

        }

        public static List<TempKunder> GetDataFrom_tbl_temp_privatkunder_extra(SqlConnection conn)
        {
            const string query = @"SELECT p.kundnr, p.kundnamn, p.salesforceId
                                   FROM tbl_temp_privatkunder p WHERE p.kundnr <> '' AND (p.klar is not null or p.klar < 1) AND p.status = 'N'";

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

                if (!resp.IsSuccessStatusCode)
                {
                    LogHelper.WriteLine($"PATCH feilet: {resp.StatusCode} {respJson}");
                    return false;
                }
                return true;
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

                for (int i = 0; i < tempKunderList.Count; i += 200)
                {
                    string ids = string.Join(",", tempKunderList.Skip(i).Take(200).Select(k => $"'{k.Kundnr}'"));
                    var salesforceAccounts = GetAccountByIds(ids, token, ocpkey, apiUrl);

                    if(salesforceAccounts != null)
                    {
                        foreach (var account in salesforceAccounts)
                        {
                            //Patch CustomerID__c i Salesforce genom att lägga till X till customerID__c för att undvika dubbletter
                            string customerId = account["CustomerID__c"]?.ToString();
                            string id = account["Id"]?.ToString();
                            bool isPersonAccount = account["IsPersonAccount"]?.ToObject<bool>() ?? false;   

                            if(isPersonAccount)
                            {
                                LogHelper.WriteLine($"Redan privat: {customerId}");
                                //LogHelper.WriteLine($"SfId: {id} med CustomerID__c: {customerId} är redan privat");
                                continue;
                            }

                            Dictionary<string, string> data = new Dictionary<string, string>();
                            data["CustomerID__c"] = $"X{customerId}";

                            bool svar = PatchDataToSalesForce("Account", id, data, token, apiUrl, ocpkey);
                            if (svar)
                                LogHelper.WriteLine($"Uppdaterat {id} till CustomerID__c: X{customerId}");
                            else
                            {
                                LogHelper.WriteLine($"Fel. Gick inte uppdatera {id}");
                            }

                            if (!string.IsNullOrEmpty(customerId) && !string.IsNullOrEmpty(id))
                            {
                                using (var cmd = conn.CreateCommand())
                                {
                                    cmd.CommandText = $"UPDATE tbl_sf_accounts SET Id = '{id}', CustomerID__c = 'X{customerId}' WHERE CustomerID__c = '{customerId}'";
                                    cmd.ExecuteNonQuery();
                                    cmd.CommandText = $"UPDATE tbl_temp_privatkunder SET klar = 1 WHERE kundnr = '{customerId}'";
                                    cmd.ExecuteNonQuery();
                                }
                            }
                        }
                    }
                }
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
                //List<DpUsers> dp_users = GetDpUsers(conn);

                foreach (var kund in tempKunderList)
                {
                    string soql = $"SELECT Id, CustomerID__c, IsPersonAccount FROM Account WHERE CustomerID__c = '{kund.Kundnr}'";
                    JArray salesforceAccounts = Utilities.GetDataFromSalesforce(soql, token_sf, ocpkey_sf, apiUrl_sf);

                    if (salesforceAccounts != null)
                    {
                        foreach (var account in salesforceAccounts)
                        {
                            bool isPersonAccount = account["IsPersonAccount"]?.ToObject<bool>() ?? false;

                            if (isPersonAccount)
                            {
                                LogHelper.WriteLine($"Redan privat: {kund.Kundnr}");
                                Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=1 where kundnr='{kund.Kundnr}'", conn);
                            }
                            else
                            {
                                LogHelper.WriteLine($"Denna kund {kund.Kundnr} verkar vara en bedriftskund. Vi behöver uppdatera med X till kundnumret");
                            }
                        }
                    }
                    else
                    {
                        List<JsonElement> dp_kUNDS = Utilities.GetCustomerFromDataplattformen(ocpkey_dp, token_dp, apiUrl_dp, kund.Kundnr);
                        //LogHelper.WriteLine($"ToBe: {kund.Kundnr}");

                        var dp_kund = dp_kUNDS.FirstOrDefault();
                        string json = dp_kund.GetRawText();
                        Dictionary<string, string> data = new Dictionary<string, string>();
                        
                        if(dp_kUNDS.Count == 0)
                        {
                            LogHelper.WriteLine($"Ingen kund hittades i Dataplattformen för kundnummer: {kund.Kundnr}");
                            continue;
                        }

                        //Get Owner (Kundeansvarlig)
                        if(apiUrl_sf.Contains("test"))
                        {
                            data["OwnerId"] = "005Sh000005LzSDIA0";  //Test: GK Koordinator
                        }
                        else
                        {
                            if(string.IsNullOrEmpty(kund.salesforceId))
                            {
                                data["OwnerId"] = "005Sh000005LzSDIA0";  //Test: GK Koordinator
                            }
                            else
                            {
                                data["OwnerId"] = kund.salesforceId;
                            }
                        }

                        counter++;


                        var address = dp_kund.GetProperty("address");
                        var contactInfo = dp_kund.GetProperty("contactInfo");

                        data["LastName"] =  Utilities.GetJsonString(dp_kund, "name");
                        data["Type"] = "Private";
                        data["RecordTypeId"] = "012Sh000003G0dRIAS";   //RecordTypeId for Person Account
                        data["BillingStreet"] = Utilities.GetJsonString(address, "invoice", "streetAddress");
                        data["BillingCity"] = Utilities.GetJsonString(address, "invoice", "place");
                        data["BillingState"] = null;
                        data["BillingPostalCode"] = GetPostalCode(address);
                        data["BillingCountry"] = Utilities.GetJsonString(address, "invoice", "countryCode") == "NO" ? "Norway" : "";
                        data["BillingStateCode"] = null;
                        data["BillingCountryCode"] = Utilities.GetJsonString(address, "invoice", "countryCode");
                        data["CurrencyIsoCode"] = Utilities.GetJsonString(dp_kund, "currency");
                        data["SourceSystemIdentifier"] = null;
                        data["AccountSource"] = null;
                        data["PersonEmail"] = EmailHelper.ValidEmail(Utilities.GetJsonString(contactInfo, "email"));
                        data["PersonMobilePhone"] = Utilities.GetJsonString(contactInfo, "phoneNumber");
                        data["CustomerID__c"] = kund.Kundnr;
                        data["SicDesc"] = null;

                        if (string.IsNullOrEmpty(data["BillingStreet"]?.ToString()))
                        {
                            counter--;
                            continue;
                            //data["BillingStreet"] = Utilities.GetJsonString(address, "invoice", "streetAddress");
                        }

                        customers.Add(Utilities.GetSalesForceCompositeObject("Account", data));
                        
                        if(counter % 20 == 0 || counter == tempKunderList.Count)
                        {
                            var result = Utilities.PostMultipleDataToSalesForce("Account", customers, token_sf, apiUrl_sf, ocpkey_sf);
                            
                            if(result != null)
                            {
                                foreach (var res in result)
                                {
                                    LogHelper.WriteLine($"Kund {res.Value} skapad i Salesforce för kundnummer: {res.Key}");
                                    Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=1 where kundnr='{res.Key}'", conn);
                                }
                            }
                            LogHelper.WriteLine($"Uppdaterat {counter} kunder i Salesforce");

                            customers.Clear();
                        }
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

                    List<JObject> rec = Utilities.GetDataFromSqlServer(conn, $"select top (1) externalSystemIds from tbl_dp_customers where customerId = '{tempCustomer.Kundnr}'");
                    
                    if(rec.Count > 0)
                    {
                        var item = rec.First();

                        extSystems =
                            JsonConvert.DeserializeObject<Dictionary<string, string>>(
                                item["externalSystemIds"]?.ToString() ?? "{}"
                            ) ?? new Dictionary<string, string>();

                        extSystems["Salesforce"] = tempCustomer.salesforce_dp_id;
                    }
                    else
                    {
                        extSystems = new Dictionary<string, string>
                        {
                            ["Salesforce"] = $"{tempCustomer.salesforce_dp_id}"
                        };
                    }


                    //Skapa upp ett Json-object med externalSystemIds för att uppdatera Dataplattformen
                    var data = new Dictionary<string, object>
                    {
                        ["companyId"] = "210",
                        ["customerId"] = tempCustomer.Kundnr,
                        ["externalSystemIds"] = extSystems,
                        ["upsertedBy"] = "Jörgen Granefelt",
                        ["upsertedAtUtc"] = DateTime.UtcNow.ToString("o")

                    }
                ;

                    bool res = Utilities.PatchDataToDataplattformen(data, token, apiUrl, ocpkey);
                    if(res)
                    {
                        LogHelper.WriteLine($"{counter} / {tempKunderList.Count}. Uppdaterat Dataplattformen med SalesforceId {tempCustomer.salesforce_dp_id} för kundnummer: {tempCustomer.Kundnr}");
                        Utilities.SqlServer_Command($"update tbl_temp_privatkunder set Klar=2 where kundnr='{tempCustomer.Kundnr}'", conn);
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


        private static string GetPostalCode(JsonElement address)
        {
            string countryCode = Utilities.GetJsonString(address, "invoice", "countryCode");
            string postalCode = Utilities.GetJsonString(address, "invoice", "postCode");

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
    }

    public class DpUsers
    {
        public string CustomerId { get; set; }
        public string OwnerId { get; set; }
        public string SalesforceId { get; set; }
    }
}
