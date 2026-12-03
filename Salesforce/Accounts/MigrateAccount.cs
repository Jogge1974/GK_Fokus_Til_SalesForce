using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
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

namespace MigrateFokusToSF
{

    public static class MigrateAccount
    {

        public static JArray GetAccountIDs(string ids, string ocpkey, string apiurl)
        {

            string token2 = GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {

                // === HEADERS ===
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                // 👇 VIKTIG: Authorization SKAL settes slik
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);




                string url = $"{apiurl}/salesforce/v1/query/?q=" + "SELECT Id,Name,CustomerID__c,CompanyRegistrationNumber__c,ExternalID__c " + "FROM Account WHERE id IN (" + ids + ") LIMIT 200";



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
        public class SfUserLookupResult
        {
            public string Upn { get; set; }
            public string SfUserId { get; set; }
            public bool CreatedInSf { get; set; }
            public string ErrorMessage { get; set; }
        }
        public static SfUserLookupResult EnsureSfUserByUpn(SqlConnection conn, string sfid, string sfToken, string ocpKey, string apiUrl)
        {

            var result = new SfUserLookupResult() { Upn = "" };

            try
            {
                EnsureSfUserTable(conn);

                string baseUrl = NormalizeSfBaseUrl(apiUrl);
                string token2 = GetSalesforceTokenProd();
                // Dim soql As String =
                // $"SELECT Id, Username FROM User WHERE Username LIKE '{EscapeSoql(upnWithLike)}' LIMIT 1"

                // Bruk FederationIdentifier (SF sin ekte UPN med riktig case), konsistent med
                // PrestageSfUsers/GetSFOwnerID – ikke Username (kan ha avvikende form).
                string soql = $"SELECT Id, FederationIdentifier FROM User where Id = '{EscapeSoql(sfid)}' LIMIT 1";

                string url = $"{baseUrl}/query/?q={Uri.EscapeDataString(soql)}";

                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                    LogHelper.WriteLine($"Getting user record: [{sfid}]");

                    var response = client.GetAsync(url).GetAwaiter().GetResult();

                    string responseJson = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new Exception($"SF query failed ({response.StatusCode}): {responseJson}");
                    }

                    var root = JsonConvert.DeserializeObject<JObject>(responseJson);
                    JArray records = root["records"] as JArray;

                    if (records is not null && records.Count > 0)
                    {

                        string sfUserId = records[0]["Id"]?.ToString();
                        string sfupn = records[0]["FederationIdentifier"]?.ToString();
                        SaveSfUser(conn, sfupn, sfid);

                        result.Upn = sfupn;
                        result.SfUserId = sfUserId;
                        result.CreatedInSf = false;

                        return result;

                    }

                    // Dim bruker = Post_User(token, dprecord, apiUrl)
                    // 
                    // SaveSfUser(conn, bruker.Upn, bruker.Id)


                    // result.Upn = bruker.Upn
                    // result.SfUserId = bruker.Id
                    // result.CreatedInSf = True

                    return result;

                }
            }

            catch (Exception ex)
            {

                result.ErrorMessage = ex.Message;
                LogHelper.WriteLine($"EnsureSfUserByUpn failed for {sfid}: {ex.Message}");
                return result;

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

        public static void EnsureSfUserTable(SqlConnection conn)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"IF OBJECT_ID(N'tbl_sf_user', N'U') IS NULL
CREATE TABLE tbl_sf_user (
    upn NVARCHAR(450) COLLATE Latin1_General_BIN2 PRIMARY KEY,
    sf_userid NVARCHAR(MAX) NOT NULL
);";

                cmd.ExecuteNonQuery();

            }

        }
        public static void MigrateAccountData(SqlConnection conn, OAuthConfig CustKeys, OAuthConfig EmpsKeys, string produrl, OracleConnection connection, string ocpkey, string env, string sourceUrl, string sourceOcpKey, OAuthConfig sourceCustKeys)
        {
            try
            {
                string tokenProd = SFToken.GetTokenCustomer(CustKeys);
                string SfToken = dpUtil.RequestToken("https://login.microsoftonline.com/2ee9dc6c-c8c5-4dc5-becd-502e17631358/oauth2/v2.0/token", CustKeys.ClientId, CustKeys.ClientSecret, CustKeys.Scope, ocpkey);
                string tokenEmp = SFToken.GetTokenEmps(EmpsKeys);
                var dpCustomersProd = GetAllDPCustomers(ocpkey, tokenProd, produrl, "210");
                SaveDPCustomers(conn, dpCustomersProd);

                //SyncDpData(conn, tokenEmp, EmpsKeys, tokenEmp, produrl)
                //Dim results = SyncLocalSfAccountsFromSalesforce(conn, connection, SfToken, produrl, ocpkey, tokenProd, CustKeys)

                UpdateDPAccounts(conn, tokenProd, false, produrl, ocpkey, CustKeys, tokenEmp, EmpsKeys, connection, env, sourceUrl, sourceOcpKey, sourceCustKeys);
            }
            // SaveDPCustomers(conn, dpCustomersProd)
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                dpUtil.WriteLog(ex);
            }
        }

        public static void UpdateKunderFraDP(SqlConnection conn, OAuthConfig customerConfig, string url)
        {
            try
            {
                string token_dp = dpUtil.RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey);
                int counter = 0;
                //Get customers fra DP
                List<JsonElement> result;

                using (var client = new HttpClient())
                {

                    // Headers
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", customerConfig.OcpSubscriptionKey);
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                    client.DefaultRequestHeaders.Add("api-version", "1");
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token_dp}");

                    string baseUri = $"{url}/customerdataplatform/v1/Customers?maxPageSize=3000&companyId=210";

                    string requestUri = baseUri;

                    do
                    {
                        result = new List<JsonElement>();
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

                        counter += result.Count;

                        SaveDPCustomers2(conn, result);

                        // Read continuationToken from headers
                        IEnumerable<string> argvalues = null;
                        if (response.Headers.TryGetValues("continuationToken", out argvalues))
                        {
                            string tokenHeader = response.Headers.GetValues("continuationToken").FirstOrDefault();
                            requestUri = $"{baseUri}&continuationToken={tokenHeader}";

                            LogHelper.WriteLine($"{counter} / {result.Count}");
                        }
                        else
                        {
                            LogHelper.WriteLine($"Färdig.");
                            break;
                        }
                    } while (true);
                }

            }
            // SaveDPCustomers(conn, dpCustomersProd)
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                dpUtil.WriteLog(ex);
            }
        }

        public class SfAccountCheckResult
        {
            public string DpId { get; set; }
            public string LocalId { get; set; }
            public string SfId { get; set; }

            public string LocalExternalId { get; set; }
            public string SfExternalId { get; set; }

            public string LocalIndustry { get; set; }
            public string SfIndustry { get; set; }

            public string LocalOwnerId { get; set; }
            public string SfOwnerId { get; set; }

            public string FokusOwnerID { get; set; }

            public bool HasChanged { get; set; }
            public string ErrorMessage { get; set; }

            /// <summary>Kunde-nr (reskontro) – for rapportering/opprydding.</summary>
            public string CustomerId { get; set; }
            /// <summary>KAM er en sluttet ansatt (&lt;upn&gt;_EXP) i Fokus – bør ryddes i Fokus.</summary>
            public bool KamExpired { get; set; }
            /// <summary>Rå KAM-verdi fra Fokus (nyttig når KamExpired = True eller KAM mangler i tbl_sf_user).</summary>
            public string KamValue { get; set; }
        }

        /// <summary>Tellere for én kunde-synk-kjøring (nullstilles ved start av UpdateDPAccounts).</summary>
        public class SyncStats
        {
            public int Created { get; set; }          // nye konti opprettet i SF
            public int CreateFailed { get; set; }     // opprettelse feilet (ekte feil, f.eks. postnummer)
            public int DuplicateInSf { get; set; }     // duplikat DUPLICATE_VALUE med ulik orgnr (manuell vurdering)
            public int LinkedLocal { get; set; }       // duplikat samme kunde -> koblet lokal rad til eksisterende SF-konto
            public int DkExcluded { get; set; }        // DK (companyId 410) utelatt (solgt)
            public int Existing { get; set; }         // fantes i SF fra før
            public int SfOwnerUpdated { get; set; }   // PASS 1: SF-eier satt fra Fokus
            public int DpOwnerUpdated { get; set; }   // PASS 2: dP-eier satt fra SF
            public int LocalAttrUpdated { get; set; } // ExternalID/Industry speilet lokalt
            public int Noop { get; set; }             // ingen endring
            public int ExpiredKam { get; set; }       // sluttede KAM (_EXP) funnet
            public int SyncFailed { get; set; }       // V2-synk kastet (f.eks. SF avviste eier-oppdatering)
            public int OraLocalHit { get; set; }      // Oracle-oppslag traff lokalt (tbl_ora_customers)
            public int OraLocalMiss { get; set; }     // lokalt bom (ingen aktiv Oracle-kunde) – ingen live-tur
            public int OraFallbackHit { get; set; }   // (V2-fallback, kun uten preFokus) live-Oracle fant noe
            public int OraFallbackEmpty { get; set; } // (V2-fallback, kun uten preFokus) live-Oracle tomt
                                                      // Eier-fallback: hvilket steg som ga eieren (per kunde gjennom V2).
            public int OwnerViaKam { get; set; }
            public int OwnerViaAvtale { get; set; }
            public int OwnerViaProsjekt { get; set; }
            public int OwnerViaWorkorder { get; set; }
            public int OwnerViaDummy { get; set; }
        }

        /// <summary>Delt teller for gjeldende kunde-synk-kjøring. / Shared counters for the current customer sync run.</summary>
        public static SyncStats RunStats = new SyncStats();

        /// <summary>Utfalls-kategori for gjeldende kunde (settes underveis, brukes til snitt-tid per kategori).</summary>
        public static string LastCustomerCategory = "Ukjent";

        // ─── Enkel steg-timing (akkumulert per navn) for å finne tidstyver ───
        public static Dictionary<string, long> RunTimersMs = new Dictionary<string, long>();
        public static Dictionary<string, int> RunTimerHits = new Dictionary<string, int>();

        /// <summary>Legg til målt tid (ms) på en navngitt bøtte. Tråd-enkelt (sekvensiell bruk).</summary>
        public static void AddTiming(string name, long ms)
        {
            long cur = 0L;
            RunTimersMs.TryGetValue(name, out cur);
            RunTimersMs[name] = cur + ms;
            int hits = 0;
            RunTimerHits.TryGetValue(name, out hits);
            RunTimerHits[name] = hits + 1;
        }

        /// <summary>Nullstill alle timere (ved kjørestart).</summary>
        public static void ResetTimings()
        {
            RunTimersMs.Clear();
            RunTimerHits.Clear();
        }

        /// <summary>Skriver timing-oversikt sortert på total tid (desc) til loggen.</summary>
        public static void WriteTimings()
        {
            if (RunTimersMs.Count == 0)
                return;
            LogHelper.WriteLine("   --- Steg-timing (total / antall / snitt ms) ---");
            foreach (var kv in RunTimersMs.OrderByDescending(x => x.Value))
            {
                int hits = 0;
                RunTimerHits.TryGetValue(kv.Key, out hits);
                double avg = hits > 0 ? kv.Value / (double)hits : 0d;
                LogHelper.WriteLine($"   {kv.Key.PadRight(28)} {kv.Value / 1000.0d,10:0.0}s  n={hits}  snitt={avg,7:0.0}ms");
            }
        }

        /// <summary>Stoppeklokke som måler tid siden forrige Lap og bokfører på navngitt bøtte.</summary>
        public class StepTimer
        {
            private Stopwatch sw = Stopwatch.StartNew();
            /// <summary>Bokfør tid siden forrige Lap/opprettelse på {name}, og start på nytt.</summary>
            public void Lap(string name)
            {
                AddTiming(name, sw.ElapsedMilliseconds);
                sw.Restart();
            }
            /// <summary>Nullstill klokka uten å bokføre (hopp over et steg).</summary>
            public void Skip()
            {
                sw.Restart();
            }
        }
        public static SfUser Get_SFUserFromOwnerid(string ownerid, SqlConnection conn, string sfToken, string ocpKey, string apiurl)
        {

            string query = "SELECT * FROM tbl_sf_user WHERE sf_userid = @ownerid";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            cmd.Parameters.AddWithValue("@ownerid", string.IsNullOrEmpty(ownerid) ? global::System.DBNull.Value : ownerid);

            var reader = cmd.ExecuteReader();

            try
            {
                if (reader.Read())
                {
                    return new SfUser()
                    {
                        Sf_UserId = ReferenceEquals(reader["sf_userid"], DBNull.Value) ? null : reader["sf_userid"].ToString(),
                        Upn = ReferenceEquals(reader["upn"], DBNull.Value) ? null : reader["upn"].ToString()
                    };
                }
                else
                {
                    var userResult = EnsureSfUserByUpn(conn, ownerid, sfToken, ocpKey, apiurl);

                    string sfUserId = userResult.SfUserId;
                    return null;
                }
            }
            finally
            {
                reader.Close();
            }

        }
        private static void SyncSfUsers(HttpClient client, string apiUrl, SqlConnection sqliteConnection, string ocpkey, string token2)
        {

            string baseUrl = NormalizeSfBaseUrl(apiUrl);

            string soql = "SELECT Id, FederationIdentifier,EmployeeNumber,Name " + "FROM User " + "WHERE EmployeeNumber != NULL";

            string nextUrl = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

            using (var transaction = sqliteConnection.BeginTransaction())
            {

                while (!string.IsNullOrWhiteSpace(nextUrl))
                {

                    var req = new HttpRequestMessage(HttpMethod.Get, nextUrl);

                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                    req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

                    using (var resp = client.SendAsync(req).GetAwaiter().GetResult())
                    {

                        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        if (!resp.IsSuccessStatusCode)
                        {
                            throw new Exception($"Kunne ikke hente Salesforce-brukere: {json}");
                        }

                        var root = JObject.Parse(json);
                        JArray records = root["records"] as JArray;

                        if (records is not null)
                        {

                            foreach (JObject @record in records)
                            {

                                string sfUserId = @record["Id"]?.ToString();

                                string employeeNumber = @record["EmployeeNumber"]?.ToString();

                                if (string.IsNullOrWhiteSpace(sfUserId) || string.IsNullOrWhiteSpace(employeeNumber))
                                {

                                    continue;
                                }

                                string upn = @record["FederationIdentifier"]?.ToString();
                                // GetUpnByEmployeeNumber(
                                // sqliteConnection,
                                // transaction,
                                // employeeNumber
                                // )

                                if (string.IsNullOrWhiteSpace(upn))
                                {
                                    LogHelper.WriteLine($"Fant ikke UPN for EmployeeNumber={employeeNumber}, " + $"SfUserId={sfUserId}");

                                    continue;
                                }

                                SaveSfUser(sqliteConnection, transaction, upn, sfUserId);

                            }

                        }

                        bool done = (bool)root["done"]?.Value<bool>();

                        if (done)
                        {
                            nextUrl = null;
                        }
                        else
                        {
                            string nextRecordsUrl = root["nextRecordsUrl"]?.ToString();

                            if (string.IsNullOrWhiteSpace(nextRecordsUrl))
                            {
                                nextUrl = null;
                            }
                            else
                            {
                                nextUrl = BuildNextSalesforceUrl(baseUrl, nextRecordsUrl);

                            }
                        }

                    }
                }

                transaction.Commit();

            }

        }
        private static string GetUpnByEmployeeNumber(SqlConnection connection, SqlTransaction transaction, string employeeNumber)
        {

            const string sql = "SELECT TOP (1) userPrincipalName " + "FROM tbl_dP_Users " + "WHERE TRIM(nr) = TRIM(@nr) " + "  AND userPrincipalName IS NOT NULL " + "  AND TRIM(userPrincipalName) <> '' " + ";";

            using (var cmd = connection.CreateCommand())
            {

                cmd.Transaction = transaction;
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@nr", string.IsNullOrEmpty(employeeNumber) ? global::System.DBNull.Value : employeeNumber.Trim());

                var result = cmd.ExecuteScalar();

                if (result is null || ReferenceEquals(result, DBNull.Value))
                {
                    return null;
                }

                return result.ToString().Trim().ToLowerInvariant();

            }

        }
        private static void SaveSfUser(SqlConnection connection, SqlTransaction transaction, string upn, string sfUserId)
        {

            if (string.IsNullOrWhiteSpace(upn) || string.IsNullOrWhiteSpace(sfUserId))
            {
                return;
            }

            string normalizedUpn = upn.Trim().ToLowerInvariant();

            string localPart = GetUpnLocalPart(normalizedUpn);

            if (string.IsNullOrWhiteSpace(localPart))
            {
                return;
            }

            // Fjern gammel lokal variant og alle gamle domenevarianter
            // for samme brukernavn.
            const string deleteSql = "DELETE FROM tbl_sf_user " + "WHERE LOWER(TRIM(upn)) = @localPart " + "   OR LOWER(TRIM(upn)) LIKE @localWithDomain;";

            using (var deleteCmd = connection.CreateCommand())
            {

                deleteCmd.Transaction = transaction;
                deleteCmd.CommandText = deleteSql;

                deleteCmd.Parameters.AddWithValue("@localPart", localPart);

                deleteCmd.Parameters.AddWithValue("@localWithDomain", localPart + "@%");

                deleteCmd.ExecuteNonQuery();

            }

            const string insertSql = "MERGE tbl_sf_user AS tgt " + "USING (SELECT @upn AS upn, @sfUserId AS sf_userid) AS src(upn, sf_userid) " + "ON tgt.upn = src.upn " + "WHEN MATCHED THEN UPDATE SET " + "sf_userid = src.sf_userid " + "WHEN NOT MATCHED THEN INSERT (upn, sf_userid) VALUES (src.upn, src.sf_userid);";

            // Lagre uten domene
            InsertSfUser(connection, transaction, insertSql, localPart, sfUserId);

            // Lagre full UPN hvis den faktisk inneholder domene
            if (!string.Equals(normalizedUpn, localPart, StringComparison.OrdinalIgnoreCase))
            {

                InsertSfUser(connection, transaction, insertSql, normalizedUpn, sfUserId);

            }

        }
        private static void InsertSfUser(SqlConnection connection, SqlTransaction transaction, string sql, string upn, string sfUserId)
        {

            using (var insertCmd = connection.CreateCommand())
            {

                insertCmd.Transaction = transaction;
                insertCmd.CommandText = sql;

                insertCmd.Parameters.AddWithValue("@upn", upn);

                insertCmd.Parameters.AddWithValue("@sfUserId", sfUserId);

                insertCmd.ExecuteNonQuery();

            }

        }
        private static string GetUpnLocalPart(string upn)
        {

            if (string.IsNullOrWhiteSpace(upn))
            {
                return null;
            }

            string value = upn.Trim().ToLowerInvariant();
            int atPosition = value.IndexOf('@');

            if (atPosition < 0)
            {
                return value;
            }

            if (atPosition == 0)
            {
                return null;
            }

            return value.Substring(0, atPosition);

        }
        public static string BuildNextSalesforceUrl(string baseUrl, string nextRecordsUrl)
        {

            if (string.IsNullOrWhiteSpace(nextRecordsUrl))
            {
                return null;
            }

            if (Uri.IsWellFormedUriString(nextRecordsUrl, UriKind.Absolute))
            {
                return nextRecordsUrl;
            }

            string relativeUrl = nextRecordsUrl.Trim();

            // Salesforce returnerer typisk:
            // /services/data/v65.0/query/...
            // 
            // Gatewayen forventer:
            // /salesforce/v1/query/...

            relativeUrl = Regex.Replace(relativeUrl, @"^/services/data/v\d+\.\d+", "", RegexOptions.IgnoreCase);

            return baseUrl.TrimEnd('/') + "/" + relativeUrl.TrimStart('/');

        }
        public static List<SfAccountCheckResult> SyncLocalSfAccountsFromSalesforceOne(SqlConnection conn, OracleConnection connection, string SFToken, string apiUrl, string ocpKey, string tokenprod, OAuthConfig CustKeys, string reskontrono)
        {

            var results = new List<SfAccountCheckResult>();

            // Indeksert enkeltoppslag på kunden (ikke full tabell-reload per kunde)
            var accounts = GetLocalAccountsWithSfId(conn, reskontrono);

            // LogHelper.WriteLine($"Accounts to check: {accounts.Count}")
            string token = GetSalesforceTokenProd();
            var startTime2 = DateTime.UtcNow;
            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                // client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey)
                // client.DefaultRequestHeaders.Add("Authorization", sfToken)

                // Dim url As String =
                // $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}"

                // Dim req As New HttpRequestMessage(HttpMethod.Get, url)

                // req.Headers.Authorization = New Headers.AuthenticationHeaderValue("Bearer", token2)
                // req.Headers.Add("Ocp-apim-subscription-key", ocpKey)

                // Dim resp = client.SendAsync(req).GetAwaiter().GetResult()

                // SyncSfUsers(client, apiUrl, conn, ocpKey, token)

                string customerIdsText = new XElement("text", new XCData(@"
2000409
2000853
2002274
2002740
2003048
2003042
2003103
2003375
")).Value;

                var customerIds = new HashSet<string>(customerIdsText.Split(new[] { Constants.vbCrLf, Constants.vbLf, Constants.vbCr }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)), StringComparer.OrdinalIgnoreCase);




                int lv_upd = 0;
                int lv_tot = 0;
                int lv_cnt = 0;
                string lv_step = "";
                bool lv_patch = false;
                lv_tot = accounts.Count;
                foreach (var acc in accounts.OrderByDescending(a => a.name ?? "", StringComparer.OrdinalIgnoreCase).Where(a => (a.CustomerID__c ?? "") == (reskontrono ?? "")))
                {
                    // For Each acc In accounts.OrderByDescending(Function(a) If(a.name, ""), StringComparer.OrdinalIgnoreCase).Where(Function(a) customerIds.Contains(a.CustomerID__c))
                    lv_cnt += 1;
                    lv_step = "loop start";
                    if (DateTime.UtcNow - startTime2 >= TimeSpan.FromSeconds(3490d))
                    {
                        // sfToken = GetSalesforceTokenProd()
                        startTime2 = DateTime.UtcNow;
                        lv_step = "new token";
                        token = GetSalesforceTokenProd();
                        SFToken = dpUtil.RequestToken("https://login.microsoftonline.com/2ee9dc6c-c8c5-4dc5-becd-502e17631358/oauth2/v2.0/token", CustKeys.ClientId, CustKeys.ClientSecret, CustKeys.Scope, ocpKey);
                    }
                    var result = new SfAccountCheckResult()
                    {
                        DpId = acc.DpId,
                        LocalId = acc.Id,
                        LocalExternalId = acc.ExternalID__c,
                        LocalIndustry = acc.Industry,
                        LocalOwnerId = acc.OwnerId
                    };

                    try
                    {
                        lv_step = "GetSfAcccountByID";
                        // Lokal-først fra tbl_sf_customers (pre-staget); live-fallback for nye/manglende
                        var sf = GetSfAccountByIdLocal(conn, acc.Id);
                        if (sf is null)
                            sf = GetSfAccountById(client, apiUrl, acc.Id, ocpKey, token);

                        if (sf is null)
                        {
                            result.ErrorMessage = "Not found in Salesforce";
                            UpdateAccountError(conn, acc.DpId, result.ErrorMessage);
                            results.Add(result);
                            continue;
                        }
                        string FokusOwnerId = "";
                        lv_step = "GetCustomersFromOracleById";
                        // Lokal-først fra tbl_ora_customers (pre-staget); live-fallback hvis ikke funnet
                        var Fokus = GetOraCustomerLocal(conn, acc.CompanyRegistrationNumber__c, acc.CustomerID__c);
                        if (Fokus is null || Fokus.Count == 0)
                            Fokus = oraAccounts.GetCustomersFromOracleById(connection, acc.CompanyRegistrationNumber__c, acc.CustomerID__c);
                        if (Fokus.Count > 0)
                        {
                            // LogHelper.WriteLine($" Fokus: {Fokus.Count} ")
                            lv_step = "Get_SFUSer";
                            var sfUser = Get_SFUser(Fokus[0].KAM, conn);
                            FokusOwnerId = (sfUser?.Sf_UserId) ?? "005Sh000005LzSDIA0"; // "gk.koordinator@gk.no"
                        }
                        else
                        {
                            FokusOwnerId = "005Sh000005LzSDIA0";
                        }

                        // Dim FokusOwnerId As String = If(sfUser?.Sf_UserId, "005Sh000005LzSDIA0") ' "gk.koordinator@gk.no"
                        // Dim FokusOwnerId = Get_SFUser(Fokus(0).KAM, conn).Sf_UserId
                        lv_step = "Get_dPCustomer";
                        var dpOwnerUpn = GetAccounts.Get_dPCustomer(conn, acc.DpId, acc.CustomerID__c, acc.CompanyRegistrationNumber__c);
                        string dpOwnerUpnEpost = Conversions.ToString(dpOwnerUpn["ownerId"]);

                        result.FokusOwnerID = FokusOwnerId;
                        result.SfId = sf.Id;
                        result.SfExternalId = sf.ExternalID__c;
                        result.SfIndustry = sf.Industry;
                        result.SfOwnerId = sf.OwnerId;

                        bool hasChanged = false;
                        bool HasChangedOwner = false;
                        if (!Same(acc.ExternalID__c, sf.ExternalID__c))
                            hasChanged = true;
                        if (!Same(acc.Industry, sf.Industry))
                            hasChanged = true;
                        if (!Same3(acc.OwnerId, sf.OwnerId, FokusOwnerId))
                            HasChangedOwner = true;
                        // If Not Same(acc.OwnerId, sf.OwnerId) Then 
                        result.HasChanged = hasChanged;

                        if (HasChangedOwner)
                        {
                            lv_step = "HasChangedOwner";
                            var fksdt = DateTime.Now.AddYears(-50);
                            if (Fokus.Count > 0)
                            {
                                fksdt = Conversions.ToDate(Fokus[0].LAST_UPD);
                            }
                            var sfdt = sf.LastModifiedDate.HasValue ? sf.LastModifiedDate.Value.ToUniversalTime() : DateTime.Now.AddYears(-50);
                            Debug.WriteLine(fksdt.ToString("yyyy-MM-dd HH:mm:ss"));
                            Debug.WriteLine(sfdt.ToString("yyyy-MM-dd HH:mm:ss"));
                            Debug.WriteLine(fksdt > sfdt);
                            // If 
                            // Else
                            if (fksdt > sfdt || (acc.OwnerId ?? "") == (FokusOwnerId ?? "") & FokusOwnerId != "005Sh000005LzSDIA0")
                            {
                                // Update SF sin owner og dP,samt LocalAccount
                                lv_upd += 1;
                                lv_step = "UpdateSfAccountOwner";
                                UpdateSfAccountOwner(client, apiUrl, acc.Id, FokusOwnerId, ocpKey, token);
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, FokusOwnerId);
                                string LocalAcc = Get_SFUserByOwnerid(FokusOwnerId, conn)?.Upn;
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($" - UPDATED1 account dpid={acc.DpId},  " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Fokus");
                                lv_patch = true;
                            }
                            else if (sf.OwnerId == "005Sh000005LzSDIA0" & acc.OwnerId == "005Sh000005LzSDIA0" & FokusOwnerId != "005Sh000005LzSDIA0")
                            {
                                lv_upd += 1;
                                lv_step = "UpdateSfAccountOwner";
                                UpdateSfAccountOwner(client, apiUrl, acc.Id, FokusOwnerId, ocpKey, token);
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, FokusOwnerId);
                                string LocalAcc = Get_SFUserByOwnerid(FokusOwnerId, conn)?.Upn;
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($" - UPDATED2 account dpid={acc.DpId},  " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Bak to Fokus");
                                lv_patch = true;
                            }
                            // Update dP sin owner, Samt LocalAccount
                            else if (!Same(acc.OwnerId, sf.OwnerId))
                            {
                                lv_upd += 1;
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, sf.OwnerId);
                                string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                lv_step = "UpdateDP_OwnerID";
                                UpdateDP_OwnerID(acc.DpId, upn, conn, ocpKey, SFToken, apiUrl);
                                string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($" - UPDATED3 account dpid={acc.DpId}, " + $"Owner local='{LocalAcc}' sf='{upn}' - Salesforce");
                                lv_patch = true;
                            }
                            else
                            {
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                if (!SameCase(dpOwnerUpnEpost, SfAcc))
                                {
                                    lv_upd += 1;
                                    UpdateDP_OwnerID(acc.DpId, SfAcc, conn, ocpKey, SFToken, apiUrl);
                                    string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                                    LogHelper.WriteLine($" - UPDATED4 account dpid={acc.DpId}, " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Epost update - dP");
                                    lv_patch = true;
                                }
                            }
                        }
                        else if (dpOwnerUpn["ownerid"] is DBNull || string.IsNullOrWhiteSpace(dpOwnerUpn["ownerid"].ToString()))
                        {
                            string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            GetUsers.DpUser dprecord = null;
                            string UserPrincipalName = "";
                            if (!string.IsNullOrWhiteSpace(upn))
                            {
                                string upnnr = new string(upn.Where(char.IsDigit).ToArray());
                                if (upnnr is DBNull || string.IsNullOrWhiteSpace(upnnr))
                                {
                                    UserPrincipalName = upn;
                                }
                                else
                                {
                                    dprecord = GetUsers.GetDpUser(upnnr, conn);
                                    UserPrincipalName = dprecord.UserPrincipalName;
                                }
                                // Dim ownerid = GetSFOwnerID(dprecord.UserPrincipalName, token, conn, dprecord.UserPrincipalName.Split("@"c)(0).ToUpper(), dprecord, apiUrl)
                                lv_step = "UpdateDP_OwnerID2";
                                UpdateDP_OwnerID(acc.DpId, UserPrincipalName, conn, ocpKey, SFToken, apiUrl);
                                lv_upd += 1;
                                LogHelper.WriteLine($" - UPDATED5 account dpid={acc.DpId}, " + $"Owner local='' sf='{upn}' - BlankOwner - dummy@gk.no");
                                lv_patch = true;
                            }
                        }
                        else if (Conversions.ToBoolean(Operators.ConditionalCompareObjectEqual(dpOwnerUpn["ownerid"], "gk.koordinator@gk.no", false)))
                        {
                            string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            lv_step = "UpdateDP_OwnerID3";
                            UpdateDP_OwnerID(acc.DpId, upn, conn, ocpKey, SFToken, apiUrl);
                            lv_upd += 1;
                            LogHelper.WriteLine($" - UPDATED6 " + $"Owner local='{dpOwnerUpn["ownerid"]}' sf='{upn}' - Sets dummy@gk.no");
                            lv_patch = true;
                        }
                        else
                        {
                            string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            if (!SameCase(dpOwnerUpnEpost, SfAcc))
                            {
                                Debug.Print(acc.CustomerID__c);
                                UpdateDP_OwnerID(acc.DpId, SfAcc, conn, ocpKey, SFToken, apiUrl);
                                // Dim LocalAcc As String = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn
                                lv_upd += 1;
                                LogHelper.WriteLine($" - UPDATED7 account dpid={acc.DpId}, " + $"Owner dP='{dpOwnerUpnEpost}' sf='{SfAcc}' - Epost update - dP");
                                lv_patch = true;
                            }
                        }

                        if (hasChanged)
                        {
                            lv_step = "UpdateLocalSFAccountFromSF";
                            UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, sf.OwnerId);
                            string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                            string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            lv_upd += 1;
                            LogHelper.WriteLine($" - UPDATED8 account dpid={acc.DpId}, Id={acc.Id}, " + $"ExternalID local='{acc.ExternalID__c}' sf='{sf.ExternalID__c}', " + $"Industry local='{acc.Industry}' sf='{sf.Industry}', " + $"Owner local='{LocalAcc}' sf='{SfAcc}'");
                        }

                        else if (!lv_patch)
                        {
                            LogHelper.WriteLine($" - NOOP account dpid={acc.DpId}, Id={acc.Id}");
                        }
                        else
                        {
                            lv_patch = false;
                        }
                    }

                    catch (Exception ex)
                    {

                        result.ErrorMessage = ex.Message;
                        UpdateAccountError(conn, acc.DpId, ex.Message);

                        LogHelper.WriteLine($" - Step: {lv_step} " + $"ERROR account dpid={acc.DpId}, Id={acc.Id}: {ex.ToString()}");
                        Debug.Print("Err");

                    }

                    results.Add(result);

                }
                // LogHelper.WriteLine($" Antall updated {lv_upd} av {lv_tot}")
            }

            return results;

        }

        /// <summary>
    /// NY eier-synk (V2). Samme signatur som SyncLocalSfAccountsFromSalesforceOne, men eier-logikken
    /// er skrevet om i to klare pass:
    ///   PASS 1 – Fokus ↔ SF (Fokus er master, kun to tilfeller):
    ///     Regel 1: SF-eier = dummy (GK Koordinator) og Fokus har en reell eier  → SF ← Fokus
    ///     Regel 2: Fokus-kunden er endret (LAST_UPD) ETTER at kontoen ble opprettet i SF (CreatedDate)
    ///              og Fokus-eier avviker fra SF-eier                            → SF ← Fokus
    ///     (Vi pusher aldri dummy ned til SF – en fjernet KAM nullstiller ikke SF-eier.)
    ///   PASS 2 – SF ↔ dP (dP speiler alltid SF, alltid småbokstaver):
    ///     Regel 3+4: avviker dP fra SF (innhold ELLER bokstavstørrelse) → dP = LCase(upn(SF-eier))
    /// Den gamle SyncLocalSfAccountsFromSalesforceOne er beholdt urørt.
    /// </summary>
        public static List<SfAccountCheckResult> SyncLocalSfAccountsFromSalesforceOneV2(SqlConnection conn, OracleConnection connection, string SFToken, string apiUrl, string ocpKey, string tokenprod, OAuthConfig CustKeys, string reskontrono, string sourceOcpKey, string sourceToken, string sourceUrl, List<oraAccounts.OracleCustomer> preFokus = null)
        {

            const string DUMMY = "005Sh000005LzSDIA0";   // GK Koordinator (dummy-eier)
            var results = new List<SfAccountCheckResult>();

            var accounts = GetLocalAccountsWithSfId(conn, reskontrono);
            // Cachet token (fornyes automatisk i GetSalesforceTokenProd hvert 50. min).
            string token = GetSalesforceTokenProd();

            using (var client = new HttpClient())
            {
                string lv_step = "";

                var fksdt = default(DateTime);
                foreach (var acc in accounts.OrderByDescending(a => a.name ?? "", StringComparer.OrdinalIgnoreCase).Where(a => (a.CustomerID__c ?? "") == (reskontrono ?? "")))
                {

                    var result = new SfAccountCheckResult()
                    {
                        DpId = acc.DpId,
                        LocalId = acc.Id,
                        CustomerId = acc.CustomerID__c,
                        LocalExternalId = acc.ExternalID__c,
                        LocalIndustry = acc.Industry,
                        LocalOwnerId = acc.OwnerId
                    };

                    try
                    {
                        // --- Hent SF-konto (lokal-først, live-fallback) ---
                        lv_step = "GetSfAccountById";
                        var sf = GetSfAccountByIdLocal(conn, acc.Id);
                        if (sf is null)
                            sf = GetSfAccountById(client, apiUrl, acc.Id, ocpKey, token);
                        if (sf is null)
                        {
                            result.ErrorMessage = "Not found in Salesforce";
                            UpdateAccountError(conn, acc.DpId, result.ErrorMessage);
                            results.Add(result);
                            continue;
                        }

                        // --- Fokus-eier: bruk forhåndshentet (dedup fra ProcessSingleCustomer) hvis gitt,
                        // ellers lokal-først + live-fallback ---
                        lv_step = "GetCustomersFromOracleById";
                        List<oraAccounts.OracleCustomer> Fokus;
                        if (preFokus is not null)
                        {
                            Fokus = preFokus;
                        }
                        else
                        {
                            Fokus = GetOraCustomerLocal(conn, acc.CompanyRegistrationNumber__c, acc.CustomerID__c);
                            if (Fokus is null || Fokus.Count == 0)
                            {
                                Fokus = oraAccounts.GetCustomersFromOracleById(connection, acc.CompanyRegistrationNumber__c, acc.CustomerID__c);
                                if (Fokus is not null && Fokus.Count > 0)
                                    RunStats.OraFallbackHit += 1;
                                else
                                    RunStats.OraFallbackEmpty += 1;
                            }
                            else
                            {
                                RunStats.OraLocalHit += 1;
                            }
                        }

                        string FokusOwnerId = DUMMY;
                        if (Fokus is not null && Fokus.Count > 0)
                        {
                            string kamRaw = "" + Fokus[0].KAM;
                            result.KamValue = kamRaw;

                            // Eier-fallback FØRST: KAM → avtale (KAM1/KAM2) → dP-prosjekt → dP-workorder → dummy.
                            lv_step = "ResolveOwnerFallback";
                            var own = ResolveOwnerFallback(conn, acc.CustomerID__c, kamRaw);
                            FokusOwnerId = own.SfUserId;

                            switch (own.Source ?? "")
                            {
                                case "KAM":
                                    {
                                        RunStats.OwnerViaKam += 1;
                                        break;
                                    }
                                case "Avtale":
                                    {
                                        RunStats.OwnerViaAvtale += 1;
                                        break;
                                    }
                                case "Prosjekt":
                                    {
                                        RunStats.OwnerViaProsjekt += 1;
                                        break;
                                    }
                                case "Workorder":
                                    {
                                        RunStats.OwnerViaWorkorder += 1;
                                        break;
                                    }

                                default:
                                    {
                                        RunStats.OwnerViaDummy += 1;
                                        break;
                                    }
                            }

                            if (own.Source != "Dummy")
                            {
                                // Eier funnet (KAM eller fallback) → kunden er håndtert, INGEN CSV-oppføring.
                                if (own.Source != "KAM")
                                {
                                    LogHelper.WriteLine($" - EIER via {own.Source}: dpid={acc.DpId} kam='{kamRaw}' => {own.Upn}");
                                }
                            }
                            // Ingen eier i hele kjeden → rapporter for opprydding i Fokus (kun her skrives CSV).
                            else if (kamRaw.EndsWith("_EXP", StringComparison.OrdinalIgnoreCase))
                            {
                                result.KamExpired = true;
                                RunStats.ExpiredKam += 1;
                                SaveExpiredKam(conn, acc.CustomerID__c, acc.DpId, kamRaw);
                            }
                            else if (string.Equals(kamRaw, "SADMIN", StringComparison.OrdinalIgnoreCase))
                            {
                                SaveExpiredKam(conn, acc.CustomerID__c, acc.DpId, kamRaw, "SADMIN");
                            }
                            else if (!string.IsNullOrWhiteSpace(kamRaw))
                            {
                                // KAM finnes, men verken KAM, avtale, prosjekt eller workorder ga en gyldig SF-bruker.
                                LogHelper.WriteLine($" - WARN dpid={acc.DpId}: ingen eier funnet (KAM '{kamRaw}' + avtale/prosjekt/workorder), beholder SF-eier");
                            }

                            if (AppConfig.IsCustomerDebug(acc.CustomerID__c))
                            {
                                LogHelper.WriteLine($"DEBUG[{acc.CustomerID__c}] eier-fallback: kilde={own.Source} sfUserId={own.SfUserId} upn='{own.Upn}' (kam='{kamRaw}')");
                            }
                        }

                        // --- dP nåværende eier ---
                        lv_step = "Get_dPCustomer";
                        var dpOwnerUpn = GetAccounts.Get_dPCustomer(conn, acc.DpId, acc.CustomerID__c, acc.CompanyRegistrationNumber__c);
                        string dpOwnerUpnEpost = Conversions.ToString(Operators.ConcatenateObject("", dpOwnerUpn["ownerId"]));

                        result.FokusOwnerID = FokusOwnerId;
                        result.SfId = sf.Id;
                        result.SfExternalId = sf.ExternalID__c;
                        result.SfIndustry = sf.Industry;
                        result.SfOwnerId = sf.OwnerId;

                        string sfOwner = "" + sf.OwnerId;
                        bool didSomething = false;

                        // ══════════ PASS 1: Fokus ↔ SF (Fokus master) ══════════
                        if ((FokusOwnerId ?? "") != DUMMY && !Same(FokusOwnerId, sfOwner))
                        {
                            bool fokusEndretEtterOpprettelse = false;
                            DateTime sfCreated;
                            if (Fokus is not null && Fokus.Count > 0 && DateTime.TryParse("" + Fokus[0].LAST_UPD, out fksdt) && sf.CreatedDate.HasValue && (sf.CreatedDate is { } arg1 ? arg1 != DateTime.MinValue : (bool?)null).GetValueOrDefault())
                            {
                                sfCreated = sf.CreatedDate.Value.ToUniversalTime();
                                fokusEndretEtterOpprettelse = fksdt.ToUniversalTime() > sfCreated;
                            }

                            if ((sfOwner ?? "") == DUMMY || fokusEndretEtterOpprettelse)
                            {
                                lv_step = "UpdateSfAccountOwner";
                                UpdateSfAccountOwner(client, apiUrl, acc.Id, FokusOwnerId, ocpKey, token);
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, FokusOwnerId);
                                string gammel = Get_SFUserByOwnerid(sfOwner, conn)?.Upn;
                                string ny = Get_SFUserByOwnerid(FokusOwnerId, conn)?.Upn;
                                string aarsak = (sfOwner ?? "") == DUMMY ? "Regel1-dummy" : "Regel2-endret-etter-opprettelse";
                                LogHelper.WriteLine($" - SF<-FOKUS dpid={acc.DpId}, eier '{gammel}' => '{ny}' ({aarsak})");
                                sfOwner = FokusOwnerId;    // gjeldende SF-eier videre til PASS 2
                                RunStats.SfOwnerUpdated += 1;
                                didSomething = true;
                            }
                        }

                        // ══════════ PASS 2: SF ↔ dP (dP speiler SF sin FAKTISKE case) ══════════
                        lv_step = "PASS2 dP-sync";
                        // SF (tbl_sf_user) er fasit for case – IKKE lowercase. Ren case-sjekk (SameCase).
                        string desiredDp = "" + Get_SFUserByOwnerid(sfOwner, conn)?.Upn;

                        // Sjekk også external-id: dP.externalSystemIds.Salesforce vs SF ExternalID__c.
                        // Nyopprettede får ikke external-id tilbake til dP uten dette (unngår "kjør 2 ganger").
                        string dpExtId = "";
                        try
                        {
                            if (!(dpOwnerUpn["externalSystemIds"] is DBNull))
                            {
                                var extj = JObject.Parse(Conversions.ToString(Operators.ConcatenateObject("", dpOwnerUpn["externalSystemIds"])));
                                dpExtId = (extj["Salesforce"]?.ToString()) ?? "";
                            }
                        }
                        catch
                        {
                        }
                        bool extIdDiff = !Same(dpExtId, "" + sf.ExternalID__c);

                        // Industry-avvik dP vs SF (samme regel som UpdateDP_OwnerID bruker internt:
                        // bare når SF-industry ikke er tom og avviker case-insensitivt).
                        string dpIndustry = Conversions.ToString(dpOwnerUpn["industry"] is DBNull ? "" : Operators.ConcatenateObject("", dpOwnerUpn["industry"]));
                        bool industryDiff = !string.IsNullOrWhiteSpace("" + sf.Industry) && !string.Equals(("" + sf.Industry).Trim(), dpIndustry.Trim(), StringComparison.OrdinalIgnoreCase);

                        // --- DEBUG: forklar PASS 2-beslutningen for sporet reskontro (Kunde:DebugReskontro) ---
                        if (AppConfig.IsCustomerDebug(acc.CustomerID__c))
                        {
                            bool ownerCaseDiff = !SameCase(dpOwnerUpnEpost, desiredDp);
                            bool vil = !string.IsNullOrWhiteSpace(desiredDp) && (ownerCaseDiff || extIdDiff || industryDiff);
                            LogHelper.WriteLine($"DEBUG[{acc.CustomerID__c}] PASS2 dpid={acc.DpId} sfOwner='{sfOwner}' desiredDp='{desiredDp}' dpOwner='{dpOwnerUpnEpost}' | eier-case-avvik={ownerCaseDiff} extId-avvik={extIdDiff}('{dpExtId}'vs'{sf.ExternalID__c}') industry-avvik={industryDiff}('{dpIndustry}'vs'{sf.Industry}') => oppdaterer dP? {vil}");
                            if (string.IsNullOrWhiteSpace(desiredDp))
                                LogHelper.WriteLine($"DEBUG[{acc.CustomerID__c}] desiredDp er TOM (ingen SF-bruker for owner '{sfOwner}') -> porten skriver aldri");
                        }

                        // UpdateDP_OwnerID setter eier + external-id + industry, så vi fyrer den når enten
                        // eier-case, external-id eller industry avviker (krever en gyldig eier å skrive).
                        if (!string.IsNullOrWhiteSpace(desiredDp) && (!SameCase(dpOwnerUpnEpost, desiredDp) || extIdDiff || industryDiff))
                        {
                            lv_step = "UpdateDP_OwnerID";
                            UpdateDP_OwnerID(acc.DpId, desiredDp, conn, ocpKey, SFToken, apiUrl);
                            LogHelper.WriteLine($" - dP<-SF dpid={acc.DpId}, eier='{dpOwnerUpnEpost}'=>'{desiredDp}' extId='{dpExtId}'=>'{sf.ExternalID__c}' industry='{dpIndustry}'=>'{sf.Industry}'");
                            RunStats.DpOwnerUpdated += 1;
                            didSomething = true;
                        }

                        // --- ExternalID/Industry-synk (uavhengig av eier) ---
                        bool hasChanged = false;
                        if (!Same(acc.ExternalID__c, sf.ExternalID__c))
                            hasChanged = true;
                        if (!Same(acc.Industry, sf.Industry))
                            hasChanged = true;
                        result.HasChanged = hasChanged;
                        if (hasChanged)
                        {
                            lv_step = "UpdateLocalSfAccountFromSf (attr)";
                            // behold nåværende (evt. oppdaterte) SF-eier lokalt
                            UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, sfOwner);
                            LogHelper.WriteLine($" - LOCAL<-SF dpid={acc.DpId}, ExternalID local='{acc.ExternalID__c}' sf='{sf.ExternalID__c}', Industry local='{acc.Industry}' sf='{sf.Industry}'");
                            RunStats.LocalAttrUpdated += 1;
                            didSomething = true;
                        }

                        if (!didSomething)
                        {
                            RunStats.Noop += 1;
                            LogHelper.WriteLine($" - NOOP dpid={acc.DpId}, Id={acc.Id}");
                        }
                        LastCustomerCategory = didSomething ? "Exists-Endret" : "Exists-NOOP";
                    }

                    catch (Exception ex)
                    {
                        result.ErrorMessage = ex.Message;
                        UpdateAccountError(conn, acc.DpId, ex.Message);
                        RunStats.SyncFailed += 1;
                        SaveFailedSync(conn, acc.DpId, acc.CustomerID__c, acc.Id, lv_step, ex.Message);
                        LogHelper.WriteLine($" - Step: {lv_step} ERROR account dpid={acc.DpId}, Id={acc.Id}: {ex.ToString()}");
                    }

                    results.Add(result);
                }
                // _EXP-kunder logges ikke per kunde – de fanges i telleren (RunStats.ExpiredKam)
                // og skrives samlet til ExpiredKam.csv via WriteExpiredKamCsv.
            }

            return results;

        }

        public static List<SfAccountCheckResult> SyncLocalSfAccountsFromSalesforce(SqlConnection conn, OracleConnection connection, string SFToken, string apiUrl, string ocpKey, string tokenprod, OAuthConfig CustKeys)
        {

            var results = new List<SfAccountCheckResult>();

            var accounts = GetLocalAccountsWithSfId(conn);

            LogHelper.WriteLine($"Accounts to check: {accounts.Count}");
            string token = GetSalesforceTokenProd();
            var startTime2 = DateTime.UtcNow;
            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                // client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey)
                // client.DefaultRequestHeaders.Add("Authorization", sfToken)

                // Dim url As String =
                // $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}"

                // Dim req As New HttpRequestMessage(HttpMethod.Get, url)

                // req.Headers.Authorization = New Headers.AuthenticationHeaderValue("Bearer", token2)
                // req.Headers.Add("Ocp-apim-subscription-key", ocpKey)

                // Dim resp = client.SendAsync(req).GetAwaiter().GetResult()

                SyncSfUsers(client, apiUrl, conn, ocpKey, token);

                string customerIdsText = new XElement("text", new XCData(@"
2000409
2000853
2002274
2002740
2003048
2003042
2003103
2003375
2003342
2003562
2003605
2003603
2003637
2003774
2003775
2003938
2003709
2004074
2004487
2004303
2004769
2004607
2004846
2004965
2004911
2004914
2004933
2005149
2005110
2005283
2005213
2005347
2005626
2005734
2005952
2005940
2005960
2005919
2006191
2006149
2006266
2006361
2006511
2006625
2006537
2006780
2006848
2006904
2007026
2006705
2007218
2007273
2007132
2007262
2007213
2007378
2007430
2007311
2007629
2007648
2007832
2007973
2008018
2008255
2008440
2008381
2008695
2008653
2008796
2008655
2008976
2009155
2009462
2009583
2009529
2009793
2009794
2009984
2010046
2010143
2010262
2010213
2010307
2010304
2010484
2010563
2010608
2010841
2010972
2010975
2010983
2010976
2010974
2010973
2010923
2011075
2011001
2011004
2011185
2011148
2011240
2011203
2011425
2011619
2011764
2011798
2011980
2011960
2011898
2012081
2012073
2012130
2012266
2012337
2012422
2012423
2012624
2012852
2012886
2013348
2013507
2013564
2013655
2013784
2013704
2013765
2013875
2013822
2014003
2014116
2014322
2014305
2014398
2014759
2014924
2014901
2015134
2015435
2015523
2016060
2016264
2016260
2016412
2016589
2016934
2017061
2017184
2017111
2017346
2017875
2017797
2017834
2017956
2018134
2018336
2018804
2019191
2019479
2019450
2019423
2019564
2020458
2020568
2020633
2020657
2020701
2020906
2021012
2021293
2021257
2021452
2021416
2021583
2021564
2021541
2022642
2024335
2024477
2024725
2025910
2025920
2026145
2026149
2026279
2026394
2026412
2026843
2027380
2027500
2028069
2028011
2028436
2028437
2028676
2028742
2030317
2030152
2030414
2031035
2031006
2031728
2031752
210
2032259
2032302
2032755
2033009
2033242
2033288
2033536
2034215
2034557
2034861
2034909
2035167
2035695
2034358
2034359
2036640
2036684
2037133
2037345
2037346
2038170
2038910
2039252
2039876
2040407
2040702
2040711
2040746
2040903
2041291
2041293
2041822
2041980
2042005
2042729
2043337
2043629
2043749
2043826
2043866
2043904
2044341
2044873
2045201
2045308
2045436
2045573
2046358
2046743
2046852
2046853
2046954
2047474
2047742
2047895
2047940
2047982
2048040
2048617
2048959
2048970
2049071
2049120
2049519
2049859
2049907
2050037
2050095
2050107
2050211
2050334
2050492
2050667
2050899
2050905
2050937
2051007
2051443
2051516
2051554
2051603
2051929
2052110
2052142
2052144
2052299
2052343
2052388
2052407
2052538
2052759
")).Value;

                var customerIds = new HashSet<string>(customerIdsText.Split(new[] { Constants.vbCrLf, Constants.vbLf, Constants.vbCr }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)), StringComparer.OrdinalIgnoreCase);




                int lv_upd = 0;
                int lv_tot = 0;
                int lv_cnt = 0;
                string lv_step = "";
                bool lv_patch = false;
                lv_tot = accounts.Count;
                // For Each acc In accounts.OrderByDescending(Function(a) If(a.name, ""), StringComparer.OrdinalIgnoreCase) '.Where(Function(a) a.CustomerID__c = "2002902")
                foreach (var acc in accounts.OrderByDescending(a => a.name ?? "", StringComparer.OrdinalIgnoreCase).Where(a => customerIds.Contains(a.CustomerID__c)))
                {
                    lv_cnt += 1;
                    lv_step = "loop start";
                    if (DateTime.UtcNow - startTime2 >= TimeSpan.FromSeconds(3490d))
                    {
                        // sfToken = GetSalesforceTokenProd()
                        startTime2 = DateTime.UtcNow;
                        lv_step = "new token";
                        token = GetSalesforceTokenProd();
                        SFToken = dpUtil.RequestToken("https://login.microsoftonline.com/2ee9dc6c-c8c5-4dc5-becd-502e17631358/oauth2/v2.0/token", CustKeys.ClientId, CustKeys.ClientSecret, CustKeys.Scope, ocpKey);
                    }
                    var result = new SfAccountCheckResult()
                    {
                        DpId = acc.DpId,
                        LocalId = acc.Id,
                        LocalExternalId = acc.ExternalID__c,
                        LocalIndustry = acc.Industry,
                        LocalOwnerId = acc.OwnerId
                    };

                    try
                    {
                        lv_step = "GetSfAcccountByID";
                        var sf = GetSfAccountById(client, apiUrl, acc.Id, ocpKey, token);

                        if (sf is null)
                        {
                            result.ErrorMessage = "Not found in Salesforce";
                            UpdateAccountError(conn, acc.DpId, result.ErrorMessage);
                            results.Add(result);
                            continue;
                        }
                        string FokusOwnerId = "";
                        lv_step = "GetCustomersFromOracleById";
                        var Fokus = oraAccounts.GetCustomersFromOracleById(connection, acc.CompanyRegistrationNumber__c, acc.CustomerID__c);
                        if (Fokus.Count > 0)
                        {
                            // LogHelper.WriteLine($" Fokus: {Fokus.Count} ")
                            lv_step = "Get_SFUSer";
                            var sfUser = Get_SFUser(Fokus[0].KAM, conn);
                            FokusOwnerId = (sfUser?.Sf_UserId) ?? "005Sh000005LzSDIA0"; // "gk.koordinator@gk.no"
                        }
                        else
                        {
                            FokusOwnerId = "005Sh000005LzSDIA0";
                        }

                        // Dim FokusOwnerId As String = If(sfUser?.Sf_UserId, "005Sh000005LzSDIA0") ' "gk.koordinator@gk.no"
                        // Dim FokusOwnerId = Get_SFUser(Fokus(0).KAM, conn).Sf_UserId
                        lv_step = "Get_dPCustomer";
                        var dpOwnerUpn = GetAccounts.Get_dPCustomer(conn, acc.DpId, acc.CustomerID__c, acc.CompanyRegistrationNumber__c);
                        string dpOwnerUpnEpost = Conversions.ToString(dpOwnerUpn["ownerId"]);

                        result.FokusOwnerID = FokusOwnerId;
                        result.SfId = sf.Id;
                        result.SfExternalId = sf.ExternalID__c;
                        result.SfIndustry = sf.Industry;
                        result.SfOwnerId = sf.OwnerId;

                        bool hasChanged = false;
                        bool HasChangedOwner = false;
                        if (!Same(acc.ExternalID__c, sf.ExternalID__c))
                            hasChanged = true;
                        if (!Same(acc.Industry, sf.Industry))
                            hasChanged = true;
                        if (!Same3(acc.OwnerId, sf.OwnerId, FokusOwnerId))
                            HasChangedOwner = true;
                        // If Not Same(acc.OwnerId, sf.OwnerId) Then 
                        result.HasChanged = hasChanged;

                        if (HasChangedOwner)
                        {
                            lv_step = "HasChangedOwner";
                            var fksdt = DateTime.Now.AddYears(-50);
                            if (Fokus.Count > 0)
                            {
                                fksdt = Conversions.ToDate(Fokus[0].LAST_UPD);
                            }
                            var sfdt = sf.LastModifiedDate.HasValue ? sf.LastModifiedDate.Value.ToUniversalTime() : DateTime.Now.AddYears(-50);
                            Debug.WriteLine(fksdt.ToString("yyyy-MM-dd HH:mm:ss"));
                            Debug.WriteLine(sfdt.ToString("yyyy-MM-dd HH:mm:ss"));
                            Debug.WriteLine(fksdt > sfdt);
                            // If 
                            // Else
                            if (fksdt > sfdt || (acc.OwnerId ?? "") == (FokusOwnerId ?? "") & FokusOwnerId != "005Sh000005LzSDIA0")
                            {
                                // Update SF sin owner og dP,samt LocalAccount
                                lv_upd += 1;
                                lv_step = "UpdateSfAccountOwner";
                                UpdateSfAccountOwner(client, apiUrl, acc.Id, FokusOwnerId, ocpKey, token);
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, FokusOwnerId);
                                string LocalAcc = Get_SFUserByOwnerid(FokusOwnerId, conn)?.Upn;
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED1 account dpid={acc.DpId},  " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Fokus");
                                lv_patch = true;
                            }
                            else if (sf.OwnerId == "005Sh000005LzSDIA0" & acc.OwnerId == "005Sh000005LzSDIA0" & FokusOwnerId != "005Sh000005LzSDIA0")
                            {
                                lv_upd += 1;
                                lv_step = "UpdateSfAccountOwner";
                                UpdateSfAccountOwner(client, apiUrl, acc.Id, FokusOwnerId, ocpKey, token);
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, FokusOwnerId);
                                string LocalAcc = Get_SFUserByOwnerid(FokusOwnerId, conn)?.Upn;
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED2 account dpid={acc.DpId},  " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Bak to Fokus");
                                lv_patch = true;
                            }
                            // Update dP sin owner, Samt LocalAccount
                            else if (!Same(acc.OwnerId, sf.OwnerId))
                            {
                                lv_upd += 1;
                                lv_step = "UpdateLocalSfAccountFromSf";
                                UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, sf.OwnerId);
                                string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                lv_step = "UpdateDP_OwnerID";
                                UpdateDP_OwnerID(acc.DpId, upn, conn, ocpKey, SFToken, apiUrl);
                                string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                                LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED3 account dpid={acc.DpId}, " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='{LocalAcc}' sf='{upn}' - Salesforce");
                                lv_patch = true;
                            }
                            else
                            {
                                string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                                if (!SameCase(dpOwnerUpnEpost, SfAcc))
                                {
                                    lv_upd += 1;
                                    UpdateDP_OwnerID(acc.DpId, SfAcc, conn, ocpKey, SFToken, apiUrl);
                                    string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                                    LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED4 account dpid={acc.DpId}, " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='{LocalAcc}' sf='{SfAcc}' - Epost update - dP");
                                    lv_patch = true;
                                }
                            }
                        }
                        else if (dpOwnerUpn["ownerid"] is DBNull || string.IsNullOrWhiteSpace(dpOwnerUpn["ownerid"].ToString()))
                        {
                            string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            GetUsers.DpUser dprecord = null;
                            string UserPrincipalName = "";
                            if (!string.IsNullOrWhiteSpace(upn))
                            {
                                string upnnr = new string(upn.Where(char.IsDigit).ToArray());
                                if (upnnr is DBNull || string.IsNullOrWhiteSpace(upnnr))
                                {
                                    UserPrincipalName = upn;
                                }
                                else
                                {
                                    dprecord = GetUsers.GetDpUser(upnnr, conn);
                                    UserPrincipalName = dprecord.UserPrincipalName;
                                }
                                // Dim ownerid = GetSFOwnerID(dprecord.UserPrincipalName, token, conn, dprecord.UserPrincipalName.Split("@"c)(0).ToUpper(), dprecord, apiUrl)
                                lv_step = "UpdateDP_OwnerID2";
                                UpdateDP_OwnerID(acc.DpId, UserPrincipalName, conn, ocpKey, SFToken, apiUrl);
                                lv_upd += 1;
                                LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED5 account dpid={acc.DpId}, " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='' sf='{upn}' - BlankOwner - dummy@gk.no");
                                lv_patch = true;
                            }
                        }
                        else if (Conversions.ToBoolean(Operators.ConditionalCompareObjectEqual(dpOwnerUpn["ownerid"], "gk.koordinator@gk.no", false)))
                        {
                            string upn = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            lv_step = "UpdateDP_OwnerID3";
                            UpdateDP_OwnerID(acc.DpId, upn, conn, ocpKey, SFToken, apiUrl);
                            lv_upd += 1;
                            LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED6 " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner local='{dpOwnerUpn["ownerid"]}' sf='{upn}' - Sets dummy@gk.no");
                            lv_patch = true;
                        }
                        else
                        {
                            string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            if (!SameCase(dpOwnerUpnEpost, SfAcc))
                            {
                                Debug.Print(acc.CustomerID__c);
                                UpdateDP_OwnerID(acc.DpId, SfAcc, conn, ocpKey, SFToken, apiUrl);
                                // Dim LocalAcc As String = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn
                                lv_upd += 1;
                                LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED7 account dpid={acc.DpId}, " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Owner dP='{dpOwnerUpnEpost}' sf='{SfAcc}' - Epost update - dP");
                                lv_patch = true;
                            }
                        }

                        if (hasChanged)
                        {
                            lv_step = "UpdateLocalSFAccountFromSF";
                            UpdateLocalSfAccountFromSf(conn, acc.DpId, sf.ExternalID__c, sf.Industry, sf.OwnerId);
                            string LocalAcc = Get_SFUserByOwnerid(acc.OwnerId, conn)?.Upn;
                            string SfAcc = Get_SFUserByOwnerid(sf.OwnerId, conn)?.Upn;
                            lv_upd += 1;
                            LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"UPDATED account dpid={acc.DpId}, Id={acc.Id}, " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"ExternalID local='{acc.ExternalID__c}' sf='{sf.ExternalID__c}', " + $"Industry local='{acc.Industry}' sf='{sf.Industry}', " + $"Owner local='{LocalAcc}' sf='{SfAcc}'");
                        }

                        else if (!lv_patch)
                        {
                            LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"NOOP account dpid={acc.DpId}, Id={acc.Id}");
                        }
                        else
                        {
                            lv_patch = false;
                        }
                    }

                    catch (Exception ex)
                    {

                        result.ErrorMessage = ex.Message;
                        UpdateAccountError(conn, acc.DpId, ex.Message);

                        LogHelper.WriteLine($"Nr: {lv_cnt,-5}/{lv_tot} upd: {lv_upd} " + $"Reskontro= {acc.CustomerID__c}, AccountName={acc.name,-50} , Created: {acc.credt}, Updated: {acc.upddt} " + $"Step: {lv_step} " + $"ERROR account dpid={acc.DpId}, Id={acc.Id}: {ex.ToString()}");
                        Debug.Print("Err");

                    }

                    results.Add(result);

                }
                LogHelper.WriteLine($" Antall updated {lv_upd} av {lv_tot}");
            }

            return results;

        }
        private static List<LocalSfAccountRow> GetLocalAccountsWithSfId(SqlConnection conn, string customerId = null)
        {

            var result = new List<LocalSfAccountRow>();

            using (var cmd = conn.CreateCommand())
            {

                // Med customerId settes et indeksert enkeltoppslag (unngår full tabell-reload
                // per kunde i SyncLocalSfAccountsFromSalesforceOne). Uten = hele tabellen (bulk).
                string custFilter = string.IsNullOrWhiteSpace(customerId) ? "" : " AND CustomerID__c = @cid";

                cmd.CommandText = @"SELECT
    dpid,
    Id,
    ExternalID__c,
    CustomerID__c,
    CompanyRegistrationNumber__c,
    Industry,
    owner,
    name,
    createdt,
    updatedt
 FROM tbl_sf_accounts
 WHERE Id IS NOT NULL
   AND TRIM(Id) <> ''
   AND Id LIKE '001%'" + custFilter + @"
 ORDER BY Name;";

                if (!string.IsNullOrWhiteSpace(customerId))
                    cmd.Parameters.AddWithValue("@cid", customerId);

                using (var r = cmd.ExecuteReader())
                {

                    while (r.Read())
                    {

                        DateTime credtVal;
                        DateTime updtVal;
                        string credtStr = DbStr(r, "createdt");
                        string updtStr = DbStr(r, "updatedt");
                        var credt = string.IsNullOrWhiteSpace(credtStr) || !DateTime.TryParse(credtStr, out credtVal) ? default(DateTime?) : credtVal;
                        var upddt = string.IsNullOrWhiteSpace(updtStr) || !DateTime.TryParse(updtStr, out updtVal) ? default(DateTime?) : updtVal;
                        result.Add(new LocalSfAccountRow()
                        {
                            DpId = DbStr(r, "dpid"),
                            Id = DbStr(r, "Id"),
                            ExternalID__c = DbStr(r, "ExternalID__c"),
                            Industry = DbStr(r, "Industry"),
                            OwnerId = DbStr(r, "owner"),
                            CustomerID__c = DbStr(r, "CustomerID__c"),
                            CompanyRegistrationNumber__c = DbStr(r, "CompanyRegistrationNumber__c"),
                            name = DbStr(r, "name"),
                            credt = credt,
                            upddt = upddt
                        });

                    }

                }

            }

            return result;

        }
        private static bool UpdateSfAccountOwner(HttpClient client, string apiUrl, string accountId, string newOwnerId, string ocpkey, string token2)
        {

            if (string.IsNullOrWhiteSpace(accountId))
            {
                throw new ArgumentException("accountId mangler.", nameof(accountId));
            }

            if (string.IsNullOrWhiteSpace(newOwnerId))
            {
                throw new ArgumentException("newOwnerId mangler.", nameof(newOwnerId));
            }

            string baseUrl = NormalizeSfBaseUrl(apiUrl);

            // Dersom NormalizeSfBaseUrl returnerer eksempelvis:
            // https://gateway/salesforce/v1/services/data/v62.0
            string compositeUrl = $"{baseUrl}/composite";

            var compositeBody = new JObject() { { "allOrNone", true }, { "compositeRequest", new JArray() { new JObject() { { "method", "PATCH" }, { "url", $"/services/data/v62.0/sobjects/Account/{accountId}" }, { "referenceId", "updateAccountOwner" }, { "body", new JObject() { { "OwnerId", newOwnerId } } } } } } };

            using (var req = new HttpRequestMessage(HttpMethod.Post, compositeUrl))
            {

                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

                req.Content = new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                using (var resp = client.SendAsync(req).GetAwaiter().GetResult())
                {

                    string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!resp.IsSuccessStatusCode)
                    {
                        throw new Exception($"Composite-request feilet. HTTP {(int)resp.StatusCode}: {json}");
                    }

                    var root = JObject.Parse(json);
                    JArray responses = root["compositeResponse"] as JArray;

                    if (responses is null || responses.Count == 0)
                    {
                        throw new Exception($"Composite-response mangler compositeResponse: {json}");
                    }

                    var updateResponse = responses.OfType<JObject>().FirstOrDefault(x => string.Equals(x["referenceId"]?.ToString(), "updateAccountOwner", StringComparison.OrdinalIgnoreCase));

                    if (updateResponse is null)
                    {
                        throw new Exception($"Fant ikke updateAccountOwner i response: {json}");
                    }

                    int httpStatusCode = (int)updateResponse["httpStatusCode"]?.Value<int>();

                    if (httpStatusCode == 204)
                    {
                        return true;
                    }

                    string responseBody = updateResponse["body"]?.ToString(Formatting.None);

                    throw new Exception($"Oppdatering av Account.OwnerId feilet. " + $"HTTP {httpStatusCode}: {responseBody}");

                }
            }

        }
        private static SfAccountRow GetSfAccountById(HttpClient client, string apiUrl, string accountId, string ocpkey, string token2)
        {

            if (string.IsNullOrWhiteSpace(accountId))
                return null;

            string baseUrl = NormalizeSfBaseUrl(apiUrl);

            string soql = $@"SELECT Id,Industry,OwnerId,ExternalID__c,CustomerID__c,LastModifiedDate,CreatedDate
  FROM Account
  WHERE Id = '{EscapeSoql(accountId)}'
  LIMIT 1";

            string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";



            var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token2);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = client.SendAsync(req).GetAwaiter().GetResult();


            // 'Dim resp = client.GetAsync(url).GetAwaiter().GetResult()
            string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (!resp.IsSuccessStatusCode)
            {
                throw new Exception(json);
            }

            var root = JObject.Parse(json);
            JArray records = root["records"] as JArray;

            if (records is null || records.Count == 0)
            {
                return null;
            }

            JObject rec = (JObject)records[0];

            SfAccountRow @init = new SfAccountRow();
            return (@init.Id = rec["Id"]?.ToString(), @init.Industry = rec["Industry"]?.ToString(), @init.OwnerId = rec["OwnerId"]?.ToString(), @init.ExternalID__c = rec["ExternalID__c"]?.ToString(), @init.CustomerID__c = rec["CustomerID__c"]?.ToString(), @init.LastModifiedDate = Conversions.ToDate(rec["LastModifiedDate"]?.ToString()), @init.CreatedDate = Conversions.ToDate(rec["CreatedDate"]?.ToString()), @init).@init;

        }
        /// <summary>
    /// Pre-staging: henter ALLE Fokus-kunder én gang (samme spørring, uten reskNo/orgNo-filter)
    /// til tbl_ora_customers, så per-kunde Oracle-oppslag blir lokalt i stedet for én Oracle-
    /// spørring per kunde. Ikke-fatal: feiler den, faller kallerne tilbake til live Oracle.
    /// </summary>
        public static void PrestageOracleCustomers(SqlConnection conn, OracleConnection connection)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_ora_customers', N'U') IS NULL
CREATE TABLE tbl_ora_customers (
    reskontro NVARCHAR(255), orgno NVARCHAR(255), k_id NVARCHAR(MAX), f_id NVARCHAR(MAX), nn_nr NVARCHAR(MAX),
    kam NVARCHAR(MAX), kam_sent_kostno NVARCHAR(MAX), kam_sent_kostnavn NVARCHAR(MAX), kundenavn NVARCHAR(MAX),
    last_upd NVARCHAR(MAX), created NVARCHAR(MAX), cust_stat_cd NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "DELETE FROM tbl_ora_customers;";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_ora_customers_resk' AND object_id=OBJECT_ID('tbl_ora_customers')) CREATE INDEX idx_ora_customers_resk ON tbl_ora_customers(reskontro);";
                cmd.ExecuteNonQuery();
            }

            var all = oraAccounts.GetCustomersFromOracleById(connection, "", "");   // tom => alle aktive kunder
            var tx = conn.BeginTransaction();
            try
            {
                foreach (var c in all)
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = @"INSERT INTO tbl_ora_customers (reskontro,orgno,k_id,f_id,nn_nr,kam,kam_sent_kostno,kam_sent_kostnavn,kundenavn,last_upd,created,cust_stat_cd)
 VALUES (@resk,@org,@kid,@fid,@nn,@kam,@ko,@kon,@navn,@lastupd,@created,@stat);";
                        cmd.Parameters.AddWithValue("@resk", c.Reskontro ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@org", c.OrgNo ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@kid", c.K_ID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@fid", c.F_ID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@nn", c.NN_NR ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@kam", c.KAM ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@ko", c.KAM_SENT_KOSTNO ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@kon", c.KAM_SENT_KOSTNAVN ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@navn", c.Kundenavn ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@lastupd", c.LAST_UPD ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@created", c.CREATED ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@stat", c.CUST_STAT_CD ?? (object)DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }
                }
                tx.Commit();
            }
            catch
            {
                try
                {
                    tx.Rollback();
                }
                catch
                {
                }
                tx.Dispose();
                throw;
            }
            tx.Dispose();
            LogHelper.WriteLine($"tbl_ora_customers pre-staget: {all.Count} Fokus-kunder");
        }

        /// <summary>Lokalt oppslag av Fokus-kunde fra tbl_ora_customers (pre-staget). Tom liste hvis ikke funnet.</summary>
        public static List<oraAccounts.OracleCustomer> GetOraCustomerLocal(SqlConnection conn, string orgNo, string reskNo)
        {
            var result = new List<oraAccounts.OracleCustomer>();
            if (string.IsNullOrWhiteSpace(reskNo))
                return result;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT reskontro,orgno,k_id,f_id,nn_nr,kam,kam_sent_kostno,kam_sent_kostnavn,kundenavn,last_upd,created,cust_stat_cd
 FROM tbl_ora_customers
 WHERE reskontro = @resk AND (orgno = @org OR orgno IS NULL OR orgno = '');";
                cmd.Parameters.AddWithValue("@resk", reskNo);
                cmd.Parameters.AddWithValue("@org", orgNo ?? (object)DBNull.Value);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        result.Add(new oraAccounts.OracleCustomer()
                        {
                            Reskontro = DbStr(r, "reskontro"),
                            OrgNo = DbStr(r, "orgno"),
                            K_ID = DbStr(r, "k_id"),
                            F_ID = DbStr(r, "f_id"),
                            NN_NR = DbStr(r, "nn_nr"),
                            KAM = DbStr(r, "kam"),
                            KAM_SENT_KOSTNO = DbStr(r, "kam_sent_kostno"),
                            KAM_SENT_KOSTNAVN = DbStr(r, "kam_sent_kostnavn"),
                            Kundenavn = DbStr(r, "kundenavn"),
                            LAST_UPD = DbStr(r, "last_upd"),
                            CREATED = DbStr(r, "created"),
                            CUST_STAT_CD = DbStr(r, "cust_stat_cd")
                        });
                }
            }
            return result;
        }

        /// <summary>
    /// Pre-staging: henter ALLE aktive avtaler fra Oracle (alle avdelinger) én gang til
    /// tbl_ora_avtaler. Brukes av eier-fallback: avtaleansvarlig = KAM-login (KAM1..KAM5) på
    /// en aktiv avtale for kundens reskontro. Tømmer tabellen først. Indeksert på reskontro.
    /// Ikke-fatal (kaster videre, fanges i prestage-blokken).
    /// </summary>
        public static void PrestageOracleAvtaler(SqlConnection conn, OracleConnection connection)
        {

            using (var cmd = conn.CreateCommand())
            {
                // Full rebuild hver kjøring (DROP+CREATE) så skjemaendringer (nye kolonner) alltid slår igjennom.
                cmd.CommandText = "DROP TABLE IF EXISTS tbl_ora_avtaler;";
                cmd.ExecuteNonQuery();
                cmd.CommandText = @"CREATE TABLE tbl_ora_avtaler (
    reskontro NVARCHAR(450), orgno NVARCHAR(MAX), avtaleid NVARCHAR(MAX), avtalenavn NVARCHAR(MAX), agree_num NVARCHAR(MAX), amendment NVARCHAR(MAX), po_num NVARCHAR(MAX),
    kam1 NVARCHAR(MAX), kam2 NVARCHAR(MAX), kam3 NVARCHAR(MAX), kam4 NVARCHAR(MAX), kam5 NVARCHAR(MAX),
    selskapid NVARCHAR(MAX), gk_selskap NVARCHAR(MAX), fp NVARCHAR(MAX), fp_row_id NVARCHAR(MAX), integration_id NVARCHAR(MAX),
    service_flg NVARCHAR(MAX), valid_flg NVARCHAR(MAX), all_prod_flg NVARCHAR(MAX), price_type NVARCHAR(MAX),
    eff_date NVARCHAR(MAX), eff_start_dt NVARCHAR(MAX), eff_end_dt NVARCHAR(MAX), created NVARCHAR(MAX),
    depno NVARCHAR(MAX), depname NVARCHAR(MAX), byggid NVARCHAR(MAX),
    contact_id NVARCHAR(MAX), contact_first_name NVARCHAR(MAX), contact_last_name NVARCHAR(MAX), contact_email_addr NVARCHAR(MAX),
    contact_work_ph_num NVARCHAR(MAX), contact_cell_phone NVARCHAR(MAX), contact_job_title NVARCHAR(MAX), contact_cust_stat_cd NVARCHAR(MAX),
    billing_id NVARCHAR(MAX), billing_first_name NVARCHAR(MAX), billing_last_name NVARCHAR(MAX), billing_email_addr NVARCHAR(MAX),
    billing_work_ph_num NVARCHAR(MAX), billing_cell_phone NVARCHAR(MAX), billing_job_title NVARCHAR(MAX), billing_cust_stat_cd NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_ora_avtaler_resk' AND object_id=OBJECT_ID('tbl_ora_avtaler')) CREATE INDEX idx_ora_avtaler_resk ON tbl_ora_avtaler(reskontro);";
                cmd.ExecuteNonQuery();
            }

            // allDepartments:=True -> henter alle avdelinger (dropper dept-filteret). STAT_CD='Active' i spørringen.
            var all = GetOracleContactData.GetAvtalerNOfromOracle(connection, null, allDepartments: true);
            var tx = conn.BeginTransaction();
            try
            {
                foreach (var a in all)
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = tx;
                        cmd.CommandText = @"INSERT INTO tbl_ora_avtaler
 (reskontro,orgno,avtaleid,avtalenavn,agree_num,amendment,po_num,
  kam1,kam2,kam3,kam4,kam5,
  selskapid,gk_selskap,fp,fp_row_id,integration_id,
  service_flg,valid_flg,all_prod_flg,price_type,
  eff_date,eff_start_dt,eff_end_dt,created,
  depno,depname,byggid,
  contact_id,contact_first_name,contact_last_name,contact_email_addr,
  contact_work_ph_num,contact_cell_phone,contact_job_title,contact_cust_stat_cd,
  billing_id,billing_first_name,billing_last_name,billing_email_addr,
  billing_work_ph_num,billing_cell_phone,billing_job_title,billing_cust_stat_cd)
 VALUES
 (@resk,@org,@avid,@navn,@agreenum,@amend,@po,
  @k1,@k2,@k3,@k4,@k5,
  @selskap,@gkselskap,@fp,@fprow,@integ,
  @service,@valid,@allprod,@price,
  @effdate,@effstart,@effend,@created,
  @dep,@depname,@bygg,
  @cid,@cfn,@cln,@cmail,
  @cph,@ccell,@cjob,@cstat,
  @bid,@bfn,@bln,@bmail,
  @bph,@bcell,@bjob,@bstat);";
                        cmd.Parameters.AddWithValue("@resk", a.RESKONTRO ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@org", a.ORGNO ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@avid", a.AVTALEID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@navn", a.AvtaleNavn ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@agreenum", a.AGREE_NUM ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@amend", a.AMENDMENT ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@po", a.PO_NUM ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@k1", a.KAM1 ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@k2", a.KAM2 ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@k3", a.KAM3 ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@k4", a.KAM4 ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@k5", a.KAM5 ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@selskap", a.Selskapid ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@gkselskap", a.GK_SELSKAP ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@fp", a.FP ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@fprow", a.FP_ROW_ID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@integ", a.INTEGRATION_ID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@service", a.SERVICE_FLG ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@valid", a.VALID_FLG ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@allprod", a.PrePaid ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@price", a.PriceType ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@effdate", a.EFF_DATE.HasValue ? a.EFF_DATE.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value);
                        cmd.Parameters.AddWithValue("@effstart", a.EFF_START_DT.HasValue ? a.EFF_START_DT.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value);
                        cmd.Parameters.AddWithValue("@effend", a.EFF_END_DT.HasValue ? a.EFF_END_DT.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value);
                        cmd.Parameters.AddWithValue("@created", a.CREATED.HasValue ? a.CREATED.Value.ToString("yyyy-MM-dd HH:mm:ss") : global::System.DBNull.Value);
                        cmd.Parameters.AddWithValue("@dep", a.DEPNO ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@depname", a.DEPNAME ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bygg", a.BYGGID ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cid", a.contact_id ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cfn", a.contact_first_name ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cln", a.contact_last_name ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cmail", a.contact_email_addr ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cph", a.contact_work_ph_num ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@ccell", a.contact_cell_phone ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cjob", a.contact_job_title ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@cstat", a.contact_cust_stat_cd ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bid", a.billing_id ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bfn", a.billingfirstname ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bln", a.billinglastname ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bmail", a.billing_email_addr ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bph", a.billing_work_ph_num ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bcell", a.billing_cell_phone ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bjob", a.billing_job_title ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@bstat", a.billing_cust_stat_cd ?? (object)DBNull.Value);
                        cmd.ExecuteNonQuery();
                    }
                }
                tx.Commit();
            }
            catch
            {
                try
                {
                    tx.Rollback();
                }
                catch
                {
                }
                tx.Dispose();
                throw;
            }
            tx.Dispose();
            LogHelper.WriteLine($"tbl_ora_avtaler pre-staget: {all.Count} aktive avtaler (alle avdelinger)");
        }

        /// <summary>
    /// Avtaleeier-kandidater (login) for et reskontro fra pre-staget tbl_ora_avtaler.
    /// Avtaleeier = KAM1; er KAM1 blank eller ikke i tbl_sf_user, prøves KAM2 (steg 1b).
    /// Returnerer distinkte ikke-tomme logins prioritert: per avtale (nyeste først,
    /// eff_start_dt/created desc) KAM1 før KAM2. Kaller prøver dem i tur mot tbl_sf_user.
    /// </summary>
        public static List<string> GetAvtaleansvarligLocal(SqlConnection conn, string reskNo)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(reskNo))
                return result;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT kam1, kam2 FROM tbl_ora_avtaler
 WHERE reskontro = @resk
 ORDER BY COALESCE(eff_start_dt, created) DESC;";
                cmd.Parameters.AddWithValue("@resk", reskNo);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        // KAM1 (avtaleeier) før KAM2 (ordinær KAM) – samme avtale.
                        foreach (var col in new[] { "kam1", "kam2" })
                        {
                            string v = DbStr(r, col);
                            if (!string.IsNullOrWhiteSpace(v) && !result.Contains(v, StringComparer.OrdinalIgnoreCase))
                            {
                                result.Add(v);
                            }
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
    /// Prosjektleder-kandidater (projectManagerId) for et reskontro fra pre-staget tbl_dP_Workorders.
    /// Kobling til kunde via den utpakkede customerId-kolonnen (= customerInformation.customerId).
    /// Returnerer distinkte ikke-tomme projectManagerId prioritert etter nyeste (updatedAtUtc/
    /// createdAtUtc desc). Tom liste hvis ingen. Oppslaget mot tbl_sf_user gjøres av kaller.
    /// </summary>
        public static List<string> GetDpProjectManagerLocal(SqlConnection conn, string reskNo)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(reskNo))
                return result;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT projectManagerId FROM tbl_dP_Workorders
 WHERE customerId = @resk AND projectManagerId IS NOT NULL AND TRIM(projectManagerId) <> ''
 ORDER BY COALESCE(updatedAtUtc, createdAtUtc) DESC;";
                cmd.Parameters.AddWithValue("@resk", reskNo);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string v = DbStr(r, "projectManagerId");
                        if (!string.IsNullOrWhiteSpace(v) && !result.Contains(v, StringComparer.OrdinalIgnoreCase))
                        {
                            result.Add(v);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
    /// Prosjektleder-kandidater (projectManagerEmployeeNr, ansattnummer) for et reskontro fra
    /// pre-staget tbl_dp_projects. Kobling til kunde via customerInfoId (= reskontronummer).
    /// Returnerer distinkte ikke-tomme ansattnr prioritert etter nyeste (projectDuration_createdAt/
    /// dateFrom desc). Kaller slår dem opp via Get_SFUserByEmployeeNr. Tom liste hvis ingen.
    /// </summary>
        public static List<string> GetDpProjectEmployeeNrLocal(SqlConnection conn, string reskNo)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(reskNo))
                return result;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT projectManagerEmployeeNr FROM tbl_dp_projects
 WHERE customerInfoId = @resk AND projectManagerEmployeeNr IS NOT NULL AND TRIM(projectManagerEmployeeNr) <> ''
 ORDER BY COALESCE(projectDuration_createdAt, dateFrom) DESC;";
                cmd.Parameters.AddWithValue("@resk", reskNo);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string v = DbStr(r, "projectManagerEmployeeNr");
                        if (!string.IsNullOrWhiteSpace(v) && !result.Contains(v, StringComparer.OrdinalIgnoreCase))
                        {
                            result.Add(v);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>Resultat fra eier-fallback: SF-bruker + hvilket steg som traff.</summary>
        public class OwnerResolveResult
        {
            public string SfUserId { get; set; }
            public string Upn { get; set; }
            public string Source { get; set; }   // KAM / Avtale / Prosjekt / Workorder / Dummy
        }

        /// <summary>
    /// Løser eier for en kunde via fallback-kjede (se docs/eier-resolusjon-flow.svg):
    ///   0) KAM (login) fra Fokus                         → Get_SFUser
    ///   1) Avtaleeier KAM1, ellers KAM2 (login)          → Get_SFUser
    ///   2) dP-prosjekt: projectManagerEmployeeNr (ansattnr) → Get_SFUserByEmployeeNr
    ///   3) dP-workorder: projectManagerId (ansattnr)     → Get_SFUserByEmployeeNr
    ///   4) Dummy (GK Koordinator) – eneste utvei.
    /// Hver kandidat må finnes i tbl_sf_user. _EXP/SADMIN følger samme kjede (finnes ikke → faller videre).
    /// </summary>
        public static OwnerResolveResult ResolveOwnerFallback(SqlConnection conn, string reskNo, string kamLogin)
        {
            const string DUMMY = "005Sh000005LzSDIA0";   // GK Koordinator

            // Steg 0: KAM (login) fra Fokus.
            if (!string.IsNullOrWhiteSpace(kamLogin))
            {
                var u = Get_SFUser(kamLogin, conn);
                if (u is not null && !string.IsNullOrWhiteSpace(u.Sf_UserId))
                {
                    return new OwnerResolveResult() { SfUserId = u.Sf_UserId, Upn = u.Upn, Source = "KAM" };
                }
            }

            // Steg 1: Avtaleeier (KAM1, ellers KAM2) – login.
            foreach (var login in GetAvtaleansvarligLocal(conn, reskNo))
            {
                var u = Get_SFUser(login, conn);
                if (u is not null && !string.IsNullOrWhiteSpace(u.Sf_UserId))
                {
                    return new OwnerResolveResult() { SfUserId = u.Sf_UserId, Upn = u.Upn, Source = "Avtale" };
                }
            }

            // Steg 2: dP-prosjekt – projectManagerEmployeeNr (ansattnr).
            foreach (var nr in GetDpProjectEmployeeNrLocal(conn, reskNo))
            {
                var u = Get_SFUserByEmployeeNr(nr, conn);
                if (u is not null && !string.IsNullOrWhiteSpace(u.Sf_UserId))
                {
                    return new OwnerResolveResult() { SfUserId = u.Sf_UserId, Upn = u.Upn, Source = "Prosjekt" };
                }
            }

            // Steg 3: dP-workorder – projectManagerId (ansattnr).
            foreach (var nr in GetDpProjectManagerLocal(conn, reskNo))
            {
                var u = Get_SFUserByEmployeeNr(nr, conn);
                if (u is not null && !string.IsNullOrWhiteSpace(u.Sf_UserId))
                {
                    return new OwnerResolveResult() { SfUserId = u.Sf_UserId, Upn = u.Upn, Source = "Workorder" };
                }
            }

            // Steg 4: dummy (eneste utvei).
            return new OwnerResolveResult() { SfUserId = DUMMY, Upn = null, Source = "Dummy" };
        }

        /// <summary>
    /// Pre-staging: henter ALLE SF-brukere (Id + FederationIdentifier) én gang til tbl_sf_user
    /// med SF sin FAKTISKE case. Da slipper GetSFOwnerID å slå opp per KAM (per-bruker-SOQL
    /// blir kun fallback ved miss). Keyset-paginering. Tømmer tabellen først så gammel/feil case
    /// erstattes. Ikke-fatal.
    /// </summary>
    /// <summary>
    /// Synker tbl_sf_accounts.owner fra det ferske SF-øyeblikksbildet (tbl_sf_customers) der de
    /// avviker – så jobbens lokale tabell speiler faktisk SF-eier (unngår stale verdier).
    /// Matcher på SF-Id. Ikke-fatal.
    /// </summary>
        public static void ReconcileSfAccountsFromCustomers(SqlConnection conn)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_accounts
 SET owner = (SELECT c.OwnerId FROM tbl_sf_customers c WHERE c.Id = tbl_sf_accounts.Id COLLATE DATABASE_DEFAULT)
 WHERE EXISTS (
     SELECT 1 FROM tbl_sf_customers c
     WHERE c.Id = tbl_sf_accounts.Id COLLATE DATABASE_DEFAULT
       AND ISNULL(c.OwnerId,'') <> ISNULL(tbl_sf_accounts.owner,'')
 );";
                int n = cmd.ExecuteNonQuery();
                LogHelper.WriteLine($"tbl_sf_accounts eier synket fra tbl_sf_customers: {n} rader oppdatert");
            }
        }

        public static void PrestageSfUsers(SqlConnection conn, string apiUrl, string ocpKey, string token)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "IF OBJECT_ID(N'tbl_sf_user', N'U') IS NULL CREATE TABLE tbl_sf_user (upn NVARCHAR(450) COLLATE Latin1_General_BIN2 PRIMARY KEY, sf_userid NVARCHAR(MAX) NOT NULL);";
                cmd.ExecuteNonQuery();
                cmd.CommandText = "DELETE FROM tbl_sf_user;";
                cmd.ExecuteNonQuery();
            }

            string baseUrl = NormalizeSfBaseUrl(apiUrl);
            string lastId = "";
            int total = 0;

            using (var client = new HttpClient())
            {
                var tx = conn.BeginTransaction();
                try
                {
                    do
                    {
                        string soql = $"SELECT Id,FederationIdentifier FROM User WHERE FederationIdentifier != null AND Id > '{EscapeSoql(lastId)}' ORDER BY Id LIMIT 2000";
                        string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";
                        var req = new HttpRequestMessage(HttpMethod.Get, url);
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                        var resp = client.SendAsync(req).GetAwaiter().GetResult();
                        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        if (!resp.IsSuccessStatusCode)
                            throw new Exception(json);

                        JArray records = JObject.Parse(json)["records"] as JArray;
                        if (records is null || records.Count == 0)
                            break;

                        foreach (JObject rec in records)
                        {
                            string fed = rec["FederationIdentifier"]?.ToString();
                            string sfid = rec["Id"]?.ToString();
                            // Lagre SF sin faktiske case – ikke lowercase.
                            if (!string.IsNullOrWhiteSpace(fed) && !string.IsNullOrWhiteSpace(sfid))
                            {
                                using (var c = conn.CreateCommand())
                                {
                                    c.Transaction = tx;
                                    c.CommandText = "MERGE tbl_sf_user AS tgt USING (SELECT @u AS upn, @s AS sf_userid) AS src(upn, sf_userid) ON tgt.upn = src.upn WHEN MATCHED THEN UPDATE SET sf_userid=src.sf_userid WHEN NOT MATCHED THEN INSERT (upn, sf_userid) VALUES (src.upn, src.sf_userid);";
                                    c.Parameters.AddWithValue("@u", fed);
                                    c.Parameters.AddWithValue("@s", sfid);
                                    c.ExecuteNonQuery();
                                }
                            }
                            lastId = sfid;
                            total += 1;
                        }

                        if (records.Count < 2000)
                            break;
                    }
                    while (true);
                    tx.Commit();
                }
                catch (Exception ex)
                {
                    try
                    {
                        tx.Rollback();
                    }
                    catch
                    {
                    }
                    tx.Dispose();
                    throw;
                }
                tx.Dispose();
            }

            LogHelper.WriteLine($"tbl_sf_user pre-staget: {total} SF-brukere (SF sin faktiske case)");
        }

        /// <summary>
    /// Pre-staging: henter ALLE SF-Accounts (feltene GetSfAccountById bruker) én gang til
    /// tbl_sf_customers, så per-kunde-oppslaget i SyncLocalSfAccountsFromSalesforceOne blir
    /// lokalt i stedet for ett HTTP-kall per kunde. Keyset-paginering (Id > lastId), proxy-robust.
    /// Ikke-fatal: feiler den, faller ...One tilbake til live GetSfAccountById.
    /// </summary>
        public static void PrestageSfCustomers(SqlConnection conn, string apiUrl, string ocpKey, string token)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_sf_customers', N'U') IS NULL
CREATE TABLE tbl_sf_customers (
    Id NVARCHAR(450) PRIMARY KEY,
    Industry NVARCHAR(MAX),
    OwnerId NVARCHAR(MAX),
    ExternalID__c NVARCHAR(MAX),
    CustomerID__c NVARCHAR(MAX),
    LastModifiedDate NVARCHAR(MAX),
    CreatedDate NVARCHAR(MAX),
    Name NVARCHAR(MAX),
    CompanyRegistrationNumber__c NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                // Sørg for nyere kolonner finnes på eldre databaser (ignorer feil hvis de alt finnes)
                foreach (var col in new[] { "CreatedDate", "Name", "CompanyRegistrationNumber__c" })
                {
                    try
                    {
                        cmd.CommandText = $"IF COL_LENGTH('tbl_sf_customers','{col}') IS NULL ALTER TABLE tbl_sf_customers ADD {col} TEXT;";
                        cmd.ExecuteNonQuery();
                    }
                    catch
                    {
                    }
                }
            }

            string baseUrl = NormalizeSfBaseUrl(apiUrl);
            string lastId = "";
            int total = 0;

            using (var client = new HttpClient())
            {
                var tx = conn.BeginTransaction();
                try
                {
                    do
                    {
                        string soql = $"SELECT Id,Industry,OwnerId,ExternalID__c,CustomerID__c,LastModifiedDate,CreatedDate,Name,CompanyRegistrationNumber__c FROM Account WHERE Id > '{EscapeSoql(lastId)}' ORDER BY Id LIMIT 2000";
                        string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";
                        var req = new HttpRequestMessage(HttpMethod.Get, url);
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                        var resp = client.SendAsync(req).GetAwaiter().GetResult();
                        string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        if (!resp.IsSuccessStatusCode)
                            throw new Exception(json);

                        JArray records = JObject.Parse(json)["records"] as JArray;
                        if (records is null || records.Count == 0)
                            break;

                        foreach (JObject rec in records)
                        {
                            using (var c = conn.CreateCommand())
                            {
                                c.Transaction = tx;
                                c.CommandText = @"MERGE tbl_sf_customers AS tgt
 USING (SELECT @Id AS Id, @Industry AS Industry, @OwnerId AS OwnerId, @ExternalID__c AS ExternalID__c, @CustomerID__c AS CustomerID__c, @LastModifiedDate AS LastModifiedDate, @CreatedDate AS CreatedDate, @Name AS Name, @Orgno AS CompanyRegistrationNumber__c) AS src(Id,Industry,OwnerId,ExternalID__c,CustomerID__c,LastModifiedDate,CreatedDate,Name,CompanyRegistrationNumber__c)
 ON tgt.Id = src.Id
 WHEN MATCHED THEN UPDATE SET
    Industry=src.Industry, OwnerId=src.OwnerId, ExternalID__c=src.ExternalID__c,
    CustomerID__c=src.CustomerID__c, LastModifiedDate=src.LastModifiedDate, CreatedDate=src.CreatedDate,
    Name=src.Name, CompanyRegistrationNumber__c=src.CompanyRegistrationNumber__c
 WHEN NOT MATCHED THEN INSERT (Id,Industry,OwnerId,ExternalID__c,CustomerID__c,LastModifiedDate,CreatedDate,Name,CompanyRegistrationNumber__c)
    VALUES (src.Id,src.Industry,src.OwnerId,src.ExternalID__c,src.CustomerID__c,src.LastModifiedDate,src.CreatedDate,src.Name,src.CompanyRegistrationNumber__c);";
                                c.Parameters.AddWithValue("@Id", (rec["Id"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@Industry", (rec["Industry"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@OwnerId", (rec["OwnerId"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@ExternalID__c", (rec["ExternalID__c"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@CustomerID__c", (rec["CustomerID__c"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@LastModifiedDate", (rec["LastModifiedDate"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@CreatedDate", (rec["CreatedDate"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@Name", (rec["Name"]?.ToString()) ?? (object)DBNull.Value);
                                c.Parameters.AddWithValue("@Orgno", (rec["CompanyRegistrationNumber__c"]?.ToString()) ?? (object)DBNull.Value);
                                c.ExecuteNonQuery();
                            }
                            lastId = rec["Id"]?.ToString();
                            total += 1;
                        }

                        if (records.Count < 2000)
                            break;
                    }
                    while (true);
                    tx.Commit();
                }
                catch (Exception ex)
                {
                    try
                    {
                        tx.Rollback();
                    }
                    catch
                    {
                    }
                    tx.Dispose();
                    throw;
                }
                tx.Dispose();
            }

            LogHelper.WriteLine($"tbl_sf_customers pre-staget: {total} SF-konti");
        }

        /// <summary>Lokalt oppslag av SF-konto fra tbl_sf_customers (pre-staget). Nothing hvis ikke funnet.</summary>
        private static SfAccountRow GetSfAccountByIdLocal(SqlConnection conn, string accountId)
        {
            if (string.IsNullOrWhiteSpace(accountId))
                return null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) Id,Industry,OwnerId,ExternalID__c,CustomerID__c,LastModifiedDate,CreatedDate FROM tbl_sf_customers WHERE Id = @id;";
                cmd.Parameters.AddWithValue("@id", accountId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                        return null;
                    DateTime lastModified;
                    DateTime created;
                    string lastModStr = DbStr(r, "LastModifiedDate");
                    string createdStr = DbStr(r, "CreatedDate");
                    var lastModifiedDate = string.IsNullOrWhiteSpace(lastModStr) || !DateTime.TryParse(lastModStr, out lastModified) ? default(DateTime?) : lastModified;
                    var createdDate = string.IsNullOrWhiteSpace(createdStr) || !DateTime.TryParse(createdStr, out created) ? default(DateTime?) : created;
                    return new SfAccountRow()
                    {
                        Id = DbStr(r, "Id"),
                        Industry = DbStr(r, "Industry"),
                        OwnerId = DbStr(r, "OwnerId"),
                        ExternalID__c = DbStr(r, "ExternalID__c"),
                        CustomerID__c = DbStr(r, "CustomerID__c"),
                        LastModifiedDate = lastModifiedDate,
                        CreatedDate = createdDate
                    };
                }
            }
        }

        /// <summary>Lokalt oppslag av SF-konto på CustomerID__c (fra prestaget tbl_sf_customers).
    /// Brukt for å oppdage konti som finnes i SF men mangler i tbl_sf_accounts (DUPLICATE_VALUE).</summary>
    /// <summary>Navn + orgnr for en SF-konto på Id, fra prestaget tbl_sf_customers. For «samme kunde»-vurdering.</summary>
        public static (string Name, string OrgNo) GetSfCustomerBasicLocal(SqlConnection conn, string sfId)
        {
            if (string.IsNullOrWhiteSpace(sfId))
                return (null, null);
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) Name, CompanyRegistrationNumber__c FROM tbl_sf_customers WHERE Id = @id;";
                cmd.Parameters.AddWithValue("@id", sfId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read())
                        return (null, null);
                    return (DbStr(r, "Name"), DbStr(r, "CompanyRegistrationNumber__c"));
                }
            }
        }

        /// <summary>Orgnr (CompanyRegistrationNumber__c) for en SF-konto på Id, fra prestaget tbl_sf_customers.</summary>
        public static string GetSfOrgNoByIdLocal(SqlConnection conn, string sfId)
        {
            if (string.IsNullOrWhiteSpace(sfId))
                return null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) CompanyRegistrationNumber__c FROM tbl_sf_customers WHERE Id = @id;";
                cmd.Parameters.AddWithValue("@id", sfId);
                var v = cmd.ExecuteScalar();
                return v is null || ReferenceEquals(v, DBNull.Value) ? null : v.ToString();
            }
        }

        public static string GetSfIdByCustomerIdLocal(SqlConnection conn, string customerId)
        {
            if (string.IsNullOrWhiteSpace(customerId))
                return null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) Id FROM tbl_sf_customers WHERE CustomerID__c = @cid;";
                cmd.Parameters.AddWithValue("@cid", customerId);
                var v = cmd.ExecuteScalar();
                return v is null || ReferenceEquals(v, DBNull.Value) ? null : v.ToString();
            }
        }

        private static void UpdateLocalSfAccountFromSf(SqlConnection conn, string dpid, string externalId, string industry, string ownerId)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"UPDATE tbl_sf_accounts
 SET ExternalID__c = @ExternalID__c,
     Industry = @Industry,
     owner = @owner,
     errormsg = NULL,
     updatedt = SYSUTCDATETIME()
 WHERE dpid = @dpid;";

                cmd.Parameters.AddWithValue("@ExternalID__c", DbVal(externalId));
                cmd.Parameters.AddWithValue("@Industry", DbVal(industry));
                cmd.Parameters.AddWithValue("@owner", DbVal(ownerId));
                cmd.Parameters.AddWithValue("@dpid", string.IsNullOrEmpty(dpid) ? global::System.DBNull.Value : dpid);

                cmd.ExecuteNonQuery();

            }

        }
        private static void UpdateAccountError(SqlConnection conn, string dpid, string errMsg)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"UPDATE tbl_sf_accounts
 SET errormsg = @errormsg,
     updatedt = SYSUTCDATETIME()
 WHERE dpid = @dpid;";

                cmd.Parameters.AddWithValue("@errormsg", DbVal(errMsg));
                cmd.Parameters.AddWithValue("@dpid", string.IsNullOrEmpty(dpid) ? global::System.DBNull.Value : dpid);

                cmd.ExecuteNonQuery();

            }

        }
        /// <summary>Oppretter (og evt. tømmer) tabellen for sluttede KAM-er (_EXP). / Create/clear the expired-KAM table.</summary>
        public static void EnsureExpiredKamTable(SqlConnection conn, bool clear)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_expired_kam', N'U') IS NULL
CREATE TABLE tbl_expired_kam (
    customerid NVARCHAR(450) PRIMARY KEY, dpid NVARCHAR(MAX), kam NVARCHAR(MAX), type NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                try
                {
                    cmd.CommandText = "IF COL_LENGTH('tbl_expired_kam','type') IS NULL ALTER TABLE tbl_expired_kam ADD type TEXT;";
                    cmd.ExecuteNonQuery();
                }
                catch
                {
                }
                if (clear)
                {
                    cmd.CommandText = "DELETE FROM tbl_expired_kam;";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Lagrer et KAM-avvik (sluttet _EXP eller SADMIN) for senere CSV-rapport. Ikke-fatal.</summary>
        private static void SaveExpiredKam(SqlConnection conn, string customerId, string dpId, string kam, string kamType = "EXP")
        {
            try
            {
                EnsureExpiredKamTable(conn, false);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_expired_kam AS tgt
 USING (SELECT @c AS customerid, @d AS dpid, @k AS kam, @t AS type) AS src(customerid, dpid, kam, type)
 ON tgt.customerid = src.customerid
 WHEN MATCHED THEN UPDATE SET dpid=src.dpid, kam=src.kam, type=src.type
 WHEN NOT MATCHED THEN INSERT (customerid, dpid, kam, type) VALUES (src.customerid, src.dpid, src.kam, src.type);";
                    cmd.Parameters.AddWithValue("@c", customerId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@d", dpId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@k", kam ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@t", kamType ?? (object)DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        /// <summary>Skriver CSV over kunder med sluttet KAM (_EXP) i Fokus – for opprydding i Fokus.</summary>
        public static void WriteExpiredKamCsv(SqlConnection conn)
        {
            EnsureExpiredKamTable(conn, false);
            var lines = new List<string>() { "Type;Kundenr;DpId;KAM" };
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT customerid, dpid, kam, type FROM tbl_expired_kam ORDER BY type, customerid;";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "type")), CsvCell(DbStr(r, "customerid")), CsvCell(DbStr(r, "dpid")), CsvCell(DbStr(r, "kam")) }));
                }
            }
            string dir = AppConfig.ReportPath;
            System.IO.Directory.CreateDirectory(dir);
            string filePath = System.IO.Path.Combine(dir, $"ExpiredKam-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            System.IO.File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Sluttede KAM (_EXP) CSV: {filePath} ({lines.Count - 1} kunder)");
        }

        /// <summary>Oppretter (og evt. tømmer) tabellen for opprettede kunder denne kjøringen.</summary>
        public static void EnsureCreatedCustomersTable(SqlConnection conn, bool clear)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_created_customers', N'U') IS NULL
CREATE TABLE tbl_created_customers (
    customerid NVARCHAR(450) PRIMARY KEY, dpid NVARCHAR(MAX), sfid NVARCHAR(MAX), navn NVARCHAR(MAX), ownerid NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                if (clear)
                {
                    cmd.CommandText = "DELETE FROM tbl_created_customers;";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Lagrer en nyopprettet kunde for CSV-rapport. Ikke-fatal.</summary>
        public static void SaveCreatedCustomer(SqlConnection conn, string customerId, string dpId, string sfId, string navn, string ownerid)
        {
            try
            {
                EnsureCreatedCustomersTable(conn, false);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_created_customers AS tgt
 USING (SELECT @c AS customerid, @d AS dpid, @s AS sfid, @n AS navn, @o AS ownerid) AS src(customerid, dpid, sfid, navn, ownerid)
 ON tgt.customerid = src.customerid
 WHEN MATCHED THEN UPDATE SET dpid=src.dpid, sfid=src.sfid, navn=src.navn, ownerid=src.ownerid
 WHEN NOT MATCHED THEN INSERT (customerid, dpid, sfid, navn, ownerid) VALUES (src.customerid, src.dpid, src.sfid, src.navn, src.ownerid);";
                    cmd.Parameters.AddWithValue("@c", customerId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@d", dpId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@s", sfId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@n", navn ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@o", ownerid ?? (object)DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        /// <summary>Skriver CSV over kunder opprettet i SF denne kjøringen.</summary>
        public static void WriteCreatedCustomersCsv(SqlConnection conn)
        {
            EnsureCreatedCustomersTable(conn, false);
            var lines = new List<string>() { "Kundenr;DpId;SfId;Navn;OwnerId" };
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT customerid, dpid, sfid, navn, ownerid FROM tbl_created_customers ORDER BY navn;";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "customerid")), CsvCell(DbStr(r, "dpid")), CsvCell(DbStr(r, "sfid")), CsvCell(DbStr(r, "navn")), CsvCell(DbStr(r, "ownerid")) }));
                }
            }
            string dir = AppConfig.ReportPath;
            System.IO.Directory.CreateDirectory(dir);
            string filePath = System.IO.Path.Combine(dir, $"CreatedCustomers-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            System.IO.File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Opprettede kunder CSV: {filePath} ({lines.Count - 1} kunder)");
        }

        /// <summary>Oppretter (og evt. tømmer) tabellen for feilede opprettelser denne kjøringen.</summary>
        public static void EnsureFailedCreateTable(SqlConnection conn, bool clear)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_failed_create', N'U') IS NULL
CREATE TABLE tbl_failed_create (
    customerid NVARCHAR(450) PRIMARY KEY, dpid NVARCHAR(MAX), orgno NVARCHAR(MAX), navn NVARCHAR(MAX), feil NVARCHAR(MAX),
    sf_id NVARCHAR(MAX), sf_navn NVARCHAR(MAX), sf_dpid NVARCHAR(MAX), sf_orgno NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                foreach (var col in new[] { "sf_id", "sf_navn", "sf_dpid", "sf_orgno" })
                {
                    try
                    {
                        cmd.CommandText = $"IF COL_LENGTH('tbl_failed_create','{col}') IS NULL ALTER TABLE tbl_failed_create ADD {col} TEXT;";
                        cmd.ExecuteNonQuery();
                    }
                    catch
                    {
                    }
                }
                if (clear)
                {
                    cmd.CommandText = "DELETE FROM tbl_failed_create;";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Lagrer en feilet opprettelse (SF-feil) for CSV-rapport. Ikke-fatal.</summary>
        public static void SaveFailedCreate(SqlConnection conn, string customerId, string dpId, string orgNo, string navn, string feil, string sfId = null)
        {
            try
            {
                EnsureFailedCreateTable(conn, false);

                // Slå opp den kolliderende SF-kontoen. Navn/orgno hentes fra tbl_sf_customers (autoritativt
                // SF-øyeblikksbilde fra prestagingen). dP-Id hentes fra tbl_sf_accounts (jobbens lokale kobling,
                // finnes bare om VI har prosessert kontoen før) – tom hvis ikke.
                string sfNavn = null;
                string sfDpId = null;
                string sfOrgNo = null;
                if (!string.IsNullOrWhiteSpace(sfId))
                {
                    using (var q = conn.CreateCommand())
                    {
                        q.CommandText = "SELECT TOP (1) Name, CompanyRegistrationNumber__c FROM tbl_sf_customers WHERE Id = @id;";
                        q.Parameters.AddWithValue("@id", sfId);
                        using (var r = q.ExecuteReader())
                        {
                            if (r.Read())
                            {
                                sfNavn = DbStr(r, "Name");
                                sfOrgNo = DbStr(r, "CompanyRegistrationNumber__c");
                            }
                        }
                    }
                    using (var q = conn.CreateCommand())
                    {
                        q.CommandText = "SELECT TOP (1) dpid FROM tbl_sf_accounts WHERE Id = @id;";
                        q.Parameters.AddWithValue("@id", sfId);
                        var v = q.ExecuteScalar();
                        if (v is not null && !ReferenceEquals(v, DBNull.Value))
                            sfDpId = v.ToString();
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_failed_create AS tgt
 USING (SELECT @c AS customerid, @d AS dpid, @o AS orgno, @n AS navn, @f AS feil, @s AS sf_id, @sn AS sf_navn, @sd AS sf_dpid, @so AS sf_orgno) AS src(customerid, dpid, orgno, navn, feil, sf_id, sf_navn, sf_dpid, sf_orgno)
 ON tgt.customerid = src.customerid
 WHEN MATCHED THEN UPDATE SET dpid=src.dpid, orgno=src.orgno, navn=src.navn, feil=src.feil,
    sf_id=src.sf_id, sf_navn=src.sf_navn, sf_dpid=src.sf_dpid, sf_orgno=src.sf_orgno
 WHEN NOT MATCHED THEN INSERT (customerid, dpid, orgno, navn, feil, sf_id, sf_navn, sf_dpid, sf_orgno)
    VALUES (src.customerid, src.dpid, src.orgno, src.navn, src.feil, src.sf_id, src.sf_navn, src.sf_dpid, src.sf_orgno);";
                    cmd.Parameters.AddWithValue("@c", customerId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@d", dpId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@o", orgNo ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@n", navn ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@f", feil ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@s", sfId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@sn", sfNavn ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@sd", sfDpId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@so", sfOrgNo ?? (object)DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        /// <summary>Skriver CSV over kunder der opprettelse i SF feilet (med SF-feilmelding).</summary>
        public static void WriteFailedCreateCsv(SqlConnection conn)
        {
            EnsureFailedCreateTable(conn, false);
            var lines = new List<string>() { "Kundenr;Navn(dP);OrgNo(dP);DpId(dP);SfId(finnes i SF);SF_Navn;SF_OrgNo;SF_DpId;SammeKunde;Anbefaling;SF-feil" };
            int antallLocalUpdate = 0;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT customerid, dpid, orgno, navn, feil, sf_id, sf_navn, sf_dpid, sf_orgno FROM tbl_failed_create ORDER BY navn;";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string navnDp = DbStr(r, "navn");
                        string navnSf = DbStr(r, "sf_navn");
                        string orgDp = DbStr(r, "orgno");
                        string orgSf = DbStr(r, "sf_orgno");
                        bool erDuplikat = !string.IsNullOrWhiteSpace(DbStr(r, "sf_id"));
                        // Samme kunde = orgnr-match (selskaper) ELLER navn-match når orgnr er blank/"." (private).
                        bool orgDpBlank = string.IsNullOrEmpty(CleanValue(orgDp)) || CleanValue(orgDp) == ".";
                        bool orgMatch = !orgDpBlank && string.Equals(CleanValue(orgDp), CleanValue(orgSf), StringComparison.OrdinalIgnoreCase);
                        bool navnMatch = orgDpBlank && !string.IsNullOrWhiteSpace(navnDp) && string.Equals(CleanValue(navnDp), CleanValue(navnSf), StringComparison.OrdinalIgnoreCase);
                        bool sammeKunde = orgMatch || navnMatch;
                        string anbefaling;
                        if (!erDuplikat)
                        {
                            anbefaling = "RETT FEIL";
                        }
                        else if (sammeKunde)
                        {
                            anbefaling = "LOCAL UPDATE";
                            antallLocalUpdate += 1;
                        }
                        else
                        {
                            anbefaling = "MANUELL VURDERING";
                        }
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "customerid")), CsvCell(navnDp), CsvCell(orgDp), CsvCell(DbStr(r, "dpid")), CsvCell(DbStr(r, "sf_id")), CsvCell(navnSf), CsvCell(orgSf), CsvCell(DbStr(r, "sf_dpid")), CsvCell(sammeKunde ? "JA" : ""), CsvCell(anbefaling), CsvCell(DbStr(r, "feil")) }));
                    }
                }
            }
            string dir = AppConfig.ReportPath;
            System.IO.Directory.CreateDirectory(dir);
            string filePath = System.IO.Path.Combine(dir, $"FailedCreate-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            System.IO.File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Feilede opprettelser CSV: {filePath} ({lines.Count - 1} kunder, anbefalt LOCAL UPDATE: {antallLocalUpdate})");
        }

        /// <summary>Oppretter (og evt. tømmer) tabellen for feilede V2-synk denne kjøringen.</summary>
        public static void EnsureFailedSyncTable(SqlConnection conn, bool clear)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"IF OBJECT_ID(N'tbl_failed_sync', N'U') IS NULL
CREATE TABLE tbl_failed_sync (
    dpid NVARCHAR(450) PRIMARY KEY, customerid NVARCHAR(MAX), sfid NVARCHAR(MAX), steg NVARCHAR(MAX), feil NVARCHAR(MAX)
);";
                cmd.ExecuteNonQuery();
                if (clear)
                {
                    cmd.CommandText = "DELETE FROM tbl_failed_sync;";
                    cmd.ExecuteNonQuery();
                }
            }
        }

        /// <summary>Lagrer en feilet V2-synk (SF/dP avviste, unntak) for CSV-rapport. Ikke-fatal.</summary>
        public static void SaveFailedSync(SqlConnection conn, string dpId, string customerId, string sfId, string steg, string feil)
        {
            try
            {
                EnsureFailedSyncTable(conn, false);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_failed_sync AS tgt
 USING (SELECT @d AS dpid, @c AS customerid, @s AS sfid, @t AS steg, @f AS feil) AS src(dpid, customerid, sfid, steg, feil)
 ON tgt.dpid = src.dpid
 WHEN MATCHED THEN UPDATE SET customerid=src.customerid, sfid=src.sfid, steg=src.steg, feil=src.feil
 WHEN NOT MATCHED THEN INSERT (dpid, customerid, sfid, steg, feil) VALUES (src.dpid, src.customerid, src.sfid, src.steg, src.feil);";
                    cmd.Parameters.AddWithValue("@d", dpId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@c", customerId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@s", sfId ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@t", steg ?? (object)DBNull.Value);
                    cmd.Parameters.AddWithValue("@f", feil ?? (object)DBNull.Value);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        /// <summary>Skriver CSV over kunder der V2-synk feilet (steg + SF/dP-feilmelding).</summary>
        public static void WriteFailedSyncCsv(SqlConnection conn)
        {
            EnsureFailedSyncTable(conn, false);
            var lines = new List<string>() { "DpId;Kundenr;SfId;Steg;Feil" };
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT dpid, customerid, sfid, steg, feil FROM tbl_failed_sync ORDER BY steg, customerid;";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "dpid")), CsvCell(DbStr(r, "customerid")), CsvCell(DbStr(r, "sfid")), CsvCell(DbStr(r, "steg")), CsvCell(DbStr(r, "feil")) }));
                }
            }
            string dir = AppConfig.ReportPath;
            System.IO.Directory.CreateDirectory(dir);
            string filePath = System.IO.Path.Combine(dir, $"FailedSync-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            System.IO.File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Feilede V2-synk CSV: {filePath} ({lines.Count - 1} kunder)");
        }

        /// <summary>
    /// READ-ONLY rapport: lister kunder der dP-eier avviker fra forventet (SF-eierens lowercase UPN),
    /// med samme sammenligning som V2 PASS 2. Skriver INGENTING – kun CSV + tellere.
    /// DiffType: CASE (kun store/små), INNHOLD (annen eier), DP_BLANK, INGEN_SF_BRUKER.
    /// Kilder er lokale tabeller (tbl_sf_accounts, tbl_dp_customers, tbl_sf_user) – speiler det V2 ser.
    /// </summary>
        public static void ReportDpOwnerCase(SqlConnection conn)
        {
            var accounts = GetLocalAccountsWithSfId(conn);   // alle konti med SF-Id
            var lines = new List<string>() { "Kundenr;DpId;Navn;PaymentStatus;UtenforNko;dP_owner;SF_ownerid;Forventet_upn;OwnerDiff;dP_ExtId;SF_ExtId;ExtIdDiff;dP_Industry;SF_Industry;IndustryDiff;SF_Created;SF_Modified" };
            int nCase = 0;
            int nInnhold = 0;
            int nDpBlank = 0;
            int nNoUser = 0;
            int nOk = 0;
            int nExtId = 0;
            int nIndustry = 0;
            int nUtenforKo = 0;

            foreach (var acc in accounts)
            {
                // SF-eier fra tbl_sf_customers (fersk prestage = det SF FAKTISK har), ikke tbl_sf_accounts (stale lokal).
                var sfRow = GetSfAccountByIdLocal(conn, acc.Id);
                string sfOwnerId = sfRow is not null && !string.IsNullOrWhiteSpace(sfRow.OwnerId) ? sfRow.OwnerId : acc.OwnerId;
                string upn = "" + Get_SFUserByOwnerid(sfOwnerId, conn)?.Upn;
                // SF sin faktiske case er fasit – IKKE lowercase.
                string desired = upn;

                var dpRow = GetAccounts.Get_dPCustomer(conn, acc.DpId, acc.CustomerID__c, acc.CompanyRegistrationNumber__c);
                string dpOwner = "";
                if (dpRow is not null && !(dpRow["ownerId"] is DBNull))
                    dpOwner = Conversions.ToString(Operators.ConcatenateObject("", dpRow["ownerId"]));

                // paymentStatus forklarer hvorfor et avvik henger igjen: Kunde-jobben behandler kun 'N'.
                // Alt annet (f.eks. 'C') er utenfor N-køen og fikses ikke av Kunde – kun av FixDpOwnerCase.
                string dpPayStatus = "";
                if (dpRow is not null && !(dpRow["paymentStatus"] is DBNull))
                    dpPayStatus = Conversions.ToString(Operators.ConcatenateObject("", dpRow["paymentStatus"]));
                string utenforKo = string.Equals(dpPayStatus.Trim(), "N", StringComparison.OrdinalIgnoreCase) ? "" : "JA";

                // --- Eier-klassifisering (tom = OK) ---
                string ownerDiff = "";
                if (string.IsNullOrWhiteSpace(upn))
                {
                    ownerDiff = "INGEN_SF_BRUKER";
                    nNoUser += 1;
                }
                else if (string.IsNullOrWhiteSpace(dpOwner))
                {
                    ownerDiff = "DP_BLANK";
                    nDpBlank += 1;
                }
                else if (SameCase(dpOwner, desired))
                {
                }
                // OK eier
                else if (Same(dpOwner, desired))
                {
                    ownerDiff = "CASE";
                    nCase += 1;
                }
                else
                {
                    ownerDiff = "INNHOLD";
                    nInnhold += 1;
                }

                // --- ExternalSystemIds: dP sin "Salesforce"-verdi vs SF sin ExternalID__c ---
                string dpExtId = "";
                try
                {
                    if (dpRow is not null && !(dpRow["externalSystemIds"] is DBNull))
                    {
                        var ext = JObject.Parse(Conversions.ToString(Operators.ConcatenateObject("", dpRow["externalSystemIds"])));
                        dpExtId = (ext["Salesforce"]?.ToString()) ?? "";
                    }
                }
                catch
                {
                }
                string sfExtId = sfRow is not null ? "" + sfRow.ExternalID__c : "";
                bool extIdDiff = !string.Equals(dpExtId.Trim(), sfExtId.Trim(), StringComparison.OrdinalIgnoreCase);
                if (extIdDiff)
                    nExtId += 1;

                // --- Industry: dP vs SF (samme regel som synk: kun når SF-industry ikke er tom og avviker) ---
                string dpIndustry = "";
                if (dpRow is not null && !(dpRow["industry"] is DBNull))
                    dpIndustry = Conversions.ToString(Operators.ConcatenateObject("", dpRow["industry"]));
                string sfIndustry = sfRow is not null ? "" + sfRow.Industry : "";
                bool industryDiff = !string.IsNullOrWhiteSpace(sfIndustry) && !string.Equals(sfIndustry.Trim(), dpIndustry.Trim(), StringComparison.OrdinalIgnoreCase);
                if (industryDiff)
                    nIndustry += 1;

                // Ingen avvik i det hele tatt -> hopp over
                if (string.IsNullOrEmpty(ownerDiff) && !extIdDiff && !industryDiff)
                {
                    nOk += 1;
                    continue;
                }

                // SF opprettet/endret (fra tbl_sf_customers) – for å se om avvik henger sammen med opprettelse.
                string sfCreated = sfRow is not null && (sfRow.CreatedDate is { } arg3 ? arg3 != DateTime.MinValue : (bool?)null).GetValueOrDefault() ? Conversions.ToString(sfRow.CreatedDate.ToString()[Conversions.ToInteger("yyyy-MM-dd HH:mm:ss")]) : "";
                string sfModified = sfRow is not null && (sfRow.LastModifiedDate is { } arg5 ? arg5 != DateTime.MinValue : (bool?)null).GetValueOrDefault() ? Conversions.ToString(sfRow.LastModifiedDate.ToString()[Conversions.ToInteger("yyyy-MM-dd HH:mm:ss")]) : "";
                string ownerLabel = string.IsNullOrEmpty(ownerDiff) ? "-" : ownerDiff;
                string extLabel = extIdDiff ? "JA" : "";
                string industryLabel = industryDiff ? "JA" : "";
                if (utenforKo == "JA")
                    nUtenforKo += 1;

                LogHelper.WriteLine($"   [{ownerLabel}{(extIdDiff ? "+EXTID" : "")}{(industryDiff ? "+INDUSTRY" : "")}{(utenforKo == "JA" ? "+UTENFOR-N" : "")}] resk={acc.CustomerID__c} navn='{acc.name}' payStatus='{dpPayStatus}' dP='{dpOwner}' SF='{desired}' dpExtId='{dpExtId}' sfExtId='{sfExtId}' dpIndustry='{dpIndustry}' sfIndustry='{sfIndustry}' created='{sfCreated}' modified='{sfModified}'");

                lines.Add(string.Join(";", new[] { CsvCell(acc.CustomerID__c), CsvCell(acc.DpId), CsvCell(acc.name), CsvCell(dpPayStatus), CsvCell(utenforKo), CsvCell(dpOwner), CsvCell(sfOwnerId), CsvCell(desired), CsvCell(ownerLabel), CsvCell(dpExtId), CsvCell(sfExtId), CsvCell(extLabel), CsvCell(dpIndustry), CsvCell(sfIndustry), CsvCell(industryLabel), CsvCell(sfCreated), CsvCell(sfModified) }));
            }

            string dir = AppConfig.ReportPath;
            System.IO.Directory.CreateDirectory(dir);
            string filePath = System.IO.Path.Combine(dir, $"DpOwnerCase-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            System.IO.File.WriteAllLines(filePath, lines, new UTF8Encoding(true));

            LogHelper.WriteLine("");
            LogHelper.WriteLine("dP avviks-rapport (READ-ONLY, ingen endring):");
            LogHelper.WriteLine($"   Konti sjekket    : {accounts.Count}");
            LogHelper.WriteLine($"   OK (likt)        : {nOk}");
            LogHelper.WriteLine($"   Eier CASE        : {nCase}");
            LogHelper.WriteLine($"   Eier INNHOLD     : {nInnhold}");
            LogHelper.WriteLine($"   dP blank         : {nDpBlank}");
            LogHelper.WriteLine($"   Ingen SF-bruker  : {nNoUser}");
            LogHelper.WriteLine($"   ExternalId avvik : {nExtId}");
            LogHelper.WriteLine($"   Industry avvik   : {nIndustry}");
            LogHelper.WriteLine($"   -> herav utenfor N-kø (fikses ikke av Kunde, kun FixDpOwnerCase): {nUtenforKo}");
            LogHelper.WriteLine($"   CSV: {filePath} ({lines.Count - 1} avvik)");
        }

        /// <summary>
    /// Setter dP-eier til SF sin EKSAKTE case for kun CASE-avvikene (likt bortsett fra store/små).
    /// Rører ikke INNHOLD-avvik (ekte eier-endring – det gjør V2 i Kunde). Krever ferske
    /// tbl_sf_customers/tbl_sf_user/tbl_dp_customers (prestages i subjobben før dette kalles).
    /// </summary>
        public static void FixDpOwnerCase(SqlConnection conn, string ocpKey, string dpToken, string apiUrl)
        {
            var accounts = GetLocalAccountsWithSfId(conn);
            int nFixed = 0;
            int nErr = 0;
            int nSjekket = 0;

            foreach (var acc in accounts)
            {
                var sfRow = GetSfAccountByIdLocal(conn, acc.Id);
                string sfOwnerId = sfRow is not null && !string.IsNullOrWhiteSpace(sfRow.OwnerId) ? sfRow.OwnerId : acc.OwnerId;
                string desired = "" + Get_SFUserByOwnerid(sfOwnerId, conn)?.Upn;
                if (string.IsNullOrWhiteSpace(desired))
                    continue;

                var dpRow = GetAccounts.Get_dPCustomer(conn, acc.DpId, acc.CustomerID__c, acc.CompanyRegistrationNumber__c);
                string dpOwner = "";
                if (dpRow is not null && !(dpRow["ownerId"] is DBNull))
                    dpOwner = Conversions.ToString(Operators.ConcatenateObject("", dpRow["ownerId"]));

                // KUN case-avvik: likt bortsett fra store/små.
                if (!string.IsNullOrWhiteSpace(dpOwner) && Same(dpOwner, desired) && !SameCase(dpOwner, desired))
                {
                    nSjekket += 1;
                    try
                    {
                        UpdateDP_OwnerID(acc.DpId, desired, conn, ocpKey, dpToken, apiUrl);
                        nFixed += 1;
                        LogHelper.WriteLine($"   [FIKSET CASE] resk={acc.CustomerID__c} dP='{dpOwner}' -> '{desired}'");
                    }
                    catch (Exception ex)
                    {
                        nErr += 1;
                        LogHelper.WriteLine($"   [FEIL] resk={acc.CustomerID__c}: {ex.Message}");
                    }
                }
            }

            LogHelper.WriteLine("");
            LogHelper.WriteLine($"FixDpOwnerCase ferdig: {nFixed} dP-eiere satt til SF-case ({nErr} feil, av {nSjekket} case-avvik)");
        }

        /// <summary>Escaper en verdi for CSV (semikolon-separert). / Escapes a value for semicolon CSV.</summary>
        private static string CsvCell(string s)
        {
            if (s is null)
                return "";
            string v = s.Replace("\"", "\"\"");
            if (v.Contains(";") || v.Contains("\"") || v.Contains(Constants.vbCr) || v.Contains(Constants.vbLf))
            {
                return "\"" + v + "\"";
            }
            return v;
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(CleanValue(a), CleanValue(b), StringComparison.OrdinalIgnoreCase);
        }
        private static bool SameCase(string a, string b)
        {
            return string.Equals(CleanValue(a), CleanValue(b), StringComparison.Ordinal);
        }
        private static bool Same3(params string[] values)
        {

            if (values is null || values.Length < 2)
                return false;

            string first = CleanValue(values[0]);

            return values.Skip(1).All(v => string.Equals(first, CleanValue(v), StringComparison.OrdinalIgnoreCase));

        }

        private static string CleanValue(object value)
        {
            if (value is null || ReferenceEquals(value, DBNull.Value))
                return "";
            return value.ToString().Trim();
        }

        private static object DbVal(object value)
        {
            if (value is null)
                return DBNull.Value;
            if (value is string && string.IsNullOrWhiteSpace(Conversions.ToString(value)))
                return DBNull.Value;
            return value;
        }

        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static string EscapeSoql(string value)
        {
            if (value is null)
                return "";
            return value.Replace("'", @"\'");
        }

        private static string NormalizeSfBaseUrl(string apiUrl)
        {

            string baseUrl = apiUrl.TrimEnd('/');

            if (!baseUrl.EndsWith("/salesforce/v1", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl += "/salesforce/v1";
            }

            return baseUrl;

        }
        private class LocalSfAccountRow
        {
            public string DpId { get; set; }
            public string Id { get; set; }
            public string ExternalID__c { get; set; }
            public string Industry { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }
            public string OwnerId { get; set; }
            public string name { get; set; }
            public DateTime? credt { get; set; }
            public DateTime? upddt { get; set; }
        }

        private class SfAccountRow
        {
            public string Id { get; set; }
            public string ExternalID__c { get; set; }
            public string Industry { get; set; }
            public string OwnerId { get; set; }
            public string CustomerID__c { get; set; }
            public DateTime? LastModifiedDate { get; set; }
            public DateTime? CreatedDate { get; set; }

        }
        public static void SaveDPCustomers(SqlConnection connection, IEnumerable<JsonElement> customers)
        {

            string sql = @"MERGE tbl_dP_customers AS tgt
USING (SELECT
    @id AS id, @companyId AS companyId, @companyRegistrationNumber AS companyRegistrationNumber, @customerId AS customerId, @nnNumber AS nnNumber,
    @name AS name, @industry AS industry, @currency AS currency, @creditRating AS creditRating, @creditRatingDate AS creditRatingDate,
    @paymentStatus AS paymentStatus, @paymentTermsId AS paymentTermsId, @customerGroupId AS customerGroupId,
    @ownerId AS ownerId, @createdBy AS createdBy, @updatedBy AS updatedBy,
    @createdAtUtc AS createdAtUtc, @updatedAtUtc AS updatedAtUtc, @lastUpdated AS lastUpdated, @lastUpdatedSalesforce AS lastUpdatedSalesforce,
    @address AS address, @contactInfo AS contactInfo, @externalSystemIds AS externalSystemIds, @relatedValues AS relatedValues,
    @systemIdReferences AS systemIdReferences, @eTag AS eTag, @glnNumber AS glnNumber
) AS src (
    id, companyId, companyRegistrationNumber, customerId, nnNumber,
    name, industry, currency, creditRating, creditRatingDate,
    paymentStatus, paymentTermsId, customerGroupId,
    ownerId, createdBy, updatedBy,
    createdAtUtc, updatedAtUtc, lastUpdated, lastUpdatedSalesforce,
    address, contactInfo, externalSystemIds, relatedValues,
    systemIdReferences, eTag, glnNumber
)
ON tgt.id = src.id
WHEN MATCHED THEN UPDATE SET
    companyId = src.companyId, companyRegistrationNumber = src.companyRegistrationNumber, customerId = src.customerId, nnNumber = src.nnNumber,
    name = src.name, industry = src.industry, currency = src.currency, creditRating = src.creditRating, creditRatingDate = src.creditRatingDate,
    paymentStatus = src.paymentStatus, paymentTermsId = src.paymentTermsId, customerGroupId = src.customerGroupId,
    ownerId = src.ownerId, createdBy = src.createdBy, updatedBy = src.updatedBy,
    createdAtUtc = src.createdAtUtc, updatedAtUtc = src.updatedAtUtc, lastUpdated = src.lastUpdated, lastUpdatedSalesforce = src.lastUpdatedSalesforce,
    address = src.address, contactInfo = src.contactInfo, externalSystemIds = src.externalSystemIds, relatedValues = src.relatedValues,
    systemIdReferences = src.systemIdReferences, eTag = src.eTag, glnNumber = src.glnNumber
WHEN NOT MATCHED THEN INSERT (
    id, companyId, companyRegistrationNumber, customerId, nnNumber,
    name, industry, currency, creditRating, creditRatingDate,
    paymentStatus, paymentTermsId, customerGroupId,
    ownerId, createdBy, updatedBy,
    createdAtUtc, updatedAtUtc, lastUpdated, lastUpdatedSalesforce,
    address, contactInfo, externalSystemIds, relatedValues,
    systemIdReferences, eTag, glnNumber
) VALUES (
    src.id, src.companyId, src.companyRegistrationNumber, src.customerId, src.nnNumber,
    src.name, src.industry, src.currency, src.creditRating, src.creditRatingDate,
    src.paymentStatus, src.paymentTermsId, src.customerGroupId,
    src.ownerId, src.createdBy, src.updatedBy,
    src.createdAtUtc, src.updatedAtUtc, src.lastUpdated, src.lastUpdatedSalesforce,
    src.address, src.contactInfo, src.externalSystemIds, src.relatedValues,
    src.systemIdReferences, src.eTag, src.glnNumber
);";

            using (var transaction = connection.BeginTransaction())
            {
                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = sql;
                        cmd.Transaction = transaction;

                        foreach (JsonElement c in customers)
                        {

                            cmd.Parameters.Clear();

                            // Simple fields
                            cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(c.GetProperty("id").ToString()) ? global::System.DBNull.Value : c.GetProperty("id").ToString());
                            cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(c.GetProperty("companyId").ToString()) ? global::System.DBNull.Value : c.GetProperty("companyId").ToString());
                            cmd.Parameters.AddWithValue("@companyRegistrationNumber", string.IsNullOrEmpty(c.GetProperty("companyRegistrationNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("companyRegistrationNumber").ToString());
                            cmd.Parameters.AddWithValue("@customerId", string.IsNullOrEmpty(c.GetProperty("customerId").ToString()) ? global::System.DBNull.Value : c.GetProperty("customerId").ToString());
                            cmd.Parameters.AddWithValue("@nnNumber", string.IsNullOrEmpty(c.GetProperty("nnNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("nnNumber").ToString());

                            cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(c.GetProperty("name").ToString()) ? global::System.DBNull.Value : c.GetProperty("name").ToString());
                            cmd.Parameters.AddWithValue("@industry", string.IsNullOrEmpty(c.GetProperty("industry").ToString()) ? global::System.DBNull.Value : c.GetProperty("industry").ToString());
                            cmd.Parameters.AddWithValue("@currency", string.IsNullOrEmpty(c.GetProperty("currency").ToString()) ? global::System.DBNull.Value : c.GetProperty("currency").ToString());
                            cmd.Parameters.AddWithValue("@creditRating", string.IsNullOrEmpty(c.GetProperty("creditRating").ToString()) ? global::System.DBNull.Value : c.GetProperty("creditRating").ToString());
                            cmd.Parameters.AddWithValue("@creditRatingDate", string.IsNullOrEmpty(c.GetProperty("creditRatingDate").ToString()) ? global::System.DBNull.Value : c.GetProperty("creditRatingDate").ToString());

                            cmd.Parameters.AddWithValue("@paymentStatus", string.IsNullOrEmpty(c.GetProperty("paymentStatus").ToString()) ? global::System.DBNull.Value : c.GetProperty("paymentStatus").ToString());
                            cmd.Parameters.AddWithValue("@paymentTermsId", string.IsNullOrEmpty(c.GetProperty("paymentTermsId").ToString()) ? global::System.DBNull.Value : c.GetProperty("paymentTermsId").ToString());
                            cmd.Parameters.AddWithValue("@customerGroupId", string.IsNullOrEmpty(c.GetProperty("customerGroupId").ToString()) ? global::System.DBNull.Value : c.GetProperty("customerGroupId").ToString());

                            cmd.Parameters.AddWithValue("@ownerId", string.IsNullOrEmpty(c.GetProperty("ownerId").ToString()) ? global::System.DBNull.Value : c.GetProperty("ownerId").ToString());
                            cmd.Parameters.AddWithValue("@createdBy", string.IsNullOrEmpty(c.GetProperty("createdBy").ToString()) ? global::System.DBNull.Value : c.GetProperty("createdBy").ToString());
                            cmd.Parameters.AddWithValue("@updatedBy", string.IsNullOrEmpty(c.GetProperty("updatedBy").ToString()) ? global::System.DBNull.Value : c.GetProperty("updatedBy").ToString());

                            cmd.Parameters.AddWithValue("@createdAtUtc", string.IsNullOrEmpty(c.GetProperty("createdAtUtc").ToString()) ? global::System.DBNull.Value : c.GetProperty("createdAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@updatedAtUtc", string.IsNullOrEmpty(c.GetProperty("updatedAtUtc").ToString()) ? global::System.DBNull.Value : c.GetProperty("updatedAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@lastUpdated", string.IsNullOrEmpty(c.GetProperty("lastUpdated").ToString()) ? global::System.DBNull.Value : c.GetProperty("lastUpdated").ToString());
                            cmd.Parameters.AddWithValue("@lastUpdatedSalesforce", string.IsNullOrEmpty(c.GetProperty("lastUpdatedSalesforce").ToString()) ? global::System.DBNull.Value : c.GetProperty("lastUpdatedSalesforce").ToString());

                            // JSON objects → lagres som JSON-tekst
                            cmd.Parameters.AddWithValue("@address", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("address")));

                            cmd.Parameters.AddWithValue("@contactInfo", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("contactInfo")));

                            cmd.Parameters.AddWithValue("@externalSystemIds", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("externalSystemIds")));

                            cmd.Parameters.AddWithValue("@relatedValues", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("relatedValues")));

                            cmd.Parameters.AddWithValue("@systemIdReferences", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("systemIdReferences")));

                            cmd.Parameters.AddWithValue("@eTag", string.IsNullOrEmpty(c.GetProperty("eTag").ToString()) ? global::System.DBNull.Value : c.GetProperty("eTag").ToString());
                            cmd.Parameters.AddWithValue("@glnNumber", string.IsNullOrEmpty(c.GetProperty("glnNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("glnNumber").ToString());

                            cmd.ExecuteNonQuery();
                        }
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }

        }

        public static void SaveDPCustomers2(SqlConnection connection, IEnumerable<JsonElement> customers)
        {

            string sql = @"IF EXISTS (SELECT 1 FROM tbl_dP_customers WHERE id = @id)
                            BEGIN
                                UPDATE tbl_dP_customers
                                SET
                                    companyId = @companyId,
                                    companyRegistrationNumber = @companyRegistrationNumber,
                                    customerId = @customerId,
                                    nnNumber = @nnNumber,
                                    name = @name,
                                    industry = @industry,
                                    currency = @currency,
                                    creditRating = @creditRating,
                                    creditRatingDate = @creditRatingDate,
                                    paymentStatus = @paymentStatus,
                                    paymentTermsId = @paymentTermsId,
                                    customerGroupId = @customerGroupId,
                                    ownerId = @ownerId,
                                    createdBy = @createdBy,
                                    updatedBy = @updatedBy,
                                    createdAtUtc = @createdAtUtc,
                                    updatedAtUtc = @updatedAtUtc,
                                    lastUpdated = @lastUpdated,
                                    lastUpdatedSalesforce = @lastUpdatedSalesforce,
                                    address = @address,
                                    contactInfo = @contactInfo,
                                    externalSystemIds = @externalSystemIds,
                                    relatedValues = @relatedValues,
                                    systemIdReferences = @systemIdReferences,
                                    eTag = @eTag,
                                    glnNumber = @glnNumber
                                WHERE id = @id;
                            END
                            ELSE
                            BEGIN
                                INSERT INTO tbl_dP_customers (
                                    id,
                                    companyId,
                                    companyRegistrationNumber,
                                    customerId,
                                    nnNumber,
                                    name,
                                    industry,
                                    currency,
                                    creditRating,
                                    creditRatingDate,
                                    paymentStatus,
                                    paymentTermsId,
                                    customerGroupId,
                                    ownerId,
                                    createdBy,
                                    updatedBy,
                                    createdAtUtc,
                                    updatedAtUtc,
                                    lastUpdated,
                                    lastUpdatedSalesforce,
                                    address,
                                    contactInfo,
                                    externalSystemIds,
                                    relatedValues,
                                    systemIdReferences,
                                    eTag,
                                    glnNumber
                                )
                                VALUES (
                                    @id,
                                    @companyId,
                                    @companyRegistrationNumber,
                                    @customerId,
                                    @nnNumber,
                                    @name,
                                    @industry,
                                    @currency,
                                    @creditRating,
                                    @creditRatingDate,
                                    @paymentStatus,
                                    @paymentTermsId,
                                    @customerGroupId,
                                    @ownerId,
                                    @createdBy,
                                    @updatedBy,
                                    @createdAtUtc,
                                    @updatedAtUtc,
                                    @lastUpdated,
                                    @lastUpdatedSalesforce,
                                    @address,
                                    @contactInfo,
                                    @externalSystemIds,
                                    @relatedValues,
                                    @systemIdReferences,
                                    @eTag,
                                    @glnNumber
                                );
                            END;";

            using (var transaction = connection.BeginTransaction())
            {
                try
                {
                    using (var cmd = connection.CreateCommand())
                    {
                        cmd.CommandText = sql;
                        cmd.Transaction = transaction;

                        foreach (JsonElement c in customers)
                        {

                            cmd.Parameters.Clear();

                            // Simple fields
                            cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(c.GetProperty("id").ToString()) ? global::System.DBNull.Value : c.GetProperty("id").ToString());
                            cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(c.GetProperty("companyId").ToString()) ? global::System.DBNull.Value : c.GetProperty("companyId").ToString());
                            cmd.Parameters.AddWithValue("@companyRegistrationNumber", string.IsNullOrEmpty(c.GetProperty("companyRegistrationNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("companyRegistrationNumber").ToString());
                            cmd.Parameters.AddWithValue("@customerId", string.IsNullOrEmpty(c.GetProperty("customerId").ToString()) ? global::System.DBNull.Value : c.GetProperty("customerId").ToString());
                            cmd.Parameters.AddWithValue("@nnNumber", string.IsNullOrEmpty(c.GetProperty("nnNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("nnNumber").ToString());

                            cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(c.GetProperty("name").ToString()) ? global::System.DBNull.Value : c.GetProperty("name").ToString());
                            cmd.Parameters.AddWithValue("@industry", string.IsNullOrEmpty(c.GetProperty("industry").ToString()) ? global::System.DBNull.Value : c.GetProperty("industry").ToString());
                            cmd.Parameters.AddWithValue("@currency", string.IsNullOrEmpty(c.GetProperty("currency").ToString()) ? global::System.DBNull.Value : c.GetProperty("currency").ToString());
                            cmd.Parameters.AddWithValue("@creditRating", string.IsNullOrEmpty(c.GetProperty("creditRating").ToString()) ? global::System.DBNull.Value : c.GetProperty("creditRating").ToString());
                            cmd.Parameters.AddWithValue("@creditRatingDate", string.IsNullOrEmpty(c.GetProperty("creditRatingDate").ToString()) ? global::System.DBNull.Value : c.GetProperty("creditRatingDate").ToString());

                            cmd.Parameters.AddWithValue("@paymentStatus", string.IsNullOrEmpty(c.GetProperty("paymentStatus").ToString()) ? global::System.DBNull.Value : c.GetProperty("paymentStatus").ToString());
                            cmd.Parameters.AddWithValue("@paymentTermsId", string.IsNullOrEmpty(c.GetProperty("paymentTermsId").ToString()) ? global::System.DBNull.Value : c.GetProperty("paymentTermsId").ToString());
                            cmd.Parameters.AddWithValue("@customerGroupId", string.IsNullOrEmpty(c.GetProperty("customerGroupId").ToString()) ? global::System.DBNull.Value : c.GetProperty("customerGroupId").ToString());

                            cmd.Parameters.AddWithValue("@ownerId", string.IsNullOrEmpty(c.GetProperty("ownerId").ToString()) ? global::System.DBNull.Value : c.GetProperty("ownerId").ToString());
                            cmd.Parameters.AddWithValue("@createdBy", string.IsNullOrEmpty(c.GetProperty("createdBy").ToString()) ? global::System.DBNull.Value : c.GetProperty("createdBy").ToString());
                            cmd.Parameters.AddWithValue("@updatedBy", string.IsNullOrEmpty(c.GetProperty("updatedBy").ToString()) ? global::System.DBNull.Value : c.GetProperty("updatedBy").ToString());

                            cmd.Parameters.AddWithValue("@createdAtUtc", string.IsNullOrEmpty(c.GetProperty("createdAtUtc").ToString()) ? global::System.DBNull.Value : c.GetProperty("createdAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@updatedAtUtc", string.IsNullOrEmpty(c.GetProperty("updatedAtUtc").ToString()) ? global::System.DBNull.Value : c.GetProperty("updatedAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@lastUpdated", string.IsNullOrEmpty(c.GetProperty("lastUpdated").ToString()) ? global::System.DBNull.Value : c.GetProperty("lastUpdated").ToString());
                            cmd.Parameters.AddWithValue("@lastUpdatedSalesforce", string.IsNullOrEmpty(c.GetProperty("lastUpdatedSalesforce").ToString()) ? global::System.DBNull.Value : c.GetProperty("lastUpdatedSalesforce").ToString());

                            // JSON objects → lagres som JSON-tekst
                            cmd.Parameters.AddWithValue("@address", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("address")));

                            cmd.Parameters.AddWithValue("@contactInfo", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("contactInfo")));

                            cmd.Parameters.AddWithValue("@externalSystemIds", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("externalSystemIds")));

                            cmd.Parameters.AddWithValue("@relatedValues", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("relatedValues")));

                            cmd.Parameters.AddWithValue("@systemIdReferences", System.Text.Json.JsonSerializer.Serialize(c.GetProperty("systemIdReferences")));

                            cmd.Parameters.AddWithValue("@eTag", string.IsNullOrEmpty(c.GetProperty("eTag").ToString()) ? global::System.DBNull.Value : c.GetProperty("eTag").ToString());
                            cmd.Parameters.AddWithValue("@glnNumber", string.IsNullOrEmpty(c.GetProperty("glnNumber").ToString()) ? global::System.DBNull.Value : c.GetProperty("glnNumber").ToString());

                            cmd.ExecuteNonQuery();
                        }
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }

        }

        /// <summary>DEBUG: finnes denne dP-id-en (dpid) i dagens PROD-kilde (tbl_dP_customers)?</summary>
        public static bool DpIdExistsInProdSource(SqlConnection conn, string dpid)
        {
            if (string.IsNullOrWhiteSpace(dpid))
                return false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(1) FROM tbl_dP_customers WHERE id = @dpid;";
                cmd.Parameters.AddWithValue("@dpid", dpid);
                return Conversions.ToInteger(cmd.ExecuteScalar()) > 0;
            }
        }

        /// <summary>DEBUG: finnes denne dP-id-en (dpid) i mål-cachen (tbl_dp_customers_target, TEST/PROD)?</summary>
        public static bool DpIdExistsInTargetSource(SqlConnection conn, string dpid)
        {
            if (string.IsNullOrWhiteSpace(dpid))
                return false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "IF OBJECT_ID(N'tbl_dp_customers_target', N'U') IS NULL SELECT 0 ELSE SELECT COUNT(1) FROM tbl_dp_customers_target WHERE id = @dpid;";
                cmd.Parameters.AddWithValue("@dpid", dpid);
                return Conversions.ToInteger(cmd.ExecuteScalar()) > 0;
            }
        }

        public static bool DPCustomerExistsInTargetLocal(SqlConnection conn, string companyRegistrationNumber, string customerId)
        {
            // Check if a dP customer exists in the target environment cache
            if (string.IsNullOrWhiteSpace(customerId) && string.IsNullOrWhiteSpace(companyRegistrationNumber))
                return false;
            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "IF OBJECT_ID(N'tbl_dp_customers_target', N'U') IS NULL SELECT 0 ELSE SELECT COUNT(1) FROM tbl_dp_customers_target WHERE (id = @customerId OR companyRegistrationNumber = @companyRegistrationNumber);";
                    cmd.Parameters.AddWithValue("@customerId", string.IsNullOrWhiteSpace(customerId) ? global::System.DBNull.Value : customerId);
                    cmd.Parameters.AddWithValue("@companyRegistrationNumber", string.IsNullOrWhiteSpace(companyRegistrationNumber) ? global::System.DBNull.Value : companyRegistrationNumber);
                    return Conversions.ToInteger(cmd.ExecuteScalar()) > 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void UpdateDP_OwnerID(string customerId, string kam, SqlConnection conn, string ocpkey, string token, string apiurl, string sourceOcpKey = "", string sourceToken = "", string sourceUrl = "")
        {
            // TODO: Implement dP owner update via API using the provided credentials
            if (!string.IsNullOrWhiteSpace(sourceUrl))
            {
                // Use PROD source if provided
            }
        }

        public class SfAccount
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

            public string Industry { get; set; }
            public string Ownerid { get; set; }
            public string IsPersonAccount { get; set; }

        }
        public class AccountReportRow
        {
            public string FK_NAVN { get; set; }
            public string FK_ORGNO { get; set; }
            public string DP_NAVN { get; set; }
            public string StatusFK { get; set; }
            public string StatusDP { get; set; }
            public string StatusSF { get; set; }
            public int AntallAvtaler { get; set; }
            public bool SfUpdate { get; set; }
        }

        public class KundToUpdate
        {
            public string kundnr { get; set; }
            public string salesforce_dp_id { get; set; }
        }

        public static Task SyncDpOrgStructure(string ocpApimOrgKey, string clientOrgId, string clientOrgSecret, string scopeOrgStruktur, string dpUrl, string token, SqlConnection sqliteConnection)
        {

            LogHelper.WriteLine("📥 Fetching organization structures...");

            // SQL Server: ingen PRAGMA/WAL/BEGIN IMMEDIATE. Autocommit per insert (tabellen skrives helt om per kjøring).
            string continuationToken = null;
            token = dpUtil.RequestToken("https://login.microsoftonline.com/2ee9dc6c-c8c5-4dc5-becd-502e17631358/oauth2/v2.0/token", "b0abd67d-1c6b-4f6a-b278-1cb7a54027d6", "***REMOVED***", "api://285d3aca-9ce7-4a8a-a3de-67758ea23c2d/.default", ocpApimOrgKey);
            try
            {
                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpApimOrgKey);
                    client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                    string baseUrl = $"{dpUrl}/organizationstructuredataplatform/v1/OrganizationStructures";

                    string requestUrl = baseUrl;

                    do
                    {
                        var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();
                        response.EnsureSuccessStatusCode();

                        string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        var doc = JsonDocument.Parse(json);

                        foreach (JsonElement o in doc.RootElement.EnumerateArray())
                        {

                            using (var cmd = sqliteConnection.CreateCommand())
                            {
                                cmd.CommandText = @"MERGE tbl_dP_org AS tgt
USING (SELECT
    @id AS id, @organizationStructureId AS organizationStructureId,
    @companyId AS companyId, @companyName AS companyName, @country AS country,
    @name AS name, @type AS type, @departmentType AS departmentType, @fag AS fag, @status AS status,
    @parentId AS parentId, @parentName AS parentName, @parentType AS parentType, @parentLevel AS parentLevel,
    @hasEmployees AS hasEmployees, @manager AS manager,
    @dateFrom AS dateFrom, @dateTo AS dateTo,
    @createdAtUtc AS createdAtUtc, @createdBy AS createdBy,
    @updatedAtUtc AS updatedAtUtc, @updatedBy AS updatedBy,
    @lastUpdate AS lastUpdate, @version AS version, @eTag AS eTag
) AS src (
    id, organizationStructureId,
    companyId, companyName, country,
    name, type, departmentType, fag, status,
    parentId, parentName, parentType, parentLevel,
    hasEmployees, manager,
    dateFrom, dateTo,
    createdAtUtc, createdBy,
    updatedAtUtc, updatedBy,
    lastUpdate, version, eTag
)
ON tgt.id = src.id
WHEN MATCHED THEN UPDATE SET
    organizationStructureId = src.organizationStructureId,
    companyId = src.companyId, companyName = src.companyName, country = src.country,
    name = src.name, type = src.type, departmentType = src.departmentType, fag = src.fag, status = src.status,
    parentId = src.parentId, parentName = src.parentName, parentType = src.parentType, parentLevel = src.parentLevel,
    hasEmployees = src.hasEmployees, manager = src.manager,
    dateFrom = src.dateFrom, dateTo = src.dateTo,
    createdAtUtc = src.createdAtUtc, createdBy = src.createdBy,
    updatedAtUtc = src.updatedAtUtc, updatedBy = src.updatedBy,
    lastUpdate = src.lastUpdate, version = src.version, eTag = src.eTag
WHEN NOT MATCHED THEN INSERT (
    id, organizationStructureId,
    companyId, companyName, country,
    name, type, departmentType, fag, status,
    parentId, parentName, parentType, parentLevel,
    hasEmployees, manager,
    dateFrom, dateTo,
    createdAtUtc, createdBy,
    updatedAtUtc, updatedBy,
    lastUpdate, version, eTag
) VALUES (
    src.id, src.organizationStructureId,
    src.companyId, src.companyName, src.country,
    src.name, src.type, src.departmentType, src.fag, src.status,
    src.parentId, src.parentName, src.parentType, src.parentLevel,
    src.hasEmployees, src.manager,
    src.dateFrom, src.dateTo,
    src.createdAtUtc, src.createdBy,
    src.updatedAtUtc, src.updatedBy,
    src.lastUpdate, src.version, src.eTag
);";

                                cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(o.GetProperty("id").ToString()) ? global::System.DBNull.Value : o.GetProperty("id").ToString());
                                cmd.Parameters.AddWithValue("@organizationStructureId", string.IsNullOrEmpty(o.GetProperty("organizationStructureId").ToString()) ? global::System.DBNull.Value : o.GetProperty("organizationStructureId").ToString());
                                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(o.GetProperty("companyId").ToString()) ? global::System.DBNull.Value : o.GetProperty("companyId").ToString());
                                cmd.Parameters.AddWithValue("@companyName", string.IsNullOrEmpty(o.GetProperty("companyName").ToString()) ? global::System.DBNull.Value : o.GetProperty("companyName").ToString());
                                cmd.Parameters.AddWithValue("@country", string.IsNullOrEmpty(o.GetProperty("country").ToString()) ? global::System.DBNull.Value : o.GetProperty("country").ToString());

                                cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(o.GetProperty("name").ToString()) ? global::System.DBNull.Value : o.GetProperty("name").ToString());
                                cmd.Parameters.AddWithValue("@type", string.IsNullOrEmpty(o.GetProperty("type").ToString()) ? global::System.DBNull.Value : o.GetProperty("type").ToString());
                                cmd.Parameters.AddWithValue("@departmentType", string.IsNullOrEmpty(o.GetProperty("departmentType").ToString()) ? global::System.DBNull.Value : o.GetProperty("departmentType").ToString());
                                cmd.Parameters.AddWithValue("@fag", string.IsNullOrEmpty(o.GetProperty("fag").ToString()) ? global::System.DBNull.Value : o.GetProperty("fag").ToString());
                                cmd.Parameters.AddWithValue("@status", string.IsNullOrEmpty(o.GetProperty("status").ToString()) ? global::System.DBNull.Value : o.GetProperty("status").ToString());

                                cmd.Parameters.AddWithValue("@parentId", string.IsNullOrEmpty(o.GetProperty("parentId").ToString()) ? global::System.DBNull.Value : o.GetProperty("parentId").ToString());
                                cmd.Parameters.AddWithValue("@parentName", string.IsNullOrEmpty(o.GetProperty("parentName").ToString()) ? global::System.DBNull.Value : o.GetProperty("parentName").ToString());
                                cmd.Parameters.AddWithValue("@parentType", string.IsNullOrEmpty(o.GetProperty("parentType").ToString()) ? global::System.DBNull.Value : o.GetProperty("parentType").ToString());
                                cmd.Parameters.AddWithValue("@parentLevel", string.IsNullOrEmpty(o.GetProperty("parentLevel").ToString()) ? global::System.DBNull.Value : o.GetProperty("parentLevel").ToString());

                                cmd.Parameters.AddWithValue("@hasEmployees", o.GetProperty("hasEmployees").GetBoolean() ? 1 : 0);
                                cmd.Parameters.AddWithValue("@manager", System.Text.Json.JsonSerializer.Serialize(o.GetProperty("manager")));

                                cmd.Parameters.AddWithValue("@dateFrom", string.IsNullOrEmpty(o.GetProperty("dateFrom").ToString()) ? global::System.DBNull.Value : o.GetProperty("dateFrom").ToString());
                                cmd.Parameters.AddWithValue("@dateTo", string.IsNullOrEmpty(o.GetProperty("dateTo").ToString()) ? global::System.DBNull.Value : o.GetProperty("dateTo").ToString());

                                cmd.Parameters.AddWithValue("@createdAtUtc", string.IsNullOrEmpty(o.GetProperty("createdAtUtc").ToString()) ? global::System.DBNull.Value : o.GetProperty("createdAtUtc").ToString());
                                cmd.Parameters.AddWithValue("@createdBy", string.IsNullOrEmpty(o.GetProperty("createdBy").ToString()) ? global::System.DBNull.Value : o.GetProperty("createdBy").ToString());
                                cmd.Parameters.AddWithValue("@updatedAtUtc", string.IsNullOrEmpty(o.GetProperty("updatedAtUtc").ToString()) ? global::System.DBNull.Value : o.GetProperty("updatedAtUtc").ToString());
                                cmd.Parameters.AddWithValue("@updatedBy", string.IsNullOrEmpty(o.GetProperty("updatedBy").ToString()) ? global::System.DBNull.Value : o.GetProperty("updatedBy").ToString());

                                cmd.Parameters.AddWithValue("@lastUpdate", string.IsNullOrEmpty(o.GetProperty("lastUpdate").ToString()) ? global::System.DBNull.Value : o.GetProperty("lastUpdate").ToString());
                                cmd.Parameters.AddWithValue("@version", string.IsNullOrEmpty(o.GetProperty("version").ToString()) ? global::System.DBNull.Value : o.GetProperty("version").ToString());
                                cmd.Parameters.AddWithValue("@eTag", string.IsNullOrEmpty(o.GetProperty("eTag").ToString()) ? global::System.DBNull.Value : o.GetProperty("eTag").ToString());

                                cmd.ExecuteNonQuery();
                            }
                        }

                        // --- ContinuationToken ---
                        IEnumerable<string> argvalues = null;
                        if (response.Headers.TryGetValues("ContinuationToken", out argvalues))
                        {
                            continuationToken = response.Headers.GetValues("ContinuationToken").FirstOrDefault();
                            requestUrl = $"{baseUrl}?ContinuationToken={continuationToken}";
                            Task.Delay(1000).GetAwaiter().GetResult();
                        }
                        else
                        {
                            continuationToken = null;
                        }
                    }

                    while (continuationToken is not null);
                }

                LogHelper.WriteLine("✅ Organization structures synced");
            }
            catch
            {
                using (var rollbackCmd = sqliteConnection.CreateCommand())
                {
                    rollbackCmd.CommandText = "ROLLBACK;";
                    rollbackCmd.ExecuteNonQuery();
                }
                throw;
            }

            return default;

        }

        public static object SyncDpUsers(string ansattnr, string ocpApimSubscriptionKey, string token, string dpUrl, SqlConnection sqliteConnection)                  // "all" eller konkret nr
        {

            // -----------------------------
            // Headers + URL
            // -----------------------------
            string requestUrl;

            if (ansattnr.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                requestUrl = $"{dpUrl}/employeedataplatform/v1/Employee/all";
            }
            else
            {
                requestUrl = $"{dpUrl}/employeedataplatform/v1/Employee?Nr={ansattnr}";
            }

            LogHelper.WriteLine($"📥 Fetching DP users from {requestUrl}");

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpApimSubscriptionKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");

                var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (string.IsNullOrWhiteSpace(json))
                {
                    LogHelper.WriteLine("⚠️ No users returned");
                    return null;
                }

                var doc = JsonDocument.Parse(json);

                // Sikre array
                IEnumerable<JsonElement> users;
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    users = doc.RootElement.EnumerateArray();
                }
                else
                {
                    users = new[] { doc.RootElement };
                }

                // SQL Server: ingen PRAGMA/WAL/BEGIN IMMEDIATE (autocommit per insert).

                try
                {
                    int count = 0;

                    foreach (JsonElement u in users)
                    {

                        using (var cmd = sqliteConnection.CreateCommand())
                        {
                            cmd.CommandText = @"MERGE tbl_dP_Users AS tgt
USING (SELECT
    @id AS id, @nr AS nr, @firstName AS firstName, @lastName AS lastName, @fullName AS fullName, @gender AS gender, @birthDate AS birthDate,
    @companyId AS companyId, @departmentId AS departmentId, @languageCode AS languageCode, @personalType AS personalType,
    @mobileNr AS mobileNr, @privateMobileNr AS privateMobileNr, @privateEmail AS privateEmail, @workEmail AS workEmail, @userPrincipalName AS userPrincipalName,
    @address AS address, @employment AS employment, @externalSystemIds AS externalSystemIds, @lastUpdated AS lastUpdated,
    @createdAtUtc AS createdAtUtc, @createdBy AS createdBy, @updatedAtUtc AS updatedAtUtc, @updatedBy AS updatedBy, @eTag AS eTag
) AS src (
    id, nr, firstName, lastName, fullName, gender, birthDate,
    companyId, departmentId, languageCode, personalType,
    mobileNr, privateMobileNr, privateEmail, workEmail, userPrincipalName,
    address, employment, externalSystemIds, lastUpdated,
    createdAtUtc, createdBy, updatedAtUtc, updatedBy, eTag
)
ON tgt.id = src.id
WHEN MATCHED THEN UPDATE SET
    nr = src.nr, firstName = src.firstName, lastName = src.lastName, fullName = src.fullName, gender = src.gender, birthDate = src.birthDate,
    companyId = src.companyId, departmentId = src.departmentId, languageCode = src.languageCode, personalType = src.personalType,
    mobileNr = src.mobileNr, privateMobileNr = src.privateMobileNr, privateEmail = src.privateEmail, workEmail = src.workEmail, userPrincipalName = src.userPrincipalName,
    address = src.address, employment = src.employment, externalSystemIds = src.externalSystemIds, lastUpdated = src.lastUpdated,
    createdAtUtc = src.createdAtUtc, createdBy = src.createdBy, updatedAtUtc = src.updatedAtUtc, updatedBy = src.updatedBy, eTag = src.eTag
WHEN NOT MATCHED THEN INSERT (
    id, nr, firstName, lastName, fullName, gender, birthDate,
    companyId, departmentId, languageCode, personalType,
    mobileNr, privateMobileNr, privateEmail, workEmail, userPrincipalName,
    address, employment, externalSystemIds, lastUpdated,
    createdAtUtc, createdBy, updatedAtUtc, updatedBy, eTag
)
VALUES (
    src.id, src.nr, src.firstName, src.lastName, src.fullName, src.gender, src.birthDate,
    src.companyId, src.departmentId, src.languageCode, src.personalType,
    src.mobileNr, src.privateMobileNr, src.privateEmail, src.workEmail, src.userPrincipalName,
    src.address, src.employment, src.externalSystemIds, src.lastUpdated,
    src.createdAtUtc, src.createdBy, src.updatedAtUtc, src.updatedBy, src.eTag
);";

                            cmd.Parameters.AddWithValue("@id", u.GetProperty("id").ToString());
                            cmd.Parameters.AddWithValue("@nr", u.GetProperty("nr").ToString());
                            cmd.Parameters.AddWithValue("@firstName", u.GetProperty("firstName").ToString());
                            cmd.Parameters.AddWithValue("@lastName", u.GetProperty("lastName").ToString());
                            cmd.Parameters.AddWithValue("@fullName", u.GetProperty("fullName").ToString());
                            cmd.Parameters.AddWithValue("@gender", u.GetProperty("gender").ToString());
                            cmd.Parameters.AddWithValue("@birthDate", u.GetProperty("birthDate").ToString());

                            cmd.Parameters.AddWithValue("@companyId", u.GetProperty("companyId").ToString());
                            cmd.Parameters.AddWithValue("@departmentId", u.GetProperty("departmentId").ToString());
                            cmd.Parameters.AddWithValue("@languageCode", u.GetProperty("languageCode").ToString());
                            cmd.Parameters.AddWithValue("@personalType", u.GetProperty("personalType").ToString());

                            cmd.Parameters.AddWithValue("@mobileNr", u.GetProperty("mobileNr").ToString());
                            cmd.Parameters.AddWithValue("@privateMobileNr", u.GetProperty("privateMobileNr").ToString());
                            cmd.Parameters.AddWithValue("@privateEmail", u.GetProperty("privateEmail").ToString());
                            cmd.Parameters.AddWithValue("@workEmail", u.GetProperty("workEmail").ToString());
                            cmd.Parameters.AddWithValue("@userPrincipalName", u.GetProperty("userPrincipalName").ToString());

                            cmd.Parameters.AddWithValue("@address", System.Text.Json.JsonSerializer.Serialize(u.GetProperty("address")));
                            cmd.Parameters.AddWithValue("@employment", System.Text.Json.JsonSerializer.Serialize(u.GetProperty("employment")));
                            cmd.Parameters.AddWithValue("@externalSystemIds", System.Text.Json.JsonSerializer.Serialize(u.GetProperty("externalSystemIds")));
                            cmd.Parameters.AddWithValue("@lastUpdated", System.Text.Json.JsonSerializer.Serialize(u.GetProperty("lastUpdated")));

                            cmd.Parameters.AddWithValue("@createdAtUtc", u.GetProperty("createdAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@createdBy", u.GetProperty("createdBy").ToString());
                            cmd.Parameters.AddWithValue("@updatedAtUtc", u.GetProperty("updatedAtUtc").ToString());
                            cmd.Parameters.AddWithValue("@updatedBy", u.GetProperty("updatedBy").ToString());
                            cmd.Parameters.AddWithValue("@eTag", u.GetProperty("eTag").ToString());

                            cmd.ExecuteNonQuery();
                        }

                        count += 1;
                    }

                    LogHelper.WriteLine($"✅ DP users synced: {count}");
                }
                catch
                {
                    using (var rollbackCmd = sqliteConnection.CreateCommand())
                    {
                        rollbackCmd.CommandText = "ROLLBACK;";
                        rollbackCmd.ExecuteNonQuery();
                    }
                    throw;
                }
            }

            return default;

        }
        public class DpCustomer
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
        public static List<DpCustomer> GetDPCustomersWithPaymentStatusN(SqlConnection connection)
        {

            var result = new List<DpCustomer>();

            string sql = @"SELECT *
 FROM tbl_dP_customers
 WHERE paymentStatus = 'N' 

order by Name;";
            //AND customerId in ('2004153','2006090','2005131')

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        result.Add(new DpCustomer()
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
        private static void WriteSummary(int processed, DateTime startTime, int queueTotal = -1)
        {

            var elapsed = DateTime.Now - startTime;

            int hours = (int)Math.Round(Math.Floor(elapsed.TotalHours));
            int minutes = elapsed.Minutes;
            int seconds = elapsed.Seconds;


            LogHelper.WriteLine("");
            LogHelper.WriteLine("✅ Customers/Accounts completed");
            LogHelper.WriteLine($"   Accounts processed : {processed}{(queueTotal >= 0 ? $" av {queueTotal} i kø" : "")}");
            double avgMs = processed > 0 ? elapsed.TotalMilliseconds / processed : 0d;
            LogHelper.WriteLine($"   Snitt per kunde    : {avgMs:0}ms");
            LogHelper.WriteLine($"   Nye i SF (Created) : {RunStats.Created}");
            LogHelper.WriteLine($"   Opprettelse FEILET : {RunStats.CreateFailed}");
            LogHelper.WriteLine($"   Koblet lokalt      : {RunStats.LinkedLocal}   (samme kunde, koblet til eksisterende SF-konto)");
            LogHelper.WriteLine($"   Duplikat reskontro : {RunStats.DuplicateInSf}   (ulik orgnr, se FailedCreate.csv)");
            LogHelper.WriteLine($"   Fantes i SF        : {RunStats.Existing}");
            LogHelper.WriteLine($"   --- Eier-fallback (hvilket steg ga eier) ---");
            LogHelper.WriteLine($"   Eier via KAM       : {RunStats.OwnerViaKam}");
            LogHelper.WriteLine($"   Eier via avtale    : {RunStats.OwnerViaAvtale}");
            LogHelper.WriteLine($"   Eier via prosjekt  : {RunStats.OwnerViaProsjekt}");
            LogHelper.WriteLine($"   Eier via workorder : {RunStats.OwnerViaWorkorder}");
            LogHelper.WriteLine($"   Eier dummy (ingen) : {RunStats.OwnerViaDummy}");
            LogHelper.WriteLine($"   SF-eier oppdatert  : {RunStats.SfOwnerUpdated}   (PASS 1: SF<-Fokus)");
            LogHelper.WriteLine($"   dP-eier oppdatert  : {RunStats.DpOwnerUpdated}   (PASS 2: dP<-SF)");
            LogHelper.WriteLine($"   Local attr speilet : {RunStats.LocalAttrUpdated}   (ExternalID/Industry)");
            LogHelper.WriteLine($"   Uendret (NOOP)     : {RunStats.Noop}");
            LogHelper.WriteLine($"   DK utelatt (solgt) : {RunStats.DkExcluded}");
            LogHelper.WriteLine($"   Sluttet KAM (_EXP) : {RunStats.ExpiredKam}   (se ExpiredKam.csv)");
            LogHelper.WriteLine($"   V2-synk FEILET     : {RunStats.SyncFailed}   (se FailedSync.csv)");
            LogHelper.WriteLine($"   Oracle lokal treff : {RunStats.OraLocalHit}  (bom {RunStats.OraLocalMiss}, ingen live-tur)");
            LogHelper.WriteLine($"   Total elapsed time : {hours:00}:{minutes:00}:{seconds:00}");
            WriteTimings();

        }

        private static void PersistSfAccounts(IEnumerable<SfAccount> accounts, SqlConnection conn)
        {
            foreach (var acc in accounts)
                Save_SFAccount2(acc, conn);
        }

        private static SfAccount CreateOrUpdateSfAccount(DpCustomer dpcust, (string Kam, string CostCenter) kamInfo, string ownerId, string ocpkey, SqlConnection conn, string sfToken, string p_url, string env)
        {

            var existing = GetSFAccountByCustomerIDv3(dpcust.Id, conn);

            if (existing is not null)
            {
                existing.costcenterno = kamInfo.CostCenter;
                return existing;
            }

            return PostCustomer(sf_token: sfToken, @record: dpcust, ownerid: ownerId, fk_rowid: dpcust.NnNumber, ocpkey, p_url, env);

        }


        private static string ResolveSalesforceOwner((string Kam, string CostCenter) kamInfo, DpCustomer dpcust, SqlConnection conn, string sfToken, string p_url)
        {

            if (string.IsNullOrWhiteSpace(kamInfo.Kam))
            {
                return null;
            }

            string upnLike = kamInfo.Kam + "@%";
            var user = GetUsers.GetDpUser(kamInfo.Kam, conn);

            if (user is null)
                return null;

            return GetSFOwnerID(upn: user.UserPrincipalName, token: sfToken, conn: conn, upnwithlike: upnLike, dprecord: user, p_url);

        }

        private static (string Kam, string CostCenter) ResolveKamAndCost(DpCustomer dpcust, IEnumerable<object> oracleRows, SqlConnection conn)
        {

            if (oracleRows.Any())
            {
                var r = oracleRows.First();
                return ((string Kam, string CostCenter))(((dynamic)r).KAM, ((dynamic)r).KAM_SENT_KOSTNO);
            }

            var workorders = GetDPWorkordersWithJsonFieldsByCustomerId(conn, dpcust.CustomerId);

            if (workorders.Any())
            {
                var last = workorders.Last();
                return (last.ProjectManagerId, last.CostCenter);
            }

            return (null, null);

        }

        public static List<SfAccount> ProcessSingleCustomer2(DpCustomer dpcust, SqlConnection conn, string sfToken, string dpToken, OracleConnection connection, string p_url, string ocpkey, string env)
        {

            var results = new List<SfAccount>();

            var oracleRows = oraAccounts.GetCustomersFromOracleById(connection: connection, orgNo: dpcust.CompanyRegistrationNumber, reskNo: dpcust.CustomerId);

            var kamInfo = ResolveKamAndCost(dpcust, oracleRows, conn);

            string ownerId = ResolveSalesforceOwner(kamInfo, dpcust, conn, sfToken, p_url);

            var sfAccount = CreateOrUpdateSfAccount(dpcust, kamInfo, ownerId, ocpkey, conn, sfToken, p_url, env);

            if (sfAccount is not null)
            {
                results.Add(sfAccount);
            }

            return results;

        }


        private static void SyncDpData(SqlConnection conn, string empToken, OAuthConfig empoAuth, string token, string p_url)
        {

            SyncDpOrgStructure(empoAuth.OcpSubscriptionKey, empoAuth.ClientId, empoAuth.ClientSecret, empoAuth.Scope, p_url, token, conn);
            SyncDpUsers("all", empoAuth.OcpSubscriptionKey, empToken, p_url, conn);

        }
        public static string RefreshSalesforceTokenIfNeeded(OAuthConfig custoAuth, ref string sfToken, ref DateTime tokenStartUtc)
        {

            if (DateTime.UtcNow - tokenStartUtc >= TimeSpan.FromSeconds(3490d))
            {
                // sfToken = GetSalesforceTokenProd()
                tokenStartUtc = DateTime.UtcNow;
                return SFToken.GetSalesforceToken(custoAuth);
            }
            return sfToken;
        }
        public static string RefreshSalesforceTokenIfNeeded2(ref string sfToken, ref DateTime tokenStartUtc)
        {

            if (DateTime.UtcNow - tokenStartUtc >= TimeSpan.FromSeconds(3590d))
            {
                sfToken = GetSalesforceTokenProd();
                tokenStartUtc = DateTime.UtcNow;
            }

            return sfToken;
        }

        public static void UpdateDPAccounts(SqlConnection conn, string token, bool sync, string p_url, string ocpkey, OAuthConfig custoAuth, string empToken, OAuthConfig empoAuth, OracleConnection connection, string env, string sourceUrl = "", string sourceOcpKey = "", OAuthConfig sourceCustKeys = null)
        {

            if (sync)
            {
                //SyncDpData(conn, empToken, empoAuth, token, p_url);
            }

            string sfToken = SFToken.GetSalesforceToken(custoAuth);
            var startTime2 = DateTime.UtcNow;
            // Vegg-klokke for korrekt kjøretid (startTime2 er UTC og brukes kun til token-refresh).
            var runStart = DateTime.Now;
            // Nullstill tellere + timere for denne kjøringen.
            RunStats = new SyncStats();
            ResetTimings();

            var customers = GetDPCustomersWithPaymentStatusN(conn);

            // --- DEBUG: spor ett eller flere reskontro (komma-separert i Kunde:DebugReskontro) ---
            var dbgList = AppConfig.CustomerDebugReskontros;
            if (dbgList.Count > 0)
            {
                foreach (var dbgResk in dbgList)
                {
                    bool inQueue = customers.Any(c => (c.CustomerId ?? "") == (dbgResk ?? ""));
                    LogHelper.WriteLine($"DEBUG[{dbgResk}]: i kø (paymentStatus=N)? {inQueue}");
                    if (!inQueue)
                    {
                        // Vis faktisk paymentStatus i dP så vi ser HVORFOR den ble filtrert bort.
                        using (var c = conn.CreateCommand())
                        {
                            c.CommandText = "SELECT TOP (3) id, name, paymentStatus, customerGroupId, companyId FROM tbl_dp_customers WHERE customerId = @r;";
                            c.Parameters.AddWithValue("@r", dbgResk);
                            using (var rd = c.ExecuteReader())
                            {
                                bool any = false;
                                while (rd.Read())
                                {
                                    any = true;
                                    LogHelper.WriteLine($"DEBUG[{dbgResk}]: dP-rad id={rd["id"]} navn='{rd["name"]}' paymentStatus='{rd["paymentStatus"]}' grp='{rd["customerGroupId"]}' company='{rd["companyId"]}' -> UTENFOR kø (kun paymentStatus=N behandles)");
                                }
                                if (!any)
                                    LogHelper.WriteLine($"DEBUG[{dbgResk}]: finnes IKKE i tbl_dp_customers");
                            }
                        }
                    }
                }
                // Kjør KUN disse reskontroene når debug er på (rask isolert feilsøking).
                customers = customers.Where(c => dbgList.Contains(c.CustomerId, StringComparer.OrdinalIgnoreCase)).ToList();
                LogHelper.WriteLine($"DEBUG: kjører isolert – {customers.Count} kunde(r) i kø ({dbgList.Count} reskontro angitt)");
            }

            // Indekser for raskt per-kunde oppslag. IKKE-FATAL: hvis en indeksert kolonne er
            // NVARCHAR(MAX) (ikke reseedet med ny MigrateToSql), kan den ikke indekseres – da
            // hopper vi bare over indeksen (tregere, men jobben kjører). Reseed gir 450 -> indeks OK.
            string[] idxStmts = new[] { "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_accounts_customerid' AND object_id=OBJECT_ID('tbl_sf_accounts')) CREATE INDEX idx_sf_accounts_customerid ON tbl_sf_accounts(CustomerID__c);", "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_accounts_dpid' AND object_id=OBJECT_ID('tbl_sf_accounts')) CREATE INDEX idx_sf_accounts_dpid ON tbl_sf_accounts(dpid);", "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_dp_projects_custinfo' AND object_id=OBJECT_ID('tbl_dp_projects')) CREATE INDEX idx_dp_projects_custinfo ON tbl_dp_projects(customerInfoId, companyId);", "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_dp_customers_org_resk' AND object_id=OBJECT_ID('tbl_dp_customers')) CREATE INDEX idx_dp_customers_org_resk ON tbl_dp_customers(companyRegistrationNumber, customerId);", "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_dp_customers_id' AND object_id=OBJECT_ID('tbl_dp_customers')) CREATE INDEX idx_dp_customers_id ON tbl_dp_customers(id);", "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_dp_users_nr' AND object_id=OBJECT_ID('tbl_dp_users')) CREATE INDEX idx_dp_users_nr ON tbl_dp_users(nr);" };
            foreach (var stmt in idxStmts)
            {
                try
                {
                    using (var idxCmd = conn.CreateCommand())
                    {
                        idxCmd.CommandText = stmt;
                        idxCmd.ExecuteNonQuery();
                    }
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine("Indeks hoppet over (kolonne ikke indekserbar?): " + ex.Message);
                }
            }

            var tPre = new StepTimer();
            // Pre-stage alle Fokus-kunder én gang → tbl_ora_customers (lokal-først per kunde). Ikke-fatal.
            try
            {
                //PrestageOracleCustomers(conn, connection);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("PrestageOracleCustomers feilet (faller tilbake til live): " + ex.Message);
            }
            // Pre-stage alle aktive avtaler (alle avdelinger) → tbl_ora_avtaler for eier-fallback (avtaleansvarlig). Ikke-fatal.
            try
            {
                //PrestageOracleAvtaler(conn, connection);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("PrestageOracleAvtaler feilet: " + ex.Message);
            }
            tPre.Lap("Prestage-Oracle");

            // Pre-stage alle SF-konti én gang → tbl_sf_customers (lokal-først i ...One). Ikke-fatal.
            try
            {
                //PrestageSfCustomers(conn, p_url, ocpkey, GetSalesforceTokenProd());
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("PrestageSfCustomers feilet (faller tilbake til live): " + ex.Message);
            }

            // Pre-stage alle SF-brukere én gang → tbl_sf_user (SF sin faktiske case). Fallback = per-KAM-oppslag.
            try
            {
                //PrestageSfUsers(conn, p_url, ocpkey, GetSalesforceTokenProd());
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("PrestageSfUsers feilet (faller tilbake til per-bruker-oppslag): " + ex.Message);
            }

            // Synk lokal tbl_sf_accounts.owner fra ferske tbl_sf_customers (unngå stale eier).
            try
            {
                //ReconcileSfAccountsFromCustomers(conn);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("ReconcileSfAccountsFromCustomers feilet: " + ex.Message);
            }
            tPre.Lap("Prestage-SF");

            // Fersk _EXP-tabell for denne kjøringen (V2 fyller den per kunde, CSV skrives til slutt).
            try
            {
                //EnsureExpiredKamTable(conn, true);
                //EnsureCreatedCustomersTable(conn, true);
                //EnsureFailedCreateTable(conn, true);
                //EnsureFailedSyncTable(conn, true);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("EnsureExpiredKamTable/CreatedCustomers feilet: " + ex.Message);
            }

            var processedAccounts = new List<SfAccount>();
            //string customerId = "2006090";
            //string Orgnr = "968044923";

            int index = 0;
            int maxRows = AppConfig.CustomerMaxRows;   // 0 = alle (fra appsettings.json:Kunde.MaxRows)
            if (maxRows > 0)
                LogHelper.WriteLine($"TEST-modus: stopper etter {maxRows} kunder (Kunde.MaxRows)");
            // For Each cust In customers.Where(Function(c) (String.IsNullOrEmpty(customerId) OrElse c.CustomerId = customerId) AndAlso (String.IsNullOrEmpty(Orgnr) OrElse c.CompanyRegistrationNumber = Orgnr)).OrderBy(Function(c) c.Name)

            foreach (var cust in customers.OrderBy(c => c.Name))
            {

                if (maxRows > 0 && index >= maxRows)
                    break;

                // Console.Write(
                // "Cust: [" & index.ToString().PadLeft(5) & "] " &
                // cust.Name.PadRight(75) & " | " &
                // cust.CompanyRegistrationNumber.PadRight(15) & " | " &
                // cust.CustomerId.PadRight(15) & " | State: "
                // )
                LogHelper.Write("Cust: [" + index.ToString().PadLeft(5) + "] " + cust.Name.PadRight(75) + " | " + cust.CompanyRegistrationNumber.PadRight(15) + " | " + cust.CustomerId.PadRight(15) + " | State:");
                if (index == 60)
                {
                    Debug.Print("Sjekk");
                }
                index += 1;
                sfToken = RefreshSalesforceTokenIfNeeded(custoAuth, ref sfToken, ref startTime2);
                try
                {
                    LastCustomerCategory = "Ukjent";
                    var swCust = Stopwatch.StartNew();
                    var result = ProcessAccount.ProcessSingleCustomer(cust, conn, connection, sfToken, ocpkey, p_url, env, custoAuth, sourceUrl, sourceOcpKey, "");
                    swCust.Stop();
                    AddTiming("ProcessSingleCustomer-TOT", swCust.ElapsedMilliseconds);
                    AddTiming($"KAT: {LastCustomerCategory}", swCust.ElapsedMilliseconds);
                    if (result is not null)
                    {
                        processedAccounts.Add(result);
                    }
                    else
                    {
                        Debug.Print("Already saved");
                    }
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine(ex.Message);
                }



            }

            var tPersist = new StepTimer();
            PersistSfAccounts(processedAccounts, conn);
            tPersist.Lap("PersistSfAccounts");

            // CSV over kunder med sluttet KAM (_EXP) i Fokus – for opprydding. Ikke-fatal.
            try
            {
                WriteExpiredKamCsv(conn);
                WriteCreatedCustomersCsv(conn);
                WriteFailedCreateCsv(conn);
                WriteFailedSyncCsv(conn);
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine("WriteExpiredKamCsv/CreatedCustomers/FailedCreate/FailedSync feilet: " + ex.Message);
            }

            WriteSummary(index, runStart, customers.Count);

        }


        public static object UpdateDPAccount(SqlConnection conn, OAuthConfig empoAuth, OAuthConfig custoAuth, string empToken, string token, string sync, string p_url, OracleConnection connection)
        {

            // === Hent Employee-token ===

            // === Sync hvis ønsket ===
            if (sync == "Y")
            {
                SyncDpOrgStructure(empoAuth.OcpSubscriptionKey, empoAuth.ClientId, empoAuth.ClientSecret, empoAuth.Scope, p_url, token, conn);
                SyncDpUsers("all", empoAuth.OcpSubscriptionKey, empToken, p_url, conn);
            }

            var report = new List<AccountReportRow>();
            var accountsToSave = new List<SfAccount>();

            string sfToken = SFToken.GetSalesforceToken(custoAuth);
            var tokenStart = DateTime.UtcNow;
            var startTime = DateTime.Now;

            var dpCustomers = GetDPCustomersWithPaymentStatusN(conn).OrderBy(c => c.Name).ToList();

            int total = dpCustomers.Count;
            int index = 0;

            foreach (var dpCust in dpCustomers)
            {
                index += 1;

                // === Progress ===
                // ShowProgress(index, total, startTime)

                // === Refresh SF token etter ~1 time ===
                if (DateTime.UtcNow - tokenStart >= TimeSpan.FromSeconds(3590d))
                {
                    sfToken = SFToken.GetSalesforceToken(custoAuth);
                    tokenStart = DateTime.UtcNow;
                }

                // === Oracle lookup ===
                var oracleRows = oraAccounts.GetCustomersFromOracleById(connection: connection, orgNo: dpCust.CompanyRegistrationNumber, reskNo: dpCust.CustomerId);

                string kam = null;
                string cost = null;

                if (oracleRows.Count > 1)
                {
                    var match = oracleRows.FirstOrDefault(x => (x.NN_NR ?? "") == (dpCust.NnNumber ?? ""));

                    if (match is not null)
                    {
                        kam = match.KAM;
                        cost = match.KAM_SENT_KOSTNO;
                    }
                }
                else if (oracleRows.Count == 1)
                {
                    kam = oracleRows[0].KAM;
                    cost = oracleRows[0].KAM_SENT_KOSTNO;
                }

                var woCust = GetDPWorkordersWithJsonFieldsByCustomerId(conn, dpCust.CustomerId);

                if (oracleRows.Count == 0)
                {
                    if (woCust is not null && woCust.Count > 0)
                    {
                        var last = woCust.Last();
                        kam = last.ProjectManagerId;
                        cost = last.CostCenter;
                    }
                }

                // === Bygg rapportlinje ===
                // Dim reportRow As New AccountReportRow(dpCust, oracleRows)

                // === Finn SF owner ===
                string ownerId = null;

                string upnnr = Regex.Replace(kam, "[^0-9]", "");
                var dpRecord = GetUsers.GetDpUser(upnnr, conn);

                // If dpRecord.Count = 0 Then
                var depLeder = GetOrgData.GetDpOrg(cost, conn);

                // If depLeder IsNot Nothing AndAlso depLeder.ManagerId IsNot Nothing Then
                // dpRecord = GetDpUser(depLeder.ManagerId, conn)
                // End If

                // If dpRecord.Count = 0 AndAlso depLeder.ParentId IsNot Nothing Then
                // Dim depLeder2 = GetDpOrg(conn, depLeder.ParentId)
                // If depLeder2 IsNot Nothing AndAlso depLeder2.ManagerId IsNot Nothing Then
                // dpRecord = GetDpUser(depLeder2.ManagerId, conn)
                // End If
                // End If

                // If dpRecord.Count = 0 Then
                var wrk = GetDPWorkordersWithJsonFieldsByCustomerId(conn, dpCust.CustomerId);
                if (wrk.Count > 0)
                {
                    dpRecord = GetUsers.GetDpUser(wrk.Last().ProjectManagerId, conn);
                }
                // End If
                // End If

                // Dim upn As String = If(dpRecord.Count > 0, dpRecord(0).UserPrincipalName, Nothing)

                // If Not String.IsNullOrWhiteSpace(upn) AndAlso upn.Contains("@") Then
                // ownerId = GetSFOwnerId(upn, sfToken, conn, kam, dpRecord)
                // Else
                // ownerId = Nothing
                // End If
                // 
                // === Opprett / oppdater SF Account ===
                var createInSalesforce = GetSFAccountByCustomerIDv3(dpCust.Id, conn);

                // Dim account As SfAccount

                // '   If createInSalesforce.Count = 0 OrElse createInSalesforce.Id.Length = 1 Then

                // '   account = PostCustomer(
                // 'sfToken,
                // 'dpCust,
                // 'ownerId,
                // 'r.NN_NR
                // ')

                // If account.Id = "n/a" Then
                // account.Name = dpCust.Name
                // '                account.CompanyRegistrationNumber = dpCust.CompanyRegistrationNumber
                // '           account.CustomerId = dpCust.CustomerId
                // '         account.ErrorMsg = account.errormsg
                // '          End If
                // Else
                // account = New SfAccount With {
                // .Id = createInSalesforce.Id,
                // .Name = dpCust.Name,
                // '.CustomerId = dpCust.CustomerId,
                // '.CompanyRegistrationNumber = dpCust.CompanyRegistrationNumber,
                // '.ErrorMsg = createInSalesforce.ErrorMsg
                // }
                // End If

                // arrAccounts.Add(account)
            }

            // === Lagre SF accounts lokalt ===
            foreach (var acc in accountsToSave)
                Save_SFAccount2(acc, conn);
            return default;

            // === Ferdig ===
            // WriteCompletion(startTime, total)
            // ExportReport(report)

        }
        // Public Function ConvertFromJsonSafe(value As Object) As Object

        // If value Is Nothing Then Return Nothing

        // ' Hvis det allerede er et objekt, returner som det er
        // If Not TypeOf value Is String Then Return value

        // Dim s As String = value.ToString().Trim()

        // If String.IsNullOrWhiteSpace(s) OrElse s = "null" Then
        // Return Nothing
        // End If

        // Try
        // Return JsonConvert.DeserializeObject(s)
        // Catch
        // ' Hvis det ikke er gyldig JSON, returner original verdi
        // Return value
        // End Try

        // End Function
        public static void Save_SFAccount2(object account, SqlConnection conn)
        {

            string query = @"MERGE tbl_sf_accounts AS tgt
 USING (SELECT @Id AS Id, @Name AS Name, @CustomerID__c AS CustomerID__c, @CompanyRegistrationNumber__c AS CompanyRegistrationNumber__c, @errormsg AS errormsg,
  @dp_row_id AS dp_row_id, @fk_row_id AS fk_row_id, @ExternalID__c AS ExternalID__c, @costcenterno AS costcenterno, @dpid AS dpid, @Industry AS Industry, @ownerid AS owner) AS src
  (Id, Name, CustomerID__c, CompanyRegistrationNumber__c, errormsg,
   dp_row_id, fk_row_id, ExternalID__c, costcenterno, dpid, Industry, owner)
 ON tgt.dpid = src.dpid
 WHEN MATCHED THEN UPDATE SET
     Name = src.Name,
     CustomerID__c = src.CustomerID__c,
     errormsg = src.errormsg,
     dp_row_id = src.dp_row_id,
     id = src.id,
     CompanyRegistrationNumber__c = src.CompanyRegistrationNumber__c,
     ExternalID__c = src.ExternalID__c,
     dpid = src.dpid,
     Industry = src.Industry,
     Owner = src.owner,
     costcenterno = src.costcenterno
 WHEN NOT MATCHED THEN INSERT
 (Id, Name, CustomerID__c, CompanyRegistrationNumber__c, errormsg,
  dp_row_id, fk_row_id, ExternalID__c, costcenterno, dpid, Industry, owner)
 VALUES
 (src.Id, src.Name, src.CustomerID__c, src.CompanyRegistrationNumber__c, src.errormsg,
  src.dp_row_id, src.fk_row_id, src.ExternalID__c, src.costcenterno, src.dpid, src.Industry, src.owner);";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;

            cmd.Parameters.AddWithValue("@Id", ((dynamic)account).Id is null ? DBNull.Value : ((dynamic)account).Id);
            cmd.Parameters.AddWithValue("@Name", ((dynamic)account).Name is null ? DBNull.Value : ((dynamic)account).Name);
            cmd.Parameters.AddWithValue("@CustomerID__c", ((dynamic)account).CustomerID__c is null ? DBNull.Value : ((dynamic)account).CustomerID__c);
            cmd.Parameters.AddWithValue("@CompanyRegistrationNumber__c", ((dynamic)account).CompanyRegistrationNumber__c is null ? DBNull.Value : ((dynamic)account).CompanyRegistrationNumber__c);
            cmd.Parameters.AddWithValue("@errormsg", ((dynamic)account).errormsg is null ? DBNull.Value : ((dynamic)account).errormsg);
            cmd.Parameters.AddWithValue("@dp_row_id", ((dynamic)account).dp_row_id is null ? DBNull.Value : ((dynamic)account).dp_row_id);
            cmd.Parameters.AddWithValue("@fk_row_id", ((dynamic)account).fk_row_id is null ? DBNull.Value : ((dynamic)account).fk_row_id);
            cmd.Parameters.AddWithValue("@ExternalID__c", ((dynamic)account).ExternalID__c is null ? DBNull.Value : ((dynamic)account).ExternalID__c);
            cmd.Parameters.AddWithValue("@dpid", ((dynamic)account).dpid is null ? DBNull.Value : ((dynamic)account).dpid);
            cmd.Parameters.AddWithValue("@costcenterno", ((dynamic)account).costcenterno is null ? DBNull.Value : ((dynamic)account).costcenterno);
            cmd.Parameters.AddWithValue("@Industry", ((dynamic)account).Industry is null ? DBNull.Value : ((dynamic)account).Industry);
            cmd.Parameters.AddWithValue("@Ownerid", ((dynamic)account).Ownerid is null ? DBNull.Value : ((dynamic)account).Ownerid);

            try
            {
                // If Id is null, set errormsg to indicate not created in SF
                if (((dynamic)account).Id is null)
                {
                    if (string.IsNullOrWhiteSpace(Conversions.ToString(((dynamic)account).errormsg)))
                    {
                        ((dynamic)account).errormsg = "Private or Employee";
                    }
                }

                if (!string.IsNullOrWhiteSpace(Conversions.ToString(((dynamic)account).dpid)))
                {
                    // Update @errormsg parameter if it was set above
                    cmd.Parameters["@errormsg"].Value = string.IsNullOrWhiteSpace(Conversions.ToString(((dynamic)account).errormsg)) ? DBNull.Value : ((dynamic)account).errormsg;
                    cmd.ExecuteNonQuery();
                }
                else
                {
                    LogHelper.WriteLine(Conversions.ToString(Operators.ConcatenateObject(Operators.ConcatenateObject("Account: ", ((dynamic)account).Name), " can not be saved. Blank dpid")));
                }
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }

        }


        public static string ConvertToInvalidEmail(string Email, string name, string FallbackDomain = "uat-sf.invalid")
        {
            //Specialare
            if (Email == "thor.dremailto:thor.drechsler%40bilinord.nochsler@bilinord.no")
                Email = "thor.drechsler@bilinord.no";


            // Null/empty handling
            string e = (Email ?? "").Trim();

            if (string.IsNullOrWhiteSpace(e))
            {
                return $"{name}@{FallbackDomain}";
            }

            MailAddress addr = null;
            try
            {
                addr = new MailAddress(e);
            }
            catch
            {
            }

            if (addr is not null)
            {
                string local = addr.User;
                string domain = addr.Host.ToLowerInvariant();

                bool domainIsValid = Regex.IsMatch(domain, @"^(?=.{1,253}$)(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])$");

                if (domainIsValid)
                {
                    int lastDot = domain.LastIndexOf('.');
                    if (lastDot >= 0)
                    {
                        string withoutTld = domain.Substring(0, lastDot);
                        return $"{local}@{withoutTld}.invalid";
                    }
                }

                return $"{local}@{FallbackDomain}";
            }
            else
            {
                string local = Regex.Replace(e, "@", "");
                local = Regex.Replace(local, @"[^A-Za-z0-9.!#$%&'*+\-/=?^_`{|}~]", "");
                if (string.IsNullOrEmpty(local))
                    local = "user";
                return $"{local}@{FallbackDomain}";
            }

        }

        public static object ConvertFromJsonSafe3(object value)
        {

            if (value is null)
                return null;

            // Hvis det allerede er et objekt, returner som det er
            if (!(value is string))
                return value;

            string s = value.ToString().Trim();

            if (string.IsNullOrWhiteSpace(s) || s == "null")
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject(s);
            }
            catch
            {
                // Hvis det ikke er gyldig JSON, returner original verdi
                return value;
            }

        }
        public static object Get_BooleanText(string inputValue)
        {

            switch (Strings.UCase(inputValue) ?? "")
            {
                case "J":
                    {
                        return true;
                    }
                case "N":
                    {
                        return false;
                    }

                default:
                    {
                        return false;
                    }
            }

        }

        public static string Get_BusinessCategory(string pnum)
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
        public static string Get_StatusCategory(string statusCode)
        {

            switch (statusCode ?? "")
            {
                case "N":
                    {
                        return "Active";
                    }
                case "P":
                    {
                        return "Parked";
                    }
                case "Closed":
                    {
                        return "Closed";
                    }
                case "C":
                    {
                        return "Cancelled";
                    }

                default:
                    {
                        return "Unknown";
                    }
            }

        }
        public static JObject ConvertFromJsonSafe(object value)
        {

            if (value is null)
            {
                return null;
            }

            // Hvis det allerede er JObject
            if (value is JObject)
            {
                return (JObject)value;
            }

            // Hvis det ikke er string → kan ikke parse
            if (!(value is string))
            {
                return null;
            }

            string s = Conversions.ToString(value).Trim();

            if (string.IsNullOrWhiteSpace(s) || s.ToLower() == "null")
            {
                return null;
            }

            try
            {
                return JObject.Parse(s);
            }
            catch
            {
                // Ikke gyldig JSON → returner Nothing (failsafe)
                return null;
            }

        }
        public static object GetJsonField(object @record, string fieldName)
        {
            if (@record is null)
                return null;

            // Allerede JObject
            if (@record is JObject)
            {
                JObject jo = (JObject)@record;
                return jo[fieldName];
            }

            // String som JSON
            if (@record is string)
            {
                string s = @record.ToString().Trim();
                if (s.StartsWith("{") || s.StartsWith("["))
                {
                    var jo = JObject.Parse(s);
                    return jo[fieldName];
                }
            }

            return null;
        }
        public static string FixPrivateAccount(string accountId, string recordTypeId, string fullName, string sfToken, string apiUrl, string ocpKey)
        {

            if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(fullName))
            {
                return "Invalid input";
            }

            // -----------------------------
            // 🔹 Split navn (enkelt)
            // -----------------------------
            // Dim parts = fullName.Trim().Split(" "c)

            // Dim firstName As String = Nothing
            // Dim lastName As String = Nothing

            // If parts.Length = 1 Then
            // firstName = parts(0)
            // ElseIf parts.Length >= 2 Then
            // firstName = parts(0)
            // lastName = String.Join(" ", parts.Skip(1))
            // End If

            string[] parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            string firstName = null;
            string lastName = null;

            if (parts.Length == 1)
            {
                lastName = parts[0];
            }
            else if (parts.Length >= 2)
            {
                lastName = parts[parts.Length - 1];
                firstName = string.Join(" ", parts.Take(parts.Length - 1));
            }


            try
            {
                using (var client = new HttpClient())
                {

                    string token2 = GetSalesforceTokenProd();
                    // client.DefaultRequestHeaders.Clear()
                    // client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey)
                    // client.DefaultRequestHeaders.Accept.Add(New MediaTypeWithQualityHeaderValue("application/json"))

                    // 👇 VIKTIG: Authorization SKAL settes slik
                    // client.DefaultRequestHeaders.Authorization = New AuthenticationHeaderValue("Bearer", token2)

                    // -----------------------------
                    // 🔹 Hent fra SF
                    // -----------------------------
                    string soql = $"SELECT Id, FirstName, LastName FROM Account WHERE Id = '{accountId}' AND RecordTypeId = '{recordTypeId}'";

                    string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                    var req = new HttpRequestMessage(HttpMethod.Get, url);

                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token2);
                    req.Headers.Add("Ocp-apim-subscription-key", ocpKey);

                    var resp = client.SendAsync(req).GetAwaiter().GetResult();


                    // Dim response = client.GetAsync(url).GetAwaiter().GetResult()
                    string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!resp.IsSuccessStatusCode)
                    {
                        return $"SF query error: {json}";
                    }

                    var token = JToken.Parse(json);
                    var records = token["records"];

                    if (records is null || !records.HasValues)
                    {
                        return "Account not found";
                    }

                    var sfAcc = records[0];

                    string sfFirst = sfAcc["FirstName"]?.ToString();
                    string sfLast = sfAcc["LastName"]?.ToString();

                    // -----------------------------
                    // 🔹 Sammenlign som én streng
                    // -----------------------------
                    string sfFull = $"{sfFirst} {sfLast}".Trim();
                    string inputFull = $"{firstName} {lastName}".Trim();

                    if (string.Equals(sfFull, inputFull, StringComparison.OrdinalIgnoreCase))
                    {
                        return "OK - No update needed";
                    }

                    // -----------------------------
                    // 🔹 Oppdater
                    // -----------------------------
                    string payload = JsonConvert.SerializeObject(new
                    {
                        FirstName = firstName,
                        LastName = lastName
                    });

                    // Dim patchUrl As String =
                    // $"{apiUrl}/salesforce/v1/sobjects/Account/{accountId}"

                    // Dim request As New HttpRequestMessage(New HttpMethod("PATCH"), patchUrl)
                    // request.Content = New StringContent(payload, Encoding.UTF8, "application/json")

                    // Dim patchResponse = client.SendAsync(request).GetAwaiter().GetResult()
                    // Dim patchText = patchResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                    string compositePayload = JsonConvert.SerializeObject(new
                    {
                        allOrNone = true,
                        compositeRequest = new object[] {
                        new
                            {
                            @method = "PATCH",
                            url = $"/services/data/v62.0/sobjects/Account/{accountId}",
                            referenceId = "refAccount",
                            body = new
                                {
                                FirstName = firstName,
                                LastName = lastName
                            }
                        }
                    }
                    });

                    // Dim response = client.PostAsync(
                    // $"{apiUrl}/salesforce/v1/composite",
                    // New StringContent(compositePayload, Encoding.UTF8, "application/json")
                    // ).GetAwaiter().GetResult()

                    using (var client2 = new HttpClient())
                    {

                        client2.DefaultRequestHeaders.Clear();
                        client2.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                        client2.DefaultRequestHeaders.Add("Authorization", token2);

                        var response = client2.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(compositePayload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                        string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();




                        // Dim responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult()

                        if (response.IsSuccessStatusCode)
                        {
                            return $"UPDATED ({sfFull} → {inputFull})";
                        }
                        else
                        {
                            return $"UPDATE FAILED: {responseText}";
                        }
                    }

                }
            }

            catch (Exception ex)
            {
                return $"EXCEPTION: {ex.Message}";
            }

        }
        public static JToken ConvertFromJsonSafe2(object value)
        {
            if (value is null)
                return null;

            // Hvis det allerede er JToken → returner direkte
            if (value is JToken)
            {
                return (JToken)value;
            }

            // Hvis det ikke er string → kan ikke parse
            string s = value as string;
            if (string.IsNullOrWhiteSpace(s))
                return null;

            s = s.Trim();
            if (s == "null")
                return null;

            try
            {
                return JToken.Parse(s);   // <-- VIKTIG
            }
            catch
            {
                return null;
            }
        }
        public static SfAccount PostCustomer(string sf_token, object @record, string ownerid, string fk_rowid, string ocpkey, string p_url, string env)
        {



            var headers = new Dictionary<string, string>();
            string token2 = GetSalesforceTokenProd();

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
                var rv = MigrateAccount.ConvertFromJsonSafe2(((dynamic)@record).RelatedValuesJson);
                var creditCheck = default(string);
                if (rv is not null && rv.Type == JTokenType.Array)
                {       
                    var o02 = ((JArray)rv).Children<JObject>().FirstOrDefault(x => x.Value<string>("relationId") == "O02");

                    creditCheck = o02?.Value<string>("relatedValue");
                }

                // ---- address / contact ----

                var addr = MigrateAccount.ConvertFromJsonSafe(((dynamic)@record).AddressJson);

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
                // Dim env As String = "Prod"
                if (!string.IsNullOrWhiteSpace(emailRaw))
                {
                    if (env == "PROD")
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
                switch (((dynamic)@record).CustomerGroupId)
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
                if (@record is not null && ((dynamic)@record).CreditRatingDate is not null)
                {
                    var raw = ((dynamic)@record).CreditRatingDate;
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

                string butype = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupId)); // "DomesticBusiness"

                object customObject;


                if (butype == "DomesticBusiness")
                {
                    customObject = new
                    {
                        attributes = new { @type = "Account" },
                        ((dynamic)@record).Name,
                        Type = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupId)),
                        RecordTypeId = recordtype,
                        BillingStreet = street,
                        BillingCity = place,
                        BillingPostalCode = pcode,
                        BillingCountryCode = countryCode,
                        Industry = (object)null, // OfficeAndCommercialBuildings
                        CurrencyIsoCode = ((dynamic)@record).Currency,
                        OwnerId = ownerid,
                        CompanyRegistrationNumber__c = ((dynamic)@record).CompanyRegistrationNumber,
                        CreditRatingDate__c = sfDate,
                        CreditRating__c = ((dynamic)@record).CreditRating,
                        Email__c = "#EPOST#",
                        CreditCheck__c = Get_BooleanText(creditCheck),
                        IntegrationMessage__c = "Migraded from Fokus and DP",
                        PaymentCondition__c = ((dynamic)@record).PaymentTermsId,
                        PaymentStatus__c = MigrateAccount.Get_StatusCategory(Conversions.ToString(((dynamic)@record).PaymentStatus)),
                        CustomerID__c = ((dynamic)@record).CustomerId,
                        glnNumber__c = ((dynamic)@record).GlnNumber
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
                        Type = MigrateAccount.Get_BusinessCategory(Conversions.ToString(((dynamic)@record).CustomerGroupId)),
                        RecordTypeId = recordtype,
                        BillingStreet = street,
                        BillingCity = place,
                        BillingPostalCode = pcode,
                        BillingCountryCode = countryCode,
                        Industry = (object)null, // OfficeAndCommercialBuildings
                        CurrencyIsoCode = ((dynamic)@record).Currency,
                        OwnerId = ownerid,
                        CompanyRegistrationNumber__c = ((dynamic)@record).CompanyRegistrationNumber,
                        CreditRating__c = ((dynamic)@record).CreditRating,
                        Email__c = "#EPOST#",
                        CreditCheck__c = Get_BooleanText(creditCheck),
                        IntegrationMessage__c = "Migraded from Fokus and DP",
                        PaymentCondition__c = ((dynamic)@record).PaymentTermsId,
                        PaymentStatus__c = MigrateAccount.Get_StatusCategory(Conversions.ToString(((dynamic)@record).PaymentStatus)),
                        CustomerID__c = ((dynamic)@record).CustomerId,
                        glnNumber__c = ((dynamic)@record).GlnNumber
                    };
                }

                string payload = JsonConvert.SerializeObject(customObject).Replace("#EPOST#", epost);
                if (Conversions.ToBoolean(Operators.OrObject(Operators.ConditionalCompareObjectEqual(((dynamic)@record).CustomerId, "2042282", false), Operators.ConditionalCompareObjectEqual(((dynamic)@record).CustomerId, "2017356", false))))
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
                    return new SfAccount()
                    {
                        Id = id,
                        Name = Conversions.ToString(((dynamic)@record).Name),
                        CustomerID__c = Conversions.ToString(((dynamic)@record).CustomerId),
                        CompanyRegistrationNumber__c = Conversions.ToString(((dynamic)@record).CompanyRegistrationNumber),
                        errormsg = Msg,
                        dp_row_id = Conversions.ToString(((dynamic)@record).NnNumber),
                        fk_row_id = fk_rowid,
                        ExternalID__c = null,
                        costcenterno = "",
                        dpid = Conversions.ToString(((dynamic)@record).Id)
                    };
                }

                catch (Exception ex)
                {
                    return new SfAccount()
                    {
                        Id = "n/a",
                        Name = Conversions.ToString(((dynamic)@record).Name),
                        CustomerID__c = Conversions.ToString(((dynamic)@record).CustomerId),
                        CompanyRegistrationNumber__c = Conversions.ToString(((dynamic)@record).CompanyRegistrationNumber),
                        errormsg = ex.Message,
                        dp_row_id = Conversions.ToString(((dynamic)@record).NnNumber),
                        fk_row_id = fk_rowid,
                        ExternalID__c = null,
                        costcenterno = "",
                        dpid = Conversions.ToString(((dynamic)@record).Id)
                    };
                }
            }
        }
        public class SfAccountResult
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string CustomerID__c { get; set; }
            public string CompanyRegistrationNumber__c { get; set; }
            public string ErrorMsg { get; set; }
            public string Dp_Row_Id { get; set; }
            public string Fk_Row_Id { get; set; }
            public string ExternalID__c { get; set; }
            public string CostCenterNo { get; set; }
            public string DpId { get; set; }
        }

        public static void Save_SFUser(string upn, string sf_userid, SqlConnection conn)
        {

            // upn er case-sensitiv PK, så ON CONFLICT(upn) fanger ikke case-endring (VS5333 vs vs5333).
            // Slett-så-sett-inn: matcher case-insensitivt på upn OG på sf_userid, så case-endring i SF
            // erstatter raden (ikke duplikat) og lagrer den nye casen.
            using (var del = conn.CreateCommand())
            {
                del.CommandText = "DELETE FROM tbl_sf_user WHERE lower(upn) = lower(@upn) OR sf_userid = @sf_userid;";
                del.Parameters.AddWithValue("@upn", upn ?? (object)DBNull.Value);
                del.Parameters.AddWithValue("@sf_userid", sf_userid ?? (object)DBNull.Value);
                del.ExecuteNonQuery();
            }

            var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO tbl_sf_user (upn, sf_userid) VALUES (@upn, @sf_userid);";
            cmd.Parameters.AddWithValue("@upn", upn);
            cmd.Parameters.AddWithValue("@sf_userid", sf_userid);

            cmd.ExecuteNonQuery();

            LogHelper.WriteLine("Record for UPN '" + upn + "' saved successfully.");

        }
        public static SfUser Get_SFUser(string upn, SqlConnection conn)
        {

            // KAM fra Fokus er en LOGIN (f.eks. 'SS2758'), mens tbl_sf_user.upn er den fulle UPN-en
            // (f.eks. 'ss2758@gk.no'). Match derfor både eksakt OG mot lokaldelen (login @ ...).
            string query = "SELECT TOP (1) * FROM tbl_sf_user WHERE lower(upn) = @upn OR lower(upn) LIKE @upnlike";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            cmd.Parameters.AddWithValue("@upn", upn.ToLower());
            cmd.Parameters.AddWithValue("@upnlike", upn.ToLower() + "@%");

            var reader = cmd.ExecuteReader();

            try
            {
                if (reader.Read())
                {
                    return new SfUser()
                    {
                        Sf_UserId = ReferenceEquals(reader["sf_userid"], DBNull.Value) ? null : reader["sf_userid"].ToString(),
                        Upn = ReferenceEquals(reader["upn"], DBNull.Value) ? null : reader["upn"].ToString()
                    };
                }
                else
                {
                    return null;
                }
            }
            finally
            {
                reader.Close();
            }

        }

        /// <summary>
    /// Slår opp SF-bruker på ansattnummer (fra dP-prosjekt: projectManagerEmployeeNr).
    /// UPN inneholder ansattnummeret (f.eks. 'ks5000@gk.no'); vi trekker ut BARE tallet i UPN
    /// og matcher eksakt mot ansattnummeret (unikt). Snevrer først med LIKE, bekrefter i minne.
    /// Returnerer Nothing hvis ingen entydig treff.
    /// </summary>
        public static SfUser Get_SFUserByEmployeeNr(string employeeNr, SqlConnection conn)
        {
            if (string.IsNullOrWhiteSpace(employeeNr))
                return null;
            string nr = new string(employeeNr.Where(char.IsDigit).ToArray());
            if (string.IsNullOrEmpty(nr))
                return null;

            using (var cmd = conn.CreateCommand())
            {
                // Kandidatsett: UPN som har tallet rett før '@' (f.eks. '%5000@%'). Endelig likhet i minne.
                cmd.CommandText = "SELECT upn, sf_userid FROM tbl_sf_user WHERE upn LIKE @like";
                cmd.Parameters.AddWithValue("@like", "%" + nr + "@%");
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string upn = ReferenceEquals(r["upn"], DBNull.Value) ? "" : r["upn"].ToString();
                        string upnDigits = new string(upn.Where(char.IsDigit).ToArray());
                        if ((upnDigits ?? "") == (nr ?? ""))
                        {
                            return new SfUser()
                            {
                                Sf_UserId = ReferenceEquals(r["sf_userid"], DBNull.Value) ? null : r["sf_userid"].ToString(),
                                Upn = upn
                            };
                        }
                    }
                }
            }
            return null;
        }

        public static SfUser Get_SFUserByOwnerid(string Sf_UserId, SqlConnection conn)
        {

            string query = "SELECT TOP (1) * " + "FROM tbl_sf_user " + "WHERE lower(sf_userid) = @Sf_UserId " + "ORDER BY CASE WHEN CHARINDEX('@', upn) > 0 THEN 0 ELSE 1 END ";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            cmd.Parameters.AddWithValue("@Sf_UserId", Sf_UserId.ToLower());

            var reader = cmd.ExecuteReader();

            try
            {
                if (reader.Read())
                {
                    return new SfUser()
                    {
                        Sf_UserId = ReferenceEquals(reader["sf_userid"], DBNull.Value) ? null : reader["sf_userid"].ToString(),
                        Upn = ReferenceEquals(reader["upn"], DBNull.Value) ? null : reader["upn"].ToString()
                    };
                }
                else
                {
                    return null;
                }
            }
            finally
            {
                reader.Close();
            }

        }
        // Cache for prod-token: unngår ett OAuth-kall per kunde (V2 + PostCustomer kaller denne per kunde).
        private static string _prodToken = null;
        private static DateTime _prodTokenExpiryUtc = DateTime.MinValue;

        public static string GetSalesforceTokenProd()
        {

            // Returner cachet token hvis det fortsatt er friskt (token varer ~1t, vi fornyer etter 50 min).
            if (_prodToken is not null && DateTime.UtcNow < _prodTokenExpiryUtc)
            {
                return _prodToken;
            }

            var cfg = AppConfig.SalesforceTokenProd;
            string tokenUrl = AppConfig.AzureTokenUrl;

            // Body (samme som PowerShell) – verdier fra appsettings.json
            string body = "grant_type=client_credentials" + "&client_secret=" + Uri.EscapeDataString(cfg.ClientSecret) + "&client_id=" + Uri.EscapeDataString(cfg.ClientId) + "&scope=" + Uri.EscapeDataString(cfg.Scope);

            using (var client = new HttpClient())
            {

                // Headers
                client.DefaultRequestHeaders.Clear();
                if (!string.IsNullOrWhiteSpace(cfg.Cookie))
                {
                    client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cfg.Cookie);
                }

                var content = new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded");

                // POST
                var response = client.PostAsync(tokenUrl, content).Result;
                response.EnsureSuccessStatusCode();

                string responseJson = response.Content.ReadAsStringAsync().Result;

                // Parse JSON
                var json = JObject.Parse(responseJson);

                string token = json["access_token"]?.ToString();

                // Cache tokenet i 50 minutter (token varer typisk 60 min).
                _prodToken = token;
                _prodTokenExpiryUtc = DateTime.UtcNow.AddMinutes(50d);

                return token;
            }

        }
        public static string GetSFOwnerID(string upn, string token, SqlConnection conn, string upnwithlike, object dprecord, string p_url)
        {

            var sfuser = Get_SFUser(upnwithlike, conn);
            var firstRow = sfuser;
            bool hasRow = firstRow is not null;

            string userid = hasRow ? firstRow.Sf_UserId : null;

            bool hasValue = hasRow && userid is not null && !string.IsNullOrWhiteSpace(userid);

            bool oppdateres = !(hasRow && hasValue);

            if (oppdateres && !string.IsNullOrEmpty(upn))
            {

                // Dim headers As New Dictionary(Of String, String)
                // headers.Add("Ocp-apim-subscription-key", "6a375ff4e6fa4a6483275c44bfbdf04b")
                // headers.Add("Content-Type", "application/json")
                // headers.Add("Authorization", token)

                // LogHelper.WriteLine("Getting user record: [" & upn & "] [" & dprecord.userPrincipalName & "]")

                // Dim url As String = p_url & "/salesforce/v1/query/?q=" &
                // "SELECT Id FROM User where FederationIdentifier like '" & upn & "' LIMIT 1"

                // Dim client As New HttpClient()
                // For Each h In headers
                // client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value)
                // Next

                // Dim responseJson As String = client.GetStringAsync(url).Result
                // Hent også FederationIdentifier (den faktiske UPN-en med riktig case fra SF),
                // så vi lagrer den i tbl_sf_user – ikke den store søkenøkkelen (upnwithlike).
                string query = "SELECT Id, FederationIdentifier FROM User where FederationIdentifier like '" + upn + "' LIMIT 1";

                string encodedQuery = Uri.EscapeDataString(query);

                string url = p_url + "/salesforce/v1/query/?q=" + encodedQuery;
                string token2 = GetSalesforceTokenProd();

                using (var client = new HttpClient())
                {

                    // === HEADERS ===
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", "6a375ff4e6fa4a6483275c44bfbdf04b");
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                    // 👇 VIKTIG: Authorization SKAL settes slik
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

                    LogHelper.WriteLine($"Getting user record:   [{upn}] [{((dynamic)dprecord).userPrincipalName}]");

                    var response = client.GetAsync(url).Result;

                    string responseJson = response.Content.ReadAsStringAsync().Result;

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new Exception($"SF query failed ({response.StatusCode}): {responseJson}");
                    }

                    var result = JsonConvert.DeserializeObject<JObject>(responseJson);


                    // Dim response = JsonConvert.DeserializeObject(Of Object)(responseJson)

                    var recordsToken = result["records"];

                    if (recordsToken is null || recordsToken.Type != JTokenType.Array)
                    {
                        // Ingen records
                        return null;
                    }

                    JArray records = (JArray)recordsToken;

                    if (records.Count == 0)
                    {
                        var bruker = Post_User(token, (GetUsers.DpUser)dprecord, p_url);
                        // SF-bruker-opprettelse kan feile (f.eks. ugyldig valuta/land) -> ingen Id.
                        // Ikke kræsj på NOT NULL; logg og returner Nothing (kaller faller til avtale-eier/dummy).
                        if (bruker is null || string.IsNullOrWhiteSpace(bruker.Id) || bruker.Id == "n/a")
                        {
                            // Bruker-opprettelse feilet (f.eks. dansk konto / DK solgt) -> dummy (GK Koordinator) blir eier.
                            LogHelper.WriteLine($" - WARN: kunne inte opprette SF-bruker for '{((dynamic)dprecord)?.UserPrincipalName ?? "?"}': {(bruker?.ErrMsg) ?? "ingen Id returnert"} -> dummy-eier");
                            return "005Sh000005LzSDIA0";
                        }
                        Save_SFUser(bruker.Upn, bruker.Id, conn);
                        return bruker.Id;
                    }
                    else
                    {
                        string foundId = records[0]["Id"]?.ToString();
                        if (string.IsNullOrWhiteSpace(foundId))
                            return "005Sh000005LzSDIA0";
                        // Lagre den FAKTISKE UPN-en fra SF (FederationIdentifier, riktig case) – ikke
                        // søkenøkkelen (upnwithlike) og IKKE lowercase. SF har begge case-typer, så vi
                        // må speile SF sin verdi eksakt. Fallback til upnwithlike hvis feltet mangler.
                        string sfUpn = records[0]["FederationIdentifier"]?.ToString();
                        if (string.IsNullOrWhiteSpace(sfUpn))
                            sfUpn = upnwithlike;
                        Save_SFUser(sfUpn, foundId, conn);
                        return foundId;
                    }
                }
            }
            else
            {
                return sfuser.Sf_UserId;
            }

        }

        public static string Get_ByggCountryCode(string country)
        {
            switch (country ?? "")
            {
                case "Norge":
                    {
                        return "NO";
                    }
                case "Sverige":
                    {
                        return "SE";
                    }
                case "Danmark":
                    {
                        return "DK";
                    }

                default:
                    {
                        return "NOK";
                    }
            }
        }
        public static string Get_CountryLanguageyCode(string country)
        {
            switch (country ?? "")
            {
                case "210":
                    {
                        return "no_NO";
                    }
                case "200":
                    {
                        return "no_NO";
                    }
                case "310":
                    {
                        return "sv_SE";
                    }
                case "3121":
                    {
                        return "sv_SE";
                    }
                case "312":
                    {
                        return "sv_SE";
                    }
                case "410":
                    {
                        return "da_DK";
                    }
                case "412":
                    {
                        return "da_DK";
                    }

                default:
                    {
                        return "en_US";
                    }
            }
        }
        public static string Get_CountryShortLangCode(string country)
        {
            switch (country ?? "")
            {
                case "210":
                    {
                        return "no";
                    }
                case "200":
                    {
                        return "no";
                    }
                case "310":
                    {
                        return "sv";
                    }
                case "3121":
                    {
                        return "sv";
                    }
                case "312":
                    {
                        return "sv";
                    }
                case "410":
                    {
                        return "da";
                    }
                case "412":
                    {
                        return "da";
                    }

                default:
                    {
                        return "en_US";
                    }
            }
        }

        public static string Get_CountryCurrencyCode(string country)
        {
            switch (country ?? "")
            {
                case "210":
                    {
                        return "NOK";
                    }
                case "200":
                    {
                        return "NOK";
                    }
                case "310":
                    {
                        return "SEK";
                    }
                case "3121":
                    {
                        return "SEK";
                    }
                case "312":
                    {
                        return "SEK";
                    }
                case "410":
                    {
                        return "DKK";
                    }
                case "412":
                    {
                        return "SEK";
                    }

                default:
                    {
                        return "NOK";
                    }
            }
        }
        public static long getEpoc(DateTime dt, string ptype)
        {

            var date1 = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var date2 = dt.ToUniversalTime();
            var span = date2 - date1;

            long epoc;

            switch (ptype ?? "")
            {
                case "sec":
                    {
                        epoc = (long)Math.Round(span.TotalSeconds);
                        break;
                    }

                case "milli":
                    {
                        epoc = (long)Math.Round(span.TotalMilliseconds);
                        break;
                    }

                case "micro":
                    {
                        epoc = span.Ticks / 10L;        // 1 tick = 100 ns
                        break;
                    }

                case "nano":
                    {
                        epoc = span.Ticks * 100L;       // 1 tick = 100 ns
                        break;
                    }

                default:
                    {
                        epoc = span.Ticks * 100L;
                        break;
                    }
            }

            return epoc;
        }
        public static string Get_CountryFromCode(string pnum)
        {
            switch (pnum ?? "")
            {
                case "NO":
                    {
                        return "Norway";
                    }
                case "SE":
                    {
                        return "Sweden";
                    }
                case "DK":
                    {
                        return "Denmark";
                    }

                default:
                    {
                        return "Unknown";
                    }
            }
        }
        public static string GetJsonStringValueSafe(string json, string propertyName)
        {

            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                var obj = JObject.Parse(json);
                var token = obj[propertyName];
                if (token is null || token.Type == JTokenType.Null)
                {
                    return null;
                }
                return token.ToString();
            }
            catch
            {
                return null;
            }

        }
        public static SfUserResult Post_User(string sfToken, GetUsers.DpUser @record, string p_url)   // tilsvarer $Record / $dprecord
        {

            var result = new SfUserResult();

            // -----------------------------
            // Headers
            // -----------------------------
            var headers = new Dictionary<string, string>() { { "Ocp-apim-subscription-key", "6a375ff4e6fa4a6483275c44bfbdf04b" }, { "Authorization", sfToken }, { "Content-Type", "application/json" } };

            // -----------------------------
            // Payload (1–1 mot PSCustomObject)
            // -----------------------------
            string countryCode = GetJsonStringValueSafe(@record.Address, "countryCode");
            var payloadObj = new Dictionary<string, object>() { { "attributes", new Dictionary<string, object>() { { "type", "User" } } }, { "Username", @record.UserPrincipalName }, { "LastName", @record.LastName }, { "FirstName", @record.FirstName }, { "FederationID__c", @record.UserPrincipalName }, { "UserRoleId", "00ESh000005hbO4MAI" }, { "CostCenterId__c", @record.DepartmentId }, { "Persona__c", "Coordinator" }, { "State", null }, { "Country", Get_CountryFromCode(countryCode) }, { "StateCode", null }, { "CountryCode", countryCode }, { "Latitude", null }, { "Longitude", null }, { "GeocodeAccuracy", null }, { "Email", @record.UserPrincipalName }, { "EmailPreferencesAutoBcc", true }, { "EmailPreferencesAutoBccStayInTouch", false }, { "EmailPreferencesStayInTouchReminder", true }, { "Phone", @record.MobileNr }, { "Fax", null }, { "MobilePhone", null }, { "Alias", @record.UserPrincipalName.Split('@')[0] }, { "CommunityNickname", "User" + getEpoc(DateTime.Now, "nano").ToString() }, { "IsActive", false }, { "TimeZoneSidKey", "Europe/Paris" }, { "LocaleSidKey", Get_CountryLanguageyCode(@record.CompanyId) }, { "ReceivesInfoEmails", false }, { "ReceivesAdminInfoEmails", true }, { "EmailEncodingKey", "UTF-8" }, { "DefaultCurrencyIsoCode", Get_CountryCurrencyCode(@record.CompanyId) }, { "CurrencyIsoCode", Get_CountryCurrencyCode(@record.CompanyId) }, { "EmployeeNumber", @record.Nr }, { "DelegatedApproverId", null }, { "ContactId", null }, { "CallCenterId", null }, { "Extension", null }, { "AboutMe", null }, { "DigestFrequency", "D" }, { "DefaultGroupNotificationFrequency", "N" }, { "UserPermissionsInteractionUser", true }, { "UserPermissionsSupportUser", true }, { "ProfileId", "00eJ90000011w9KIAQ" }, { "LanguageLocaleKey", Get_CountryShortLangCode(@record.CompanyId) } };

            string payload = JsonConvert.SerializeObject(payloadObj, Formatting.None);

            LogHelper.WriteLine(payload);

            // -----------------------------
            // HTTP POST
            // -----------------------------
            try
            {
                string url = p_url + "/salesforce/v1/sobjects/User";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                foreach (var h in headers)
                    req.Headers.Add(h.Key, h.Value);

                using (var sw = new System.IO.StreamWriter(req.GetRequestStream()))
                {
                    sw.Write(payload);
                }

                HttpWebResponse resp = (HttpWebResponse)req.GetResponse();
                string respText;

                using (var sr = new System.IO.StreamReader(resp.GetResponseStream()))
                {
                    respText = sr.ReadToEnd();
                }

                var json = JObject.Parse(respText);

                result.Id = json["id"]?.ToString();
                result.Name = @record.FirstName + " " + @record.LastName;
                result.ErrMsg = null;
                result.Upn = @record.UserPrincipalName.Split('@')[0];
            }

            catch (WebException ex)
            {

                string errText = "";

                if (ex.Response is not null)
                {
                    using (var sr = new System.IO.StreamReader(ex.Response.GetResponseStream()))
                    {
                        errText = sr.ReadToEnd();
                    }
                }

                if (errText.TrimStart().StartsWith("["))
                {
                    var arr = JArray.Parse(errText);
                    var item = arr[0];

                    string message = item["message"]?.ToString();
                    string errorCode = item["errorCode"]?.ToString();
                    string fields = item["fields"] is not null ? string.Join(", ", item["fields"].Select(f => f.ToString())) : "";

                    result.ErrMsg = $"{message} [{errorCode}] ({fields})";
                }
                else
                {
                    result.ErrMsg = errText;
                }

                result.Id = null;
                result.Name = @record.FirstName + " " + @record.LastName;
                result.Upn = @record.UserPrincipalName.Split('@')[0];

            }

            return result;

        }

        public class SfUserResult
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string ErrMsg { get; set; }
            public string Upn { get; set; }
        }
        public class SfUser
        {
            public string Sf_UserId { get; set; }
            public string Upn { get; set; }
        }
        public static SfAccount GetSFAccountByCustomerIDv3(string fk_row_id, SqlConnection conn)
        {

            string query = "Select * FROM tbl_sf_accounts WHERE dpid = @fk_row_id And id <> 'n/a'";

            var cmd = conn.CreateCommand();
            cmd.CommandText = query;
            cmd.Parameters.Add(new SqlParameter("@fk_row_id", fk_row_id));

            var reader = cmd.ExecuteReader();

            try
            {
                if (reader.Read())
                {
                    var result = new SfAccount()
                    {
                        Id = ReferenceEquals(reader["Id"], DBNull.Value) ? null : reader["Id"].ToString(),
                        Name = ReferenceEquals(reader["Name"], DBNull.Value) ? null : reader["Name"].ToString(),
                        CustomerID__c = ReferenceEquals(reader["CustomerID__c"], DBNull.Value) ? null : reader["CustomerID__c"].ToString(),
                        CompanyRegistrationNumber__c = ReferenceEquals(reader["CompanyRegistrationNumber__c"], DBNull.Value) ? null : reader["CompanyRegistrationNumber__c"].ToString(),
                        errormsg = ReferenceEquals(reader["errormsg"], DBNull.Value) ? null : reader["errormsg"].ToString(),
                        fk_row_id = ReferenceEquals(reader["fk_row_id"], DBNull.Value) ? null : reader["fk_row_id"].ToString(),
                        dp_row_id = ReferenceEquals(reader["dp_row_id"], DBNull.Value) ? null : reader["dp_row_id"].ToString(),
                        ExternalID__c = ReferenceEquals(reader["ExternalID__c"], DBNull.Value) ? null : reader["ExternalID__c"].ToString(),
                        dpid = ReferenceEquals(reader["dpid"], DBNull.Value) ? null : reader["dpid"].ToString(),
                        Industry = ReferenceEquals(reader["Industry"], DBNull.Value) ? null : reader["Industry"].ToString(),
                        Ownerid = ReferenceEquals(reader["owner"], DBNull.Value) ? null : reader["owner"].ToString()
                    };

                    return result;
                }
                else
                {
                    return null;
                }
            }
            finally
            {
                reader.Close();
            }

        }





        public static List<JsonElement> GetAllDPCustomers(string ocpKey, string token, string url, string companyId = "210")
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

                string baseUri = $"{url}/customerdataplatform/v1/Customers?maxPageSize=3000&companyId={companyId}";

                string requestUri = baseUri;

                do
                {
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

                    // Read continuationToken from headers
                    IEnumerable<string> argvalues = null;
                    if (response.Headers.TryGetValues("continuationToken", out argvalues))
                    {
                        string tokenHeader = response.Headers.GetValues("continuationToken").FirstOrDefault();
                        requestUri = $"{baseUri}&continuationToken={tokenHeader}";

                        LogHelper.WriteLine($"{result.Count} : {tokenHeader}");
                    }
                    else
                    {
                        break;
                    }
                }

                while (true);
            }

            return result;

        }

        public static List<DpWorkorder> GetDPWorkordersWithJsonFieldsByCustomerId(SqlConnection sqliteConnection, string customerId)
        {

            var result = new List<DpWorkorder>();

            using (var cmd = sqliteConnection.CreateCommand())
            {

                cmd.CommandText = @"SELECT
    id,
    workorderId,
    workorderName,
    status,
    salesforceStatus,
    companyId,
    projectId,
    customerId,
    projectManagerId,
    productType,
    projectType,
    costCenter,
    createdAtUtc,
    updatedAtUtc
FROM tbl_dP_Workorders
WHERE customerId = @customerId
ORDER BY updatedAtUtc DESC;";

                cmd.Parameters.AddWithValue("@customerId", customerId);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())

                        result.Add(new DpWorkorder()
                        {
                            Id = reader["id"].ToString(),
                            WorkorderId = reader["workorderId"].ToString(),
                            WorkorderName = reader["workorderName"].ToString(),
                            Status = reader["status"].ToString(),
                            SalesforceStatus = reader["salesforceStatus"].ToString(),
                            CompanyId = reader["companyId"].ToString(),
                            ProjectId = reader["projectId"].ToString(),
                            CustomerId = reader["customerId"].ToString(),
                            ProjectManagerId = reader["projectManagerId"].ToString(),
                            ProductType = reader["productType"].ToString(),
                            ProjectType = reader["projectType"].ToString(),
                            CostCenter = reader["costCenter"].ToString(),
                            CreatedAtUtc = reader["createdAtUtc"].ToString(),
                            UpdatedAtUtc = reader["updatedAtUtc"].ToString()

                        });
                }
            }

            return result;   // alltid liste – aldri Nothing

        }


        public class DpWorkorder
        {
            public string Id { get; set; }
            public string WorkorderId { get; set; }
            public string WorkorderName { get; set; }
            public string Status { get; set; }
            public string SalesforceStatus { get; set; }
            public string CompanyId { get; set; }
            public string ProjectId { get; set; }
            public string CustomerId { get; set; }
            public string ProjectManagerId { get; set; }
            public string ProductType { get; set; }
            public string ProjectType { get; set; }
            public string CostCenter { get; set; }
            public string CreatedAtUtc { get; set; }
            public string UpdatedAtUtc { get; set; }

            // Felt som i PowerShell er kommentert som JSON-extract
            public string BuildingId { get; set; }
            public string BuildingType { get; set; }

            public string ContactType { get; set; }
            public string ContactAddress { get; set; }
            public string ContactCountryCode { get; set; }
            public string ContactPlace { get; set; }
            public string ContactPostCode { get; set; }
            public string ContactStreetAddress { get; set; }

            public string DateFrom { get; set; }
            public string DateTo { get; set; }
            public string DatesUpdatedAt { get; set; }
        }



    }
}
