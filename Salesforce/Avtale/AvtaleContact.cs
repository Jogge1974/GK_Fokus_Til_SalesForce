using System;
using System.Collections.Generic;
using System.Data;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    public class SfAvtaleContactDetail
    {
        public string contact_row_id { get; set; }
        public string sf_accountid { get; set; }
        public string sf_contactid { get; set; }
        public string role { get; set; }
        public string avtale_row_id { get; set; }
        public string sf_avtaleid { get; set; }
        public string location_row_id { get; set; }
        public string sf_locationid { get; set; }
    }

    static class AvtaleContact
    {
        private static object DbVal(object value)
        {
            if (value is null)
                return DBNull.Value;
            return value;
        }

        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }
        public static void SaveSfAvtaleContactDetail(SqlConnection conn, SfAvtaleContactDetail row)
        {
            EnsureTblSfAvtaleContactDetails(conn);
            string sql = @"MERGE tbl_sf_avtale_contact_details AS tgt
USING (SELECT
    @contact_row_id AS contact_row_id,
    @sf_accountid AS sf_accountid,
    @sf_contactid AS sf_contactid,
    @role AS role,
    @avtale_row_id AS avtale_row_id,
    @sf_avtaleid AS sf_avtaleid,
    @location_row_id AS location_row_id,
    @sf_locationid AS sf_locationid
) AS src
ON tgt.contact_row_id = src.contact_row_id AND tgt.avtale_row_id = src.avtale_row_id AND tgt.location_row_id = src.location_row_id
WHEN MATCHED THEN UPDATE SET
    sf_accountid = src.sf_accountid,
    sf_contactid = src.sf_contactid,
    role = src.role,
    sf_avtaleid = src.sf_avtaleid,
    sf_locationid = src.sf_locationid
WHEN NOT MATCHED THEN INSERT (
    contact_row_id,
    sf_accountid,
    sf_contactid,
    role,
    avtale_row_id,
    sf_avtaleid,
    location_row_id,
    sf_locationid
) VALUES (
    src.contact_row_id,
    src.sf_accountid,
    src.sf_contactid,
    src.role,
    src.avtale_row_id,
    src.sf_avtaleid,
    src.location_row_id,
    src.sf_locationid
);";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@contact_row_id", DbVal(row.contact_row_id));
                cmd.Parameters.AddWithValue("@sf_accountid", DbVal(row.sf_accountid));
                cmd.Parameters.AddWithValue("@sf_contactid", DbVal(row.sf_contactid));
                cmd.Parameters.AddWithValue("@role", DbVal(row.role));
                cmd.Parameters.AddWithValue("@avtale_row_id", DbVal(row.avtale_row_id));
                cmd.Parameters.AddWithValue("@sf_avtaleid", DbVal(row.sf_avtaleid));
                cmd.Parameters.AddWithValue("@location_row_id", DbVal(row.location_row_id));
                cmd.Parameters.AddWithValue("@sf_locationid", DbVal(row.sf_locationid));
                cmd.ExecuteNonQuery();
            }

        }
        public static string EnsureMaintenancePlanContactId(string maintenancePlanId, string expectedContactId, string sfToken, string apiUrl, string ocpKey)
        {

            if (string.IsNullOrWhiteSpace(maintenancePlanId))
            {
                return "ERROR: maintenancePlanId is empty";
            }

            try
            {
                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Add("Authorization", sfToken);

                    // -----------------------------
                    // 1. Hent eksisterende ContactId
                    // -----------------------------
                    string safeId = maintenancePlanId.Replace("'", @"\'");
                    string soql = $"SELECT ContactId FROM MaintenancePlan WHERE Id = '{safeId}' LIMIT 1";

                    string queryUrl = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                    var queryResp = client.GetAsync(queryUrl).GetAwaiter().GetResult();
                    string queryText = queryResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!queryResp.IsSuccessStatusCode)
                    {
                        return $"ERROR QUERY: {queryText}";
                    }

                    var root = JObject.Parse(queryText);
                    var records = root["records"];

                    if (records is null || records.Type != JTokenType.Array || !records.HasValues)
                    {
                        return "ERROR: MaintenancePlan not found";
                    }

                    string sfContactId = records[0]["ContactId"]?.ToString();

                    // -----------------------------
                    // 2. Sammenlign
                    // -----------------------------
                    if (string.Equals(sfContactId, expectedContactId, StringComparison.OrdinalIgnoreCase))
                    {
                        return "OK - no update needed";
                    }

                    // -----------------------------
                    // 3. Composite PATCH
                    // -----------------------------
                    var patch = new JObject(new JProperty("ContactId", string.IsNullOrWhiteSpace(expectedContactId) ? JValue.CreateNull() : JToken.FromObject(expectedContactId)));

                    var compositeBody = new JObject(new JProperty("allOrNone", false), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/MaintenancePlan/{maintenancePlanId}"), new JProperty("referenceId", "updateMaintenancePlanContact"), new JProperty("body", patch)))));

                    var compResp = client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                    string compText = compResp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!compResp.IsSuccessStatusCode)
                    {
                        return $"ERROR COMPOSITE: {compText}";
                    }

                    var compRoot = JObject.Parse(compText);
                    var comp = compRoot["compositeResponse"]?[0];

                    if (comp is null)
                    {
                        return $"ERROR: Missing compositeResponse: {compText}";
                    }

                    var status = comp["httpStatusCode"]?.Value<int>();

                    if (((status.HasValue ? status.Value >= 200 : (bool?)null) is var arg1 && arg1.HasValue && !arg1.Value ? false : !((status.HasValue ? status.Value < 300 : (bool?)null) is { } arg2) ? null : arg2 ? arg1 : false) == true)
                    {
                        return $"UPDATED: {sfContactId} -> {expectedContactId}";
                    }

                    return $"ERROR PATCH: {GetBodyError(comp["body"])}";

                }
            }

            catch (Exception ex)
            {
                return "EXCEPTION: " + ex.Message;
            }

        }
        private static string GetBodyError(JToken body)
        {
            if (body is null)
                return null;

            if (body.Type == JTokenType.Array)
            {
                JArray arr = (JArray)body;

                if (arr.Count > 0)
                {
                    JObject first = arr[0] as JObject;
                    if (first is not null)
                    {
                        string code = first["errorCode"]?.ToString();
                        string msg = first["message"]?.ToString();
                        return $"{code} - {msg}";
                    }
                }

                return body.ToString(Formatting.None);
            }

            if (body.Type == JTokenType.Object)
            {
                string code = body["errorCode"]?.ToString();
                string msg = body["message"]?.ToString();

                if (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(msg))
                {
                    return $"{code} - {msg}";
                }

                return body.ToString(Formatting.None);
            }

            return body.ToString();
        }
        public static List<SfAvtaleContactDetail> GetSfAvtaleContactDetails(SqlConnection conn, string avtaleRowId)
        {

            var result = new List<SfAvtaleContactDetail>();

            string sql = @"SELECT *
 FROM tbl_sf_avtale_contact_details
 WHERE avtale_row_id = @avtale_row_id
 ORDER BY role, contact_row_id";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@avtale_row_id", avtaleRowId);

                using (var r = cmd.ExecuteReader())
                {

                    while (r.Read())

                        result.Add(new SfAvtaleContactDetail()
                        {
                            contact_row_id = DbStr(r, "contact_row_id"),
                            sf_accountid = DbStr(r, "sf_accountid"),
                            sf_contactid = DbStr(r, "sf_contactid"),
                            role = DbStr(r, "role"),
                            avtale_row_id = DbStr(r, "avtale_row_id"),
                            sf_avtaleid = DbStr(r, "sf_avtaleid"),
                            location_row_id = DbStr(r, "location_row_id"),
                            sf_locationid = DbStr(r, "sf_locationid")

                        });

                }

            }

            return result;

        }
        public static void EnsureTblSfAvtaleContactDetails(SqlConnection conn)
        {

            string sql = @"IF OBJECT_ID('tbl_sf_avtale_contact_details','U') IS NULL CREATE TABLE tbl_sf_avtale_contact_details (
    contact_row_id NVARCHAR(255),
    sf_accountid NVARCHAR(255),
    sf_contactid NVARCHAR(255),
    role NVARCHAR(255),
    avtale_row_id NVARCHAR(255),
    sf_avtaleid NVARCHAR(255),
    location_row_id NVARCHAR(255),
    sf_locationid NVARCHAR(255),
    PRIMARY KEY (contact_row_id, avtale_row_id, location_row_id)
);";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }

            // Indekser for raskere oppslag
            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_avtale_contact_details_sf_contactid' AND object_id=OBJECT_ID('tbl_sf_avtale_contact_details')) CREATE INDEX idx_sf_avtale_contact_details_sf_contactid
ON tbl_sf_avtale_contact_details(sf_contactid);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_avtale_contact_details_sf_avtaleid' AND object_id=OBJECT_ID('tbl_sf_avtale_contact_details')) CREATE INDEX idx_sf_avtale_contact_details_sf_avtaleid
ON tbl_sf_avtale_contact_details(sf_avtaleid);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_avtale_contact_details_sf_locationid' AND object_id=OBJECT_ID('tbl_sf_avtale_contact_details')) CREATE INDEX idx_sf_avtale_contact_details_sf_locationid
ON tbl_sf_avtale_contact_details(sf_locationid);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_sf_avtale_contact_details_role' AND object_id=OBJECT_ID('tbl_sf_avtale_contact_details')) CREATE INDEX idx_sf_avtale_contact_details_role
ON tbl_sf_avtale_contact_details(role);";
                cmd.ExecuteNonQuery();

            }

        }
    }
}