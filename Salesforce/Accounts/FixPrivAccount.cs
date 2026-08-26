using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    public static class SalesforceGatewayService
    {
        public class DpCustomer22
        {
            public string Id { get; set; }
            public string CompanyId { get; set; }
            public string CompanyRegistrationNumber { get; set; }
            public string CustomerId { get; set; }
            public string NnNumber { get; set; }
            public string Name { get; set; }
            public string Industry { get; set; }
            public string Currency { get; set; }
            public string CreditRating { get; set; }
            public string CreditRatingDate { get; set; }
            public string PaymentStatus { get; set; }
            public string PaymentTermsId { get; set; }
            public string CustomerGroupId { get; set; }
            public string OwnerId { get; set; }
            public string CreatedBy { get; set; }
            public string UpdatedBy { get; set; }
            public string CreatedAtUtc { get; set; }
            public string UpdatedAtUtc { get; set; }
            public string LastUpdated { get; set; }
            public string LastUpdatedSalesforce { get; set; }

            // JSON-felter lagret som TEXT
            public string AddressJson { get; set; }
            public string ContactInfoJson { get; set; }
            public string ExternalSystemIdsJson { get; set; }
            public string RelatedValuesJson { get; set; }
            public string SystemIdReferencesJson { get; set; }

            public string ETag { get; set; }
            public string GlnNumber { get; set; }
        }
        public class SfAccount22
        {

            public string Id { get; set; }
            public string Name { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }
            public string errormsg { get; set; }

            public DateTime? createdt { get; set; }
            public DateTime? updatedt { get; set; }

            public string dp_row_id { get; set; }
            public string fk_row_id { get; set; }
            public string ExternalID__c { get; set; }
            public string costcenterno { get; set; }
            public string dpid { get; set; }
            public DateTime? CreatedDt { get; set; }
            public DateTime? UpdatedDt { get; set; }
            public string DpRowId { get; set; }
            public string FkRowId { get; set; }
        }
        public class KundeAvtaleMatch
        {

            public string dp_id { get; set; }
            public string companyRegistrationNumber { get; set; }
            public string customerId { get; set; }
            public string customerGroupId { get; set; }
            public string dp_name { get; set; }

            public string sf_account_id { get; set; }
            public string sf_name { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }

            public string avtaleid { get; set; }
            public string avtale_name { get; set; }
            public string AccountId { get; set; }
            public string ContactId { get; set; }
            public string StartDate { get; set; }
            public string OrderNumber__c { get; set; }
            public string ContractID { get; set; }

        }
        public class SFBygg22
        {

            public string bygg_row_id { get; set; }
            public string externalid { get; set; }
            public string locationType { get; set; }
            public string CountryCode { get; set; }
            public string PostalCode { get; set; }
            public string City { get; set; }
            public string StreetName { get; set; }
            public double? latitude { get; set; }
            public double? longitude { get; set; }
            public string bygg_sf_id { get; set; }
            public string errmsg { get; set; }
            public string ExternalID__c { get; set; }
            public string accountid { get; set; }

        }

        public class SFContact22
        {

            public string row_id { get; set; }
            public string sf_contactid { get; set; }
            public string firstname { get; set; }
            public string lastname { get; set; }
            public string sf_accountid { get; set; }
            public string description { get; set; }
            public string errormsg { get; set; }
            public string fk_rowid { get; set; }
            public string ownerid { get; set; }
            public string costcenterno { get; set; }
            public string email { get; set; }
            public int billing { get; set; }
            public int contact { get; set; }
            public string lastupdated { get; set; }

        }
        public static string DeleteAccountContactRelationsByAccountId(string baseurl, string ocpkey, string accountId)
        {

            var http = new HttpClient();
            string token = MigrateAccount.GetSalesforceTokenProd();

            // 1. Query AccountContactRelation
            string soql = $"SELECT Id FROM AccountContactRelation WHERE AccountId = '{accountId}'";

            string queryUrl = $"{baseurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            var req = new HttpRequestMessage(HttpMethod.Get, queryUrl);

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).Result;
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().Result;
            var obj = JObject.Parse(json);

            if (obj["records"] is null || obj["records"].Count() == 0)
            {
                return "No AccountContactRelation found";
            }

            // 2. Build composite delete
            var compositeRequests = new JArray();
            int i = 0;

            foreach (var rec in obj["records"])
            {

                string id = rec["Id"]?.ToString();
                if (string.IsNullOrEmpty(id))
                    continue;

                compositeRequests.Add(new JObject(new JProperty("method", "DELETE"), new JProperty("url", $"/services/data/v62.0/sobjects/AccountContactRelation/{id}"), new JProperty("referenceId", $"deleteRel{i}")));

                i += 1;

            }

            var compositeBody = new JObject(new JProperty("compositeRequest", compositeRequests));

            var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

            string compositeUrl = $"{baseurl}/salesforce/v1/composite";

            var deleteReq = new HttpRequestMessage(HttpMethod.Post, compositeUrl);

            deleteReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            deleteReq.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            deleteReq.Content = content;

            var deleteResp = http.SendAsync(deleteReq).Result;
            deleteResp.EnsureSuccessStatusCode();

            return deleteResp.Content.ReadAsStringAsync().Result;

        }

        public static ContractLineItems.SfPostResult UpdateServiceContractAccount(string baseurl, string ocpkey, string token, string avtaleId, string newAccountId, string newContactId)
        {

            var composite = new JObject(new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/ServiceContract/{avtaleId}"), new JProperty("referenceId", "updateContract"), new JProperty("body", new JObject(new JProperty("ContactId", newContactId)))))));  // 'New JProperty("AccountId", newAccountId),

            using (var http = new HttpClient())
            {

                http.DefaultRequestHeaders.Add("Authorization", token);
                http.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);

                var content = new StringContent(composite.ToString(), Encoding.UTF8, "application/json");

                var resp = http.PostAsync($"{baseurl}/salesforce/v1/composite", content).Result;

                string json = resp.Content.ReadAsStringAsync().Result;

                var doc = JsonDocument.Parse(json);

                int status = 0;

                JsonElement responses;

                if (doc.RootElement.TryGetProperty("compositeResponse", out responses))
                {

                    var first = responses[0];

                    JsonElement statusElem;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {
                        status = statusElem.GetInt32();
                    }

                }

                return new ContractLineItems.SfPostResult()
                {
                    HttpStatusCode = status,
                    RawResponse = json
                };

            }

        }

        public static List<SfContactModule.SfContactRole> GetContactRoles(SqlConnection conn, string rowId)
        {

            var list = new List<SfContactModule.SfContactRole>();

            string sql = @"SELECT row_id, sf_accountid, sf_contactid, role
     FROM tbl_sf_contact_roles
     WHERE row_id = @row_id";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@row_id", rowId);

                using (var r = cmd.ExecuteReader())
                {

                    while (r.Read())

                        list.Add(new SfContactModule.SfContactRole()
                        {
                            RowId = r["row_id"].ToString(),
                            SfAccountId = r["sf_accountid"].ToString(),
                            SfContactId = r["sf_contactid"].ToString(),
                            Role = r["role"].ToString()

                        });

                }

            }

            return list;

        }

        public static List<string> GetContactRole(SqlConnection conn, string rowId)
        {

            var roles = new List<string>();

            string sql = "SELECT DISTINCT role FROM tbl_sf_contact_roles WHERE row_id = @row_id";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@row_id", rowId);

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        if (!(r["role"] is DBNull))
                        {
                            roles.Add(r["role"].ToString());
                        }
                    }
                }
            }

            return roles;

        }
        public static List<string> GetContactRoles2(SFContact22 sfContact)
        {

            var roles = new List<string>();

            if (sfContact.billing == 1)
            {
                roles.Add("invoice");
            }

            if (sfContact.contact == 1)
            {
                roles.Add("building");
            }

            return roles;

        }
        public static List<SFContact22> GetContactsByAccountId(SqlConnection conn, string accountId)
        {

            var result = new List<SFContact22>();

            string sql = "SELECT * FROM tbl_sf_contact WHERE sf_accountid = @accountId";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@accountId", accountId);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        SFContact22 @init = new SFContact22();
                        var item = (@init.row_id = reader["row_id"]?.ToString(), @init.sf_contactid = reader["sf_contactid"]?.ToString(), @init.firstname = reader["firstname"]?.ToString(), @init.lastname = reader["lastname"]?.ToString(), @init.sf_accountid = reader["sf_accountid"]?.ToString(), @init.description = reader["description"]?.ToString(), @init.errormsg = reader["errormsg"]?.ToString(), @init.fk_rowid = reader["fk_rowid"]?.ToString(), @init.ownerid = reader["ownerid"]?.ToString(), @init.costcenterno = reader["costcenterno"]?.ToString(), @init.email = reader["email"]?.ToString(), @init.billing = reader["billing"] is DBNull ? 0 : Convert.ToInt32(reader["billing"]), @init.contact = reader["contact"] is DBNull ? 0 : Convert.ToInt32(reader["contact"]), @init.lastupdated = reader["lastupdated"]?.ToString(), @init).@init;

                        result.Add(item);

                    }

                }
            }

            return result;

        }
        public static List<SFBygg22> GetByggByAccountId(SqlConnection conn, string accountId)
        {

            var result = new List<SFBygg22>();

            string sql = "SELECT * FROM tbl_sf_Bygg WHERE accountid = @accountId";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@accountId", accountId);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        SFBygg22 @init = new SFBygg22();
                        var item = (@init.bygg_row_id = reader["bygg_row_id"]?.ToString(), @init.externalid = reader["externalid"]?.ToString(), @init.locationType = reader["locationType"]?.ToString(), @init.CountryCode = reader["CountryCode"]?.ToString(), @init.PostalCode = reader["PostalCode"]?.ToString(), @init.City = reader["City"]?.ToString(), @init.StreetName = reader["StreetName"]?.ToString(), @init.latitude = reader["latitude"] is DBNull ? default(double?) : Convert.ToDouble(reader["latitude"]), @init.longitude = reader["longitude"] is DBNull ? default(double?) : Convert.ToDouble(reader["longitude"]), @init.bygg_sf_id = reader["bygg_sf_id"]?.ToString(), @init.errmsg = reader["errmsg"]?.ToString(), @init.ExternalID__c = reader["ExternalID__c"]?.ToString(), @init.accountid = reader["accountid"]?.ToString(), @init).@init;

                        result.Add(item);

                    }

                }
            }

            return result;

        }




        public static SfAccount22 PostCustomerFix(string sf_token, object @record, string ownerid, string fk_rowid, string ocpkey, string p_url)
        {



            var headers = new Dictionary<string, string>();
            string token2 = MigrateAccount.GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);
                // headers.Add("Ocp-apim-subscription-key", "<opcpkey>")
                // headers.Add("Authorization", sf_token)

                // ---- creditCheck ----
                var rv = MigrateAccount.ConvertFromJsonSafe2(((dynamic)@record).relatedValuesJson);
                var creditCheck = default(string);
                if (rv is not null && rv.Type == JTokenType.Array)
                {
                    var o02 = ((JArray)rv).Children<JObject>().FirstOrDefault(x => x.Value<string>("relationId") == "O02");

                    creditCheck = o02?.Value<string>("relatedValue");
                }

                // ---- address / contact ----

                var addr = MigrateAccount.ConvertFromJsonSafe(((dynamic)@record).addressJson);

                JObject visit = addr?["visit"] as JObject;
                JObject invoice = addr?["invoice"] as JObject;

                string street = invoice is not null && !string.IsNullOrWhiteSpace(invoice.Value<string>("streetAddress")) ? invoice.Value<string>("streetAddress") : (visit?.Value<string>("streetAddress"));

                string place = invoice is not null && !string.IsNullOrWhiteSpace(invoice.Value<string>("place")) ? invoice.Value<string>("place") : (visit?.Value<string>("place"));

                string pcode = invoice is not null && !string.IsNullOrWhiteSpace(invoice.Value<string>("postCode")) ? invoice.Value<string>("postCode") : (visit?.Value<string>("postCode"));

                string countryCode = invoice is not null && !string.IsNullOrWhiteSpace(invoice.Value<string>("countryCode")) ? invoice.Value<string>("countryCode") : (visit?.Value<string>("countryCode"));



                var ci = MigrateAccount.ConvertFromJsonSafe(((dynamic)@record).ContactInfoJson);




                string emailRaw = null;
                string epost = null;

                if (ci is not null && ci["email"] is not null)
                {
                    emailRaw = ci["email"].ToString();
                }
                string env = "Prod";
                if (!string.IsNullOrWhiteSpace(emailRaw))
                {
                    if (env == "Prod")
                    {
                        string alt_epost = "";
                        epost = emailRaw.Replace(" ", "").TrimEnd('.');
                        if (epost.EndsWith("&gt;"))
                        {
                            epost = epost.Substring(0, epost.Length - 4);
                        }
                        epost = epost.Replace("mailto:", "").Replace(":", ".");
                        epost = epost.Replace(@"\u0022", "");
                        // HTML decode hvis relevant
                        epost = System.Web.HttpUtility.HtmlDecode(epost).Replace(Constants.vbTab, "").Replace("\"", "");
                        epost = dpUtil.ValiderEpost(epost, null);
                    }
                    else
                    {
                        epost = MigrateAccount.ConvertToInvalidEmail(emailRaw, Conversions.ToString(((dynamic)@record).CustomerId), "uaf-sf.invalid");
                    }
                }

                // ---- record type ----
                string recordtype;
                switch (((dynamic)@record).CustomerGroupid)
                {
                    case var @case when Operators.ConditionalCompareObjectEqual(@case, 11, false):
                    case var case1 when Operators.ConditionalCompareObjectEqual(case1, 40, false):
                        {
                            recordtype = "012Sh000003G0dRIAS";
                            break;
                        }

                    default:
                        {
                            recordtype = "012J9000000wwqVIAQ";
                            break;
                        }
                }

                // ---- credit rating date ----
                string sfDate = null;
                if (@record is not null && ((dynamic)@record).creditRatingDate is not null)
                {
                    var raw = ((dynamic)@record).creditRatingDate;
                    // DBNull
                    if (object.ReferenceEquals(raw, DBNull.Value))
                    {
                        sfDate = null;
                    }
                    // DateTime → bruk som den er
                    else if (raw is DateTime)
                    {
                        sfDate = Conversions.ToDate(raw).ToString("yyyy-MM-ddTHH:mm:ss");
                    }
                    // String
                    else if (raw is string)
                    {
                        string s = raw.ToString().Trim();
                        if (string.IsNullOrWhiteSpace(s) || s.ToLower() == "null")
                        {
                            sfDate = null;
                        }
                        else
                        {
                            sfDate = s;
                        }   // SEND SOM DEN ER
                    }
                    else
                    {
                        sfDate = null;
                    }
                }

                string butype = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupid)); // "DomesticBusiness"

                object customObject;


                if (butype != "Private" && butype != "Employee")
                {
                    customObject = new
                    {
                        attributes = new { @type = "Account" },
                        ((dynamic)@record).Name,
                        Type = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupid)),
                        RecordTypeId = recordtype,
                        BillingStreet = street,
                        BillingCity = place,
                        BillingPostalCode = pcode,
                        BillingCountryCode = countryCode,
                        Industry = "OfficeAndCommercialBuildings",
                        CurrencyIsoCode = ((dynamic)@record).currency,
                        OwnerId = ownerid,
                        CompanyRegistrationNumber__c = ((dynamic)@record).companyRegistrationNumber,
                        CreditRatingDate__c = sfDate,
                        CreditRating__c = ((dynamic)@record).creditRating,
                        Email__c = "#EPOST#",
                        CreditCheck__c = MigrateAccount.Get_BooleanText(creditCheck),
                        IntegrationMessage__c = "Migraded from Fokus and DP",
                        PaymentCondition__c = ((dynamic)@record).paymentTermsId,
                        PaymentStatus__c = MigrateAccount.Get_StatusCategory(Conversions.ToString(((dynamic)@record).paymentStatus)),
                        CustomerID__c = ((dynamic)@record).customerId,
                        glnNumber__c = ((dynamic)@record).glnNumber
                    };
                }
                else
                {
                    string fullName = Conversions.ToString(((dynamic)@record).Name.Trim());
                    string[] parts = fullName.Split(' ');

                    string firstName = parts[0];
                    string lastName = parts.Length > 1 ? parts[parts.Length - 1] : "";

                    customObject = new
                    {
                        attributes = new { @type = "Account" },
                        firstname = firstName,
                        lastname = lastName,
                        Type = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupid)),
                        RecordTypeId = recordtype,
                        BillingStreet = street,
                        BillingCity = place,
                        BillingPostalCode = pcode,
                        BillingCountryCode = countryCode,
                        Industry = "OfficeAndCommercialBuildings",
                        CurrencyIsoCode = ((dynamic)@record).currency,
                        OwnerId = ownerid,
                        CompanyRegistrationNumber__c = ((dynamic)@record).companyRegistrationNumber,
                        CreditRating__c = ((dynamic)@record).creditRating,
                        Email__c = "#EPOST#",
                        CreditCheck__c = MigrateAccount.Get_BooleanText(creditCheck),
                        IntegrationMessage__c = "Migraded from Fokus and DP",
                        PaymentCondition__c = ((dynamic)@record).paymentTermsId,
                        PaymentStatus__c = MigrateAccount.Get_StatusCategory(Conversions.ToString(((dynamic)@record).paymentStatus)),
                        CustomerID__c = ((dynamic)@record).customerId,
                        glnNumber__c = ((dynamic)@record).glnNumber
                    };
                }

                string payload = JsonConvert.SerializeObject(customObject).Replace("#EPOST#", epost);
                if (Conversions.ToBoolean(Operators.OrObject(Operators.ConditionalCompareObjectEqual(((dynamic)@record).customerId, "2042282", false), Operators.ConditionalCompareObjectEqual(((dynamic)@record).customerId, "2017356", false))))
                {
                    Debug.Print(payload);
                    LogHelper.WriteLine(payload);
                }
                // Dim client As New HttpClient()
                // client.DefaultRequestHeaders.TryAddWithoutValidation("Ocp-apim-subscription-key", "aae530bae6414ce7bb099e87cb4ab716")
                // client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", sf_token)

                try
                {
                    var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    var response = client.PostAsync(p_url + "/salesforce/v1/sobjects/Account", content).Result;


                    string json = response.Content.ReadAsStringAsync().Result;
                    string Msg = "";
                    var token = JToken.Parse(json);
                    JObject jo; // = JObject.Parse(json)
                    var id = default(string); // = jo.Value(Of String)("id")
                    bool success; // = jo.Value(Of Boolean)("success")
                    if (token.Type == JTokenType.Object)
                    {
                        jo = (JObject)token;
                        // OK-respons (success / normal)

                        id = jo.Value<string>("id");
                        success = jo.Value<bool>("success");
                    }
                    else if (token.Type == JTokenType.Array)
                    {
                        JArray ja = (JArray)token;
                        // Feil-respons fra Salesforce
                        if (ja.Count > 0 && ja[0].Type == JTokenType.Object)
                        {
                            JObject err = (JObject)ja[0];

                            string errorCode = err["errorCode"] is not null ? err["errorCode"].ToString() : "UNKNOWN_ERROR";

                            string message = err["message"] is not null ? err["message"].ToString() : "No message";

                            string fields = null;
                            if (err["fields"] is not null && err["fields"].Type == JTokenType.Array)
                            {
                                fields = string.Join(", ", err["fields"].Select(f => f.ToString()));
                            }

                            // 👇 SETT msg-variabelen
                            Msg = $"Salesforce error {errorCode}: {message}" + (string.IsNullOrEmpty(fields) ? "" : $" (Fields: {fields})");
                        }
                        else
                        {
                            Msg = "Salesforce returned an empty or invalid error array.";
                        }
                    }
                    else
                    {
                        // Noe helt uventet
                    }

                    // Dim json = response.Content.ReadAsStringAsync().Result


                    // Dim obj = JsonConvert.DeserializeObject(Of Object)(json)
                    // Dim jo As JObject = JObject.Parse(json)

                    // Dim id As String = jo.Value(Of String)("id")
                    // Dim success As Boolean = jo.Value(Of Boolean)("success")

                    // Dim errorsToken As JToken = jo("errors")

                    // If errorsToken IsNot Nothing AndAlso
                    // errorsToken.Type = JTokenType.Array AndAlso
                    // errorsToken.HasValues Then

                    // ' Det finnes errors
                    // Dim firstError = errorsToken(0)

                    // Dim errorMessage As String = firstError.Value(Of String)("message")
                    // Dim errorCode As String = firstError.Value(Of String)("errorCode")

                    // Dim fields As String = ""
                    // If firstError("fields") IsNot Nothing AndAlso firstError("fields").Type = JTokenType.Array Then
                    // fields = String.Join(", ", firstError("fields").Select(Function(f) f.ToString()))
                    // End If
                    // If success = False Then
                    // Msg = errorCode & ":" & errorMessage & " (" & fields & ")"
                    // End If
                    // ' 👉 her bestemmer DU hva som skal skje
                    // 'Throw New Exception($"Salesforce error [{errorCode}]: {errorMessage} ({fields})")
                    // End If


                    // Dim lvError As String = jo.Value(Of String)("errors")
                    return new SfAccount22()
                    {
                        Id = id,
                        Name = Conversions.ToString(((dynamic)@record).name),
                        CustomerID__c = Conversions.ToString(((dynamic)@record).Customerid),
                        CompanyRegistrationNumber__c = Conversions.ToString(((dynamic)@record).companyRegistrationNumber),
                        errormsg = Msg,
                        dp_row_id = Conversions.ToString(((dynamic)@record).nnNumber),
                        fk_row_id = fk_rowid,
                        ExternalID__c = null,
                        costcenterno = "",
                        dpid = Conversions.ToString(((dynamic)@record).id)
                    };
                }

                catch (Exception ex)
                {
                    return new SfAccount22()
                    {
                        Id = "n/a",
                        Name = Conversions.ToString(((dynamic)@record).name),
                        CustomerID__c = Conversions.ToString(((dynamic)@record).CustomerId),
                        CompanyRegistrationNumber__c = Conversions.ToString(((dynamic)@record).companyRegistrationNumber),
                        errormsg = ex.Message,
                        dp_row_id = Conversions.ToString(((dynamic)@record).nnNumber),
                        fk_row_id = fk_rowid,
                        ExternalID__c = null,
                        costcenterno = "",
                        dpid = Conversions.ToString(((dynamic)@record).id)
                    };
                }
            }
        }
        public static string GetBusinessCategory(string pnum)
        {

            switch (pnum ?? "")
            {
                case "10":
                    {
                        return "DomesticBusiness";
                    }

                case "11":
                    {
                        return "Private";
                    }

                case "12":
                    {
                        return "PublicSector";
                    }

                case "20":
                    {
                        return "ForeignBusiness";
                    }

                case "30":
                    {
                        return "Group";
                    }

                case "40":
                    {
                        return "Employee";
                    }

                case "50":
                    {
                        return "InternalBusiness";
                    }

                default:
                    {
                        return "Unknown";
                    }
            }

        }

        public static List<KundeAvtaleMatch> GetKundeAvtaleMatches(SqlConnection conn)
        {

            var result = new List<KundeAvtaleMatch>();

            string sql = @"SELECT
    dp.id                AS dp_id,
    dp.companyRegistrationNumber,
    dp.customerId,
    dp.customerGroupId,
    dp.name              AS dp_name,

    sf.Id                AS sf_account_id,
    sf.Name              AS sf_name,
    sf.CustomerID__c,
    sf.CompanyRegistrationNumber__c,

    av.avtaleid,
    av.name              AS avtale_name,
    av.AccountId,
    av.ContactId,
    av.StartDate,
    av.OrderNumber__c,
    av.ContractID

FROM tbl_dP_customers dp

JOIN tbl_sf_accounts sf
    ON sf.CustomerID__c = dp.customerId
   AND sf.CompanyRegistrationNumber__c = dp.companyRegistrationNumber

JOIN tbl_sf_avtale av
    ON av.AccountId = sf.Id

WHERE dp.customerGroupId IN ('11','40')
  AND sf.Id LIKE '001%'

ORDER BY avtale_name";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        KundeAvtaleMatch @init = new KundeAvtaleMatch();
                        var item = (@init.dp_id = reader["dp_id"]?.ToString(), @init.companyRegistrationNumber = reader["companyRegistrationNumber"]?.ToString(), @init.customerId = reader["customerId"]?.ToString(), @init.customerGroupId = reader["customerGroupId"]?.ToString(), @init.dp_name = reader["dp_name"]?.ToString(), @init.sf_account_id = reader["sf_account_id"]?.ToString(), @init.sf_name = reader["sf_name"]?.ToString(), @init.CustomerID__c = reader["CustomerID__c"]?.ToString(), @init.CompanyRegistrationNumber__c = reader["CompanyRegistrationNumber__c"]?.ToString(), @init.avtaleid = reader["avtaleid"]?.ToString(), @init.avtale_name = reader["avtale_name"]?.ToString(), @init.AccountId = reader["AccountId"]?.ToString(), @init.ContactId = reader["ContactId"]?.ToString(), @init.StartDate = reader["StartDate"]?.ToString(), @init.OrderNumber__c = reader["OrderNumber__c"]?.ToString(), @init.ContractID = reader["ContractID"]?.ToString(), @init).@init;

                        result.Add(item);

                    }

                }
            }

            return result;

        }
        public static List<DpCustomer22> GetDPCustomersBydPid(SqlConnection connection, string id)
        {

            var result = new List<DpCustomer22>();

            string sql = $@"SELECT *
 FROM tbl_dP_customers
 WHERE id = '{id}' order by Name;";

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(new DpCustomer22()
                        {
                            Id = reader["id"].ToString(),
                            CompanyId = reader["companyId"].ToString(),
                            CompanyRegistrationNumber = reader["companyRegistrationNumber"].ToString(),
                            CustomerId = reader["customerId"].ToString(),
                            NnNumber = reader["nnNumber"].ToString(),
                            Name = reader["name"].ToString(),
                            Industry = reader["industry"].ToString(),
                            Currency = reader["currency"].ToString(),
                            CreditRating = reader["creditRating"].ToString(),
                            CreditRatingDate = reader["creditRatingDate"].ToString(),
                            PaymentStatus = reader["paymentStatus"].ToString(),
                            PaymentTermsId = reader["paymentTermsId"].ToString(),
                            CustomerGroupId = reader["customerGroupId"].ToString(),
                            OwnerId = reader["ownerId"].ToString(),
                            CreatedBy = reader["createdBy"].ToString(),
                            UpdatedBy = reader["updatedBy"].ToString(),
                            CreatedAtUtc = reader["createdAtUtc"].ToString(),
                            UpdatedAtUtc = reader["updatedAtUtc"].ToString(),
                            LastUpdated = reader["lastUpdated"].ToString(),
                            LastUpdatedSalesforce = reader["lastUpdatedSalesforce"].ToString(),
                            AddressJson = reader["address"].ToString(),
                            ContactInfoJson = reader["contactInfo"].ToString(),
                            ExternalSystemIdsJson = reader["externalSystemIds"].ToString(),
                            RelatedValuesJson = reader["relatedValues"].ToString(),
                            SystemIdReferencesJson = reader["systemIdReferences"].ToString(),
                            ETag = reader["eTag"].ToString(),
                            GlnNumber = reader["glnNumber"].ToString()
                        });
                }
            }

            return result;   // alltid liste – aldri Nothing

        }
        public static bool DeleteAccountComposite(string baseurl, string ocpkey, SqlConnection conn, string accountId)
        {

            var http = new HttpClient();

            string token = MigrateAccount.GetSalesforceTokenProd();

            var compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "DELETE"), new JProperty("url", $"/services/data/v61.0/sobjects/Account/{accountId}"), new JProperty("referenceId", "deleteAccount")))));

            string url = $"{baseurl}/salesforce/v1/composite";

            var req = new HttpRequestMessage(HttpMethod.Post, url);

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            req.Content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

            var resp = http.SendAsync(req).GetAwaiter().GetResult();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            resp.EnsureSuccessStatusCode();

            var obj = JObject.Parse(json);

            int statusCode = obj["compositeResponse"][0]["httpStatusCode"].Value<int>();

            if (statusCode >= 200 && statusCode < 300)
            {

                // DeleteAccountLocal(conn, accountId)

                return true;
            }

            else
            {

                return false;

            }

        }
        private static void DeleteAccountLocal(SqlConnection conn, string accountId)
        {

            string sql = "DELETE FROM tbl_sf_accounts WHERE Id = @Id";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@Id", accountId);

                cmd.ExecuteNonQuery();

            }

        }


        public static object FixPrivKunder(string baseurl, string ocpkey, SqlConnection conn)
        {
            var Kunder = GetKundeAvtaleMatches(conn);
            string token = MigrateAccount.GetSalesforceTokenProd();
            string OwnerId = "";
            string fk_row_id = "";
            string Accountid = "";
            string Locationid = "";
            string contactid = "";
            string AccountPersonID = "";
            // Dim s As String = "Building"

            // Dim Roles As New List(Of String) From {s}

            foreach (var k in Kunder)
            {
                if (k.dp_id == "92f8fe51-4d03-4c52-b620-354c21d34318")
                {


                    OwnerId = Conversions.ToString(FixPrivKunde(baseurl, ocpkey, k.sf_account_id));
                    var customers = GetDPCustomersBydPid(conn, k.dp_id);
                    var Locations = GetByggByAccountId(conn, k.AccountId);
                    var Contacts = GetContactsByAccountId(conn, k.AccountId);
                    var Avtaler = GetSfAvtaleByAccountId(conn, k.AccountId);
                    var svar = PostCustomerFix(token, customers[0], OwnerId, fk_row_id, ocpkey, baseurl);

                    Accountid = svar.Id;
                    AccountPersonID = GetAccountPersonId(baseurl, ocpkey, Accountid);
                    foreach (var cnt in Contacts)
                    {
                        var Roles = GetContactRole(conn, cnt.row_id);
                        ContactRela.UpsertSfAccountContactRelationRolesAsync(accessToken: token, baseUrl: baseurl, accountId: Accountid, contactId: cnt.sf_contactid, ocpkey: ocpkey, roles: Roles, failIfMultiple: true, clearIfEmpty: false, ocpApimSubscriptionKey: ocpkey);
                        foreach (var bygg in Locations)
                        {
                            Locationid = bygg.bygg_sf_id;
                            if (!string.IsNullOrEmpty(Locationid) && !string.IsNullOrEmpty(AccountPersonID))
                            {
                                LogHelper.WriteLine("  -- Add Associated->Locations Relations");
                                // For Each R In Roles
                                // Dim svar5 = EnsureSfAssociatedLocationCompositeAsync(token, AccountPersonId, Locationid, baseurl, ocpkey, R).GetAwaiter.GetResult
                                var svar3 = GetOracleContactData.EnsureSfAssociatedPrivLocationCompositeAsync(token, AccountPersonID, Locationid, baseurl, ocpkey, "Building").GetAwaiter().GetResult();
                                // Next
                                if (Roles.Count == 0)
                                {
                                    var svar5 = GetOracleContactData.EnsureSfAssociatedPrivLocationCompositeAsync(token, cnt.sf_contactid, Locationid, baseurl, ocpkey, "Invoice").GetAwaiter().GetResult();
                                }
                            }
                        }
                    }
                    foreach (var av in Avtaler)
                        UpdateServiceContractAccount(baseurl, ocpkey, token, av.ContractId, Accountid, AccountPersonID);
                    int avtalerUpd = UpdateSfAvtaleAccountId(conn, k.sf_account_id, Accountid);
                    int byggUpd = UpdateSfByggAccountId(conn, k.sf_account_id, Accountid);
                    int kontakterUpd = UpdateSfContactAccountId(conn, k.sf_account_id, Accountid);


                    // Update av
                    // AccountID -> tbl_sf_bygg
                    // AccountID -> tbl_sf_avtale
                    // AccountID -> tbl_sf_contact
                    MigrateAccount.Save_SFAccount2(svar, conn);

                    GetOracleContactData.DeleteAssociatedLocationsByAccountId(baseurl, ocpkey, k.AccountId);
                    bool ok = DeleteAccountComposite(baseurl, ocpkey, conn, k.AccountId);

                    if (ok)
                    {
                        LogHelper.WriteLine("Account slettet i SF og lokalt");
                    }
                    else
                    {
                        LogHelper.WriteLine("Feilet sletting");
                    }

                }
            }
            return "ok";
        }
        public static string GetAccountPersonId(string baseurl, string ocpkey, string accountId)
        {

            var http = new HttpClient();

            string soql = $"SELECT PersonContactId FROM Account WHERE Id = '{accountId}' LIMIT 1";

            string url = $"{baseurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            string token = MigrateAccount.GetSalesforceTokenProd();

            var req = new HttpRequestMessage(HttpMethod.Get, url);

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();

            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            var obj = JObject.Parse(json);

            if (obj["records"] is null || obj["records"].Count() == 0)
            {
                return null;
            }

            string personId = obj["records"][0]?["PersonContactId"]?.ToString();

            return personId;

        }

        public static int UpdateSfContactAccountId(SqlConnection conn, string oldAccountId, string newAccountId)
        {

            string sql = @"UPDATE tbl_sf_contact
         SET sf_accountid = @newAccountId
         WHERE sf_accountid = @oldAccountId";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@newAccountId", newAccountId);
                cmd.Parameters.AddWithValue("@oldAccountId", oldAccountId);

                return cmd.ExecuteNonQuery();

            }

        }

        public static int UpdateSfByggAccountId(SqlConnection conn, string oldAccountId, string newAccountId)
        {

            string sql = @"UPDATE tbl_sf_Bygg
         SET accountid = @newAccountId
         WHERE accountid = @oldAccountId";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@newAccountId", newAccountId);
                cmd.Parameters.AddWithValue("@oldAccountId", oldAccountId);

                return cmd.ExecuteNonQuery();

            }

        }

        public static int UpdateSfAvtaleAccountId(SqlConnection conn, string oldAccountId, string newAccountId)
        {

            string sql = @"UPDATE tbl_sf_avtale
         SET AccountId = @newAccountId
         WHERE AccountId = @oldAccountId";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@newAccountId", newAccountId);
                cmd.Parameters.AddWithValue("@oldAccountId", oldAccountId);

                return cmd.ExecuteNonQuery();

            }

        }

        public static List<SfAvtaleRow> GetSfAvtaleByAccountId(SqlConnection conn, string accountId)
        {

            var list = new List<SfAvtaleRow>();

            string sql = "SELECT * FROM tbl_sf_avtale WHERE AccountId = @AccountId";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@AccountId", accountId);

                using (var r = cmd.ExecuteReader())
                {

                    while (r.Read())

                        list.Add(new SfAvtaleRow()
                        {
                            AvtaleId = r["avtaleid"] is DBNull ? null : r["avtaleid"].ToString(),
                            Name = r["name"] is DBNull ? null : r["name"].ToString(),
                            AccountId = r["AccountId"] is DBNull ? null : r["AccountId"].ToString(),
                            ContactId = r["ContactId"] is DBNull ? null : r["ContactId"].ToString(),
                            CostCenterId = r["CostCenterId__c"] is DBNull ? null : r["CostCenterId__c"].ToString(),
                            OwnerId = r["OwnerID"] is DBNull ? null : r["OwnerID"].ToString(),
                            StartDate = r["StartDate"] is DBNull ? null : r["StartDate"].ToString(),
                            Term = r["Term"] is DBNull ? null : r["Term"].ToString(),
                            OrderNumber = r["OrderNumber__c"] is DBNull ? null : r["OrderNumber__c"].ToString(),
                            ContractId = r["ContractID"] is DBNull ? null : r["ContractID"].ToString(),
                            ErrorMsg = r["errmsg"] is DBNull ? null : r["errmsg"].ToString(),
                            Created = r["created"] is DBNull ? null : r["created"].ToString(),
                            Updated = r["updated"] is DBNull ? null : r["updated"].ToString()

                        });

                }

            }

            return list;

        }

        public class SfAvtaleRow
        {

            public string AvtaleId { get; set; }
            public string Name { get; set; }
            public string AccountId { get; set; }
            public string ContactId { get; set; }
            public string CostCenterId { get; set; }
            public string OwnerId { get; set; }
            public string StartDate { get; set; }
            public string Term { get; set; }
            public string OrderNumber { get; set; }
            public string ContractId { get; set; }
            public string ErrorMsg { get; set; }
            public string Created { get; set; }
            public string Updated { get; set; }

        }

        public static object FixPrivKunde(string baseurl, string ocpkey, string sfid)
        {

            var http = new HttpClient();

            string soql = "SELECT Id, Name, CustomerID__c,OwnerID " + "FROM Account " + "WHERE id = '" + sfid + "'";

            string url = $"{baseurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            string token = MigrateAccount.GetSalesforceTokenProd();

            var req = new HttpRequestMessage(HttpMethod.Get, url);

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).GetAwaiter().GetResult();
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var obj = JObject.Parse(json);
            string Ownerid = "";
            foreach (var rec in obj["records"])
            {

                // Dim id = rec("Id")?.ToString()
                Ownerid = rec["OwnerId"]?.ToString();
                string id = rec["Id"]?.ToString();
                string custId = rec["CustomerID__c"]?.ToString();

                if (string.IsNullOrEmpty(id))
                    continue;

                string tempCustomerId;

                if (string.IsNullOrEmpty(custId))
                {
                    tempCustomerId = "TEMP";
                }
                else if (custId.StartsWith("TEMP_"))
                {
                    tempCustomerId = custId;
                }
                else
                {
                    tempCustomerId = $"TEMP_{custId}";
                }

                SetTempCustomerIdComposite(baseurl, ocpkey, id, tempCustomerId);

            }
            return Ownerid;
        }
        public static void SetTempCustomerIdComposite(string baseurl, string ocpkey, string accountId, string tempCustomerId)
        {

            var http = new HttpClient();

            string token = MigrateAccount.GetSalesforceTokenProd();

            var compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/Account/{accountId}"), new JProperty("referenceId", "updateAccount"), new JProperty("body", new JObject(new JProperty("CustomerID__c", tempCustomerId)))))));

            string url = $"{baseurl}/salesforce/v1/composite";

            var req = new HttpRequestMessage(HttpMethod.Post, url);

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            req.Content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

            var resp = http.SendAsync(req).GetAwaiter().GetResult();

            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            resp.EnsureSuccessStatusCode();

        }




    }
}
