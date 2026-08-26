using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    static class FixTest
    {
        public class SfLocation
        {
            public string Id { get; set; }
            public string OwnerId { get; set; }
            public string Name { get; set; }
            public string LocationType { get; set; }
            public string PostalCode { get; set; }
            public string City { get; set; }
            public string ExternalId { get; set; }
            public string AccountId { get; set; }
            public string RecordTypeId { get; set; }
        }

        public static List<SfLocation> GetAllLocationsAsync(string accessToken, string ocpkey, string apiUrl)
        {

            string soql = @"SELECT id,OwnerId,Name,LocationType,
Address__PostalCode__s,Address__City__s,
ExternalID__c,RecordTypeId
FROM Location
WHERE RecordTypeId = '012Sh000003G1PpIAK'";

            string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            var results = new List<SfLocation>();

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                while (!string.IsNullOrEmpty(url))
                {

                    var resp = client.GetAsync(url).GetAwaiter().GetResult();
                    string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    var doc = JsonDocument.Parse(json);

                    foreach (var rec in doc.RootElement.GetProperty("records").EnumerateArray())

                        results.Add(new SfLocation()
                        {
                            Id = rec.GetProperty("Id").GetString(),
                            OwnerId = rec.GetProperty("OwnerId").GetString(),
                            Name = rec.GetProperty("Name").GetString(),
                            LocationType = rec.GetProperty("LocationType").GetString(),
                            PostalCode = rec.GetProperty("Address__PostalCode__s").GetString(),
                            City = rec.GetProperty("Address__City__s").GetString(),
                            ExternalId = rec.GetProperty("ExternalID__c").GetString(),
                            RecordTypeId = rec.GetProperty("RecordTypeId").GetString()

                        });

                    JsonElement argvalue = default;
                    if (doc.RootElement.TryGetProperty("nextRecordsUrl", out argvalue))
                    {
                        url = apiUrl + doc.RootElement.GetProperty("nextRecordsUrl").GetString().Replace("/services/data/v65.0/query/", "/salesforce/v1/query/");
                    }
                    else
                    {
                        url = null;
                    }

                }

            }

            return results;

        }
        public static void SaveLocationsToTemp(SqlConnection conn, List<SfLocation> locations)
        {

            using (var tran = conn.BeginTransaction())
            {

                var del = new SqlCommand("DELETE FROM tbl_sf_bygg_tmp", conn);
                del.ExecuteNonQuery();

                foreach (var l in locations)
                {

                    var cmd = new SqlCommand(@"
INSERT INTO tbl_sf_bygg_tmp
(id, ownerid, Streetname, locationtype, zipcode, city, externalid, accountid, recordtypeid)
VALUES
(@id,@owner,@name,@type,@zip,@city,@ext,@acc,@rt)", conn);

                    cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(l.Id) ? global::System.DBNull.Value : l.Id);
                    cmd.Parameters.AddWithValue("@owner", string.IsNullOrEmpty(l.OwnerId) ? global::System.DBNull.Value : l.OwnerId);
                    cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(l.Name) ? global::System.DBNull.Value : l.Name);
                    cmd.Parameters.AddWithValue("@type", string.IsNullOrEmpty(l.LocationType) ? global::System.DBNull.Value : l.LocationType);
                    cmd.Parameters.AddWithValue("@zip", string.IsNullOrEmpty(l.PostalCode) ? global::System.DBNull.Value : l.PostalCode);
                    cmd.Parameters.AddWithValue("@city", string.IsNullOrEmpty(l.City) ? global::System.DBNull.Value : l.City);
                    cmd.Parameters.AddWithValue("@ext", string.IsNullOrEmpty(l.ExternalId) ? global::System.DBNull.Value : l.ExternalId);
                    cmd.Parameters.AddWithValue("@acc", string.IsNullOrEmpty(l.AccountId) ? global::System.DBNull.Value : l.AccountId);
                    cmd.Parameters.AddWithValue("@rt", string.IsNullOrEmpty(l.RecordTypeId) ? global::System.DBNull.Value : l.RecordTypeId);

                    cmd.ExecuteNonQuery();

                }

                tran.Commit();

            }

        }
        public static List<string> FindDuplicateLocations(SqlConnection conn)
        {

            var ids = new List<string>();

            string sql = @"
SELECT t.id
FROM tbl_sf_bygg_tmp t
JOIN tbl_sf_Bygg b
ON replace(lower(CONCAT(b.StreetName, ',', b.PostalCode, b.City)),' ','') =
   replace(lower(t.StreetName),' ','')
WHERE ISNULL(t.externalid,'') <> ISNULL(b.externalid__C,'')
order by b.StreetName
";

            using (var cmd = new SqlCommand(sql, conn))
            {

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                        ids.Add(reader["id"].ToString());

                }
            }

            return ids;

        }
        public static object DeleteLocationsCompositeBatchAsync(string accessToken, string apiUrl, string ocpKey, List<string> locationIds)
        {
            var dt = DateTime.Now;
            if (locationIds is null || locationIds.Count == 0)
                return default;
            int lvLeft = locationIds.Count;
            int batchSize = 25;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                for (int i = 0, loopTo = locationIds.Count - 1; batchSize >= 0 ? i <= loopTo : i >= loopTo; i += batchSize)
                {

                    var batch = locationIds.Skip(i).Take(batchSize).ToList();

                    var compositeRequests = new List<object>();
                    int refIndex = 0;

                    foreach (var id in batch)
                    {
                        compositeRequests.Add(new
                        {
                            @method = "DELETE",
                            url = "/services/data/v62.0/sobjects/Location/" + id,
                            referenceId = "del" + refIndex
                        });
                        refIndex += 1;
                    }

                    string payload = JsonSerializer.Serialize(new
                    {
                        allOrNone = false,
                        compositeRequest = compositeRequests
                    });

                    var response = client.PostAsync(apiUrl + "/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();
                    lvLeft -= batchSize;
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    string TimeUsed = (dt - DateTime.Now).ToString();
                    LogHelper.WriteLine("Deleted batch: " + batch.Count + " (Left:) " + lvLeft + " : " + TimeUsed);
                    // LogHelper.WriteLine(json)

                }

            }

            return default;

        }

        public static object DeleteLocationsCompositeAsync(string accessToken, string apiUrl, string ocpkey, List<string> ids)
        {

            if (ids.Count == 0)
                return default;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var requests = new List<object>();

                int i = 0;

                foreach (var id in ids)
                {

                    requests.Add(new
                    {
                        @method = "DELETE",
                        url = $"/services/data/v62.0/sobjects/Location/{id}",
                        referenceId = $"del{i}"
                    });

                    i += 1;

                }

                string payload = JsonSerializer.Serialize(new
                {
                    allOrNone = true,
                    compositeRequest = requests
                });

                client.PostAsync($"{apiUrl}/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

            }

            return default;

        }

        public static void FixTestBuildings(string sftoken, string apiurl, SqlConnection conn, string ocpkey)
        {
            var locations = GetAllLocationsAsync(sftoken, ocpkey, apiurl);

            SaveLocationsToTemp(conn, locations);

            var deleteIds = FindDuplicateLocations(conn);

            // DeleteLocationsCompositeAsync(sftoken, apiurl, ocpkey, deleteIds)
            DeleteLocationsCompositeBatchAsync(sftoken, apiurl, ocpkey, deleteIds);
        }
    }
}
