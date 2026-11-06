using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using MigrateFokusToSF.Domain.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static MigrateFokusToSF.GetOracleContactData;
using static MigrateFokusToSF.SalesforceGatewayService;
using static MigrateFokusToSF.SfContactModule;

namespace MigrateFokusToSF
{

    public class SfAccountContactRelationResult
    {
        public string Action { get; set; }
        public string Id { get; set; }
        public string AccountId { get; set; }
        public string ContactId { get; set; }
        public string Roles { get; set; }
        public string RawCompositeResponse { get; set; }
    }

    public class ContactPhoneUpdate
    {
        public string Id { get; set; }
        public string Phone { get; set; }
        public string MobilePhone { get; set; }
    }

    static class ContactRela
    {
        public static string CleanupPhoneStringCompact(string phoneString)
        {

            // Hvis input er null eller tom, returner samme verdi
            if (string.IsNullOrWhiteSpace(phoneString))
            {
                return phoneString;
            }

            // Split på linjeskift og ta første linje
            string firstLine = System.Text.RegularExpressions.Regex.Split(phoneString, @"\r?\n")[0];

            // Fjern alle whitespace og trim
            string cleaned = System.Text.RegularExpressions.Regex.Replace(firstLine, @"\s+", "").Trim();

            return cleaned;

        }

        public static void FixContactPhone(string accessToken, string apiUrl, string ocpKey, SqlConnection conn, OracleConnection oracleConn, IEnumerable<string> dep)
        {
            var Avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, dep);
            foreach (var av in Avtaler)
            {
                LogHelper.WriteLine("Avtale: " + av.AvtaleNavn);
                string bill = av.billing_id;
                string cont = av.contact_id;
                var billsf = localSFContact.GetContactByRowId(conn, bill);
                var contsf = localSFContact.GetContactByRowId(conn, cont);
                if (billsf is not null)
                {
                    Console.Write("...Person: " + av.billingfirstname + " " + av.billinglastname);
                    var UpdatePhone = new ContactPhoneUpdate();
                    UpdatePhone.MobilePhone = CleanupPhoneStringCompact(av.billing_cell_phone);
                    UpdatePhone.Phone = CleanupPhoneStringCompact(av.billing_work_ph_num);
                    UpdatePhone.Id = billsf.SfContactId;
                    bool svar = EnsureContactPhonesAsync(accessToken, apiUrl, ocpKey, UpdatePhone);
                }
                if (contsf is not null)
                {
                    Console.Write("...Person: " + av.contact_first_name + " " + av.contact_last_name);
                    var UpdatePhone = new ContactPhoneUpdate();
                    UpdatePhone.MobilePhone = CleanupPhoneStringCompact(av.contact_cell_phone);
                    UpdatePhone.Phone = CleanupPhoneStringCompact(av.contact_work_ph_num);
                    UpdatePhone.Id = contsf.SfContactId;
                    bool svar = EnsureContactPhonesAsync(accessToken, apiUrl, ocpKey, UpdatePhone);
                }
            }

        }

        public static void UppdateraAllaTelefonnummer(string accessToken, string apiUrl, string ocpKey, SqlConnection conn)
        {
            string sql = $"SELECT Id, Phone, MobilePhone FROM Contact WHERE (Phone=null or Phone='') and MobilePhone != null and MobilePhone != '' LIMIT 200";
            List<ContactPhoneUpdate> contacts = GetPhonenumbersWithSql2(sql, accessToken, apiUrl, ocpKey);
            foreach (var c in contacts)
            {
                if (!string.IsNullOrEmpty(c.MobilePhone))
                {
                    Dictionary<string, string> data = new Dictionary<string, string>();
                    data["Phone"] = c.MobilePhone;

                    bool svar = PatchDataToSalesForce("Contact", c.Id, data, accessToken, apiUrl, ocpKey);
                    if (svar)
                        LogHelper.WriteLine($"Uppdaterat {c.Id}: Tel: {c.Phone}->{c.MobilePhone}");
                    else
                    {
                        LogHelper.WriteLine($"Fel. Gick inte uppdatera {c.Id}");
                    }
                }
            }

        }
        public static void UppdateraTelefonnummerForKoststed(string koststed, string accessToken, string apiUrl, string ocpKey, SqlConnection conn)
        {
            string sql = $"SELECT Id, Name, CostCenterId__c, Contact.Id, Contact.Phone, Contact.MobilePhone FROM ServiceContract  WHERE ContactId!=null and  CostCenterId__c='{koststed}' and (Contact.Phone=null or Contact.Phone='') LIMIT 200";
            List<ContactPhoneUpdate> contacts = GetPhonenumbersWithSql(sql, accessToken, apiUrl, ocpKey);
            foreach (var c in contacts)
            {
                if (!string.IsNullOrEmpty(c.MobilePhone))
                {
                    Dictionary<string, string> data = new Dictionary<string, string>();
                    data["Phone"] = c.MobilePhone;

                    bool svar = PatchDataToSalesForce("Contact", c.Id, data, accessToken, apiUrl, ocpKey);
                    if (svar)
                        LogHelper.WriteLine($"Uppdaterat {c.Id}: Tel: {c.Phone}->{c.MobilePhone}");
                    else
                    {
                        LogHelper.WriteLine($"Fel. Gick inte uppdatera {c.Id}");
                    }
                }
            }

        }


        public static void RensaNollorItelefonnummer(string accessToken, string apiUrl, string ocpKey, SqlConnection conn)
        {
            List<ContactPhoneUpdate> contacts = GetPhonenumbersWithZeros(accessToken, apiUrl, ocpKey);
            foreach (var c in contacts)
            {
                string phone = CleanPhoneNumber(c.Phone);
                string mobilePhone = CleanPhoneNumber(c.MobilePhone);

                if (c.Phone != phone || c.MobilePhone != mobilePhone)
                {
                    Dictionary<string, string> data = new Dictionary<string, string>();
                    data["Phone"] = phone;
                    data["MobilePhone"] = mobilePhone;

                    bool svar = PatchDataToSalesForce("Contact", c.Id, data, accessToken, apiUrl, ocpKey);
                    if(svar)
                        LogHelper.WriteLine($"Uppdaterat {c.Id}: Tel: {c.Phone}->{phone}, Mobil: {c.MobilePhone}->{mobilePhone}");
                    else
                    {
                        LogHelper.WriteLine($"Fel. Gick inte uppdaterat {c.Id}: Tel: {c.Phone}->{phone}, Mobil: {c.MobilePhone}->{mobilePhone}");
                    }
                }
            }

        }
        public static List<ContactPhoneUpdate> GetPhonenumbersWithSql2(string sql, string accessToken, string apiUrl, string ocpKey)
        {
            string queryUrl = $"{apiUrl}/salesforce/v1/query/?q={sql}";

            List<ContactPhoneUpdate> contacts = new List<ContactPhoneUpdate>();

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);

                LogHelper.WriteLine($"{Convert.ToInt32(doc["totalSize"])} træffar. Om >200 måste vi køra igen.");
                JArray recs = doc["records"] as JArray;

                if (recs != null && recs.Count > 0)
                {
                    foreach (var rec in recs)
                    {
                        contacts.Add(new ContactPhoneUpdate
                        {
                            Id = rec["Id"]?.ToString(),
                            Phone = rec["Phone"]?.ToString(),
                            MobilePhone = rec["MobilePhone"]?.ToString()
                        });
                    }
                }
            }
            return contacts;
        }


        public static List<ContactPhoneUpdate> GetPhonenumbersWithSql(string sql, string accessToken, string apiUrl, string ocpKey)
        {
            string queryUrl = $"{apiUrl}/salesforce/v1/query/?q={sql}";

            List<ContactPhoneUpdate> contacts = new List<ContactPhoneUpdate>();

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);

                LogHelper.WriteLine($"{Convert.ToInt32(doc["totalSize"])} træffar. Om >200 måste vi køra igen.");
                JArray recs = doc["records"] as JArray;

                if (recs != null && recs.Count > 0)
                {
                    foreach (var rec in recs)
                    {
                        var contact = JObject.FromObject(rec["Contact"]);
                        contacts.Add(new ContactPhoneUpdate
                        {
                            Id = contact["Id"]?.ToString(),
                            Phone = contact["Phone"]?.ToString(),
                            MobilePhone = contact["MobilePhone"]?.ToString()
                        });
                    }
                }
            }
            return contacts;
        }


        public static List<ContactPhoneUpdate> GetPhonenumbersWithZeros(string accessToken, string apiUrl, string ocpKey)
        {
            string soql = $"SELECT Id,Phone,MobilePhone FROM Contact WHERE Phone like '% 00%0' or MobilePhone like '% 00%0' LIMIT 200";
            string queryUrl = $"{apiUrl}/salesforce/v1/query/?q={soql}";

            List<ContactPhoneUpdate> contacts = new List<ContactPhoneUpdate>();

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);
                JArray recs = doc["records"] as JArray;

                if (recs != null && recs.Count > 0)
                {
                    foreach (var rec in recs)
                    {
                        contacts.Add(new ContactPhoneUpdate
                        {
                            Id = rec["Id"]?.ToString(),
                            Phone = rec["Phone"]?.ToString(),
                            MobilePhone = rec["MobilePhone"]?.ToString()
                        });
                    }
                }
            }
            return contacts;
        }

        public static string? CleanPhoneNumber(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            // Ta bort mellanslag och bindestreck
            var cleaned = Regex.Replace(value, @"[\s-]", "");

            // Norskt nummer med landskod: +47 + 8 siffror
            var international = Regex.Match(cleaned, @"^\+47\d{8}");

            if (international.Success)
                return international.Value;

            // Norskt nummer utan landskod: 8 siffror
            var local = Regex.Match(cleaned, @"^\d{8}");

            if (local.Success)
                return local.Value;

            return null;
        }

        public static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return false;

            email = email.Trim();

            if (email.Any(char.IsWhiteSpace))
                return false;

            try
            {
                var address = new System.Net.Mail.MailAddress(email);
                return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
            }
            catch (FormatException)
            {
                return false;
            }
        }


        public static void UppdateraKontakterPaAvtal(string koststed, string accessToken, string apiUrl, string ocpKey, SqlConnection conn, OracleConnection oracleConn, string specielleAvtaler = "")
        {

            string soql = $"SELECT Id, Name, CostCenterId__c FROM ServiceContract WHERE ContactId=null and CostCenterId__c='{koststed}'";
            List<JObject> avtalerSalesForce = Utilities.GetDataFromSalesforce(soql, accessToken, ocpKey, apiUrl);

            if (avtalerSalesForce != null)
            {
                string avtalsId = string.Join(", ", avtalerSalesForce.Select(a => $"'{a["Id"]?.ToString()}'"));
                List<JObject> tbl_sf_avtal = Utilities.GetDataFromSqlServer(conn, $"SELECT avtaleid, ContractID FROM tbl_sf_avtale WHERE ContractId in ({avtalsId})");
                
                //string oracleAvtalsId = string.Join(", ", $"'{tbl_sf_avtal.Select(a => a["avtaleid"]?.ToString())}'");
                string oracleAvtalsId = string.Join(", ", tbl_sf_avtal.Select(a => a["avtaleid"]?.ToString()).Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => $"'{id.Replace("'", "''")}'"));
                if (!string.IsNullOrEmpty(specielleAvtaler))
                {
                    oracleAvtalsId = specielleAvtaler;
                }

                var fokusavtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, new List<string> { koststed }, speciellAvtale: oracleAvtalsId);

                foreach (var avtal in fokusavtaler)
                {
                    if (avtal.billing_id is null)
                    {
                        LogHelper.WriteLine($"Avtale: {avtal.AvtaleNavn} - Billing contact saknas. Avtalsid (RowId)={avtal.AVTALEID}");
                        continue;
                    }

                    //Finns personen i tbl_sf_contacs?
                    List<JObject> sf_contacts = Utilities.GetDataFromSqlServer(conn, $"SELECT * FROM tbl_sf_contact WHERE row_id='{avtal.billing_id}'");

                    if (sf_contacts.Count == 0)
                    {
                        var oracleContact = MapOracleToContact(avtal, true);

                        if (oracleContact == null)
                        {
                            //LogHelper.WriteLine($"Avtale: {avtal.AvtaleNavn} - Billing contact saknas i Oracle. Avtalsid (RowId)={avtal.AVTALEID}. Vi kan inte skapa upp den i Salesforce.");
                            continue;
                        }

                        //LogHelper.WriteLine($"Avtale: {avtal.AvtaleNavn} - Kontakt saknas i tbl_sf_contacs. Kontaktens RowId={avtal.billing_id}. Vi førsøker skapa upp den");

                        var mailToUse = apiUrl.Contains("-test") ? MigrateAccount.ConvertToInvalidEmail(oracleContact.Email, oracleContact.FirstName + "." + oracleContact.LastName) : MakeSafeEmail(oracleContact.Email);
                        if(!IsValidEmail(mailToUse))
                        {
                            LogHelper.WriteLine($"Avtale: {avtal.AvtaleNavn} - Billing contact har ogiltig epostadresse. Avtalsid (RowId)={avtal.AVTALEID}. Epost: {mailToUse}. Vi kan ikke skapa upp den i Salesforce.");
                            continue;
                        }
                        var sfContact = GetContact(conn, mailToUse, ocpKey, apiUrl, accessToken);

                        string sfContactId = sfContact?["Id"]?.ToString();
                        SfContactRow dbRow = null;

                        if (!string.IsNullOrEmpty(sfContactId))
                        {
                            dbRow = new SfContactRow()
                            {
                                FkRowId = avtal.billing_id,
                                RowId = avtal.billing_id, // eller c.RowId dersom du har eget felt. Må være stabil sammen med fk_rowid
                                SfContactId = sfContactId,
                                FirstName = sfContact?["FirstName"]?.ToString(),
                                LastName = sfContact?["LastName"]?.ToString(),
                                SfAccountId = sfContact?["AccountId"]?.ToString(),
                                Description = sfContact?["Description"]?.ToString(),
                                Billing = 1,
                                Contact = null,
                                OwnerId = null,        // sett hvis du har det i payload
                                CostCenterNo = null,   // sett hvis du har det i payload
                                Email = mailToUse,
                                Phone = sfContact?["Phone"]?.ToString(),
                                CellPhone = sfContact?["MobilePhone"]?.ToString(),
                                ErrorMsg = null        // ✅ suksess
                            };
                        }
                        else
                        {
                            List<JObject> tbl_sf_avtale = Utilities.GetDataFromSqlServer(conn, $"select AccountId, OwnerId from tbl_sf_avtale where avtaleid = '{avtal.AVTALEID}'");
                            if (tbl_sf_avtale != null && tbl_sf_avtale.Count == 1)
                            {
                                var sf_avtal = tbl_sf_avtale.First();

                                dbRow = new SfContactRow()
                                {
                                    FkRowId = avtal.billing_id,
                                    RowId = avtal.billing_id, // eller c.RowId dersom du har eget felt. Må være stabil sammen med fk_rowid
                                    FirstName = oracleContact.FirstName,
                                    LastName = oracleContact.LastName,
                                    SfAccountId = sf_avtal?["AccountId"]?.ToString(),
                                    Description = oracleContact.Description,
                                    Billing = 1,
                                    Contact = null,
                                    OwnerId = sf_avtal?["OwnerId"]?.ToString(),        // sett hvis du har det i payload
                                    CostCenterNo = koststed,   // sett hvis du har det i payload
                                    Email = mailToUse,
                                    Phone = oracleContact.Phone,
                                    CellPhone = oracleContact.CellPhone,
                                    ErrorMsg = null        // ✅ suksess
                                };

                                var payload = new
                                {
                                    attributes = new { @type = "Contact" },
                                    AccountId = dbRow.SfAccountId,
                                    dbRow.FirstName,
                                    dbRow.LastName,
                                    dbRow.Phone,
                                    MobilePhone = dbRow.CellPhone,
                                    Email = dbRow.Email,
                                    dbRow.OwnerId,
                                    dbRow.CurrencyIsoCode,
                                    dbRow.Description,
                                    Type__c = "External"
                                };

                                string json = JsonConvert.SerializeObject(payload);
                                SfResult res = PostToSalesforce(conn, json, dbRow, ocpKey, apiUrl, accessToken);
                                if (!string.IsNullOrWhiteSpace(res?.SfId))
                                {
                                    dbRow.SfContactId = res.SfId;
                                    sfContactId = res.SfId;
                                }
                            }
                        }
                        SaveSfContact(conn, dbRow);

                        var Role = new SfContactRole();
                        Role.Role = "Billing";
                        Role.SfContactId = sfContactId;
                        Role.SfAccountId = dbRow.SfAccountId;
                        Role.RowId = dbRow.RowId;
                        SaveContactRole(conn, Role);

                        if (!string.IsNullOrEmpty(sfContactId) && !string.IsNullOrEmpty(dbRow.SfAccountId))
                        {
                            var roles = new List<string>() { "Invoice Contact" };
                            var result = ContactRela.UpsertSfAccountContactRelationRolesAsync(accessToken: accessToken, baseUrl: apiUrl, accountId: sfContact?["AccountId"]?.ToString(), contactId: sfContactId, ocpkey: ocpKey, roles: roles, failIfMultiple: true, clearIfEmpty: false, ocpApimSubscriptionKey: ocpKey);

                            //LogHelper.WriteLine(result.Action);
                            //LogHelper.WriteLine(result.Id);
                            SaveSfContact(conn, dbRow);
                        }

                        // Nu vill jag ju Patcha ContactId till SalesForce-ServiceContractet
                        Dictionary<string, string> data = new Dictionary<string, string>();
                        data["ContactId"] = sfContactId;
                        string contractId = tbl_sf_avtal
                            .Where(x => string.Equals(
                                x["avtaleid"]?.ToString()?.Trim(),
                                avtal.AVTALEID?.Trim(),
                                StringComparison.OrdinalIgnoreCase))
                            .Select(a => a["ContractID"]?.ToString()?.Trim())
                            .FirstOrDefault();

                        bool svar = PatchDataToSalesForce("ServiceContract", contractId, data, accessToken, apiUrl, ocpKey);
                        if (svar)
                            LogHelper.WriteLine($"Uppdaterat {contractId} {avtal.AvtaleNavn} med ny kontakt; {oracleContact.FirstName} {oracleContact.LastName}");
                        else
                        {
                            LogHelper.WriteLine($"Fel. Gick inte uppdatera {contractId}");
                        }
                    }
                    else
                    {
                        //LogHelper.WriteLine($"Avtale: {avtal.AvtaleNavn} - Kontakt finns redan i tbl_sf_contacs. Vi behøver inte skapa upp den utan bara uppdatera kontaktuppgiften i SalesForce.");
                        // Nu vill jag ju Patcha ContactId till SalesForce-ServiceContractet
                        Dictionary<string, string> data = new Dictionary<string, string>();
                        data["ContactId"] = sf_contacts.First()["sf_contactid"].ToString();
                        string contractId = tbl_sf_avtal
                            .Where(x => string.Equals(
                                x["avtaleid"]?.ToString()?.Trim(),
                                avtal.AVTALEID?.Trim(),
                                StringComparison.OrdinalIgnoreCase))
                            .Select(a => a["ContractID"]?.ToString()?.Trim())
                            .FirstOrDefault();

                        bool svar = PatchDataToSalesForce("ServiceContract", contractId, data, accessToken, apiUrl, ocpKey);
                        if (svar)
                            LogHelper.WriteLine($"Uppdaterat {contractId} {avtal.AvtaleNavn} med ny kontakt: {sf_contacts.First()["firstname"]} {sf_contacts.First()["lastname"]}");
                        else
                        {
                            LogHelper.WriteLine($"Fel. Gick inte uppdatera {contractId}");
                        }
                    }
                }
            }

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


        public static bool EnsureContactPhonesAsync(string accessToken, string apiUrl, string ocpKey, ContactPhoneUpdate @record, string apiVersion = "v62.0")
        {


            if (@record is null || string.IsNullOrWhiteSpace(@record.Id))
            {
                return false;
            }

            // 1) GET current values
            string soql = $"SELECT Id,Phone,MobilePhone FROM Contact WHERE Id = '{@record.Id}'";
            string queryUrl = $"{apiUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

            string currentPhone = null;
            string currentMobile = null;

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);
                JArray recs = doc["records"] as JArray;

                if (recs is null || recs.Count == 0)
                {
                    return false; // contact not found
                }

                JObject r0 = (JObject)recs[0];
                currentPhone = r0["Phone"]?.ToString();
                currentMobile = r0["MobilePhone"]?.ToString();
            }

            // Normaliser litt (valgfritt, men praktisk)
            string newPhone = string.IsNullOrWhiteSpace(@record.Phone) ? null : @record.Phone.Trim();
            string newMobile = string.IsNullOrWhiteSpace(@record.MobilePhone) ? null : @record.MobilePhone.Trim();
            string oldPhone = string.IsNullOrWhiteSpace(currentPhone) ? null : currentPhone.Trim();
            string oldMobile = string.IsNullOrWhiteSpace(currentMobile) ? null : currentMobile.Trim();

            // 2) Build PATCH body only with changed fields
            var body = new JObject();
            bool hasChanges = false;
            string updates = "";

            if ((oldPhone ?? "") != (newPhone ?? ""))
            {
                body["Phone"] = ToJTokenOrNull(newPhone);
                updates = " - Phone,";
                hasChanges = true;
            }

            if ((oldMobile ?? "") != (newMobile ?? ""))
            {
                body["MobilePhone"] = ToJTokenOrNull(newMobile);
                updates = updates + " - MobilPhone ";
                hasChanges = true;
            }


            if (!hasChanges)
            {
                LogHelper.WriteLine(" - No Updates");
                return true; // no update needed
            }

            // 3) PATCH via composite
            var payloadObj = new
            {
                allOrNone = false,
                compositeRequest = new[] {
            new
                    {
                @method = "PATCH",
                referenceId = "patchContact",
                url = $"/services/data/{apiVersion}/sobjects/Contact/{@record.Id}",
                body
            }
        }
            };

            string payload = JsonConvert.SerializeObject(payloadObj);

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.PostAsync(apiUrl + "/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                LogHelper.WriteLine(updates);
                return resp.IsSuccessStatusCode;
            }

        }
        private static JToken ToJTokenOrNull(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return JValue.CreateNull();
            }

            return new JValue(value);
        }

        public static SfAccountContactRelationResult UpsertSfAccountContactRelationRolesAsync(string accessToken, string baseUrl, string accountId, string contactId, string ocpkey, List<string> roles, string apiVersion = "62.0", bool failIfMultiple = false, bool clearIfEmpty = false, string ocpApimSubscriptionKey = null)
        {

            using (var httpClient = new HttpClient())
            {

                // Headers
                // httpClient.DefaultRequestHeaders.Clear()
                // httpClient.DefaultRequestHeaders.Add("Authorization", accessToken)
                // httpClient.DefaultRequestHeaders.Add("Content-Type", "application/json")
                httpClient.DefaultRequestHeaders.Clear();
                httpClient.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                // If Not String.IsNullOrEmpty(ocpApimSubscriptionKey) Then
                // httpClient.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpApimSubscriptionKey)
                // End If

                // 1️⃣ Lookup existing relation
                string soql = $"SELECT Id, Roles FROM AccountContactRelation WHERE AccountId = '{accountId}' AND ContactId = '{contactId}' LIMIT 2";

                string q = Uri.EscapeDataString(soql);
                string queryUrl = $"{baseUrl}/salesforce/v1/query/?q={q}";

                var lookupResponse = httpClient.GetAsync(queryUrl).GetAwaiter().GetResult();
                lookupResponse.EnsureSuccessStatusCode();

                string lookupJson = lookupResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var lookupDoc = JsonDocument.Parse(lookupJson);
                var root = lookupDoc.RootElement;

                int totalSize = root.GetProperty("totalSize").GetInt32();

                if (totalSize > 1 && failIfMultiple)
                {
                    throw new Exception($"Fant flere AccountContactRelation for AccountId={accountId} og ContactId={contactId}");
                }

                // 2️⃣ Build Roles value
                string rolesValue = null;

                if (roles is not null && roles.Count > 0)
                {
                    rolesValue = string.Join(";", roles);
                }
                else if (clearIfEmpty)
                {
                    rolesValue = null;
                }
                else
                {
                    rolesValue = "";
                }

                string compositeUrl = $"{baseUrl}/salesforce/v1/composite";

                var result = new SfAccountContactRelationResult()
                {
                    AccountId = accountId,
                    ContactId = contactId,
                    Roles = rolesValue
                };

                // 3️⃣ PATCH if exists
                if (totalSize >= 1)
                {

                    string relId = root.GetProperty("records")[0].GetProperty("Id").GetString();

                    var payloadObj = new
                    {
                        allOrNone = true,
                        compositeRequest = new[] {
                        new
                            {
                            @method = "PATCH",
                            referenceId = "patchRel",
                            url = $"/services/data/v{apiVersion}/sobjects/AccountContactRelation/{relId}",
                                                                                        body = new { Roles = rolesValue }
                        }
                    }
                    };

                    string payload = System.Text.Json.JsonSerializer.Serialize(payloadObj);

                    var content = new StringContent(payload, Encoding.UTF8, "application/json");

                    var resp = httpClient.PostAsync(compositeUrl, content).GetAwaiter().GetResult();
                    resp.EnsureSuccessStatusCode();

                    string respJson = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    result.Action = "PATCH(composite)";
                    result.Id = relId;
                    result.RawCompositeResponse = respJson;
                }

                else
                {
                    // 4️⃣ CREATE via composite

                    var payloadObj = new
                    {
                        allOrNone = true,
                        compositeRequest = new[] {
                        new
                            {
                            @method = "POST",
                            referenceId = "createRel",
                            url = $"/services/data/v{apiVersion}/sobjects/AccountContactRelation",
                            body = new
                                {
                                AccountId = accountId,
                                ContactId = contactId,
                                Roles = rolesValue
                            }
                        }
                    }
                    };

                    string payload = System.Text.Json.JsonSerializer.Serialize(payloadObj);
                    var content = new StringContent(payload, Encoding.UTF8, "application/json");

                    var resp = httpClient.PostAsync(compositeUrl, content).GetAwaiter().GetResult();
                    resp.EnsureSuccessStatusCode();

                    string respJson = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    var respDoc = JsonDocument.Parse(respJson);

                    JsonElement response = respDoc.RootElement.GetProperty("compositeResponse")[0];

                        int statusCode = response.GetProperty("httpStatusCode").GetInt32();

                    if((statusCode < 200 || statusCode > 299))
                    {
                        string? errorCode = null;

                        if (response.TryGetProperty("body", out JsonElement body) && body.ValueKind == JsonValueKind.Array && body.GetArrayLength() > 0)
                        {
                            var firstError = body[0];

                            if (firstError.TryGetProperty("errorCode", out JsonElement errorCodeElement))
                            {
                                errorCode = errorCodeElement.GetString();
                            }
                        }

                        LogHelper.WriteLine($"AccountContactRelation kunde inte skapas. {errorCode}");

                        return result;
                    }

                    
                    string newId = respDoc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body").GetProperty("id").GetString();

                    result.Action = "POST(composite)";
                    result.Id = newId;
                    result.RawCompositeResponse = respJson;

                }

                return result;

            }

        }

        public static void DeleteAccountsInSalesforce(string token, string url, string ocpkey)
        {
            string soql = "SELECT Id FROM Account WHERE CustomerID__c LIKE 'X%'";
            List<JObject> accounts = Utilities.GetDataFromSalesforce(soql, token, ocpkey, url);

            foreach (var account in accounts)
            {
                string accountId = account["Id"]?.ToString();
                if (!string.IsNullOrEmpty(accountId))
                {
                    bool deleted = Utilities.DeleteDataFromSalesforce("Account", accountId, token, url, ocpkey);
                    if (deleted)
                    {
                        LogHelper.WriteLine($"Deleted Account with Id: {accountId}");
                    }
                    else
                    {
                        LogHelper.WriteLine($"Failed to delete Account with Id: {accountId}");
                    }
                }
            }
        }
    }
}