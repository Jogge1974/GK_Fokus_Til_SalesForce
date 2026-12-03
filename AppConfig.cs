using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-13-AE — nyeste kode; verifiser mot siste git-commit ===
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MigrateFokusToSF
{

    /// <summary>
/// Leser konfigurasjon fra appsettings.json / Reads configuration from appsettings.json.
/// </summary>
    static class AppConfig
    {

        private static JObject _settings;

        /// <summary>
    /// Laster appsettings.json fra kjøremappen (cachet). / Loads appsettings.json from the run folder (cached).
    /// </summary>
        public static JObject Settings()
        {
            if (_settings is not null)
                return _settings;

            string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Fant ikke konfigurasjonsfil / Config file not found: {path}");
            }

            _settings = JObject.Parse(File.ReadAllText(path));
            return _settings;
        }

        /// <summary>
    /// Oracle-innstillinger fra appsettings.json. / Oracle settings from appsettings.json.
    /// </summary>
        public static OracleSettings Oracle
        {
            get
            {
                var o = Settings()["Oracle"];
                if (o is null)
                    throw new Exception("Mangler 'Oracle'-seksjon i appsettings.json");
                return new OracleSettings()
                {
                    Host = o.Value<string>("Host"),
                    Port = o["Port"] is not null ? o.Value<int>("Port") : 1521,
                    ServiceName = o.Value<string>("ServiceName"),
                    Username = o.Value<string>("Username"),
                    Password = o.Value<string>("Password"),
                    ConnectionTimeout = o["ConnectionTimeout"] is not null ? o.Value<int>("ConnectionTimeout") : 60,
                    Pooling = o["Pooling"] is not null ? o.Value<bool>("Pooling") : false,
                    ValidateConnection = o["ValidateConnection"] is not null ? o.Value<bool>("ValidateConnection") : true
                };
            }
        }

        // --- SQLite ---

        /// <summary>SQLite-sti for valgt miljø ("TEST"/"PROD"). / SQLite path for the given environment.</summary>
        public static string SqliteDbPath(string env)
        {
            var s = Settings()["Sqlite"];
            if (s is null)
                throw new Exception("Mangler 'Sqlite'-seksjon i appsettings.json");
            string key = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase) ? "TestDbPath" : "ProdDbPath";
            return s.Value<string>(key);
        }

        /// <summary>Prod-SQLite-sti (brukt av Prod2Test). / Prod SQLite path (used by Prod2Test).</summary>
        public static string SqliteProdDbPath
        {
            get
            {
                return Settings()["Sqlite"].Value<string>("ProdDbPath");
            }
        }

        // --- Techvask (asset-mapping) ---

        /// <summary>Skriv mapping til tbl_sf_asset (True) eller dry-run (False). / Write mapping vs dry-run.</summary>
        public static bool TechvaskMapWrite
        {
            get
            {
                var t = Settings()["Techvask"];
                return t is not null && t["MapWrite"] is not null && t.Value<bool>("MapWrite");
            }
        }

        /// <summary>Kjør kun ett bygg (bygg_row_id) for debug, eller "" for alle. / Single bygg for debug, "" = all.</summary>
        public static string TechvaskDebugBygg
        {
            get
            {
                var t = Settings()["Techvask"];
                return t is null || t["DebugBygg"] is null ? "" : t.Value<string>("DebugBygg");
            }
        }

        // --- SQL Server (migreringsmål) ---

        /// <summary>
    /// Connection string til SQL Server (migreringsmål) for valgt miljø.
    /// TEST → ConnectionStringTest, ellers ConnectionString. Faller tilbake til den andre om
    /// den valgte mangler. / SQL Server connection string (migration target) for the environment.
    /// </summary>
        public static string SqlServerConnectionString(string env)
        {
            var s = Settings()["SqlServer"];
            if (s is null)
                throw new Exception("Mangler 'SqlServer'-seksjon i appsettings.json");
            bool isTest = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase);
            string primaryKey = isTest ? "TestConnectionString" : "ProdConnectionString";
            string fallbackKey = isTest ? "ProdConnectionString" : "TestConnectionString";
            string val = s[primaryKey] is not null ? s.Value<string>(primaryKey) : null;
            if (string.IsNullOrWhiteSpace(val))
                val = s[fallbackKey] is not null ? s.Value<string>(fallbackKey) : null;
            if (string.IsNullOrWhiteSpace(val))
                throw new Exception($"Mangler '{primaryKey}' i 'SqlServer'-seksjonen i appsettings.json");
            return val;
        }

        // --- Kunde-synk ---

        /// <summary>Maks antall kunder å behandle (test). 0 = alle. / Max customers to process (test). 0 = all.</summary>
        public static int CustomerMaxRows
        {
            get
            {
                var k = Settings()["Kunde"];
                if (k is null || k["MaxRows"] is null)
                    return 0;
                return k.Value<int>("MaxRows");
            }
        }

        /// <summary>Reskontro(er) å spore i detalj – ett eller flere kommaseparert. Tom = av. / Reskontro(s) to trace, comma-separated. Empty = off.</summary>
        public static string CustomerDebugReskontro
        {
            get
            {
                var k = Settings()["Kunde"];
                if (k is null || k["DebugReskontro"] is null)
                    return "";
                return "" + k.Value<string>("DebugReskontro");
            }
        }

        /// <summary>DebugReskontro splittet på komma (trimmet, ikke-tomme). / DebugReskontro split on comma.</summary>
        public static List<string> CustomerDebugReskontros
        {
            get
            {
                string raw = CustomerDebugReskontro;
                if (string.IsNullOrWhiteSpace(raw))
                    return new List<string>();
                return raw.Split(',').Select(s => s.Trim()).Where(s => !string.IsNullOrEmpty(s)).ToList();
            }
        }

        /// <summary>Er reskontroet i debug-lista? / Is this reskontro in the debug set?</summary>
        public static bool IsCustomerDebug(string resk)
        {
            if (string.IsNullOrWhiteSpace(resk))
                return false;
            return CustomerDebugReskontros.Contains(resk.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        // --- Rapport ---

        /// <summary>Mappe for CSV-/jobbrapporter. / Folder for CSV/job reports.</summary>
        public static string ReportPath
        {
            get
            {
                var rep = Settings()["Report"];
                return rep is not null ? rep.Value<string>("Path") : "report";
            }
        }

        // --- Azure / OAuth ---

        /// <summary>Entra ID tenant-ID. / Entra ID tenant id.</summary>
        public static string TenantId
        {
            get
            {
                return Settings()["Azure"].Value<string>("TenantId");
            }
        }

        /// <summary>OAuth2 token-URL for tenant. / OAuth2 token URL for the tenant.</summary>
        public static string AzureTokenUrl
        {
            get
            {
                return $"https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token";
            }
        }

        /// <summary>OAuth-scope ("WorkOrder"/"Building"). / OAuth scope by name.</summary>
        public static string OAuthScope(string name)
        {
            return Settings()["OAuthScopes"].Value<string>(name);
        }

        // --- Salesforce ---

        /// <summary>Salesforce Asset-eier for valgt miljø. / Salesforce asset owner for the environment.</summary>
        public static string AssetOwner(string env)
        {
            var s = Settings()["Salesforce"];
            string key = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase) ? "AssetOwnerTest" : "AssetOwnerProd";
            return s.Value<string>(key);
        }

        /// <summary>
    /// Client-credentials for prod-SF-token (GetSalesforceTokenProd). / Client credentials for the prod SF token.
    /// </summary>
        public static SalesforceTokenSettings SalesforceTokenProd
        {
            get
            {
                var s = Settings()["SalesforceTokenProd"];
                if (s is null)
                    throw new Exception("Mangler 'SalesforceTokenProd'-seksjon i appsettings.json");
                return new SalesforceTokenSettings()
                {
                    ClientId = s.Value<string>("ClientId"),
                    ClientSecret = s.Value<string>("ClientSecret"),
                    Scope = s.Value<string>("Scope"),
                    Cookie = s["Cookie"] is not null ? s.Value<string>("Cookie") : ""
                };
            }
        }

        /// <summary>
    /// Service-territorie-ID for avdeling og miljø, eller Nothing om ukjent.
    /// / Service territory id for a department/environment, or Nothing if unknown.
    /// </summary>
        public static string ServiceTerritoryId(string department, string env)
        {
            var terr = Settings()["ServiceTerritories"];
            if (terr is null)
                return null;
            var dep = terr[department];
            if (dep is null)
                return null;
            bool isTest = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase);
            // Foretrekk miljø-spesifikk verdi, fall tilbake til den andre om den mangler.
            var primary = dep[isTest ? "Test" : "Prod"];
            if (primary is not null)
                return primary.Value<string>();
            var fallback = dep[isTest ? "Prod" : "Test"];
            return fallback is not null ? fallback.Value<string>() : null;
        }

        /// <summary>
    /// Henter standard department ID fra config.
    /// / Gets the default department ID from config.
    /// </summary>
        public static string DefaultDepartmentId
        {
            get
            {
                var dept = Settings()["Department"];
                if (dept is null || dept["DefaultId"] is null)
                    return "x";
                
                string avdeling = dept.Value<string>("DefaultId");
                if (string.IsNullOrWhiteSpace(avdeling))
                    return dept.Value<string>("AlleAvdelinger");
                else
                    return $"'{avdeling}'";
            }
        }

        public static string AllCostCenteres
        {
            get
            {
                var dept = Settings()["Department"];
                return dept.Value<string>("AlleAvdelinger");
            }
        }

        /// <summary>
        /// API URL for valgt miljø (TEST/PROD).
        /// / API URL for the environment.
        /// </summary>
        public static string ApiUrl(string env)
        {
            var urls = Settings()["ApiUrls"];
            if (urls is null)
                throw new Exception("Mangler 'ApiUrls'-seksjon i appsettings.json");
            bool isTest = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase);
            string key = isTest ? "TestUrl" : "ProdUrl";
            var val = urls[key];
            if (val is null)
                throw new Exception($"Mangler '{key}' i 'ApiUrls'-seksjonen i appsettings.json");
            return val.Value<string>();
        }

        public static string Unit4BaseUrl(string environment) => GetUnit4Setting(environment, "BaseUrl");

        public static string Unit4Username(string environment) => GetUnit4Setting(environment, "Username");

        public static string Unit4Password(string environment) => GetUnit4Setting(environment, "Password");

        private static string GetUnit4Setting(string environment, string name)
        {
            string environmentKey = string.Equals(environment, "TEST", StringComparison.OrdinalIgnoreCase)
                ? "Test"
                : string.Equals(environment, "PROD", StringComparison.OrdinalIgnoreCase)
                    ? "Prod"
                    : null;

            if (environmentKey is null)
                throw new Exception($"Okänd Unit4-miljö '{environment}'. Använd TEST eller PROD.");

            string value = Settings()["Unit4"]?[environmentKey]?[name]?.Value<string>();
            if (string.IsNullOrWhiteSpace(value))
                throw new Exception($"Mangler 'Unit4:{environmentKey}:{name}' i appsettings.json");
            return value;
        }

        /// <summary>
    /// Henter WorkType-mapping for valgt miljø (TEST/PROD).
    /// / Gets WorkType mapping for the environment.
    /// </summary>
        public static Dictionary<string, string> GetWorkTypeMap(string env)
        {
            var wtm = Settings()["WorkTypeMap"];
            if (wtm is null)
                throw new Exception("Mangler 'WorkTypeMap'-seksjon i appsettings.json");

            bool isTest = string.Equals(env, "TEST", StringComparison.OrdinalIgnoreCase);
            string envKey = isTest ? "Test" : "Prod";
            var envMap = wtm[envKey];

            if (envMap is null)
                throw new Exception($"Mangler '{envKey}'-nøkkel i 'WorkTypeMap'-seksjonen i appsettings.json");

            var result = new Dictionary<string, string>();
            foreach (var prop in envMap.Children().OfType<JProperty>())
                result[prop.Name] = prop.Value.Value<string>();

            return result;
        }

    }

    /// <summary>
/// Client-credentials-innstillinger for prod-SF-token. / Client-credentials settings for the prod SF token.
/// </summary>
    public class SalesforceTokenSettings
    {
        public string ClientId { get; set; }
        public string ClientSecret { get; set; }
        public string Scope { get; set; }
        public string Cookie { get; set; }
    }

    /// <summary>
/// Oracle-tilkoblingsinnstillinger. / Oracle connection settings.
/// </summary>
    public class OracleSettings
    {
        public string Host { get; set; }
        public int Port { get; set; } = 1521;
        public string ServiceName { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public int ConnectionTimeout { get; set; } = 60;
        public bool Pooling { get; set; } = false;
        public bool ValidateConnection { get; set; } = true;

        /// <summary>Bygger Oracle TNS Data Source-streng. / Builds the Oracle TNS Data Source string.</summary>
        public string DataSource
        {
            get
            {
                return $"(DESCRIPTION=(ADDRESS=(PROTOCOL=TCP)(HOST={Host})(PORT={Port}))" + $"(CONNECT_DATA=(SERVICE_NAME={ServiceName})))";
            }
        }
    }
}
