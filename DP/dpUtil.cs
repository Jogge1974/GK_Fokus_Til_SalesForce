using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    static class dpUtil
    {

        public static string GetKeyValue(DataTable keys, string keyName)
        {
            var row = keys.Select($"keyname = '{keyName}'").FirstOrDefault();
            if (row is null)
            {
                throw new Exception($"Key '{keyName}' not found");
            }
            return row["keyvalue"].ToString();
        }
        public static string GetTokenProject(OAuthConfig oAuth)
        {
            try
            {
                string Url = "https://login.microsoftonline.com/" + oAuth.TenantId + "/oauth2/v2.0/token";
                return RequestToken(Url, oAuth.ClientId, oAuth.ClientSecret, oAuth.Scope, oAuth.OcpSubscriptionKey);
            }
            catch (Exception ex)
            {
                WriteLog(ex);
                return "[|failed|]";
            }
        }
        public static object GetTokenWorkOrder(OAuthConfig Oauth)
        {

            try
            {

                string Url = "https://login.microsoftonline.com/" + Oauth.TenantId + "/oauth2/v2.0/token";
                return RequestToken(Url, Oauth.ClientId, Oauth.ClientSecret, Oauth.Scope, Oauth.OcpSubscriptionKey);
            }

            catch (Exception)
            {
                // Her kan du kalle din egen Write-Log metode
                // WriteLog(ex)

                return "[|failed|]";
            }

        }
        public static string RequestToken(string tokenUrl, string clientId, string clientSecret, string scope, string ocpKey)
        {

            using (var client = new HttpClient())
            {

                string credentials = $"{clientId}: {clientSecret}";
                string headerValue = Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials));

                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {headerValue}");
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Trace", "true");
                client.DefaultRequestHeaders.Add("api-version", "1");

                var content = new FormUrlEncodedContent(new Dictionary<string, string>() { { "client_id", clientId }, { "client_secret", clientSecret }, { "scope", scope }, { "grant_type", "client_credentials" } });

                var response = client.PostAsync(tokenUrl, content).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                return JsonDocument.Parse(json).RootElement.GetProperty("access_token").GetString();
            }

        }
        public class RepoKey
        {
            public string KeyName { get; set; }
            public string KeyValue { get; set; }
        }
        public static List<RepoKey> Main2(string p_env)
        {
            string env = (p_env ?? string.Empty).ToLowerInvariant();
            var keysSection = AppConfig.Settings()["Keys"]?[env] as JObject;
            if (keysSection is null)
            {
                throw new Exception($"Mangler 'Keys:{env}'-seksjon i appsettings.json");
            }

            return keysSection.Properties()
                .Select(p => new RepoKey()
                {
                    KeyName = p.Name,
                    KeyValue = p.Value.ToString()
                })
                .ToList();

        }

        public static List<RepoKey> GetKeysFromRepos(string env, SqlConnection conn, SqlTransaction trans)
        {
            return Main2(env);

        }


        public static int GetWeekNumber(DateTime date)
        {

            var culture = CultureInfo.CurrentCulture;
            var calendar = culture.Calendar;

            return calendar.GetWeekOfYear(date, culture.DateTimeFormat.CalendarWeekRule, culture.DateTimeFormat.FirstDayOfWeek);

        }
        public static string GetStackTrace(Exception ex)
        {
            return ex.StackTrace;
        }
        public static string GetEnglishDate(DateTime p_date)
        {
            return p_date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
        public static List<string> GetInnerException(Exception ex)
        {

            var innerExceptions = new List<string>();

            while (ex.InnerException is not null)
            {
                innerExceptions.Add(ex.InnerException.Message);
                ex = ex.InnerException;
            }

            return innerExceptions;

        }
        public static string ValiderEpost(string epost, string alt_epost)
        {
            if (string.IsNullOrWhiteSpace(epost))
            {
                return alt_epost;
            }

            string pattern = @"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$";

            if (Regex.IsMatch(epost, pattern))
            {
                // Gyldig e-post
                return epost;
            }
            else
            {
                // Ugyldig e-post → returner hele e-posten
                return alt_epost;
            }
        }
        public static void WriteLog(Exception p_ex)
        {

            try
            {
                // Logg-mappe (tilsvarer Get-Location\logs)
                string basePath = Directory.GetCurrentDirectory();
                string logDir = Path.Combine(basePath, "logs");

                if (!Directory.Exists(logDir))
                {
                    Directory.CreateDirectory(logDir);
                }

                // Filnavn: <YEAR>_w<WEEK>_error_appLog.log
                var now = DateTime.Now;
                int week = GetWeekNumber(now);

                string logPath = Path.Combine(logDir, $"{now.Year}_w{week}_error_appLog.log");

                // Hoved loggmelding
                string logMessage = $"[{now.ToShortDateString()} - {now:HH:mm:ss}] " + $"{{{GetStackTrace(p_ex)}}} Message: {p_ex.Message}";

                File.AppendAllText(logPath, logMessage + Environment.NewLine, Encoding.UTF8);

                // Inner exceptions
                var innerMessages = GetInnerException(p_ex);

                foreach (var msg in innerMessages)
                {
                    string errorMessage = $"*En ekstern kobling ble fjernet for å beskytte personvernet ditt.* - ERROR - {msg}";

                    File.AppendAllText(logPath, errorMessage + Environment.NewLine, Encoding.UTF8);
                }
            }

            catch (Exception ex)
            {
                Console.WriteLine($"WriteLog: {ex.Message}");
            }

        }


    }
}
