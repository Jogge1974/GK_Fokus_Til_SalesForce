using Microsoft.Data.SqlClient;
// Imports Domain.Models
using MigrateFokusToSF.Domain.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;

namespace MigrateFokusToSF
{
    public static class SfContactModule
    {

        #region DTO



        public class SfResult
        {
            public string SfId { get; set; }
            public string ErrorMsg { get; set; }
        }

        #endregion

        #region Public entry point

        public static SfResult ProcessContacts(SqlConnection conn, ContactPair pair, string ocpkey, string apiurl, string sfToken)
        {

            if (pair.HasNone())
            {
                CreateDummyContact(conn, sfToken);
                return default;
            }

            var ConRes = new SfResult();

            foreach (var c in pair.All())
            {
                if (!IsValid(c))
                {
                    SaveError(conn, c, "Validation failed");
                    continue;
                }

                //string existing = FindExisting(conn, c.FkRowId);
                List<SfContactRow> existing = GetExisting(conn, c.FkRowId);
                
                var mailToUse = apiurl.Contains("-test") ? MigrateAccount.ConvertToInvalidEmail(c.Email, c.FirstName + "." + c.LastName) : MakeSafeEmail(c.Email);
                var sfContact = GetContact(conn, mailToUse, ocpkey, apiurl, sfToken, c.SfContactId);

                if(existing.Count > 1)
                {
                    LogHelper.WriteLine($"Det finns multipla rader för en och samma kontakt i tbl_sf_contact och fk_rowid: {c.FkRowId}. INGEN UPPDATERING GÖRS!");
                    continue;
                }
                if ((sfContact is null && !mailToUse.EndsWith("invalid")) || (existing.Count == 0 && string.IsNullOrEmpty(sfContact?["Id"]?.ToString())))
                {
                    // c.Billing = 0
                    var res = CreateContact(conn, c, ocpkey, apiurl, sfToken);
                    // SaveSfContact(conn, res)
                    if (c.Billing is { } arg1 && arg1 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Billing";
                        Role.SfContactId = res.SfId;
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    else if (c.Contact is { } arg2 && arg2 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Contact";
                        Role.SfContactId = res.SfId;
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    if (string.IsNullOrEmpty(res.SfId) == false & string.IsNullOrEmpty(c.SfAccountId) == false)
                    {
                        var roles = new List<string>() { "Invoice Contact" };
                        var result = ContactRela.UpsertSfAccountContactRelationRolesAsync(accessToken: sfToken, baseUrl: apiurl, accountId: c.SfAccountId, contactId: res.SfId, ocpkey: ocpkey, roles: roles, failIfMultiple: true, clearIfEmpty: false, ocpApimSubscriptionKey: ocpkey);

                        LogHelper.WriteLine(result.Action);
                        LogHelper.WriteLine(result.Id);
                        ConRes.SfId = res.SfId;
                        c.SfContactId = res.SfId;
                        SaveSfContact(conn, c);
                    }
                }
                else if (existing.Count == 0 && !string.IsNullOrEmpty(sfContact?["Id"]?.ToString()))
                {
                    var dbRow = new SfContactRow()
                    {
                        FkRowId = c.FkRowId,
                        RowId = c.FkRowId, // eller c.RowId dersom du har eget felt. Må være stabil sammen med fk_rowid
                        SfContactId = sfContact?["Id"]?.ToString(),
                        FirstName = sfContact?["FirstName"]?.ToString(),
                        LastName = sfContact?["LastName"]?.ToString(),
                        SfAccountId = sfContact?["AccountId"]?.ToString(),
                        Description = sfContact?["Description"]?.ToString(),
                        Billing = c.Billing,
                        Contact = c.Contact,
                        OwnerId = null,        // sett hvis du har det i payload
                        CostCenterNo = null,   // sett hvis du har det i payload
                        Email = c.Email,
                        Phone = c.Phone,
                        CellPhone = c.CellPhone,
                        ErrorMsg = null        // ✅ suksess
                    };

                    SaveSfContact(conn, dbRow);

                    if (c.Billing is { } arg1 && arg1 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Billing";
                        Role.SfContactId = sfContact?["Id"]?.ToString();
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    else if (c.Contact is { } arg2 && arg2 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Contact";
                        Role.SfContactId = Role.SfContactId = sfContact?["Id"]?.ToString();
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    if (string.IsNullOrEmpty(sfContact?["Id"]?.ToString()) == false & string.IsNullOrEmpty(c.SfAccountId) == false)
                    {
                        var roles = new List<string>() { "Invoice Contact" };
                        var result = ContactRela.UpsertSfAccountContactRelationRolesAsync(accessToken: sfToken, baseUrl: apiurl, accountId: c.SfAccountId, contactId: sfContact?["Id"]?.ToString(), ocpkey: ocpkey, roles: roles, failIfMultiple: true, clearIfEmpty: false, ocpApimSubscriptionKey: ocpkey);

                        LogHelper.WriteLine(result.Action);
                        LogHelper.WriteLine(result.Id);
                        ConRes.SfId = sfContact?["Id"]?.ToString();
                        c.SfContactId = sfContact?["Id"]?.ToString();
                        SaveSfContact(conn, c);
                    }
                }
                else if (existing.Count == 1)
                {
                    SfContactRow tbl_contact_row = existing.First();
                    var res = UpdateContactInclPhone(conn, tbl_contact_row, c, ocpkey, apiurl, sfToken);
                    if (c.Billing is { } arg3 && arg3 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Billing";
                        Role.SfContactId = res.SfId;
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    else if (c.Contact is { } arg4 && arg4 == 1)
                    {
                        var Role = new SfContactRole();
                        Role.Role = "Contact";
                        Role.SfContactId = res.SfId;
                        Role.SfAccountId = c.AccountId;
                        Role.RowId = c.RowId;
                        SaveContactRole(conn, Role);
                    }
                    if (string.IsNullOrWhiteSpace(res.SfId) == false)
                    {
                        c.SfContactId = res.SfId;
                        var roles = new List<string>() { "Invoice Contact" };
                        var result = ContactRela.UpsertSfAccountContactRelationRolesAsync(accessToken: sfToken, baseUrl: apiurl, accountId: c.SfAccountId, contactId: res.SfId, ocpkey: ocpkey, roles: roles, failIfMultiple: true, clearIfEmpty: false, ocpApimSubscriptionKey: ocpkey);

                        // LogHelper.WriteLine(result.Action)
                        // LogHelper.WriteLine(result.Id)
                        ConRes.SfId = res.SfId;
                        SaveSfContact(conn, c);
                    }

                    if (string.IsNullOrEmpty(c.SfContactId))
                    {
                        //var sfContact = GetContact(conn, c.Email, ocpkey, apiurl, sfToken);
                        c.SfContactId = sfContact?["Id"]?.ToString();
                        c.SfAccountId = sfContact?["AccountId"]?.ToString();
                        c.OwnerId = sfContact?["OwnerId"]?.ToString();
                        SaveSfContact(conn, c);
                    }

                }
            }
            return ConRes;
        }

        #endregion

        #region Validation
        public static void SaveContactRole(SqlConnection conn, SfContactRole role)
        {

            string sql = @"MERGE tbl_sf_contact_roles AS tgt
     USING (SELECT @row_id AS row_id, @sf_accountid AS sf_accountid, @sf_contactid AS sf_contactid, @role AS role) AS src(row_id, sf_accountid, sf_contactid, role)
     ON tgt.row_id = src.row_id AND tgt.role = src.role
     WHEN MATCHED THEN UPDATE SET sf_accountid = src.sf_accountid, sf_contactid = src.sf_contactid
     WHEN NOT MATCHED THEN INSERT (row_id, sf_accountid, sf_contactid, role) VALUES (src.row_id, src.sf_accountid, src.sf_contactid, src.role);";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@row_id", string.IsNullOrEmpty(role.RowId) ? global::System.DBNull.Value : role.RowId);
                cmd.Parameters.AddWithValue("@sf_accountid", string.IsNullOrEmpty(role.SfAccountId) ? global::System.DBNull.Value : role.SfAccountId);
                cmd.Parameters.AddWithValue("@sf_contactid", string.IsNullOrEmpty(role.SfContactId) ? global::System.DBNull.Value : role.SfContactId);
                cmd.Parameters.AddWithValue("@role", string.IsNullOrEmpty(role.Role) ? global::System.DBNull.Value : role.Role);

                cmd.ExecuteNonQuery();

            }

        }

        public class SfContactRole
        {

            public string RowId { get; set; }
            public string SfAccountId { get; set; }
            public string SfContactId { get; set; }
            public string Role { get; set; }

        }

        private static bool IsValid(SfContactRow c)
        {
            if (string.IsNullOrWhiteSpace(c.FirstName))
                return false;
            if (string.IsNullOrWhiteSpace(c.LastName))
                return false;
            if (string.IsNullOrWhiteSpace(c.AccountId))
                return false;
            return true;
        }

        #endregion

        #region Salesforce

        private static SfResult CreateContact(SqlConnection conn, SfContactRow c, string ocpkey, string apiurl, string sfToken)
        {
            string epost;

            if (apiurl.Contains("-test"))
            {
                epost = MigrateAccount.ConvertToInvalidEmail(c.Email, c.FirstName + "." + c.LastName);
            }
            else
            {
                epost = MakeSafeEmail(c.Email);
            }

            var payload = new
            {
                attributes = new { @type = "Contact" },
                c.AccountId,
                c.FirstName,
                c.LastName,
                c.Phone,
                MobilePhone = c.CellPhone,
                Email = epost,
                c.OwnerId,
                c.CurrencyIsoCode,
                c.Description,
                Type__c = "External"
            };

            return PostToSalesforce(conn, JsonConvert.SerializeObject(payload), c, ocpkey, apiurl, sfToken);
        }
        private static string N(string v)
        {
            if (v is null)
                return "";
            return v.Trim();
        }

        private static SfResult UpdateContact(SqlConnection conn, string sfId, SfContactRow c, string ocpkey, string apiurl, string sfToken)
        {

            string token2 = MigrateAccount.GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                // =========================================================
                // 1. GET eksisterende kontakt fra Salesforce
                // =========================================================
                var getResp = client.GetAsync($"{apiurl}/salesforce/v1/sobjects/contact/{sfId}").Result;

                string getBody = getResp.Content.ReadAsStringAsync().Result;

                if (!getResp.IsSuccessStatusCode)
                {
                    c.ErrorMsg = "GET failed: " + getBody;
                    SaveSfContact(conn, c);
                    return new SfResult() { ErrorMsg = c.ErrorMsg };
                }

                var sfObj = JObject.Parse(getBody);

                // =========================================================
                // 2. Diff – bygg PATCH-body
                // =========================================================
                var patch = new JObject();

                string sfFirstName = sfObj["FirstName"]?.ToString();
                string sfLastName = sfObj["LastName"]?.ToString();
                string sfEmail = sfObj["Email"]?.ToString();
                string sfDescription = sfObj["Description"]?.ToString();
                string sfName = sfObj["Name"]?.ToString();
                string sfAccountID = sfObj["AccountId"]?.ToString();
                string sfOwnerID = sfObj["OwnerId"]?.ToString();

                string epost;

                if (apiurl.Contains("-test"))
                {
                    epost = MigrateAccount.ConvertToInvalidEmail(c.Email, c.FirstName + "." + c.LastName);
                }
                else
                {
                    epost = MakeSafeEmail(c.Email);
                }


                string desiredName = $"{c.FirstName} {c.LastName}".Trim();

                if ((N(sfFirstName) ?? "") != (N(c.FirstName) ?? ""))
                    patch["FirstName"] = c.FirstName;
                if ((N(sfLastName) ?? "") != (N(c.LastName) ?? ""))
                    patch["LastName"] = c.LastName;
                if ((N(sfEmail) ?? "") != (N(epost) ?? ""))
                    patch["Email"] = epost;
                if ((N(sfDescription) ?? "") != (N(c.Description) ?? ""))
                    patch["Description"] = c.Description;
                // If N(sfName) <> desiredName Then patch("Name") = desiredName

                // =========================================================
                // 3. Ingen endringer → ferdig
                // =========================================================
                if (patch.Count == 0)
                {
                    c.ErrorMsg = null;
                    c.SfContactId = sfId;
                    c.SfAccountId = sfAccountID;
                    c.OwnerId = sfOwnerID;
                    SaveSfContact(conn, c);
                    return new SfResult() { SfId = sfId };
                }

                // =========================================================
                // 4. Composite PATCH (POST)
                // =========================================================
                var compositeBody = new JObject(new JProperty("allOrNone", false), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/Contact/{sfId}"), new JProperty("referenceId", "updateContact"), new JProperty("body", patch)))));

                var compositeContent = new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                var compResp = client.PostAsync($"{apiurl}/salesforce/v1/composite", compositeContent).Result;

                string compBody = compResp.Content.ReadAsStringAsync().Result;

                // =========================================================
                // 5. Tolke composite-respons
                // =========================================================
                if (compResp.IsSuccessStatusCode)
                {

                    var compObj = JObject.Parse(compBody);
                    var compResult = compObj["compositeResponse"][0];
                    int statusCode = compResult["httpStatusCode"].Value<int>();

                    if (statusCode >= 200 && statusCode < 300)
                    {
                        c.ErrorMsg = null;
                        c.SfContactId = sfId;
                        c.SfAccountId = sfAccountID;
                        c.OwnerId = sfOwnerID;
                        SaveSfContact(conn, c);
                        return new SfResult() { SfId = sfId };
                    }
                    else
                    {
                        string err = compResult["body"]?.ToString();
                        c.ErrorMsg = "Composite PATCH failed: " + err;
                        c.SfContactId = sfId;
                        c.SfAccountId = sfAccountID;
                        c.OwnerId = sfOwnerID;
                        SaveSfContact(conn, c);
                        return new SfResult() { ErrorMsg = c.ErrorMsg };
                    }
                }

                else
                {
                    c.ErrorMsg = "Composite call failed: " + compBody;
                    c.SfContactId = sfId;
                    c.SfAccountId = sfAccountID;
                    c.OwnerId = sfOwnerID;
                    SaveSfContact(conn, c);
                    return new SfResult() { ErrorMsg = c.ErrorMsg };
                }

            }
        }

        private static SfResult UpdateContactInclPhone(SqlConnection conn, SfContactRow tbl_sf_contactrow, SfContactRow c, string ocpkey, string apiurl, string sfToken)
        {

            string token2 = MigrateAccount.GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                // =========================================================
                // 1. GET eksisterende kontakt fra Salesforce
                // =========================================================
                var getResp = client.GetAsync($"{apiurl}/salesforce/v1/sobjects/contact/{tbl_sf_contactrow.SfContactId}").Result;

                string getBody = getResp.Content.ReadAsStringAsync().Result;

                if (!getResp.IsSuccessStatusCode)
                {
                    c.ErrorMsg = "GET failed: " + getBody;
                    SaveSfContact(conn, c);
                    return new SfResult() { ErrorMsg = c.ErrorMsg };
                }

                var sfObj = JObject.Parse(getBody);

                // =========================================================
                // 2. Diff – bygg PATCH-body
                // =========================================================
                var patch = new JObject();

                string sfFirstName = sfObj["FirstName"]?.ToString();
                string sfLastName = sfObj["LastName"]?.ToString();
                string sfEmail = sfObj["Email"]?.ToString();
                string sfDescription = sfObj["Description"]?.ToString();
                string sfName = sfObj["Name"]?.ToString();
                string sfAccountID = sfObj["AccountId"]?.ToString();
                string sfOwnerID = sfObj["OwnerId"]?.ToString();
                string sfPhone = sfObj["Phone"]?.ToString();
                string sfCellPhone = sfObj["MobilePhone"]?.ToString();

                string epost;

                if (apiurl.Contains("-test"))
                {
                    epost = MigrateAccount.ConvertToInvalidEmail(c.Email, c.FirstName + "." + c.LastName);
                }
                else
                {
                    epost = MakeSafeEmail(c.Email);
                }

                string desiredName = $"{c.FirstName} {c.LastName}".Trim();

                if ((N(sfFirstName) ?? "") != (N(c.FirstName) ?? ""))
                    patch["FirstName"] = c.FirstName;
                if ((N(sfLastName) ?? "") != (N(c.LastName) ?? ""))
                    patch["LastName"] = c.LastName;
                if ((N(sfEmail) ?? "") != (N(epost) ?? ""))
                    patch["Email"] = epost;
                if ((N(sfDescription) ?? "") != (N(c.Description) ?? ""))
                    patch["Description"] = c.Description;
                if (string.IsNullOrEmpty(sfPhone) && !string.IsNullOrEmpty(N(c.Phone)))
                    patch["Phone"] = c.Phone;
                if (string.IsNullOrEmpty(sfCellPhone) && !string.IsNullOrEmpty(N(c.CellPhone)))
                    patch["MobilePhone"] = c.CellPhone;
                // If N(sfName) <> desiredName Then patch("Name") = desiredName

                // =========================================================
                // 3. Ingen endringer → ferdig
                // =========================================================
                if (patch.Count == 0)
                {
                    c.ErrorMsg = null;
                    c.SfContactId = tbl_sf_contactrow.SfContactId;
                    c.SfAccountId = sfAccountID;
                    c.OwnerId = sfOwnerID;
                    SaveSfContact(conn, c);
                    return new SfResult() { SfId = tbl_sf_contactrow.SfContactId };
                }

                // =========================================================
                // 4. Composite PATCH (POST)
                // =========================================================
                var compositeBody = new JObject(new JProperty("allOrNone", false), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/Contact/{tbl_sf_contactrow.SfContactId}"), new JProperty("referenceId", "updateContact"), new JProperty("body", patch)))));

                var compositeContent = new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                var compResp = client.PostAsync($"{apiurl}/salesforce/v1/composite", compositeContent).Result;

                string compBody = compResp.Content.ReadAsStringAsync().Result;

                // =========================================================
                // 5. Tolke composite-respons
                // =========================================================
                if (compResp.IsSuccessStatusCode)
                {

                    var compObj = JObject.Parse(compBody);
                    var compResult = compObj["compositeResponse"][0];
                    int statusCode = compResult["httpStatusCode"].Value<int>();

                    if (statusCode >= 200 && statusCode < 300)
                    {
                        c.ErrorMsg = null;
                        c.SfContactId = tbl_sf_contactrow.SfContactId;
                        c.SfAccountId = sfAccountID;
                        c.OwnerId = sfOwnerID;
                        SaveSfContact(conn, c);
                        return new SfResult() { SfId = tbl_sf_contactrow.SfContactId };
                    }
                    else
                    {
                        string err = compResult["body"]?.ToString();
                        c.ErrorMsg = "Composite PATCH failed: " + err;
                        c.SfContactId = tbl_sf_contactrow.SfContactId;
                        c.SfAccountId = sfAccountID;
                        c.OwnerId = sfOwnerID;
                        SaveSfContact(conn, c);
                        return new SfResult() { ErrorMsg = c.ErrorMsg };
                    }
                }

                else
                {
                    c.ErrorMsg = "Composite call failed: " + compBody;
                    c.SfContactId = tbl_sf_contactrow.SfContactId;
                    c.SfAccountId = sfAccountID;
                    c.OwnerId = sfOwnerID;
                    SaveSfContact(conn, c);
                    return new SfResult() { ErrorMsg = c.ErrorMsg };
                }

            }
        }

        public static JObject GetContact(SqlConnection conn, string value, string ocpkey, string apiurl, string sfToken, string sfId = null)
        {

            string token2 = MigrateAccount.GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                // =========================================================
                // 1. GET eksisterende kontakt fra Salesforce
                // =========================================================
                string escapedValue = value?.Replace("\\", "\\\\").Replace("'", "\\'");
                string sql = $"SELECT FIELDS(ALL) FROM Contact WHERE Email = '{escapedValue}' LIMIT 1";
                string encodedQuery = Uri.EscapeDataString(sql);
                var getResp = client.GetAsync($"{apiurl}/salesforce/v1/query?q={encodedQuery}").Result;

                string getBody = getResp.Content.ReadAsStringAsync().Result;

                if (!getResp.IsSuccessStatusCode)
                {
                    return null;
                }

                var queryResult = JObject.Parse(getBody);

                // Salesforce query returnerar posterna i records-arrayen.
                // Returnera hela den första Contact-posten, inklusive alla fält.
                return queryResult["records"]?.First as JObject;
            }
        }



        public static SfResult PostToSalesforce(SqlConnection conn, string json, SfContactRow c, string ocpkey, string apiurl, string sftoken)
        {

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sftoken);

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);

                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var resp = client.PostAsync($"{apiurl}/salesforce/v1/sobjects/contact", content).Result;

                string body = resp.Content.ReadAsStringAsync().Result;

                if (resp.IsSuccessStatusCode)
                {
                    string id = JObject.Parse(body)["id"]?.ToString();

                    var dbRow = new SfContactRow()
                    {
                        FkRowId = c.FkRowId,
                        RowId = c.FkRowId, // eller c.RowId dersom du har eget felt. Må være stabil sammen med fk_rowid
                        SfContactId = id,
                        FirstName = c.FirstName,
                        LastName = c.LastName,
                        SfAccountId = c.SfAccountId,
                        Description = c.Description,
                        Billing = c.Billing,
                        Contact = c.Contact,
                        OwnerId = null,        // sett hvis du har det i payload
                        CostCenterNo = null,   // sett hvis du har det i payload
                        Email = c.Email,
                        Phone = c.Phone,
                        CellPhone = c.CellPhone,
                        ErrorMsg = null        // ✅ suksess
                    };

                    SaveSfContact(conn, dbRow);

                    return new SfResult() { SfId = id };
                }
                else
                {
                    string errText = body; // evt ParseSalesforceErrorMessage(body)

                    var dbRow = new SfContactRow()
                    {
                        FkRowId = c.FkRowId,
                        RowId = c.FkRowId,        // samme nøkkel som ved suksess
                        SfContactId = null,
                        FirstName = c.FirstName,
                        LastName = c.LastName,
                        SfAccountId = c.SfAccountId,
                        Billing = c.Billing,
                        Contact = c.Contact,
                        Description = c.Description,
                        OwnerId = null,
                        CostCenterNo = null,
                        Email = c.Email,
                        ErrorMsg = errText        // ✅ feil lagres i errormsg
                    };

                    SaveSfContact(conn, dbRow);

                    return new SfResult() { ErrorMsg = errText };
                }

            }
        }

        #endregion

        #region SQLite
        private static string FindExisting(SqlConnection conn, string fkRowId)
        {

            using (var cmd = new SqlCommand("SELECT sf_contactid FROM tbl_sf_contact WHERE fk_rowid = @fk", conn))
            {
                cmd.Parameters.AddWithValue("@fk", string.IsNullOrEmpty(fkRowId) ? global::System.DBNull.Value : fkRowId);

                var r = cmd.ExecuteScalar();

                // Ingen rad eller NULL i database
                if (r is null || ReferenceEquals(r, DBNull.Value))
                {
                    return null;
                }

                string value = r.ToString().Trim();

                // Tom eller whitespace
                if (string.IsNullOrWhiteSpace(value))
                {
                    return null;
                }

                return value;
            }

        }

        private static List<SfContactRow> GetExisting(SqlConnection conn, string fkRowId)
        {

            using (var cmd = new SqlCommand($"SELECT * FROM tbl_sf_contact WHERE fk_rowid = '{fkRowId}'", conn))
            {
                var reader = cmd.ExecuteReader();

                var result = new List<SfContactRow>();

                while (reader.Read())
                    result.Add(new SfContactRow()
                    {
                        RowId = reader["row_id"].ToString(),
                        SfContactId = reader["sf_contactid"].ToString(),
                        FirstName = reader["firstname"].ToString(),
                        LastName = reader["lastname"].ToString(),
                        SfAccountId = reader["sf_accountid"].ToString(),
                        FkRowId = reader["fk_rowid"].ToString(),
                        OwnerId = reader["ownerid"].ToString(),
                        Email = reader["email"].ToString(),
                        Billing = reader["billing"] is DBNull ? null : Convert.ToInt32(reader["billing"].ToString()),
                        Contact = reader["contact"] is DBNull ? null : Convert.ToInt32(reader["contact"].ToString()),
                        Phone = reader["phone"].ToString(),
                        CellPhone = reader["cellphone"].ToString()
                    });
                reader.Close();
                
                return result;
            }

        }


        private static string FindExistingv2(SqlConnection conn, string fkRowId)
        {

            using (var cmd = new SqlCommand("SELECT sf_contactid FROM tbl_sf_contact WHERE fk_rowid = @fk", conn))
            {
                cmd.Parameters.AddWithValue("@fk", string.IsNullOrEmpty(fkRowId) ? global::System.DBNull.Value : fkRowId);
                var r = cmd.ExecuteScalar();
                if (r is null)
                    return null;
                return r.ToString();
            }
        }

        public static void SaveSfContact(SqlConnection conn, SfContactRow row)
        {
            if (row is null)
                throw new ArgumentNullException(nameof(row));
            if (string.IsNullOrWhiteSpace(row.FkRowId))
                throw new ArgumentException("FkRowId mangler", nameof(row));
            if (string.IsNullOrWhiteSpace(row.RowId))
                throw new ArgumentException("RowId (row_id) mangler", nameof(row));

            using (var cmd = new SqlCommand(@"
        MERGE tbl_sf_contact AS tgt
        USING (SELECT
            @row_id AS row_id,
            @sf_contactid AS sf_contactid,
            @firstname AS firstname,
            @lastname AS lastname,
            @sf_accountid AS sf_accountid,
            @description AS description,
            @errormsg AS errormsg,
            @fk_rowid AS fk_rowid,
            @ownerid AS ownerid,
            @costcenterno AS costcenterno,
            @email AS email,
            @phone AS phone,
            @cellphone AS cellphone,
            @upd AS lastupdated,
            @billing AS billing,
            @contact AS contact
        ) AS src(row_id, sf_contactid, firstname, lastname, sf_accountid, description, errormsg, fk_rowid, ownerid, costcenterno, email, phone, cellphone, lastupdated, billing, contact)
        ON tgt.fk_rowid = src.fk_rowid AND tgt.row_id = src.row_id
        WHEN MATCHED THEN UPDATE SET
            sf_contactid = src.sf_contactid,
            firstname    = src.firstname,
            lastname     = src.lastname,
            sf_accountid = src.sf_accountid,
            description  = src.description,
            errormsg     = src.errormsg,
            ownerid      = src.ownerid,
            billing      = src.billing,
            contact      = src.contact,
            costcenterno = src.costcenterno,
            email        = src.email,
            phone        = src.phone,
            cellphone    = src.cellphone,
            lastupdated  = src.lastupdated
        WHEN NOT MATCHED THEN INSERT (
            row_id, sf_contactid, firstname, lastname, sf_accountid, description, errormsg, fk_rowid, ownerid, costcenterno, email, phone, cellphone, lastupdated, billing, contact
        ) VALUES (
            src.row_id, src.sf_contactid, src.firstname, src.lastname, src.sf_accountid, src.description, src.errormsg, src.fk_rowid, src.ownerid, src.costcenterno, src.email, src.phone, src.cellphone, src.lastupdated, src.billing, src.contact
        );
    ", conn))
            {

                cmd.Parameters.AddWithValue("@row_id", row.RowId);
                cmd.Parameters.AddWithValue("@sf_contactid", row.SfContactId ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@firstname", row.FirstName ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@lastname", row.LastName ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@sf_accountid", row.SfAccountId ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@description", row.Description ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@errormsg", string.IsNullOrWhiteSpace(row.ErrorMsg) ? global::System.DBNull.Value : row.ErrorMsg);
                cmd.Parameters.AddWithValue("@fk_rowid", row.FkRowId);
                cmd.Parameters.AddWithValue("@ownerid", row.OwnerId ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@billing", row.Billing ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@contact", row.Contact ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@costcenterno", row.CostCenterNo ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@upd", DateTime.Now.ToString());
                cmd.Parameters.AddWithValue("@email", row.Email ?? (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@phone", row.Phone != null ? row.Phone.Substring(0, Math.Min(49, row.Phone.Length)) : (object)DBNull.Value);
                cmd.Parameters.AddWithValue("@cellphone", row.CellPhone != null ? row.CellPhone.Substring(0, Math.Min(49, row.CellPhone.Length)) : (object)DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }

        private static void SaveSuccess(SqlConnection conn, SfContactRow row)
        {
            row.ErrorMsg = null;
            SaveSfContact(conn, row);
        }

        private static void SaveError(SqlConnection conn, SfContactRow row, string msg)
        {
            row.ErrorMsg = msg;
            SaveSfContact(conn, row);
        }

        #endregion

        #region Helpers

        public static string MakeSafeEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return Guid.NewGuid().ToString("N") + "@prod-sf.invalid";
            }

            //Specialare
            if (email == "thor.dremailto:thor.drechsler%40bilinord.nochsler@bilinord.no")
                email = "thor.drechsler@bilinord.no";
            if (email == "54348@circlekeurope.com / albr3@cirklekeurope.com")
                email = "54348@circlekeurope.com";
            if (email == "helge haavaag <helge.haavaag@nemus.no>")
                email = "helge.haavaag@nemus.no";

            email = email.Replace(" ", "").Trim();

            return email;
        }

        private static void CreateDummyContact(SqlConnection conn, string sfToken)
        {
            // Én kontrollert dummy – aldri duplikater
        }

        #endregion

    }
}
