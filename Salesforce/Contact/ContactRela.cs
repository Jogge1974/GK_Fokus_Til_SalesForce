using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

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
                    string newId = respDoc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body").GetProperty("id").GetString();

                    result.Action = "POST(composite)";
                    result.Id = newId;
                    result.RawCompositeResponse = respJson;

                }

                return result;

            }

        }



    }
}