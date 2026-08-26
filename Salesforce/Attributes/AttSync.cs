using System;
using System.Net.Http;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class AttSync
    {
        private static string DbStr(JToken token)
        {
            if (token is null || token.Type == JTokenType.Null)
                return null;
            return token.ToString();
        }
        public static void SyncAllAttributeDefinitions(string sf_token, SqlConnection conn, string apiurl, string ocpkey, string apiVersion = "v62.0")
        {

            string baseUrl = $"{apiurl}/salesforce/v1";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Add("Authorization", sf_token);
                // client.DefaultRequestHeaders.Add("Content-Type", "application/json")

                string soql = "SELECT Id, DeveloperName, Name, DataType, IsActive, IsRequired FROM AttributeDefinition";

                string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

                bool done = false;

                while (!done)
                {

                    var response = client.GetAsync(url).GetAwaiter().GetResult();
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    var obj = JObject.Parse(json);

                    var records = obj["records"];

                    if (records is not null)
                    {

                        foreach (var r in records)
                        {

                            using (var cmd = conn.CreateCommand())
                            {

                                cmd.CommandText = @"MERGE tbl_Sf_AttributeDefinition AS tgt
USING (SELECT @dev AS developer_name, @id AS sf_id, @name AS name, @dt AS datatype, @ia AS is_active, @ir AS is_required, SYSUTCDATETIME() AS last_sync) AS src
ON tgt.developer_name = src.developer_name
WHEN MATCHED THEN UPDATE SET sf_id = src.sf_id, name = src.name, datatype = src.datatype, is_active = src.is_active, is_required = src.is_required, last_sync = src.last_sync
WHEN NOT MATCHED THEN INSERT (developer_name, sf_id, name, datatype, is_active, is_required, last_sync)
VALUES (src.developer_name, src.sf_id, src.name, src.datatype, src.is_active, src.is_required, src.last_sync);";

                                cmd.Parameters.AddWithValue("@dev", DbStr(r["DeveloperName"]));
                                cmd.Parameters.AddWithValue("@id", DbStr(r["Id"]));
                                cmd.Parameters.AddWithValue("@name", DbStr(r["Name"]));
                                cmd.Parameters.AddWithValue("@dt", DbStr(r["DataType"]));
                                cmd.Parameters.AddWithValue("@ia", r["IsActive"]?.Value<bool>() == true ? 1 : 0);
                                cmd.Parameters.AddWithValue("@ir", r["IsRequired"]?.Value<bool>() == true ? 1 : 0);

                                cmd.ExecuteNonQuery();

                            }

                        }

                    }

                    // -----------------------------
                    // Pagination
                    // -----------------------------
                    done = (obj["done"]?.Value<bool>()) ?? true;

                    if (!done)
                    {
                        string nextUrl = obj["nextRecordsUrl"]?.ToString();
                        url = $"{baseUrl}{nextUrl}";
                    }

                }

            }

        }
    }
}