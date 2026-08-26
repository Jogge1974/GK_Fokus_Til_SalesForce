using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace MigrateFokusToSF
{

    public class SfLocation
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string LocationType { get; set; }
        public string CountryCode { get; set; }
        public string PostalCode { get; set; }
        public string City { get; set; }
        public string StreetName { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string AccountId { get; set; }
    }

    public class SalesforceLocationService
    {

        public static SfLocation GetLocationAsync(string accessToken, string locationId, string instanceUrl, string ocpKey, SqlConnection conn, string byggRowId)
        {

            string soql = $"SELECT FIELDS(ALL) FROM Location WHERE Id = '{locationId}'";

            using (var Client = new HttpClient())
            {

                string url = instanceUrl + $"/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                Client.DefaultRequestHeaders.Clear();
                Client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);


                var response = Client.GetAsync(url).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                string jsonString = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var jsonDoc = JsonDocument.Parse(jsonString);
                var root = jsonDoc.RootElement;

                int totalSize = root.GetProperty("totalSize").GetInt32();

                if (totalSize == 0)
                {
                    // Ikke funnet → sett bygg_sf_id = NULL
                    SetByggSfIdToNull(conn, byggRowId);
                    return null;
                }

                var @record = root.GetProperty("records")[0];

                var loc = new SfLocation()
                {
                    Id = GetJsonValue(@record, "Id"),
                    Name = GetJsonValue(@record, "Name"),
                    LocationType = GetJsonValue(@record, "LocationType"),
                    CountryCode = GetJsonValue(@record, "CountryCode"),
                    PostalCode = GetJsonValue(@record, "PostalCode"),
                    City = GetJsonValue(@record, "City"),
                    StreetName = GetJsonValue(@record, "Street"),
                    AccountId = GetJsonValue(@record, "AccountId")
                };

                // Latitude/Longitude (kan være null)
                loc.Latitude = GetJsonDouble(@record, "Latitude");
                loc.Longitude = GetJsonDouble(@record, "Longitude");

                return loc;

            }

        }
        private static string GetJsonValue(JsonElement @record, string propertyName)
        {
            JsonElement argvalue = default;
            if (@record.TryGetProperty(propertyName, out argvalue))
            {
                var value = @record.GetProperty(propertyName);
                if (value.ValueKind == JsonValueKind.Null)
                {
                    return null;
                }
                return value.ToString();
            }
            return null;
        }

        private static double? GetJsonDouble(JsonElement @record, string propertyName)
        {
            JsonElement argvalue = default;
            if (@record.TryGetProperty(propertyName, out argvalue))
            {
                var value = @record.GetProperty(propertyName);
                if (value.ValueKind == JsonValueKind.Null)
                {
                    return default;
                }
                return value.GetDouble();
            }
            return default;
        }

        private static object SetByggSfIdToNull(SqlConnection conn, string byggRowId)
        {

            // Using conn As New SqlConnection(sqliteConnectionString)
            // conn.Open()

            string sql = "UPDATE tbl_sf_Bygg " + "SET bygg_sf_id = NULL, errmsg = @errmsg " + "WHERE bygg_row_id = @bygg_row_id";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(byggRowId) ? global::System.DBNull.Value : byggRowId);
                cmd.Parameters.AddWithValue("@errmsg", "Location not found in Salesforce");
                cmd.ExecuteNonQuery();
            }

            return default;

            // End Using

        }


        public static void fixMissingBuildings(SqlConnection conn, string url, string ocpkey)
        {
            string Token = MigrateAccount.GetSalesforceTokenProd();
            var ByggData = Locations1.GetByggRecords(conn);
            foreach (var bygg in ByggData)
            {
                Console.Write(" Bygg : " + bygg.ByggAddr);
                if (string.IsNullOrEmpty(bygg.ByggSfId) == false)
                {
                    var location = GetLocationAsync(Token, bygg.ByggSfId, url, ocpkey, conn, bygg.ByggRowId);

                    if (location is not null)
                    {
                        LogHelper.WriteLine(" - Fant location: " + location.Name);
                    }
                    else
                    {
                        LogHelper.WriteLine(" - Location finnes ikke. bygg_sf_id satt til NULL.");
                    }
                }
                else
                {
                    LogHelper.WriteLine(" - Location ikke satt");
                }


            }
            LogHelper.WriteLine("Done");
        }

    }
}