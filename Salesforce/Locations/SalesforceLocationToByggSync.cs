using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{
    static class SalesforceLocationToByggSync
    {
        private sealed class LocationRecord
        {
            public string Id { get; set; }
            public string ExternalId { get; set; }
            public string LocationType { get; set; }
            public string CountryCode { get; set; }
            public string PostalCode { get; set; }
            public string City { get; set; }
            public string StreetName { get; set; }
            public decimal? Latitude { get; set; }
            public decimal? Longitude { get; set; }
            public string AccountId { get; set; }
        }

        public static int Run(SqlConnection conn, string sfToken, string apiUrl, string ocpKey)
        {
            const string soql = @"SELECT Id, ExternalID__c, LocationType,
Address__CountryCode__s, Address__PostalCode__s, Address__City__s,
Address__Street__s, Address__Latitude__s, Address__Longitude__s, AccountId
FROM Location 
WHERE locationType != 'ConsignmentStock'";

            string requestUrl = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";
            int fetched = 0;
            int inserted = 0;
            int updated = 0;
            int unchanged = 0;
            int failed = 0;

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                while (!string.IsNullOrWhiteSpace(requestUrl))
                {
                    var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException($"Salesforce Location-query feilet (HTTP {(int)response.StatusCode}): {json}");

                    var root = JObject.Parse(json);
                    foreach (var token in root["records"] ?? new JArray())
                    {
                        var location = MapLocation(token);
                        if (string.IsNullOrWhiteSpace(location.Id))
                            continue;

                        fetched++;
                        try
                        {
                            switch (UpsertLocation(conn, location))
                            {
                                case 1: 
                                    inserted++;
                                    LogHelper.WriteLine($"Nytt bygg till tbl_sf_bygg: {location.Id} {location.StreetName}, {location.PostalCode} {location.City}");
                                    break;
                                case 2: 
                                    updated++; 
                                    break;
                                default: 
                                    unchanged++; 
                                    break;
                            }
                        }
                        catch (Exception ex)
                        {
                            failed++;
                            LogHelper.WriteLine($"Location {location.Id} feilet: {ex.Message}");
                        }
                    }

                    string nextRecordsUrl = root["nextRecordsUrl"]?.ToString();
                    requestUrl = string.IsNullOrWhiteSpace(nextRecordsUrl)
                        ? null
                        : BuildNextUrl(apiUrl, nextRecordsUrl);
                }
            }

            LogHelper.WriteLine($"Location-synk ferdig. Hentet={fetched}, Inserted={inserted}, Oppdatert={updated}, Uendret={unchanged}, Feilet={failed}");
            return inserted + updated;
        }

        public static void Run2(SqlConnection conn, string sfToken, string apiUrl, string ocpKey)
        {
            string soql = "";
            var adresser = Utilities.GetDataFromSqlServer(conn, "select * from tbl_sf_bygg where bygg_sf_id is null");

            foreach(JObject adress in adresser)
            {
                soql = @$"SELECT Id, ExternalID__c, LocationType, Address__CountryCode__s, Address__PostalCode__s, Address__City__s,
                        Address__Street__s, Address__Latitude__s, Address__Longitude__s, AccountId
                        FROM Location
                        WHERE Address__Street__s = '{adress["StreetName"]}' and Address__City__s = '{adress["City"]}'";

                string requestUrl = $"{apiUrl.TrimEnd('/')}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);

                    var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();
                    string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException($"Salesforce Location-query feilet (HTTP {(int)response.StatusCode}): {json}");

                    var root = JObject.Parse(json);

                    if (root["records"].Count() == 1)
                    {
                        var location = MapLocation(root["records"][0]);
                        try
                        {
                            int ret = UpsertLocation2(conn, location);
                            if(ret > 0)
                                LogHelper.WriteLine($"Location {location.StreetName}, {location.PostalCode} {location.City} uppdaterad med sf_id: {location.Id}");
                            else
                                LogHelper.WriteLine($"Location {location.StreetName} fick ingen uppdatering");
                        }
                        catch (Exception ex)
                        {
                            LogHelper.WriteLine($"Location {location.StreetName}, {location.PostalCode} {location.City} feilet: {ex.Message}");
                        }

                    }
                }
            }
        }

        private static int UpsertLocation(SqlConnection conn, LocationRecord location)
        {
            if (location.LocationType != "ConsignmentStock")
            {

                string byggRowId = FindExistingByggRowId(conn, location);
                if (string.IsNullOrWhiteSpace(byggRowId))
                {
                    byggRowId = !string.IsNullOrWhiteSpace(location.ExternalId) ? location.ExternalId : location.Id;

                    using (var insert = conn.CreateCommand())
                    {
                        insert.CommandText = @"INSERT INTO tbl_sf_Bygg
                    (bygg_row_id, externalid, locationType, CountryCode, PostalCode, City, StreetName,
                     latitude, longitude, errmsg, bygg_sf_id, ExternalID__c, accountid, updatedTime)
                    VALUES
                    (@bygg_row_id, @externalid, @locationType, @CountryCode, @PostalCode, @City, @StreetName,
                     @latitude, @longitude, NULL, @bygg_sf_id, @ExternalID__c, @accountid, GETDATE());";
                        AddLocationParameters(insert, byggRowId, location);
                        insert.ExecuteNonQuery();
                    }
                    //LogHelper.WriteLine($"Inserted Location={location.Id}, bygg_row_id={byggRowId}");
                    return 1;
                }

                using (var update = conn.CreateCommand())
                {
                    update.CommandText = @"UPDATE tbl_sf_Bygg SET
                 externalid = @externalid,
                 locationType = @locationType,
                 CountryCode = @CountryCode,
                 PostalCode = @PostalCode,
                 City = @City,
                 StreetName = @StreetName,
                 latitude = @latitude,
                 longitude = @longitude,
                 errmsg = NULL,
                 bygg_sf_id = @bygg_sf_id,
                 ExternalID__c = @ExternalID__c,
                 accountid = @accountid,
                 updatedTime = GETDATE()
                WHERE bygg_row_id = @bygg_row_id
                  AND (
                    ISNULL(externalid, '') <> ISNULL(@externalid, '') OR
                    ISNULL(locationType, '') <> ISNULL(@locationType, '') OR
                    ISNULL(CountryCode, '') <> ISNULL(@CountryCode, '') OR
                    ISNULL(PostalCode, '') <> ISNULL(@PostalCode, '') OR
                    ISNULL(City, '') <> ISNULL(@City, '') OR
                    ISNULL(StreetName, '') <> ISNULL(@StreetName, '') OR
                    ISNULL(latitude, -999999) <> ISNULL(@latitude, -999999) OR
                    ISNULL(longitude, -999999) <> ISNULL(@longitude, -999999) OR
                    errmsg IS NOT NULL OR
                    ISNULL(bygg_sf_id, '') <> ISNULL(@bygg_sf_id, '') OR
                    ISNULL(ExternalID__c, '') <> ISNULL(@ExternalID__c, '') OR
                    ISNULL(accountid, '') <> ISNULL(@accountid, '')
                  );";
                    AddLocationParameters(update, byggRowId, location);
                    int affected = update.ExecuteNonQuery();
                    if (affected > 0)
                    {
                        LogHelper.WriteLine($"Oppdatert Location={location.Id}, bygg_row_id={byggRowId}");
                        return 2;
                    }
                }
            }
            return 0;
        }

        private static int UpsertLocation2(SqlConnection conn, LocationRecord location)
        {
            if (location.LocationType != "ConsignmentStock")
            {

                string byggRowId = FindExistingByggRowId(conn, location);

                if(string.IsNullOrEmpty(byggRowId))
                {
                    LogHelper.WriteLine($"Location {location.StreetName}, {location.PostalCode} {location.City} finns inte i tbl_sf_bygg");
                    return 0;
                }
                using (var update = conn.CreateCommand())
                {
                    update.CommandText = $"UPDATE tbl_sf_Bygg SET bygg_sf_id='{location.Id}' WHERE bygg_row_id='{byggRowId}'";
                    int affected = update.ExecuteNonQuery();
                    if (affected > 0)
                    {
                        return 2;
                    }
                }
            }
            return 0;
        }

        private static string FindExistingByggRowId(SqlConnection conn, LocationRecord location)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"SELECT TOP (1) bygg_row_id FROM tbl_sf_Bygg WHERE StreetName='{location.StreetName}' and City='{location.City}';";
                return cmd.ExecuteScalar()?.ToString();
            }
        }

        private static void AddLocationParameters(SqlCommand cmd, string byggRowId, LocationRecord location)
        {
            cmd.Parameters.AddWithValue("@bygg_row_id", byggRowId);
            cmd.Parameters.AddWithValue("@externalid", DbValue(location.ExternalId));
            cmd.Parameters.AddWithValue("@locationType", DbValue(location.LocationType));
            cmd.Parameters.AddWithValue("@CountryCode", DbValue(location.CountryCode));
            cmd.Parameters.AddWithValue("@PostalCode", DbValue(location.PostalCode));
            cmd.Parameters.AddWithValue("@City", DbValue(location.City));
            cmd.Parameters.AddWithValue("@StreetName", DbValue(location.StreetName));
            cmd.Parameters.AddWithValue("@latitude", DbValue(location.Latitude));
            cmd.Parameters.AddWithValue("@longitude", DbValue(location.Longitude));
            cmd.Parameters.AddWithValue("@bygg_sf_id", location.Id);
            cmd.Parameters.AddWithValue("@ExternalID__c", DbValue(location.ExternalId));
            cmd.Parameters.AddWithValue("@accountid", DbValue(location.AccountId));
        }

        private static LocationRecord MapLocation(JToken record)
        {
            return new LocationRecord
            {
                Id = Text(record, "Id"),
                ExternalId = Text(record, "ExternalID__c"),
                LocationType = Text(record, "LocationType"),
                CountryCode = Text(record, "Address__CountryCode__s"),
                PostalCode = Text(record, "Address__PostalCode__s"),
                City = Text(record, "Address__City__s"),
                StreetName = Text(record, "Address__Street__s"),
                Latitude = Decimal(record, "Address__Latitude__s"),
                Longitude = Decimal(record, "Address__Longitude__s"),
                AccountId = Text(record, "AccountId")
            };
        }

        private static string Text(JToken record, string name)
        {
            var value = record[name];
            return value is null || value.Type == JTokenType.Null ? null : value.ToString().Trim();
        }

        private static decimal? Decimal(JToken record, string name)
        {
            string value = Text(record, name);
            return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                ? result
                : null;
        }

        private static object DbValue(object value)
        {
            return value is null || value is string text && string.IsNullOrWhiteSpace(text)
                ? DBNull.Value
                : value;
        }

        private static string BuildNextUrl(string apiUrl, string nextRecordsUrl)
        {
            if (Uri.IsWellFormedUriString(nextRecordsUrl, UriKind.Absolute))
                return nextRecordsUrl;

            int queryIndex = nextRecordsUrl.IndexOf("/query/", StringComparison.OrdinalIgnoreCase);
            string relative = queryIndex >= 0
                ? "/salesforce/v1" + nextRecordsUrl.Substring(queryIndex)
                : nextRecordsUrl;
            return apiUrl.TrimEnd('/') + "/" + relative.TrimStart('/');
        }
    }
}
