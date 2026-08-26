using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    /// <summary>
/// Read-only rapport for "Avtale"-løpet. Teller kun opp dataene fra kildene (Fokus/Oracle)
/// og oppretter/oppdaterer INGENTING i Salesforce eller dP.
/// Bruker de samme hentefunksjonene som selve migreringen (ProcessAvtaler, UpdateSFAssets,
/// UpdateSfLineItems, ProcessSfComponentsTechInfo, CreateAllMainPlans).
/// </summary>
    static class AvtaleReport
    {

        /// <summary>Ett resultat pr. koststed. / One result row per cost center.</summary>
        public class AvtaleReportResult
        {
            public string Dep { get; set; }
            public int Avtaler { get; set; }
            public int Bygg { get; set; }
            public int Systemer { get; set; }
            public int Komponenter { get; set; }
            public int Attributter { get; set; }
            public int Avtalelinjer { get; set; }
            public int Vedlikeholdsplaner { get; set; }
        }

        /// <summary>
    /// Teller opp kildedataene for et koststed og logger resultatet. Oppretter ingenting.
    /// </summary>
        public static AvtaleReportResult RunAvtaleReport(OracleConnection connection, string dep)
        {

            var res = new AvtaleReportResult() { Dep = dep };
            LogHelper.WriteLine($"=== AvtaleRapport for koststed {dep} (kun telling – oppretter ingenting) ===");

            // 1. Avtaler fra Fokus (samme kilde som ProcessAvtaler bruker)
            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(connection, new[] { dep });
            res.Avtaler = avtaler.Count;
            LogHelper.WriteLine($"Avtaler i Fokus:            {res.Avtaler}");

            // 2. Distinkte bygg (unngår dobbelttelling av anlegg der flere avtaler deler samme bygg)
            var byggIds = avtaler.Select(a => a.BYGGID).Where(b => !string.IsNullOrWhiteSpace(b)).Distinct().ToList();



            res.Bygg = byggIds.Count;
            LogHelper.WriteLine($"Distinkte bygg:            {res.Bygg}");

            // 3. Anlegg (system → komponent) + attributter pr. distinkt bygg
            // Samme traversering som UpdateSFAssets / ProcessSfComponentsTechInfo, men kun telling.
            foreach (var byggId in byggIds)
            {
                var systemer = sfAssetsOracle.GetAssetLevel1FromOracle(connection, byggId);
                res.Systemer += systemer.Count;
                foreach (var s in systemer)
                {
                    var komponenter = sfAssets.GetAssetLevel2FromOracle(connection, s.Asset_Row_ID);
                    res.Komponenter += komponenter.Count;
                    foreach (var k in komponenter)
                        res.Attributter += Attribute.GetTechInfoFromOracle(connection, k.Assetlevel2rowid).Count;
                }
            }
            LogHelper.WriteLine($"Systemer (nivå 1):         {res.Systemer}");
            LogHelper.WriteLine($"Komponenter (nivå 2):      {res.Komponenter}");
            LogHelper.WriteLine($"Attributter (techinfo):    {res.Attributter}");

            // 4. ContractLineItems + vedlikeholdsplaner pr. avtale
            foreach (var a in avtaler)
            {
                string ponum = (a.PO_NUM ?? "").Replace("2-", "");
                if (!string.IsNullOrWhiteSpace(ponum))
                {
                    res.Avtalelinjer += ContractLineItems.GetSiebelAgreementItems(ponum, connection).Count;
                }
                if (!string.IsNullOrWhiteSpace(a.AVTALEID))
                {
                    res.Vedlikeholdsplaner += MaintPlanType.GetMaintPlanFromOracle(connection, a.AVTALEID).Count;
                }
            }
            LogHelper.WriteLine($"Avtalelinjer (ContractLineItems): {res.Avtalelinjer}");
            LogHelper.WriteLine($"Vedlikeholdsplaner:        {res.Vedlikeholdsplaner}");

            // CSV-eksport (Metrikk;Antall)
            var lines = new List<string>() { "Metrikk;Antall", $"Avtaler;{res.Avtaler}", $"Distinkte bygg;{res.Bygg}", $"Systemer;{res.Systemer}", $"Komponenter;{res.Komponenter}", $"Attributter (techinfo);{res.Attributter}", $"Avtalelinjer;{res.Avtalelinjer}", $"Vedlikeholdsplaner;{res.Vedlikeholdsplaner}" };
            string csv = WriteCsv($"AvtaleReport-{dep}", lines);
            LogHelper.WriteLine($"CSV: {csv}");

            LogHelper.WriteLine("=== Slutt rapport ===");
            return res;

        }

        /// <summary>
    /// Read-only rapport for "Prosjekt"-løpet. Teller prosjekter i det lokale mellomlageret
    /// (tbl_dp_projects) gruppert på type og status, samt arbeidsordrer (tbl_dP_Workorders).
    /// Merk: migreringen behandler i dag kun prosjekter med type='EN' og status='N' – rapporten
    /// viser ALLE typer slik at du ser hva som ligger i tabellen. Oppretter ingenting.
    /// Forutsetter at tbl_dp_projects/tbl_dP_Workorders er oppdatert (kjør GetDpProjectsToLocalAsync
    /// / GetAllDPWorkOrders først om du vil ha ferske tall).
    /// </summary>
        public static void RunProsjektReport(SqlConnection conn, string dep)
        {

            LogHelper.WriteLine($"=== ProsjektRapport for koststed {dep} (kun telling – oppretter ingenting) ===");

            var csvLines = new List<string>() { "Kategori;Type;Status;Antall;Migreres" };

            // 1. Prosjekter gruppert på type + status
            LogHelper.WriteLine("Prosjekter i tbl_dp_projects (type / status → antall):");
            int totalProsjekt = 0;
            int migreres = 0;
            using (var cmd = new SqlCommand(@"SELECT type, status, COUNT(*) AS n
             FROM tbl_dp_projects
             WHERE costCentreId = @dep
             GROUP BY type, status
             ORDER BY type, status", conn))
            {
                cmd.Parameters.AddWithValue("@dep", string.IsNullOrEmpty(dep) ? global::System.DBNull.Value : dep);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string t = r.IsDBNull(0) ? "(null)" : r.GetString(0);
                        string s = r.IsDBNull(1) ? "(null)" : r.GetString(1);
                        int n = Convert.ToInt32(r["n"]);
                        totalProsjekt += n;
                        // Det som faktisk migreres i dag: type='EN' og status='N'
                        bool erMig = t == "EN" && s == "N";
                        if (erMig)
                            migreres += n;
                        LogHelper.WriteLine($"   {t,-6} / {s,-4} : {n}{(erMig ? "  ⟵ migreres i dag" : "")}");
                        csvLines.Add($"Prosjekt;{t};{s};{n};{(erMig ? "Ja" : "")}");
                    }
                }
            }
            LogHelper.WriteLine($"Prosjekter totalt:         {totalProsjekt}");
            LogHelper.WriteLine($"Herav migreres i dag (EN/N): {migreres}");

            // 2. Arbeidsordrer (WorkOrder) gruppert på projectType
            LogHelper.WriteLine("Arbeidsordrer i tbl_dP_Workorders (projectType → antall):");
            int totalWo = 0;
            using (var cmd = new SqlCommand(@"SELECT projectType, COUNT(*) AS n
             FROM tbl_dP_Workorders
             WHERE costCenter = @dep
             GROUP BY projectType
             ORDER BY projectType", conn))
            {
                cmd.Parameters.AddWithValue("@dep", string.IsNullOrEmpty(dep) ? global::System.DBNull.Value : dep);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string t = r.IsDBNull(0) ? "(null)" : r.GetString(0);
                        int n = Convert.ToInt32(r["n"]);
                        totalWo += n;
                        LogHelper.WriteLine($"   {t,-10} : {n}");
                        csvLines.Add($"Arbeidsordre;{t};;{n};");
                    }
                }
            }
            LogHelper.WriteLine($"Arbeidsordrer totalt:      {totalWo}");

            string csv = WriteCsv($"ProsjektReport-{dep}", csvLines);
            LogHelper.WriteLine($"CSV: {csv}");

            LogHelper.WriteLine("=== Slutt rapport ===");

        }

        /// <summary>
    /// Skriver CSV til rapportmappen (fra appsettings.json) og returnerer full sti.
    /// / Writes a CSV to the report folder (from appsettings.json) and returns the full path.
    /// </summary>
        private static string WriteCsv(string prefix, IEnumerable<string> lines)
        {
            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            return filePath;
        }

    }
}