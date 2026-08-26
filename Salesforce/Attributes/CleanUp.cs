using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    public static class CleanUp
    {

        private const string ApiVersion = "v62.0";
        private const string LocalAssetTable = "tbl_sf_asset";

        private class ByggItem
        {
            public string bygg_row_id { get; set; }
            public string bygg_sf_id { get; set; }
            public string bygg_navn { get; set; }
            public string bygg_adresse { get; set; }
        }

        private class LocalAsset
        {
            public string asset_id { get; set; }
            public string Name { get; set; }
            public string Type__c { get; set; }
            public string ParentID { get; set; }
            public string LocationId { get; set; }
            public string asset_sf_id { get; set; }
            public string errmsg { get; set; }
        }

        private class SfAsset
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Type__c { get; set; }
            public string ParentId { get; set; }
            public string LocationId { get; set; }
            public string CreatedByUsername { get; set; }
            public string LastModifiedByUsername { get; set; }
            // Ekstra felt som kan lagres tilbake i tbl_sf_asset ved mapping-backfill
            public string SerialNumber { get; set; }
            public string InstallDate { get; set; }
            public string OperatingHours__c { get; set; }
            public string OwnerId { get; set; }
            public string AccountId { get; set; }
            public string Description { get; set; }
            public string BusinessSegment__c { get; set; }
            public string Condition__c { get; set; }
            public string ConditionNote__c { get; set; }
            public string Manufacturer__c { get; set; }
            public string ServedArea__c { get; set; }
            public string Product2Id { get; set; }
        }

        private class SfAttribute
        {
            public string Id { get; set; }
            public string AssetId { get; set; }
            public string AttributeName { get; set; }
            public string AttributeValue { get; set; }
            public string AttributeDefinitionId { get; set; }
            public string CreatedByUsername { get; set; }
            public string LastModifiedByUsername { get; set; }
            public string CreatedByName { get; set; }
            public string LastModifiedByName { get; set; }
        }

        private class DeviationContext
        {
            public string bygg_row_id { get; set; }
            public string bygg_sf_id { get; set; }
            public string bygg_navn { get; set; }
            public string bygg_adresse { get; set; }
            public string system_asset_id { get; set; }
            public string system_sf_id { get; set; }
            public string system_name { get; set; }
            public string component_asset_id { get; set; }
            public string component_sf_id { get; set; }
            public string component_name { get; set; }
        }

        public static void Run(SqlConnection sqliteConn, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl)
        {

            string runId = null;
            var startTime = DateTime.Now;

            try
            {
                EnsureTables(sqliteConn);
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "oracle_component_count", "INTEGER DEFAULT 0");
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "local_component_count", "INTEGER DEFAULT 0");
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "sf_component_count", "INTEGER DEFAULT 0");
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "oracle_attribute_count", "INTEGER DEFAULT 0");
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "local_attribute_count", "INTEGER DEFAULT 0");
                EnsureColumn(sqliteConn, "tbl_sf_cleanup_system_status", "sf_attribute_count", "INTEGER DEFAULT 0");

                // Oppdater produktkatalogen (tbl_sf_Product2) før dump/mapping — ikke-fatal (bruk eksisterende katalog om synk feiler)
                try
                {
                    LogHelper.WriteLine("Synker produktkatalog (SyncSfProduct2) ...");
                    sfAssets.SyncSfProduct2(sfToken, sqliteConn, apiUrl, ocpKey);
                }
                catch (Exception exProd)
                {
                    LogHelper.WriteLine("ADVARSEL: SyncSfProduct2 feilet, fortsetter med eksisterende katalog: " + exProd.Message);
                }

                // Lært mapping PART_NUM → Product2Id (fylles av LearnPartNumProduct2, persisterer mellom kjøringer)
                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = @"IF OBJECT_ID('tbl_prodid_product2','U') IS NULL CREATE TABLE tbl_prodid_product2 (
    prod_id VARCHAR(255) PRIMARY KEY,
    product2id VARCHAR(255),
    part_num VARCHAR(255),
    sample_name VARCHAR(255),
    seen_count INTEGER DEFAULT 0,
    conflict INTEGER DEFAULT 0,
    updatedt DATETIME DEFAULT GETDATE()
);";
                    cmd.ExecuteNonQuery();
                }

                // Egen mapping-logg: alle foreslåtte/utførte koblinger + validering (også i dry-run), persistent
                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = @"IF OBJECT_ID('tbl_mapping_result','U') IS NULL CREATE TABLE tbl_mapping_result (
    id INT PRIMARY KEY IDENTITY(1,1),
    run_id VARCHAR(255),
    bygg_sf_id VARCHAR(255),
    level INTEGER,
    type VARCHAR(255),
    oracle_asset_id VARCHAR(255),
    sf_asset_id VARCHAR(255),
    note VARCHAR(255),
    written INTEGER,
    fills_gap INTEGER,
    createdt DATETIME DEFAULT GETDATE()
);";
                    cmd.ExecuteNonQuery();
                }
                // Sikre nye kolonner på eksisterende tabell (fra tidligere kjøringer)
                EnsureColumn(sqliteConn, "tbl_mapping_result", "fills_gap", "INTEGER");




                string existingRunId = GetRunIdToUse(sqliteConn);

                if (string.IsNullOrWhiteSpace(existingRunId))
                {
                    runId = StartRun(sqliteConn);
                    LogHelper.WriteLine($"Starting new CleanUp run. RunId={runId}");
                }
                else
                {
                    runId = existingRunId;
                    LogHelper.WriteLine($"Resuming CleanUp run. RunId={runId}");
                }
                _runId = runId;
                _sumMissingSys = 0;
                _sumTvetydigSys = 0;
                _sumExtraSys = 0;
                _sumMissingComp = 0;
                _sumNoMap = 0;
                _sumExtraComp = 0;

                var byggList = GetBygg(sqliteConn);
                LogHelper.WriteLine($"Bygg found: {byggList.Count}");

                // Hent avtaler med bygg fra tbl_sf_avtale_details for validering
                var avtalesWithBuilding = GetAvtalesWithBuilding(sqliteConn);
                LogHelper.WriteLine($"Avtaler with building (from tbl_sf_avtale_details): {avtalesWithBuilding.Count}");

                // Debug: ett eller flere bygg_row_id (komma/semikolon-separert), eller "" for ALLE. Fra appsettings.json ("Techvask:DebugBygg").
                string debugBygg = AppConfig.TechvaskDebugBygg;
                List<ByggItem> byggToProcess;
                if (string.IsNullOrWhiteSpace(debugBygg))
                {
                    byggToProcess = byggList;
                }
                else
                {
                    var ids = new HashSet<string>(debugBygg.Split(',', ';').Select(s => s.Trim()).Where(s => !string.IsNullOrEmpty(s)), StringComparer.OrdinalIgnoreCase);
                    byggToProcess = byggList.Where(b => ids.Contains(Nz(b.bygg_row_id))).ToList();
                    LogHelper.WriteLine($"DEBUG: kjører {ids.Count} spesifiserte bygg ({byggToProcess.Count} treff)");
                }

                int ln = 0;
                var tokenStartUtc = DateTime.UtcNow;
                foreach (var bygg in byggToProcess)
                {
                    ln += 1;

                    // SF-token varer ~1 time. En full kjøring tar lengre tid, så vi
                    // fornyer proaktivt for at SF-oppslag ikke skal begynne å returnere
                    // tomt (og feilaktig rapportere alt som "mangler i SF").
                    if (DateTime.UtcNow - tokenStartUtc >= TimeSpan.FromSeconds(3300d))
                    {
                        sfToken = MigrateAccount.GetSalesforceTokenProd();
                        tokenStartUtc = DateTime.UtcNow;
                        LogHelper.WriteLine("SF-token fornyet");
                    }

                    UpdateHeartbeat(sqliteConn, runId);

                    if (IsByggAlreadyDone(sqliteConn, runId, bygg.bygg_row_id))
                    {
                        LogHelper.WriteLine($"Skipping completed bygg: {bygg.bygg_navn} ({bygg.bygg_row_id})");
                        continue;
                    }

                    try
                    {
                        MarkByggStarted(sqliteConn, runId, bygg);

                        LogHelper.WriteLine("");
                        LogHelper.WriteLine("============================================================");
                        LogHelper.WriteLine($"Byggnr: {ln} - {byggList.Count}");
                        LogHelper.WriteLine($"Bygg: {bygg.bygg_navn} - {bygg.bygg_adresse}");
                        LogHelper.WriteLine($"bygg_row_id={bygg.bygg_row_id}, bygg_sf_id={bygg.bygg_sf_id}");
                        LogHelper.WriteLine("============================================================");

                        ProcessBygg(sqliteConn, oracleConn, sfToken, ocpKey, apiUrl, bygg, runId);

                        MarkByggDone(sqliteConn, runId, bygg.bygg_row_id);
                    }

                    catch (Exception exBygg)
                    {

                        MarkByggFailed(sqliteConn, runId, bygg.bygg_row_id, exBygg.Message);
                        LogHelper.WriteLine($"FAILED bygg={bygg.bygg_row_id}, {bygg.bygg_navn}: {exBygg.Message}");
                    }
                    finally
                    {
                        UpdateHeartbeat(sqliteConn, runId);
                    }

                }

                GenerateReport(sqliteConn, runId);

                // Dekningsrapport for lært mapping PART_NUM → Product2Id
                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), ISNULL(SUM(conflict),0) FROM tbl_prodid_product2;";
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            LogHelper.WriteLine($"Lært mapping: {r.GetInt32(0)} distinkte PROD_ID i tbl_prodid_product2 (konflikter: {r.GetInt32(1)})");
                        }
                    }
                }

                // Samlet mapping-oppsummering for denne kjøringen (fra tbl_mapping_result)
                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = @"WITH src AS (
  SELECT
    CAST(type AS VARCHAR(MAX)) AS type_cast,
    CAST(note AS VARCHAR(MAX)) AS note_cast,
    fills_gap,
    written
  FROM tbl_mapping_result
  WHERE CAST(run_id AS VARCHAR(MAX)) = @rid
)
SELECT
    ISNULL(SUM(CASE WHEN type_cast='System' THEN 1 ELSE 0 END),0)                 AS systemer,
    ISNULL(SUM(CASE WHEN type_cast='Component' THEN 1 ELSE 0 END),0)              AS komponenter,
    ISNULL(SUM(CASE WHEN note_cast LIKE '%produktdublett%' THEN 1 ELSE 0 END),0)  AS komp_dublett,
    ISNULL(SUM(CASE WHEN note_cast LIKE '%✓validert%' THEN 1 ELSE 0 END),0)        AS val_ok,
    ISNULL(SUM(CASE WHEN note_cast LIKE '%✗VALIDERING%' THEN 1 ELSE 0 END),0)      AS val_feil,
    ISNULL(SUM(written),0)                        AS skrevet,
    ISNULL(SUM(CASE WHEN fills_gap=1 AND type_cast='System' THEN 1 ELSE 0 END),0)     AS gap_sys,
    ISNULL(SUM(CASE WHEN fills_gap=1 AND type_cast='Component' THEN 1 ELSE 0 END),0)  AS gap_comp
 FROM src;";
                    cmd.Parameters.AddWithValue("@rid", runId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            LogHelper.WriteLine("=========== MAPPING-OPPSUMMERING (denne kjøringen) ===========");
                            LogHelper.WriteLine($"   Systemer mappet:      {Convert.ToInt64(r.GetValue(0))}");
                            LogHelper.WriteLine($"   Komponenter mappet:   {Convert.ToInt64(r.GetValue(1))}  (herav usikre produktdubletter: {Convert.ToInt64(r.GetValue(2))})");
                            LogHelper.WriteLine($"   Validering mot fasit: ✓{Convert.ToInt64(r.GetValue(3))}  ✗{Convert.ToInt64(r.GetValue(4))}");
                            LogHelper.WriteLine($"   Skrevet til tbl_sf_asset: {Convert.ToInt64(r.GetValue(5))}  (0 = dry-run)");
                            LogHelper.WriteLine("   --- Mangler i LOCAL (Oracle+SF finnes, ville blitt fylt) ---");
                            LogHelper.WriteLine($"   Systemer: {Convert.ToInt64(r.GetValue(6))}   Komponenter: {Convert.ToInt64(r.GetValue(7))}");
                            LogHelper.WriteLine("   --- Mangler / uavklart (Oracle finnes, men ikke i SF) ---");
                            LogHelper.WriteLine($"   Systemer:    mangler_i_SF:{_sumMissingSys}  tvetydig:{_sumTvetydigSys}  ekstra_i_SF:{_sumExtraSys}");
                            LogHelper.WriteLine($"   Komponenter: mangler_i_SF:{_sumMissingComp}  uten_lært_produkt:{_sumNoMap}  ekstra_i_SF:{_sumExtraComp}");
                            LogHelper.WriteLine("==============================================================");
                        }
                    }
                }

                // Bygg-nivå kompletthet (Oracle vs SF), fra tbl_sf_cleanup_avvik. «mangler» = Oracle finnes, ikke i SF/local.
                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = @"WITH mr AS (
    SELECT CAST(bygg_sf_id AS VARCHAR(MAX)) AS bygg_sf_id,
        SUM(CASE WHEN CAST(type AS VARCHAR(MAX))='System'    AND CAST(note AS VARCHAR(MAX)) LIKE '%MANGLER_I_SF%' THEN 1 ELSE 0 END) AS m_sys,
        SUM(CASE WHEN CAST(type AS VARCHAR(MAX))='Component' AND CAST(note AS VARCHAR(MAX)) LIKE '%MANGLER_I_SF%' THEN 1 ELSE 0 END) AS m_comp
    FROM tbl_mapping_result WHERE CAST(run_id AS VARCHAR(MAX)) = @rid GROUP BY CAST(bygg_sf_id AS VARCHAR(MAX))
),
dev AS (
    SELECT CAST(bygg_sf_id AS VARCHAR(MAX)) AS bygg_sf_id,
        MAX(CASE WHEN CAST(level AS VARCHAR(MAX))='ATTRIBUTE' AND (CAST(reason AS VARCHAR(MAX)) LIKE '%not found in SF%' OR CAST(reason AS VARCHAR(MAX)) LIKE '%but not in SF%' OR CAST(reason AS VARCHAR(MAX)) LIKE '%missing sf_tech_id%') THEN 1 ELSE 0 END) AS m_attr
    FROM tbl_sf_cleanup_avvik WHERE CAST(run_id AS VARCHAR(MAX)) = @rid AND ISNULL(is_current,1) = 1 GROUP BY CAST(bygg_sf_id AS VARCHAR(MAX))
)
SELECT
    SUM(CASE WHEN ms=0 AND mc=0 AND ma=0 THEN 1 ELSE 0 END) AS komplett,
    SUM(CASE WHEN ms=0 AND mc=0 AND ma>0 THEN 1 ELSE 0 END) AS mangler_attr,
    SUM(CASE WHEN ms=0 AND mc>0 THEN 1 ELSE 0 END)          AS mangler_comp,
    SUM(CASE WHEN ms>0 THEN 1 ELSE 0 END)                   AS mangler_sys
FROM (
    SELECT CAST(bs.bygg_sf_id AS VARCHAR(MAX)) AS bygg_sf_id,
        ISNULL(mr.m_sys,0)   AS ms,
        ISNULL(mr.m_comp,0)  AS mc,
        ISNULL(dev.m_attr,0) AS ma
    FROM tbl_sf_cleanup_bygg_status bs
    LEFT JOIN mr  ON mr.bygg_sf_id = CAST(bs.bygg_sf_id AS VARCHAR(MAX))
    LEFT JOIN dev ON dev.bygg_sf_id = CAST(bs.bygg_sf_id AS VARCHAR(MAX))
    WHERE CAST(bs.run_id AS VARCHAR(MAX)) = @rid
) x;";
                    cmd.Parameters.AddWithValue("@rid", runId);
                    using (var r = cmd.ExecuteReader())
                    {
                        if (r.Read())
                        {
                            LogHelper.WriteLine("=========== BYGG-KOMPLETTHET (Oracle vs SF) ===========");
                            LogHelper.WriteLine($"   Komplette bygg (systemer + komponenter + attributter): {Convert.ToInt64(r.GetValue(0))}");
                            LogHelper.WriteLine($"   Alle systemer + komponenter, MANGLER attributter:      {Convert.ToInt64(r.GetValue(1))}");
                            LogHelper.WriteLine($"   Alle systemer, MANGLER komponenter:                    {Convert.ToInt64(r.GetValue(2))}");
                            LogHelper.WriteLine($"   MANGLER systemer:                                      {Convert.ToInt64(r.GetValue(3))}");
                            LogHelper.WriteLine("=======================================================");
                        }
                    }
                }

                // CSV over inkomplette bygg + hvor mange som kan fullføres 100%
                try
                {
                    WriteIncompleteByggCsv(sqliteConn, runId);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteIncompleteByggCsv failed: {ex.Message}");
                }

                // CSV over local-assets med feilmelding (opprettelsesfeil i SF)
                try
                {
                    WriteAssetErrorsCsv(sqliteConn);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteAssetErrorsCsv failed: {ex.Message}");
                }

                // Aggregert liste over produkter som mangler i SF-katalogen (Product2)
                try
                {
                    WriteFailedProductsCsv(sqliteConn);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteFailedProductsCsv failed: {ex.Message}");
                }

                // CSV over attributt-avvik (techinfo) med Oracle-/local-/SF-verdi
                try
                {
                    WriteAttributeDeviationsCsv(sqliteConn, runId);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteAttributeDeviationsCsv failed: {ex.Message}");
                }

                // CSV over bygg uten avtale (alle bygg i tbl_sf_Bygg, ikke bare de prosesserte)
                try
                {
                    WriteByggUtenAvtaleCsv(sqliteConn);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteByggUtenAvtaleCsv failed: {ex.Message}");
                }

                // CSV over SF-only systemer (ekstra i SF) med eier + created/modified
                try
                {
                    WriteEkstraISfCsv(sqliteConn, runId);
                }
                catch (Exception ex)
                {
                    LogHelper.WriteLine($"⚠️ WriteEkstraISfCsv failed: {ex.Message}");
                }

                var elapsed = DateTime.Now - startTime;
                EndRun(sqliteConn, runId, "OK", $"Elapsed={elapsed:hh\\:mm\\:ss}");

                LogHelper.WriteLine($"CleanUp completed. RunId={runId}, Elapsed={elapsed:hh\\:mm\\:ss}");
            }

            catch (Exception ex)
            {

                if (!string.IsNullOrWhiteSpace(runId))
                {
                    EndRun(sqliteConn, runId, "FAILED", ex.Message);
                }

                LogHelper.WriteLine("CleanUp failed: " + ex.Message);

            }

        }

        public static void EnsureTables(SqlConnection conn)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"IF OBJECT_ID('tbl_sf_cleanup_run','U') IS NULL CREATE TABLE tbl_sf_cleanup_run (
    run_id VARCHAR(255) PRIMARY KEY,
    startedt DATETIME,
    endedt DATETIME,
    last_seen DATETIME,
    status VARCHAR(255),
    comment VARCHAR(255)
);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF OBJECT_ID('tbl_sf_cleanup_bygg_status','U') IS NULL CREATE TABLE tbl_sf_cleanup_bygg_status (
    run_id VARCHAR(255),
    bygg_row_id VARCHAR(255),
    bygg_sf_id VARCHAR(255),
    bygg_navn VARCHAR(255),
    status VARCHAR(255),
    startedt DATETIME,
    endedt DATETIME,
    errormsg VARCHAR(255),
    PRIMARY KEY (run_id, bygg_row_id)
);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF OBJECT_ID('tbl_sf_cleanup_system_status','U') IS NULL CREATE TABLE tbl_sf_cleanup_system_status (
    run_id VARCHAR(255),
    bygg_row_id VARCHAR(255),
    bygg_sf_id VARCHAR(255),
    bygg_navn VARCHAR(255),
    bygg_adresse VARCHAR(255),
    system_asset_id VARCHAR(255),
    system_sf_id VARCHAR(255),
    system_name VARCHAR(255),
    status VARCHAR(255),
    avvik_count INTEGER DEFAULT 0,
    createdt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (run_id, system_asset_id)
);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF OBJECT_ID('tbl_sf_cleanup_avvik','U') IS NULL CREATE TABLE tbl_sf_cleanup_avvik (
    id INT PRIMARY KEY IDENTITY(1,1),
    run_id VARCHAR(255),
    deviation_key VARCHAR(255),
    is_current INTEGER DEFAULT 1,
    resolvedt DATETIME,

    level VARCHAR(255),
    source_area VARCHAR(255),

    bygg_row_id VARCHAR(255),
    bygg_sf_id VARCHAR(255),
    bygg_navn VARCHAR(255),
    bygg_adresse VARCHAR(255),

    system_asset_id VARCHAR(255),
    system_sf_id VARCHAR(255),
    system_name VARCHAR(255),

    component_asset_id VARCHAR(255),
    component_sf_id VARCHAR(255),
    component_name VARCHAR(255),

    attribute_row_id VARCHAR(255),
    sf_tech_id VARCHAR(255),
    attribute_name VARCHAR(255),

    oracle_value VARCHAR(255),
    local_value VARCHAR(255),
    sf_value VARCHAR(255),

    reason VARCHAR(255),
    action VARCHAR(255),
    errormsg VARCHAR(255),

    created_by VARCHAR(255),
    last_modified_by VARCHAR(255),

    createdt DATETIME DEFAULT GETDATE()
);";
                cmd.ExecuteNonQuery();

            }

            EnsureColumn(conn, "tbl_sf_cleanup_run", "last_seen", "DATETIME");
            EnsureColumn(conn, "tbl_sf_cleanup_avvik", "deviation_key", "VARCHAR(255)");
            EnsureColumn(conn, "tbl_sf_cleanup_avvik", "is_current", "INTEGER DEFAULT 1");
            EnsureColumn(conn, "tbl_sf_cleanup_avvik", "resolvedt", "DATETIME");
            EnsureColumn(conn, "tbl_sf_cleanup_avvik", "owner", "VARCHAR(255)");

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='ux_cleanup_avvik_run_key' AND object_id=OBJECT_ID('tbl_sf_cleanup_avvik')) CREATE UNIQUE INDEX ux_cleanup_avvik_run_key
 ON tbl_sf_cleanup_avvik(run_id, deviation_key);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_cleanup_avvik_run' AND object_id=OBJECT_ID('tbl_sf_cleanup_avvik')) CREATE INDEX idx_cleanup_avvik_run
 ON tbl_sf_cleanup_avvik(run_id);";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='idx_cleanup_avvik_current' AND object_id=OBJECT_ID('tbl_sf_cleanup_avvik')) CREATE INDEX idx_cleanup_avvik_current
 ON tbl_sf_cleanup_avvik(is_current);";
                cmd.ExecuteNonQuery();

            }

        }

        private static void ProcessBygg(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl, ByggItem bygg, string runId)
        {

            var ctx = new DeviationContext()
            {
                bygg_row_id = bygg.bygg_row_id,
                bygg_sf_id = bygg.bygg_sf_id,
                bygg_navn = bygg.bygg_navn,
                bygg_adresse = bygg.bygg_adresse
            };

            var oracleSystems = sfAssetsOracle.GetAssetLevel1FromOracle(oracleConn, bygg.bygg_row_id);
            var localAssets = GetLocalAssetsForBygg(conn, bygg.bygg_sf_id);
            var sfAssets = GetSfAssetsForBygg(sfToken, ocpKey, apiUrl, bygg.bygg_sf_id);

            var localSystems = localAssets.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();
            var localComponents = localAssets.Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)).ToList();
            var sfSystems = sfAssets.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();
            var sfComponents = sfAssets.Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)).ToList();

            if (oracleSystems is null)
                oracleSystems = new List<sfAssetsOracle.OracleSystemAsset>();

            // GetAssetLevel1FromOracle joiner mot S_AGREE_ITEM/S_DOC_AGREE, så et system på flere
            // avtale-linjer kommer som flere identiske rader (kun avtale-kolonnene skiller dem).
            // Reduser til distinkte systemer (nøkkel = Asset_Row_ID) FØR avstemming, så all telling
            // og prosessering blir korrekt, og vi slipper å hente komponenter fra Oracle flere
            // ganger for samme system. Rå radtall beholdes kun for loggen.
            int oracleSystemRader = oracleSystems.Count;
            oracleSystems = oracleSystems.Where(x => !string.IsNullOrWhiteSpace(Nz(x.Asset_Row_ID))).GroupBy(x => Nz(x.Asset_Row_ID), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();


            LogHelper.WriteLine($"Oracle systems : {oracleSystems.Count} distinkt ({oracleSystemRader} rader inkl. avtale-dubletter)");
            LogHelper.WriteLine($"Local systems  : {localSystems.Count}");
            LogHelper.WriteLine($"Local comps    : {localComponents.Count}");
            LogHelper.WriteLine($"SF systems     : {sfSystems.Count}");
            LogHelper.WriteLine($"SF comps       : {sfComponents.Count}");

            // Dump alle Oracle-, SF- og LOCAL-assets side om side — kun ved debug av ett bygg (unngår 1 CSV pr. bygg på full kjøring)
            if (!string.IsNullOrWhiteSpace(AppConfig.TechvaskDebugBygg))
            {
                DumpAssetsCsv(conn, oracleConn, bygg, oracleSystems, sfAssets);
            }

            // FASE 1: systemreconciliation SF ⇄ local (nøkkel = navn i bygg), dry-run styrt av AppConfig.TechvaskMapWrite
            ReconcileSystemsForBygg(conn, bygg, oracleSystems, sfAssets);

            // LÆRING: bygg PART_NUM → Product2Id fra friske komponenter (trygt, skriver kun til tbl_partnum_product2)
            LearnPartNumProduct2(conn, oracleConn, bygg, oracleSystems, sfAssets);

            // FASE 2: komponentreconciliation via lært PART_NUM → Product2Id, dry-run styrt av AppConfig.TechvaskMapWrite
            ReconcileComponentsForBygg(conn, oracleConn, sfToken, ocpKey, apiUrl, bygg, oracleSystems, sfAssets);

            var oracleSystemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var antall = new SystemCountResult();
            foreach (var oracleSystem in oracleSystems)
            {

                UpdateHeartbeat(conn, runId);

                string oracleSystemId = GetObjStr(oracleSystem, "Asset_Row_ID");
                string oracleSystemName = FirstNonEmpty(GetObjStr(oracleSystem, "Name"), GetObjStr(oracleSystem, "Systemnr"), GetObjStr(oracleSystem, "asset_num"));

                if (string.IsNullOrWhiteSpace(oracleSystemId))
                    continue;

                oracleSystemIds.Add(oracleSystemId);

                var localSystem = localSystems.FirstOrDefault(x => string.Equals(x.asset_id, oracleSystemId, StringComparison.OrdinalIgnoreCase));

                var systemCtx = CloneContext(ctx);
                systemCtx.system_asset_id = oracleSystemId;
                systemCtx.system_name = oracleSystemName;

                if (localSystem is null)
                {

                    SaveDeviation(conn, runId, systemCtx, "SYSTEM", "ASSET", "Oracle system missing in local repository", "WARNING", null, null, null, null, null, null, null, null, null);
                    ProcessOracleComponentsWithoutLocalSystem(conn, oracleConn, oracleSystem, systemCtx, runId);
                    continue;

                }

                systemCtx.system_sf_id = localSystem.asset_sf_id;
                systemCtx.system_name = FirstNonEmpty(localSystem.Name, oracleSystemName);




                if (!string.IsNullOrWhiteSpace(localSystem.errmsg))
                {
                    SaveDeviation(conn, runId, systemCtx, "SYSTEM", "ASSET", "Local system has errormsg", "AVVIK", localSystem.errmsg, null, null, null, null, null, null, null, null);
                }

                if (string.IsNullOrWhiteSpace(localSystem.asset_sf_id))
                {
                    SaveDeviation(conn, runId, systemCtx, "SYSTEM", "ASSET", "Local system missing asset_sf_id", "WARNING", localSystem.errmsg, null, null, null, null, null, null, null, null);
                }
                else
                {
                    var sfSystem = sfSystems.FirstOrDefault(x => string.Equals(x.Id, localSystem.asset_sf_id, StringComparison.OrdinalIgnoreCase));

                    if (sfSystem is null)
                    {
                        SaveDeviation(conn, runId, systemCtx, "SYSTEM", "ASSET", "Local system has asset_sf_id, but system not found in SF for building/location", "AVVIK", localSystem.errmsg, null, null, null, null, null, null, null, null);
                    }
                }

                antall = ProcessComponentsForSystem(conn, oracleConn, sfToken, ocpKey, apiUrl, oracleSystem, localSystem, localComponents, sfComponents, systemCtx, runId);
                SaveSystemStatus(conn, runId, systemCtx, "OK", antall);
            }

            foreach (var localSystem in localSystems)
            {

                if (!oracleSystemIds.Contains(localSystem.asset_id))
                {

                    var extraCtx = CloneContext(ctx);
                    extraCtx.system_asset_id = localSystem.asset_id;
                    extraCtx.system_sf_id = localSystem.asset_sf_id;
                    extraCtx.system_name = localSystem.Name;

                    SaveSystemStatus(conn, runId, extraCtx, "AVVIK", antall);
                    SaveDeviation(conn, runId, extraCtx, "SYSTEM", "ASSET", "Local system exists, but was not found in Oracle", "AVVIK", localSystem.errmsg, null, null, null, null, null, null, null, null);

                }

            }

            foreach (var sfSystem in sfSystems)
            {

                bool existsLocal = localSystems.Any(x => string.Equals(x.asset_sf_id, sfSystem.Id, StringComparison.OrdinalIgnoreCase));

                if (!existsLocal)
                {

                    var sfCtx = CloneContext(ctx);
                    sfCtx.system_sf_id = sfSystem.Id;
                    sfCtx.system_name = sfSystem.Name;

                    string ownerUpn = LookupOwnerUpn(conn, sfSystem.OwnerId);
                    SaveDeviation(conn, runId, sfCtx, "SYSTEM", "ASSET", "SF system exists, but was not found in local repository", "AVVIK", null, null, null, null, null, null, sfSystem.CreatedByUsername, sfSystem.LastModifiedByUsername, ownerUpn);

                }

            }

        }
        private class AttributeCountResult
        {
            public int OracleAttributeCount { get; set; }
            public int LocalAttributeCount { get; set; }
            public int SfAttributeCount { get; set; }
        }

        private class SystemCountResult
        {
            public int OracleComponentCount { get; set; }
            public int LocalComponentCount { get; set; }
            public int SfComponentCount { get; set; }

            public int OracleAttributeCount { get; set; }
            public int LocalAttributeCount { get; set; }
            public int SfAttributeCount { get; set; }
        }
        private static SystemCountResult ProcessComponentsForSystem(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl, object oracleSystem, LocalAsset localSystem, List<LocalAsset> localComponents, List<SfAsset> sfComponents, DeviationContext systemCtx, string runId)
        {
            var sysCount = new SystemCountResult();
            string oracleSystemId = GetObjStr(oracleSystem, "Asset_Row_ID");
            var oracleComponents = sfAssets.GetAssetLevel2FromOracle(oracleConn, oracleSystemId);

            if (oracleComponents is null)
                oracleComponents = new List<sfAssets.OracleAssetLevel2>();

            var oracleComponentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var oracleComponent in oracleComponents)
            {

                UpdateHeartbeat(conn, runId);

                string oracleComponentId = GetObjStr(oracleComponent, "Assetlevel2rowid");
                string oracleComponentName = FirstNonEmpty(GetObjStr(oracleComponent, "ProduktLevel2"), GetObjStr(oracleComponent, "Asset_Num"), GetObjStr(oracleComponent, "asset_num"));

                if (string.IsNullOrWhiteSpace(oracleComponentId))
                    continue;

                oracleComponentIds.Add(oracleComponentId);

                var componentCtx = CloneContext(systemCtx);
                componentCtx.component_asset_id = oracleComponentId;
                componentCtx.component_name = oracleComponentName;

                var localComponent = localComponents.FirstOrDefault(x => string.Equals(x.asset_id, oracleComponentId, StringComparison.OrdinalIgnoreCase));

                if (localComponent is null)
                {
                    SaveDeviation(conn, runId, componentCtx, "COMPONENT", "ASSET", "Oracle component missing in local repository", "WARNING", null, null, null, null, null, null, null, null, null);
                    continue;
                }

                componentCtx.component_sf_id = localComponent.asset_sf_id;
                componentCtx.component_name = FirstNonEmpty(localComponent.Name, oracleComponentName);

                if (!string.IsNullOrWhiteSpace(localComponent.errmsg))
                {
                    SaveDeviation(conn, runId, componentCtx, "COMPONENT", "ASSET", "Local component has errormsg", "AVVIK", localComponent.errmsg, null, null, null, null, null, null, null, null);
                }

                if (string.IsNullOrWhiteSpace(localComponent.asset_sf_id))
                {
                    SaveDeviation(conn, runId, componentCtx, "COMPONENT", "ASSET", "Local component missing asset_sf_id", "WARNING", localComponent.errmsg, null, null, null, null, null, null, null, null);
                    continue;
                }

                var sfComponent = sfComponents.FirstOrDefault(x => string.Equals(x.Id, localComponent.asset_sf_id, StringComparison.OrdinalIgnoreCase));

                if (sfComponent is null)
                {
                    SaveDeviation(conn, runId, componentCtx, "COMPONENT", "ASSET", "Local component has asset_sf_id, but component not found in SF for building/location", "AVVIK", localComponent.errmsg, null, null, null, null, null, null, null, null);
                    continue;
                }

                var AttCount = ProcessAttributesForComponent(conn, oracleConn, sfToken, ocpKey, apiUrl, localComponent, componentCtx, runId);
                sysCount.SfAttributeCount += AttCount.SfAttributeCount;
                sysCount.LocalComponentCount += AttCount.LocalAttributeCount;
                sysCount.OracleComponentCount += AttCount.OracleAttributeCount;
            }

            sysCount.LocalComponentCount = localComponents.Count;
            sysCount.OracleComponentCount = oracleComponents.Count;
            sysCount.SfComponentCount = sfComponents.Count;

            var localChildrenForSystem = localComponents.Where(x => string.Equals(x.ParentID, localSystem.asset_sf_id, StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var localComp in localChildrenForSystem)
            {

                if (!oracleComponentIds.Contains(localComp.asset_id))
                {

                    var extraCtx = CloneContext(systemCtx);
                    extraCtx.component_asset_id = localComp.asset_id;
                    extraCtx.component_sf_id = localComp.asset_sf_id;
                    extraCtx.component_name = localComp.Name;

                    SaveDeviation(conn, runId, extraCtx, "COMPONENT", "ASSET", "Local component exists, but was not found in Oracle", "AVVIK", localComp.errmsg, null, null, null, null, null, null, null, null);

                }

            }
            return sysCount;
        }

        private static AttributeCountResult ProcessAttributesForComponent(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl, LocalAsset localComponent, DeviationContext componentCtx, string runId)
        {
            var attCount = new AttributeCountResult();
            var oracleAttrs = Attribute.GetTechInfoFromOracle(oracleConn, localComponent.asset_id);

            if (oracleAttrs is null)
                oracleAttrs = new List<Attribute.TechInfoRow>();

            var localAttrs = GetLocalTechInfoRowsForComponent(conn, localComponent.asset_sf_id);
            var sfAttrs = GetSfAttributesForComponent(sfToken, ocpKey, apiUrl, localComponent.asset_sf_id);

            attCount.OracleAttributeCount = oracleAttrs.Count;
            attCount.LocalAttributeCount = localAttrs.Count;
            attCount.SfAttributeCount = sfAttrs.Count;

            var oracleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var oracleAttr in oracleAttrs)
            {

                if (string.IsNullOrWhiteSpace(oracleAttr.desc) || oracleAttr.desc.Trim().ToLowerInvariant() == "blank")
                    continue;

                oracleIds.Add(oracleAttr.row_id);

                var localAttr = localAttrs.FirstOrDefault(x => string.Equals(x.row_id, oracleAttr.row_id, StringComparison.OrdinalIgnoreCase));
                var sfAttr = sfAttrs.FirstOrDefault(x => string.Equals(CleanValue(x.AttributeName), CleanValue(oracleAttr.name), StringComparison.OrdinalIgnoreCase));

                string action = null;
                string reason = null;
                string err = null;

                if (PickAttributeDeviationReason(oracleAttr, localAttr, sfAttr, ref action, ref reason, ref err))
                {

                    SaveDeviation(conn, runId, componentCtx, "ATTRIBUTE", "TECHINFO", reason, action, err, oracleAttr.row_id, sfAttr is null ? localAttr is null ? null : localAttr.sf_tech_id : sfAttr.Id, oracleAttr.name, oracleAttr.desc, localAttr is null ? null : localAttr.desc, sfAttr is null ? null : sfAttr.AttributeValue, sfAttr is null ? null : sfAttr.CreatedByUsername, sfAttr is null ? null : sfAttr.LastModifiedByUsername);

                }

            }

            foreach (var localAttr in localAttrs)
            {

                if (!oracleIds.Contains(localAttr.row_id))
                {

                    SaveDeviation(conn, runId, componentCtx, "ATTRIBUTE", "TECHINFO", "Local attribute exists, but was not found in Oracle", "AVVIK", localAttr.errormsg, localAttr.row_id, localAttr.sf_tech_id, localAttr.name, null, localAttr.desc, null, null, null);

                }

            }

            foreach (var sfAttr in sfAttrs)
            {

                bool existsLocal = localAttrs.Any(x => string.Equals(x.sf_tech_id, sfAttr.Id, StringComparison.OrdinalIgnoreCase));

                if (!existsLocal)
                {

                    SaveDeviation(conn, runId, componentCtx, "ATTRIBUTE", "TECHINFO", "SF attribute exists, but was not found in local repository", "AVVIK", null, null, sfAttr.Id, sfAttr.AttributeName, null, null, sfAttr.AttributeValue, sfAttr.CreatedByUsername, sfAttr.LastModifiedByUsername);

                }

            }
            return attCount;
        }

        private static bool PickAttributeDeviationReason(Attribute.TechInfoRow oracleAttr, Attribute.TechInfoRow localAttr, SfAttribute sfAttr, ref string action, ref string reason, ref string errormsg)
        {

            action = null;
            reason = null;
            errormsg = null;

            if (localAttr is null)
            {
                action = "WARNING";
                reason = "Oracle attribute missing in local repository";
                return true;
            }

            if (!string.IsNullOrWhiteSpace(localAttr.errormsg))
            {
                action = "AVVIK";
                reason = "Local attribute has errormsg";
                errormsg = localAttr.errormsg;
                return true;
            }

            if (!string.Equals(CleanValue(localAttr.desc), CleanValue(oracleAttr.desc), StringComparison.Ordinal))
            {
                action = "UPDATE-AVVIK";
                reason = "Local attribute value differs from Oracle";
                return true;
            }

            if (sfAttr is null)
            {
                action = "WARNING";
                reason = "Attribute exists in Oracle/local repository, but not in SF";
                return true;
            }

            if (string.IsNullOrWhiteSpace(localAttr.sf_tech_id))
            {
                action = "WARNING";
                reason = "Local attribute missing sf_tech_id";
                return true;
            }

            if (!string.Equals(localAttr.sf_tech_id, sfAttr.Id, StringComparison.OrdinalIgnoreCase))
            {
                action = "AVVIK";
                reason = "Local sf_tech_id differs from SF matching attribute id";
                return true;
            }

            if (!string.Equals(CleanValue(oracleAttr.desc), CleanValue(sfAttr.AttributeValue), StringComparison.Ordinal))
            {
                action = "AVVIK";
                reason = "SF attribute value differs from Oracle";
                return true;
            }

            return false;

        }

        private static void ProcessOracleComponentsWithoutLocalSystem(SqlConnection conn, OracleConnection oracleConn, object oracleSystem, DeviationContext systemCtx, string runId)
        {

            string oracleSystemId = GetObjStr(oracleSystem, "Asset_Row_ID");
            if (string.IsNullOrWhiteSpace(oracleSystemId))
                return;

            var components = sfAssets.GetAssetLevel2FromOracle(oracleConn, oracleSystemId);
            if (components is null)
                return;

            foreach (var c in components)
            {

                var componentCtx = CloneContext(systemCtx);
                componentCtx.component_asset_id = GetObjStr(c, "Asset_Row_ID");
                componentCtx.component_name = FirstNonEmpty(GetObjStr(c, "Name"), GetObjStr(c, "Asset_Num"), GetObjStr(c, "asset_num"));

                SaveDeviation(conn, runId, componentCtx, "COMPONENT", "ASSET", "Oracle component belongs to Oracle system that is missing in local repository", "WARNING", null, null, null, null, null, null, null, null, null);

            }

        }

        private static List<ByggItem> GetBygg(SqlConnection conn)
        {

            var result = new List<ByggItem>();

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"SELECT
    bygg_row_id,
    bygg_sf_id,
    externalid AS bygg_navn,
    TRIM(ISNULL(StreetName,'') + ' ' + ISNULL(PostalCode,'') + ' ' + ISNULL(City,'')) AS bygg_adresse
 FROM tbl_sf_Bygg
 WHERE bygg_sf_id IS NOT NULL
   AND TRIM(CAST(bygg_sf_id AS VARCHAR(MAX))) <> ''
   AND CAST(bygg_sf_id AS VARCHAR(MAX)) LIKE '131%'
   and bygg_sf_id in (select distinct locationid from tbl_sf_ContractLineItems)
 ORDER BY externalid COLLATE Latin1_General_CI_AS, City COLLATE Latin1_General_CI_AS, StreetName COLLATE Latin1_General_CI_AS, PostalCode;";

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        result.Add(new ByggItem()
                        {
                            bygg_row_id = DbStr(r, "bygg_row_id"),
                            bygg_sf_id = DbStr(r, "bygg_sf_id"),
                            bygg_navn = DbStr(r, "bygg_navn"),
                            bygg_adresse = DbStr(r, "bygg_adresse")
                        });
                }

            }

            return result;

        }

        private static List<LocalAsset> GetLocalAssetsForBygg(SqlConnection conn, string byggSfId)
        {

            var result = new List<LocalAsset>();

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = $@"SELECT
    asset_id,
    Name,
    Type__c,
    ParentID,
    LocationId,
    asset_sf_id,
    errmsg
 FROM {LocalAssetTable}
 WHERE 
      LocationId = @bygg_sf_id
   OR ParentID IN (
        SELECT asset_sf_id
        FROM {LocalAssetTable}
        WHERE LocationId = @bygg_sf_id
          AND Type__c = 'System'
   )
 ORDER BY Type__c, Name;";

                cmd.Parameters.AddWithValue("@bygg_sf_id", byggSfId);

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        result.Add(new LocalAsset()
                        {
                            asset_id = DbStr(r, "asset_id"),
                            Name = DbStr(r, "Name"),
                            Type__c = DbStr(r, "Type__c"),
                            ParentID = DbStr(r, "ParentID"),
                            LocationId = DbStr(r, "LocationId"),
                            asset_sf_id = DbStr(r, "asset_sf_id"),
                            errmsg = DbStr(r, "errmsg")
                        });
                }

            }

            return result;

        }

        private static List<SfAsset> GetSfAssetsForBygg(string sfToken, string ocpKey, string apiUrl, string byggSfId)
        {

            var result = new List<SfAsset>();

            if (string.IsNullOrWhiteSpace(byggSfId))
                return result;

            var systems = QuerySfAssetsPaged(sfToken, ocpKey, apiUrl, $"LocationId = '{EscapeSoql(byggSfId)}' AND Type__c = 'System'");

            result.AddRange(systems);

            foreach (var sys in systems)
            {

                var components = QuerySfAssetsPaged(sfToken, ocpKey, apiUrl, $"ParentId = '{EscapeSoql(sys.Id)}' AND Type__c = 'Component'");

                LogHelper.WriteLine($"SF system {sys.Name} ({sys.Id}) -> components={components.Count}");

                result.AddRange(components);

            }

            return result;

        }

        private static List<SfAsset> QuerySfAssetsPaged(string sfToken, string ocpKey, string apiUrl, string baseWhere)
        {

            var result = new List<SfAsset>();
            string baseUrl = NormalizeBaseUrl(apiUrl);
            string lastId = null;
            int batchSize = 2000;

            do
            {
                string whereClause = baseWhere;

                if (!string.IsNullOrWhiteSpace(lastId))
                {
                    whereClause += $" AND Id > '{EscapeSoql(lastId)}'";
                }

                string soql = $@"SELECT
    Id,
    Name,
    Type__c,
    ParentId,
    LocationId,
    SerialNumber,
    InstallDate,
    OperatingHours__c,
    OwnerId,
    AccountId,
    Description,
    BusinessSegment__c,
    Condition__c,
    ConditionNote__c,
    Manufacturer__c,
    ServedArea__c,
    Product2Id,
    CreatedBy.Username,
    LastModifiedBy.Username
 FROM Asset
 WHERE {whereClause}
 ORDER BY Id
 LIMIT {batchSize}";

                string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                    client.DefaultRequestHeaders.Add("Authorization", sfToken);

                    var resp = client.GetAsync(url).GetAwaiter().GetResult();
                    string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!resp.IsSuccessStatusCode)
                    {
                        // Auth-feil (typisk utløpt token) MÅ kaste - ellers tolkes en tom
                        // respons som "finnes ikke i SF" og alt feilrapporteres som mangler.
                        if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized || resp.StatusCode == System.Net.HttpStatusCode.Forbidden)
                        {
                            throw new Exception($"SF-autentisering feilet ({(int)resp.StatusCode}) - token sannsynligvis utløpt. Response={json}");
                        }
                        LogHelper.WriteLine($"QuerySfAssetsPaged failed. where={whereClause}. Response={json}");
                        break;
                    }

                    var root = JObject.Parse(json);
                    JArray records = root["records"] as JArray;

                    if (records is null || records.Count == 0)
                        break;

                    foreach (JObject rec in records)
                    {
                        SfAsset @init = new SfAsset();
                        result.Add((@init.Id = rec["Id"]?.ToString(), @init.Name = rec["Name"]?.ToString(), @init.Type__c = rec["Type__c"]?.ToString(), @init.ParentId = rec["ParentId"]?.ToString(), @init.LocationId = rec["LocationId"]?.ToString(), @init.SerialNumber = rec["SerialNumber"]?.ToString(), @init.InstallDate = rec["InstallDate"]?.ToString(), @init.OperatingHours__c = rec["OperatingHours__c"]?.ToString(), @init.OwnerId = rec["OwnerId"]?.ToString(), @init.AccountId = rec["AccountId"]?.ToString(), @init.Description = rec["Description"]?.ToString(), @init.BusinessSegment__c = rec["BusinessSegment__c"]?.ToString(), @init.Condition__c = rec["Condition__c"]?.ToString(), @init.ConditionNote__c = rec["ConditionNote__c"]?.ToString(), @init.Manufacturer__c = rec["Manufacturer__c"]?.ToString(), @init.ServedArea__c = rec["ServedArea__c"]?.ToString(), @init.Product2Id = rec["Product2Id"]?.ToString(), @init.CreatedByUsername = GetNestedStr(rec, "CreatedBy", "Username"), @init.LastModifiedByUsername = GetNestedStr(rec, "LastModifiedBy", "Username"), @init).@init);
                    }

                    lastId = records.Last["Id"]?.ToString();

                    if (records.Count < batchSize)
                        break;

                }
            }

            while (true);

            return result;

        }

        private static List<SfAttribute> GetSfAttributesForComponent(string sfToken, string ocpKey, string apiUrl, string componentSfId)
        {

            var result = new List<SfAttribute>();

            if (string.IsNullOrWhiteSpace(componentSfId))
                return result;

            string baseUrl = NormalizeBaseUrl(apiUrl);
            string safeId = EscapeSoql(componentSfId);

            string soql = $@"SELECT
    Id,
    AssetId,
    AttributeName,
    AttributeValue,
    AttributeDefinitionId,
    CreatedBy.Username,
    CreatedBy.Name,
    LastModifiedBy.Username,
    LastModifiedBy.Name
 FROM AssetAttribute
 WHERE AssetId = '{safeId}'";

            string url = $"{baseUrl}/query?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Add("Authorization", sfToken);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();
                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized || resp.StatusCode == System.Net.HttpStatusCode.Forbidden)
                    {
                        throw new Exception($"SF-autentisering feilet ({(int)resp.StatusCode}) - token sannsynligvis utløpt. Response={json}");
                    }
                    LogHelper.WriteLine($"GetSfAttributesForComponent failed componentSfId={componentSfId}: {json}");
                    return result;
                }

                var root = JObject.Parse(json);
                JArray records = root["records"] as JArray;

                if (records is not null)
                {
                    foreach (JObject rec in records)
                    {
                        SfAttribute @init = new SfAttribute();
                        result.Add((@init.Id = rec["Id"]?.ToString(), @init.AssetId = rec["AssetId"]?.ToString(), @init.AttributeName = rec["AttributeName"]?.ToString(), @init.AttributeValue = rec["AttributeValue"]?.ToString(), @init.AttributeDefinitionId = rec["AttributeDefinitionId"]?.ToString(), @init.CreatedByUsername = GetNestedStr(rec, "CreatedBy", "Username"), @init.CreatedByName = GetNestedStr(rec, "CreatedBy", "Name"), @init.LastModifiedByUsername = GetNestedStr(rec, "LastModifiedBy", "Username"), @init.LastModifiedByName = GetNestedStr(rec, "LastModifiedBy", "Name"), @init).@init);
                    }
                }

            }

            return result;

        }

        private static List<Attribute.TechInfoRow> GetLocalTechInfoRowsForComponent(SqlConnection conn, string componentSfId)
        {

            var result = new List<Attribute.TechInfoRow>();

            try
            {
                using (var cmd = conn.CreateCommand())
                {

                    cmd.CommandText = @"SELECT
    row_id,
    parent_id,
    typen,
    type_cd,
    qty,
    part_num_,
    [desc],
    name,
    prodid,
    sf_tech_id,
    ExternalId,
    sf_parent_assetid,
    errormsg
 FROM tbl_sf_techinfo
 WHERE sf_parent_assetid = @sf_parent_assetid
 ORDER BY CAST(name AS VARCHAR(MAX));";

                    cmd.Parameters.AddWithValue("@sf_parent_assetid", componentSfId);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                            result.Add(new Attribute.TechInfoRow()
                            {
                                row_id = DbStr(r, "row_id"),
                                parent_id = DbStr(r, "parent_id"),
                                typen = DbStr(r, "typen"),
                                type_cd = DbStr(r, "type_cd"),
                                qty = DbObj(r, "qty"),
                                part_num_ = DbStr(r, "part_num_"),
                                desc = DbStr(r, "[desc]"),
                                name = DbStr(r, "name"),
                                prodid = DbStr(r, "prodid"),
                                sf_tech_id = DbStr(r, "sf_tech_id"),
                                sf_parent_assetid = DbStr(r, "sf_parent_assetid"),
                                errormsg = DbStr(r, "errormsg")
                            });
                    }

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"⚠️ GetLocalTechInfoRowsForComponent failed for componentSfId={componentSfId}: {ex.Message}");
            }

            return result;

        }

        private static void SaveSystemStatus(SqlConnection conn, string runId, DeviationContext ctx, string status, SystemCountResult counts)
        {

            if (string.IsNullOrWhiteSpace(ctx.system_asset_id))
                return;

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"MERGE tbl_sf_cleanup_system_status AS tgt
USING (SELECT
    @run_id AS run_id,
    @bygg_row_id AS bygg_row_id,
    @bygg_sf_id AS bygg_sf_id,
    @bygg_navn AS bygg_navn,
    @bygg_adresse AS bygg_adresse,
    @system_asset_id AS system_asset_id,
    @system_sf_id AS system_sf_id,
    @system_name AS system_name,
    @status AS status,
    @oracle_component_count AS avvik_count,
    @local_component_count AS oracle_component_count,
    @sf_component_count AS local_component_count,
    @oracle_attribute_count AS sf_component_count,
    @local_attribute_count AS oracle_attribute_count,
    @sf_attribute_count AS local_attribute_count,
    COALESCE((SELECT avvik_count FROM tbl_sf_cleanup_system_status WHERE run_id = @run_id AND system_asset_id = @system_asset_id), 0) AS sf_attribute_count,
    SYSUTCDATETIME() AS createdt
) AS src
ON tgt.run_id = src.run_id AND tgt.system_asset_id = src.system_asset_id
WHEN MATCHED THEN UPDATE SET
    bygg_row_id = src.bygg_row_id,
    bygg_sf_id = src.bygg_sf_id,
    bygg_navn = src.bygg_navn,
    bygg_adresse = src.bygg_adresse,
    system_sf_id = src.system_sf_id,
    system_name = src.system_name,
    status = src.status,
    avvik_count = src.avvik_count,
    oracle_component_count = src.oracle_component_count,
    local_component_count = src.local_component_count,
    sf_component_count = src.sf_component_count,
    oracle_attribute_count = src.oracle_attribute_count,
    local_attribute_count = src.local_attribute_count,
    sf_attribute_count = src.sf_attribute_count,
    createdt = src.createdt
WHEN NOT MATCHED THEN INSERT (
    run_id,
    bygg_row_id,
    bygg_sf_id,
    bygg_navn,
    bygg_adresse,
    system_asset_id,
    system_sf_id,
    system_name,
    status,
    avvik_count,
    oracle_component_count,
    local_component_count,
    sf_component_count,
    oracle_attribute_count,
    local_attribute_count,
    sf_attribute_count,
    createdt
) VALUES (
    src.run_id,
    src.bygg_row_id,
    src.bygg_sf_id,
    src.bygg_navn,
    src.bygg_adresse,
    src.system_asset_id,
    src.system_sf_id,
    src.system_name,
    src.status,
    src.avvik_count,
    src.oracle_component_count,
    src.local_component_count,
    src.sf_component_count,
    src.oracle_attribute_count,
    src.local_attribute_count,
    src.sf_attribute_count,
    src.createdt
);";

                cmd.Parameters.AddWithValue("@run_id", DbVal(runId));
                cmd.Parameters.AddWithValue("@bygg_row_id", DbVal(ctx.bygg_row_id));
                cmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(ctx.bygg_sf_id));
                cmd.Parameters.AddWithValue("@bygg_navn", DbVal(ctx.bygg_navn));
                cmd.Parameters.AddWithValue("@bygg_adresse", DbVal(ctx.bygg_adresse));
                cmd.Parameters.AddWithValue("@system_asset_id", DbVal(ctx.system_asset_id));
                cmd.Parameters.AddWithValue("@system_sf_id", DbVal(ctx.system_sf_id));
                cmd.Parameters.AddWithValue("@system_name", DbVal(ctx.system_name));
                cmd.Parameters.AddWithValue("@status", DbVal(status));
                cmd.Parameters.AddWithValue("@oracle_component_count", counts.OracleComponentCount);
                cmd.Parameters.AddWithValue("@local_component_count", counts.LocalComponentCount);
                cmd.Parameters.AddWithValue("@sf_component_count", counts.SfComponentCount);
                cmd.Parameters.AddWithValue("@oracle_attribute_count", counts.OracleAttributeCount);
                cmd.Parameters.AddWithValue("@local_attribute_count", counts.LocalAttributeCount);
                cmd.Parameters.AddWithValue("@sf_attribute_count", counts.SfAttributeCount);
                cmd.ExecuteNonQuery();

            }

        }

        private static void MarkSystemHasAvvik(SqlConnection conn, string runId, DeviationContext ctx)
        {

            if (string.IsNullOrWhiteSpace(ctx.system_asset_id))
                return;

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"UPDATE tbl_sf_cleanup_system_status
 SET status = 'AVVIK',
     avvik_count = avvik_count + 1
 WHERE run_id = @run_id
   AND system_asset_id = @system_asset_id;";

                cmd.Parameters.AddWithValue("@run_id", DbVal(runId));
                cmd.Parameters.AddWithValue("@system_asset_id", DbVal(ctx.system_asset_id));

                cmd.ExecuteNonQuery();

            }

        }

        private static void SaveDeviation(SqlConnection conn, string runId, DeviationContext ctx, string level, string sourceArea, string reason, string action, string errormsg, string attributeRowId, string sfTechId, string attributeName, string oracleValue, string localValue, string sfValue, string createdBy = null, string lastModifiedBy = null, string owner = null)
        {

            string deviationKey = BuildDeviationKey(ctx, level, sourceArea, reason, attributeRowId, sfTechId, attributeName);

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"IF NOT EXISTS (SELECT 1 FROM tbl_sf_cleanup_avvik WHERE run_id = @run_id AND deviation_key = @deviation_key)
INSERT INTO tbl_sf_cleanup_avvik (
    run_id,
    deviation_key,
    is_current,
    level,
    source_area,
    bygg_row_id,
    bygg_sf_id,
    bygg_navn,
    bygg_adresse,
    system_asset_id,
    system_sf_id,
    system_name,
    component_asset_id,
    component_sf_id,
    component_name,
    attribute_row_id,
    sf_tech_id,
    attribute_name,
    oracle_value,
    local_value,
    sf_value,
    reason,
    action,
    errormsg,
    created_by,
    last_modified_by,
    owner
) VALUES (
    @run_id,
    @deviation_key,
    1,
    @level,
    @source_area,
    @bygg_row_id,
    @bygg_sf_id,
    @bygg_navn,
    @bygg_adresse,
    @system_asset_id,
    @system_sf_id,
    @system_name,
    @component_asset_id,
    @component_sf_id,
    @component_name,
    @attribute_row_id,
    @sf_tech_id,
    @attribute_name,
    @oracle_value,
    @local_value,
    @sf_value,
    @reason,
    @action,
    @errormsg,
    @created_by,
    @last_modified_by,
    @owner
);";

                cmd.Parameters.AddWithValue("@run_id", DbVal(runId));
                cmd.Parameters.AddWithValue("@deviation_key", DbVal(deviationKey));
                cmd.Parameters.AddWithValue("@level", DbVal(level));
                cmd.Parameters.AddWithValue("@source_area", DbVal(sourceArea));
                cmd.Parameters.AddWithValue("@bygg_row_id", DbVal(ctx.bygg_row_id));
                cmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(ctx.bygg_sf_id));
                cmd.Parameters.AddWithValue("@bygg_navn", DbVal(ctx.bygg_navn));
                cmd.Parameters.AddWithValue("@bygg_adresse", DbVal(ctx.bygg_adresse));
                cmd.Parameters.AddWithValue("@system_asset_id", DbVal(ctx.system_asset_id));
                cmd.Parameters.AddWithValue("@system_sf_id", DbVal(ctx.system_sf_id));
                cmd.Parameters.AddWithValue("@system_name", DbVal(ctx.system_name));
                cmd.Parameters.AddWithValue("@component_asset_id", DbVal(ctx.component_asset_id));
                cmd.Parameters.AddWithValue("@component_sf_id", DbVal(ctx.component_sf_id));
                cmd.Parameters.AddWithValue("@component_name", DbVal(ctx.component_name));
                cmd.Parameters.AddWithValue("@attribute_row_id", DbVal(attributeRowId));
                cmd.Parameters.AddWithValue("@sf_tech_id", DbVal(sfTechId));
                cmd.Parameters.AddWithValue("@attribute_name", DbVal(attributeName));
                cmd.Parameters.AddWithValue("@oracle_value", DbVal(oracleValue));
                cmd.Parameters.AddWithValue("@local_value", DbVal(localValue));
                cmd.Parameters.AddWithValue("@sf_value", DbVal(sfValue));
                cmd.Parameters.AddWithValue("@reason", DbVal(reason));
                cmd.Parameters.AddWithValue("@action", DbVal(action));
                cmd.Parameters.AddWithValue("@errormsg", DbVal(errormsg));
                cmd.Parameters.AddWithValue("@created_by", DbVal(createdBy));
                cmd.Parameters.AddWithValue("@last_modified_by", DbVal(lastModifiedBy));
                cmd.Parameters.AddWithValue("@owner", DbVal(owner));

                cmd.ExecuteNonQuery();

            }

            MarkSystemHasAvvik(conn, runId, ctx);

        }

        public static void GenerateReport(SqlConnection conn, string runId)
        {

            LogHelper.WriteLine("");
            LogHelper.WriteLine("============================================================");
            LogHelper.WriteLine($"CleanUp Report - RunId: {runId}");
            LogHelper.WriteLine("============================================================");

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"SELECT CAST(level AS VARCHAR(MAX)) AS level, CAST(source_area AS VARCHAR(MAX)) AS source_area, CAST(action AS VARCHAR(MAX)) AS action, CAST(reason AS VARCHAR(MAX)) AS reason, COUNT(*) AS cnt
 FROM tbl_sf_cleanup_avvik
 WHERE run_id = @run_id
 GROUP BY CAST(level AS VARCHAR(MAX)), CAST(source_area AS VARCHAR(MAX)), CAST(action AS VARCHAR(MAX)), CAST(reason AS VARCHAR(MAX))
 ORDER BY CAST(level AS VARCHAR(MAX)), CAST(source_area AS VARCHAR(MAX)), CAST(action AS VARCHAR(MAX)), cnt DESC;";

                cmd.Parameters.AddWithValue("@run_id", runId);

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        LogHelper.WriteLine($"{DbStr(r, "level"),-12} {DbStr(r, "source_area"),-12} {DbStr(r, "action"),-10} {DbStr(r, "reason"),-85} {r["cnt"],5}");
                }

            }

            LogHelper.WriteLine("============================================================");

        }

        public static string GenerateReportCsv(SqlConnection conn, string runId, string outputFolder)
        {

            if (string.IsNullOrWhiteSpace(outputFolder))
            {
                outputFolder = AppDomain.CurrentDomain.BaseDirectory;
            }

            if (!Directory.Exists(outputFolder))
            {
                Directory.CreateDirectory(outputFolder);
            }

            string safeRunId = runId.Replace("-", "");
            string filePath = Path.Combine(outputFolder, $"cleanup_avvik_{DateTime.Now:yyyyMMdd_HHmmss}_{safeRunId}.csv");

            using (var writer = new StreamWriter(filePath, false, new UTF8Encoding(true)))
            {

                writer.WriteLine(string.Join(";", new[] { "ByggNavn", "ByggAdresse", "ByggRowId", "ByggSfId", "SystemStatus", "SystemAvvikCount", "OracleComponentCount", "LocalComponentCount", "SfComponentCount", "OracleAttributeCount", "LocalAttributeCount", "SfAttributeCount", "SystemNavn", "SystemAssetId", "SystemSfId", "ComponentNavn", "ComponentAssetId", "ComponentSfId", "AttributeNavn", "AttributeRowId", "SfTechId", "Level", "SourceArea", "Action", "Reason", "OracleValue", "LocalValue", "SfValue", "ErrorMsg", "CreatedBy", "LastModifiedBy", "CreatedDt", "RunId" }));
                using (var cmd = conn.CreateCommand())
                {

                    cmd.CommandText = @"SELECT *
FROM (
    SELECT
        s.bygg_navn,
        s.bygg_adresse,
        s.bygg_row_id,
        s.bygg_sf_id,
        s.status AS system_status,
        s.avvik_count AS system_avvik_count,

        s.oracle_component_count,
        s.local_component_count,
        s.sf_component_count,
        s.oracle_attribute_count,
        s.local_attribute_count,
        s.sf_attribute_count,

        s.system_name,
        s.system_asset_id,
        s.system_sf_id,
        NULL AS component_name,
        NULL AS component_asset_id,
        NULL AS component_sf_id,
        NULL AS attribute_name,
        NULL AS attribute_row_id,
        NULL AS sf_tech_id,
        'SYSTEM' AS level,
        'ASSET' AS source_area,
        NULL AS action,
        CASE WHEN CAST(s.status AS VARCHAR(MAX)) = 'OK' THEN 'System OK' ELSE 'System has deviations' END AS reason,
        NULL AS oracle_value,
        NULL AS local_value,
        NULL AS sf_value,
        NULL AS errormsg,
        NULL AS created_by,
        NULL AS last_modified_by,
        s.createdt,
        s.run_id
    FROM tbl_sf_cleanup_system_status s
    WHERE s.run_id = @run_id

    UNION ALL

    SELECT
        a.bygg_navn,
        a.bygg_adresse,
        a.bygg_row_id,
        a.bygg_sf_id,
        COALESCE(s.status, CASE WHEN CAST(a.action AS VARCHAR(MAX)) = 'AVVIK' THEN 'AVVIK' ELSE 'WARNING' END) AS system_status,
        COALESCE(s.avvik_count, 0) AS system_avvik_count,

        COALESCE(s.oracle_component_count, 0) AS oracle_component_count,
        COALESCE(s.local_component_count, 0) AS local_component_count,
        COALESCE(s.sf_component_count, 0) AS sf_component_count,
        COALESCE(s.oracle_attribute_count, 0) AS oracle_attribute_count,
        COALESCE(s.local_attribute_count, 0) AS local_attribute_count,
        COALESCE(s.sf_attribute_count, 0) AS sf_attribute_count,

        a.system_name,
        a.system_asset_id,
        a.system_sf_id,
        a.component_name,
        a.component_asset_id,
        a.component_sf_id,
        a.attribute_name,
        a.attribute_row_id,
        a.sf_tech_id,
        a.level,
        a.source_area,
        a.action,
        a.reason,
        a.oracle_value,
        a.local_value,
        a.sf_value,
        a.errormsg,
        a.created_by,
        a.last_modified_by,
        a.createdt,
        a.run_id
    FROM tbl_sf_cleanup_avvik a
    LEFT JOIN tbl_sf_cleanup_system_status s
           ON s.run_id = a.run_id
          AND s.system_asset_id = a.system_asset_id
    WHERE a.run_id = @run_id
) x
ORDER BY
    CAST(x.bygg_navn AS VARCHAR(MAX)) COLLATE Latin1_General_CI_AS,
    CAST(x.system_name AS VARCHAR(MAX)) COLLATE Latin1_General_CI_AS,
    CASE CAST(x.level AS VARCHAR(MAX))
        WHEN 'SYSTEM' THEN 1
        WHEN 'COMPONENT' THEN 2
        WHEN 'ATTRIBUTE' THEN 3
        ELSE 9
    END,
    CAST(x.component_name AS VARCHAR(MAX)) COLLATE Latin1_General_CI_AS,
    CAST(x.attribute_name AS VARCHAR(MAX)) COLLATE Latin1_General_CI_AS,
    CAST(x.reason AS VARCHAR(MAX)) COLLATE Latin1_General_CI_AS;";

                    cmd.Parameters.AddWithValue("@run_id", runId);

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                            writer.WriteLine(string.Join(";", new[] { Csv(DbStr(r, "bygg_navn")), Csv(DbStr(r, "bygg_adresse")), Csv(DbStr(r, "bygg_row_id")), Csv(DbStr(r, "bygg_sf_id")), Csv(DbStr(r, "system_status")), Csv(DbStr(r, "system_avvik_count")), Csv(DbStr(r, "oracle_component_count")), Csv(DbStr(r, "local_component_count")), Csv(DbStr(r, "sf_component_count")), Csv(DbStr(r, "oracle_attribute_count")), Csv(DbStr(r, "local_attribute_count")), Csv(DbStr(r, "sf_attribute_count")), Csv(DbStr(r, "system_name")), Csv(DbStr(r, "system_asset_id")), Csv(DbStr(r, "system_sf_id")), Csv(DbStr(r, "component_name")), Csv(DbStr(r, "component_asset_id")), Csv(DbStr(r, "component_sf_id")), Csv(DbStr(r, "attribute_name")), Csv(DbStr(r, "attribute_row_id")), Csv(DbStr(r, "sf_tech_id")), Csv(DbStr(r, "level")), Csv(DbStr(r, "source_area")), Csv(DbStr(r, "action")), Csv(DbStr(r, "reason")), Csv(DbStr(r, "oracle_value")), Csv(DbStr(r, "local_value")), Csv(DbStr(r, "sf_value")), Csv(DbStr(r, "errormsg")), Csv(DbStr(r, "created_by")), Csv(DbStr(r, "last_modified_by")), Csv(DbStr(r, "createdt")), Csv(DbStr(r, "run_id")) }));
                    }

                }

            }

            LogHelper.WriteLine($"CSV report written:  {filePath}");

            return filePath;

        }

        public static string GenerateLatestReport(SqlConnection conn, string outputFolder = null)
        {

            string runId = GetLatestRunId(conn);

            if (string.IsNullOrWhiteSpace(runId))
            {
                LogHelper.WriteLine("No cleanup run found.");
                return null;
            }

            GenerateReport(conn, runId);

            return GenerateReportCsv(conn, runId, outputFolder);

        }

        private static string GetLatestRunId(SqlConnection conn)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT TOP (1) run_id
 FROM tbl_sf_cleanup_run
 ORDER BY startedt DESC;";

                var v = cmd.ExecuteScalar();
                if (v is null || ReferenceEquals(v, DBNull.Value))
                    return null;
                return v.ToString();
            }

        }

        private static string GetRunIdToUse(SqlConnection conn)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"SELECT TOP (1) run_id, status, last_seen
 FROM tbl_sf_cleanup_run
 ORDER BY startedt DESC;";

                using (var r = cmd.ExecuteReader())
                {

                    if (!r.Read())
                        return null;

                    string runId = DbStr(r, "run_id");
                    string status = DbStr(r, "status");
                    string lastSeenText = DbStr(r, "last_seen");

                    if (string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase))
                    {
                        return null;
                    }

                    if (string.Equals(status, "RUNNING", StringComparison.OrdinalIgnoreCase))
                    {

                        DateTime lastSeen;

                        if (DateTime.TryParse(lastSeenText, out lastSeen))
                        {
                            if ((DateTime.Now - lastSeen).TotalMinutes < 10d)
                            {
                                throw new Exception($"Cleanup run {runId} still appears active. Last seen: {lastSeenText}");
                            }
                        }

                    }

                    return runId;

                }

            }

        }

        private static string StartRun(SqlConnection conn)
        {

            string runId = Guid.NewGuid().ToString();

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = @"UPDATE tbl_sf_cleanup_avvik
 SET is_current = 0,
     resolvedt = SYSUTCDATETIME()
 WHERE is_current = 1;";
                cmd.ExecuteNonQuery();

                cmd.CommandText = @"INSERT INTO tbl_sf_cleanup_run (
    run_id,
    startedt,
    last_seen,
    status
) VALUES (
    @run_id,
    SYSUTCDATETIME(),
    SYSUTCDATETIME(),
    'RUNNING'
);";

                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.ExecuteNonQuery();

            }

            return runId;

        }

        private static void EndRun(SqlConnection conn, string runId, string status, string comment = null)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_cleanup_run
 SET endedt = SYSUTCDATETIME(),
     last_seen = SYSUTCDATETIME(),
     status = @status,
     comment = @comment
 WHERE run_id = @run_id;";

                cmd.Parameters.AddWithValue("@status", DbVal(status));
                cmd.Parameters.AddWithValue("@comment", DbVal(comment));
                cmd.Parameters.AddWithValue("@run_id", DbVal(runId));
                cmd.ExecuteNonQuery();
            }

        }

        private static void UpdateHeartbeat(SqlConnection conn, string runId)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_cleanup_run
 SET last_seen = SYSUTCDATETIME()
 WHERE run_id = @run_id;";
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.ExecuteNonQuery();
            }

        }

        private static bool IsByggAlreadyDone(SqlConnection conn, string runId, string byggRowId)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT TOP (1) 1
 FROM tbl_sf_cleanup_bygg_status
 WHERE run_id = @run_id
   AND bygg_row_id = @bygg_row_id
   AND CAST(status AS VARCHAR(MAX)) = 'OK';";
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.Parameters.AddWithValue("@bygg_row_id", byggRowId);
                var v = cmd.ExecuteScalar();
                return v is not null && !ReferenceEquals(v, DBNull.Value);
            }

        }

        private static void MarkByggStarted(SqlConnection conn, string runId, ByggItem bygg)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"MERGE tbl_sf_cleanup_bygg_status AS tgt
USING (SELECT
    @run_id AS run_id,
    @bygg_row_id AS bygg_row_id,
    @bygg_sf_id AS bygg_sf_id,
    @bygg_navn AS bygg_navn,
    'RUNNING' AS status,
    SYSUTCDATETIME() AS startedt,
    CAST(NULL AS DATETIME) AS endedt,
    CAST(NULL AS NVARCHAR(MAX)) AS errormsg
) AS src
ON tgt.run_id = src.run_id AND tgt.bygg_row_id = src.bygg_row_id
WHEN MATCHED THEN UPDATE SET
    bygg_sf_id = src.bygg_sf_id,
    bygg_navn = src.bygg_navn,
    status = src.status,
    startedt = src.startedt,
    endedt = src.endedt,
    errormsg = src.errormsg
WHEN NOT MATCHED THEN INSERT (
    run_id,
    bygg_row_id,
    bygg_sf_id,
    bygg_navn,
    status,
    startedt,
    endedt,
    errormsg
) VALUES (
    src.run_id,
    src.bygg_row_id,
    src.bygg_sf_id,
    src.bygg_navn,
    src.status,
    src.startedt,
    src.endedt,
    src.errormsg
);";
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.Parameters.AddWithValue("@bygg_row_id", DbVal(bygg.bygg_row_id));
                cmd.Parameters.AddWithValue("@bygg_sf_id", DbVal(bygg.bygg_sf_id));
                cmd.Parameters.AddWithValue("@bygg_navn", DbVal(bygg.bygg_navn));
                cmd.ExecuteNonQuery();
            }

        }

        private static void MarkByggDone(SqlConnection conn, string runId, string byggRowId)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_cleanup_bygg_status
 SET status = 'OK',
     endedt = SYSUTCDATETIME(),
     errormsg = NULL
 WHERE run_id = @run_id
   AND bygg_row_id = @bygg_row_id;";
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.Parameters.AddWithValue("@bygg_row_id", byggRowId);
                cmd.ExecuteNonQuery();
            }

        }

        private static void MarkByggFailed(SqlConnection conn, string runId, string byggRowId, string errormsg)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE tbl_sf_cleanup_bygg_status
 SET status = 'FAILED',
     endedt = SYSUTCDATETIME(),
     errormsg = @errormsg
 WHERE run_id = @run_id
   AND bygg_row_id = @bygg_row_id;";
                cmd.Parameters.AddWithValue("@run_id", runId);
                cmd.Parameters.AddWithValue("@bygg_row_id", byggRowId);
                cmd.Parameters.AddWithValue("@errormsg", DbVal(errormsg));
                cmd.ExecuteNonQuery();
            }

        }

        private static string BuildDeviationKey(DeviationContext ctx, string level, string sourceArea, string reason, string attributeRowId, string sfTechId, string attributeName)
        {

            return string.Join("|", new[] { CleanValue(ctx.bygg_row_id), CleanValue(ctx.system_asset_id), CleanValue(ctx.system_sf_id), CleanValue(ctx.component_asset_id), CleanValue(ctx.component_sf_id), CleanValue(attributeRowId), CleanValue(sfTechId), CleanValue(attributeName).ToLowerInvariant(), CleanValue(level), CleanValue(sourceArea), CleanValue(reason).ToLowerInvariant() });

        }

        private static DeviationContext CloneContext(DeviationContext ctx)
        {

            return new DeviationContext()
            {
                bygg_row_id = ctx.bygg_row_id,
                bygg_sf_id = ctx.bygg_sf_id,
                bygg_navn = ctx.bygg_navn,
                bygg_adresse = ctx.bygg_adresse,
                system_asset_id = ctx.system_asset_id,
                system_sf_id = ctx.system_sf_id,
                system_name = ctx.system_name,
                component_asset_id = ctx.component_asset_id,
                component_sf_id = ctx.component_sf_id,
                component_name = ctx.component_name
            };

        }

        private static string NormalizeBaseUrl(string apiUrl)
        {

            string baseUrl = apiUrl.TrimEnd('/');

            if (!baseUrl.EndsWith("/salesforce/v1", StringComparison.OrdinalIgnoreCase))
            {
                baseUrl += "/salesforce/v1";
            }

            return baseUrl;

        }

        private static string GetNestedStr(JObject obj, string parentName, string childName)
        {

            var parent = obj[parentName];
            if (parent is null || parent.Type != JTokenType.Object)
                return null;

            var child = parent[childName];
            if (child is null || child.Type == JTokenType.Null)
                return null;

            return child.ToString();

        }

        private static string GetObjStr(object obj, string propName)
        {

            if (obj is null)
                return null;

            try
            {
                var v = Interaction.CallByName(obj, propName, CallType.Get);
                if (v is null)
                    return null;
                return v.ToString();
            }
            catch
            {
                return null;
            }

        }

        private static string FirstNonEmpty(params string[] values)
        {

            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                    return v;
            }

            return null;

        }

        private static string EscapeSoql(string value)
        {
            if (value is null)
                return "";
            return value.Replace("'", @"\'");
        }

        private static string Csv(string value)
        {

            if (value is null)
                value = "";

            value = value.Replace(Constants.vbCrLf, " ");
            value = value.Replace(Constants.vbCr, " ");
            value = value.Replace(Constants.vbLf, " ");
            value = value.Replace("\"", "\"\"");

            return $"\"{value}\"";

        }

        // === Mapping SF ⇄ Oracle → tbl_sf_asset (Option A: posisjonsmatch ved navnedublett) ===
        // AppConfig.TechvaskMapWrite (skriv vs dry-run) og debug-bygg styres fra appsettings.json ("Techvask").

        // Aktiv run-id for mapping-loggen (settes i Run)
        private static string _runId = null;

        // Aggregerte tellere for hele kjøringen (nullstilles i Run)
        private static int _sumMissingSys;
        private static int _sumTvetydigSys;
        private static int _sumExtraSys;
        private static int _sumMissingComp;
        private static int _sumNoMap;
        private static int _sumExtraComp;

        private class MapRow
        {
            public string asset_id;
            public string asset_sf_id;
            public string Name;
            public string Type__c;
            public string SerialNumber;
            public string InstallDate;
            public string OperatingHours__c;
            public string OwnerId;
            public string LocationId;
            public string AccountId;
            public string Description;
            public string BusinessSegment__c;
            public string Condition__c;
            public string ConditionNote__c;
            public string Manufacturer__c;
            public string ServedArea__c;
            public string ParentID;
            public int level;
        }

        private static string Nz(string s)
        {
            return (s ?? "").Trim();
        }

        private static string CsvCell(string s)
        {
            string v = s ?? "";
            // Erstatt semikolon/linjeskift så CSV-en ikke sprekker
            return v.Replace(";", ",").Replace(Constants.vbCr, " ").Replace(Constants.vbLf, " ");
        }

        /// <summary>
    /// Dumper alle Oracle-systemer/komponenter og alle SF-systemer/komponenter for ett bygg
    /// til én CSV, med alle kandidat-nøkler, slik at mapping kan vurderes visuelt.
    /// </summary>
        private static void DumpAssetsCsv(SqlConnection conn, OracleConnection oracleConn, ByggItem bygg, List<sfAssetsOracle.OracleSystemAsset> oracleSystems, List<SfAsset> sfAll)
        {

            var lines = new List<string>() { "Kilde;Nivå;SystemNavn;Navn;Id;ParentId;PartNum;Produkt;Beskrivelse;SerialNumber;Manufacturer;Condition;AssetId_Oracle;Merknad;SF_Product2Id;SF_ProductCode" };

            // Sett med SF-Id-er som faktisk finnes (for å oppdage foreldreløse local-rader)
            var sfIdSet = new HashSet<string>(sfAll.Select(x => Nz(x.Id)));

            // Produktkatalog: Product2Id → ProductCode (for å se om katalogen skiller produkter)
            var prodCodeById = new Dictionary<string, string>();
            using (var pcmd = conn.CreateCommand())
            {
                pcmd.CommandText = "SELECT Id, ProductCode FROM tbl_sf_Product2";
                using (var pr = pcmd.ExecuteReader())
                {
                    while (pr.Read())
                    {
                        string pid = Nz(DbStr(pr, "Id"));
                        if (!string.IsNullOrEmpty(pid) && !prodCodeById.ContainsKey(pid))
                            prodCodeById[pid] = DbStr(pr, "ProductCode");
                    }
                }
            }

            // --- Oracle ---
            foreach (var s in oracleSystems)
            {
                lines.Add(string.Join(";", new[] { "ORACLE", "System", CsvCell(s.Systemnr), CsvCell(s.Systemnr), CsvCell(s.Asset_Row_ID), "", "", CsvCell(s.Produkt), CsvCell(s.Systembeskrivelse2), "", "", CsvCell(s.TG), CsvCell(s.Asset_Row_ID), "", "", "" }));
                var comps = sfAssetsOracle.GetAssetLevel2FromOracle(oracleConn, s.Asset_Row_ID);
                if (comps is not null)
                {
                    foreach (var c in comps)
                        lines.Add(string.Join(";", new[] { "ORACLE", "Component", CsvCell(s.Systemnr), CsvCell(c.ProduktLevel2), CsvCell(c.AssetLevel2RowId), CsvCell(c.ParentAssetId), CsvCell(c.PartNum), "", "", "", "", "", CsvCell(c.AssetLevel2RowId), "", "", "" }));
                }
            }

            // --- SF ---
            var sfSystems = sfAll.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();
            var sfSysNameById = sfSystems.ToDictionary(x => Nz(x.Id), x => x.Name);
            foreach (var s in sfSystems)
            {
                string sysCode = prodCodeById.ContainsKey(Nz(s.Product2Id)) ? prodCodeById[Nz(s.Product2Id)] : "";
                lines.Add(string.Join(";", new[] { "SF", "System", CsvCell(s.Name), CsvCell(s.Name), CsvCell(s.Id), "", "", "", CsvCell(s.Description), CsvCell(s.SerialNumber), CsvCell(s.Manufacturer__c), CsvCell(s.Condition__c), "", "", CsvCell(s.Product2Id), CsvCell(sysCode) }));
            }
            foreach (var c in sfAll.Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)))
            {
                string parentName = sfSysNameById.ContainsKey(Nz(c.ParentId)) ? sfSysNameById[Nz(c.ParentId)] : "";
                string compCode = prodCodeById.ContainsKey(Nz(c.Product2Id)) ? prodCodeById[Nz(c.Product2Id)] : "";
                lines.Add(string.Join(";", new[] { "SF", "Component", CsvCell(parentName), CsvCell(c.Name), CsvCell(c.Id), CsvCell(c.ParentId), "", "", CsvCell(c.Description), CsvCell(c.SerialNumber), CsvCell(c.Manufacturer__c), CsvCell(c.Condition__c), "", "", CsvCell(c.Product2Id), CsvCell(compCode) }));
            }

            // --- LOCAL (tbl_sf_asset) — avslører rader hvis asset_sf_id ikke lenger finnes i SF ---
            var localAssets = GetLocalAssetsForBygg(conn, bygg.bygg_sf_id);
            // Slå opp system-navn «over» en komponent via ParentID (SF-id) → lokalt system.
            var localSysNameBySfId = localAssets.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).Where(x => !string.IsNullOrWhiteSpace(x.asset_sf_id)).GroupBy(x => Nz(x.asset_sf_id)).ToDictionary(g => g.Key, g => g.First().Name);



            foreach (var la in localAssets)
            {
                bool stale = string.IsNullOrWhiteSpace(la.asset_sf_id) || !sfIdSet.Contains(Nz(la.asset_sf_id));
                string merknad = stale ? "asset_sf_id MANGLER i SF (foreldreløs)" : "";
                string systemNavn;
                if (string.Equals(la.Type__c, "System", StringComparison.OrdinalIgnoreCase))
                {
                    systemNavn = la.Name;
                }
                else if (localSysNameBySfId.ContainsKey(Nz(la.ParentID)))
                {
                    systemNavn = localSysNameBySfId[Nz(la.ParentID)];
                }
                else if (sfSysNameById.ContainsKey(Nz(la.ParentID)))
                {
                    systemNavn = sfSysNameById[Nz(la.ParentID)];
                }
                else
                {
                    systemNavn = "";
                }
                lines.Add(string.Join(";", new[] { "LOCAL", CsvCell(la.Type__c), CsvCell(systemNavn), CsvCell(la.Name), CsvCell(la.asset_sf_id), CsvCell(la.ParentID), "", "", "", "", "", "", CsvCell(la.asset_id), merknad, "", "" }));
            }

            // Prepend bygg-identitet på hver rad (så hver linje kan spores til bygget)
            var outLines = new List<string>() { "Bygg_RowId;Bygg_SfId;Bygg_Navn;" + lines[0] };
            string byggPrefix = $"{CsvCell(bygg.bygg_row_id)};{CsvCell(bygg.bygg_sf_id)};{CsvCell(bygg.bygg_navn)};";
            for (int i = 1, loopTo = lines.Count - 1; i <= loopTo; i++)
                outLines.Add(byggPrefix + lines[i]);

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"AssetDump-{bygg.bygg_row_id}-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, outLines, new UTF8Encoding(true));
            LogHelper.WriteLine($"AssetDump CSV: {filePath} ({outLines.Count - 1} rader)");

        }

        /// <summary>
    /// FASE 1 — Systemreconciliation for ett bygg. Nøkkel: systemnavn innenfor bygget
    /// (Oracle.Systemnr == SF.Name == local.Name, med LocationId = bygg_sf_id).
    /// Deterministisk: re-peker foreldreløse/utdaterte local-systemer til levende SF,
    /// oppretter manglende local-rader (asset_id fra Oracle), og flagger reelle gap.
    /// Dry-run styrt av AppConfig.TechvaskMapWrite (skriver kun når True).
    /// </summary>
    /// <summary>
    /// Matcher Oracle-systemnr mot et SF-systemnavn. SF-navn er ofte dekorert med
    /// beskrivelse (f.eks. "36.01 - Trattoria Polare" eller "360.01 Driftsbygg" for
    /// Oracle "36.01"/"360.01"). Godtar eksakt match, ELLER at SF-navnet starter med
    /// systemnr fulgt av en grense (mellomrom, '-', '/') slik at "36.01" ikke matcher
    /// "36.011" og "GK BA" ikke matcher "GK Kulde".
    /// </summary>
        private static bool SystemNameMatches(string oracleSystemnr, string sfName)
        {
            string o = Nz(oracleSystemnr).Trim();
            string s = Nz(sfName).Trim();
            if (string.IsNullOrEmpty(o) || string.IsNullOrEmpty(s))
                return false;
            if (string.Equals(o, s, StringComparison.OrdinalIgnoreCase))
                return true;
            if (s.Length > o.Length && s.StartsWith(o, StringComparison.OrdinalIgnoreCase))
            {
                char nextCh = s[o.Length];
                return nextCh == ' ' || nextCh == '-' || nextCh == '/';
            }
            return false;
        }

        private static void ReconcileSystemsForBygg(SqlConnection conn, ByggItem bygg, List<sfAssetsOracle.OracleSystemAsset> oracleSystems, List<SfAsset> sfAll)
        {

            LogHelper.WriteLine("--- FASE 1: Systemreconciliation (SF ⇄ local, nøkkel = navn i bygg) ---");
            LogHelper.WriteLine(AppConfig.TechvaskMapWrite ? "   (AppConfig.TechvaskMapWrite=True: skriver til tbl_sf_asset)" : "   (dry-run: rapporterer kun)");

            var sfSystems = sfAll.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();
            var localSystems = GetLocalAssetsForBygg(conn, bygg.bygg_sf_id).Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();

            var sfById = sfSystems.GroupBy(s => Nz(s.Id)).ToDictionary(g => g.Key, g => g.First());
            var sfByName = sfSystems.GroupBy(s => Nz(s.Name)).ToDictionary(g => g.Key, g => g.ToList());
            var localByOraId = localSystems.Where(x => !string.IsNullOrWhiteSpace(x.asset_id)).GroupBy(x => Nz(x.asset_id)).ToDictionary(g => g.Key, g => g.First());

            var consumed = new HashSet<string>();   // SF-system-id-er som er tatt
            int nHealthy = 0;
            int nRepoint = 0;
            int nCreate = 0;
            int nMissingSf = 0;
            int nOrphan = 0;
            int nExtraSf = 0;
            int nAmbig = 0;

            // 1) FRISK via LOCAL: local-rad med asset_sf_id som lever i SF
            foreach (var locRow in localSystems)
            {
                string sfid = Nz(locRow.asset_sf_id);
                if (!string.IsNullOrEmpty(sfid) && sfById.ContainsKey(sfid))
                {
                    nHealthy += 1;
                    consumed.Add(sfid);
                }
            }

            // 2) Oracle-systemer uten frisk local-kobling → re-pek/opprett via UNIKT ledig navn, ellers flagg
            foreach (var ora in oracleSystems)
            {
                string oid = Nz(ora.Asset_Row_ID);
                var locRow = localByOraId.ContainsKey(oid) ? localByOraId[oid] : null;
                if (locRow is not null && !string.IsNullOrEmpty(Nz(locRow.asset_sf_id)) && sfById.ContainsKey(Nz(locRow.asset_sf_id)))
                {
                    continue;   // allerede frisk (talt i pass 1)
                }

                // Eksakt- ELLER systemnr-prefiks-match (SF-navn kan ha påhengt beskrivelse)
                var cand = sfSystems.Where(s => !consumed.Contains(Nz(s.Id)) && SystemNameMatches(Nz(ora.Systemnr), Nz(s.Name))).ToList();

                if (cand.Count == 1)
                {
                    var sf = cand[0];
                    consumed.Add(Nz(sf.Id));
                    if (locRow is not null)
                    {
                        nRepoint += 1;
                        var row = BuildRowFromSf(sf, locRow.asset_id, "System", null, 0, bygg.bygg_sf_id);
                        WriteOrReportAssetRow(conn, row, $"REPOINT (var {Nz(locRow.asset_sf_id) ?? "<tom>"})");
                    }
                    else
                    {
                        nCreate += 1;
                        var row = BuildRowFromSf(sf, ora.Asset_Row_ID, "System", null, 0, bygg.bygg_sf_id);
                        WriteOrReportAssetRow(conn, row, "CREATE (ny local-rad)");
                    }
                }
                else if (cand.Count == 0)
                {
                    nMissingSf += 1;
                    LogMappingResult(conn, bygg.bygg_sf_id, 0, "System", ora.Asset_Row_ID, null, "MANGLER_I_SF", 0, 0);
                    LogHelper.WriteLine($"   System '{ora.Systemnr}': Oracle asset_id {ora.Asset_Row_ID} MANGLER i SF");
                }
                else
                {
                    nAmbig += 1;
                    LogHelper.WriteLine($"   System '{ora.Systemnr}': Oracle asset_id {ora.Asset_Row_ID} — {cand.Count} SF med samme navn, tvetydig (hopper over)");
                }
            }

            // 3) Foreldreløse local-systemer (dødt asset_sf_id, ingen Oracle-motpart)
            foreach (var locRow in localSystems)
            {
                string sfid = Nz(locRow.asset_sf_id);
                if (string.IsNullOrEmpty(sfid) || !sfById.ContainsKey(sfid))
                {
                    if (!oracleSystems.Any(o => (Nz(o.Asset_Row_ID) ?? "") == (Nz(locRow.asset_id) ?? "")))
                    {
                        nOrphan += 1;
                        LogHelper.WriteLine($"   System: LOCAL asset_id {locRow.asset_id} peker på {locRow.asset_sf_id} som IKKE finnes i SF (foreldreløs)");
                    }
                }
            }

            // 4) Ekstra SF-systemer uten motpart
            foreach (var sf in sfSystems)
            {
                if (!consumed.Contains(Nz(sf.Id)))
                {
                    nExtraSf += 1;
                    LogHelper.WriteLine($"   System '{sf.Name}': SF {sf.Id} uten Oracle/local-motpart (ekstra i SF)");
                }
            }

            _sumMissingSys += nMissingSf;
            _sumTvetydigSys += nAmbig;
            _sumExtraSys += nExtraSf;
            LogHelper.WriteLine($"   Systemer → frisk:{nHealthy} re-pek:{nRepoint} opprett:{nCreate} mangler_i_SF:{nMissingSf} tvetydig:{nAmbig} foreldreløs:{nOrphan} ekstra_i_SF:{nExtraSf}");

        }

        /// <summary>
    /// Gjenskaper produktnavnet SF-komponenten fikk ved opprettelse, akkurat som UpdateSFAssets:
    /// via Siebel produktbundle på PART_NUM (match på PROD_ID når det er to treff), ellers ProduktLevel2.
    /// </summary>
        private static void LearnPartNumProduct2(SqlConnection conn, OracleConnection oracleConn, ByggItem bygg, List<sfAssetsOracle.OracleSystemAsset> oracleSystems, List<SfAsset> sfAll)
        {

            // SF-komponent: Id → objekt (for Product2Id + Name)
            var sfById = sfAll.Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)).GroupBy(x => Nz(x.Id)).ToDictionary(g => g.Key, g => g.First());

            // Oracle: local asset_id (AssetLevel2RowId) → (PROD_ID, PART_NUM)
            var prodByOraId = new Dictionary<string, string>();
            var partByOraId = new Dictionary<string, string>();
            foreach (var sys in oracleSystems)
            {
                var oc = sfAssetsOracle.GetAssetLevel2FromOracle(oracleConn, sys.Asset_Row_ID);
                if (oc is not null)
                {
                    foreach (var c in oc)
                    {
                        string oid = Nz(c.AssetLevel2RowId);
                        if (!string.IsNullOrEmpty(oid) && !prodByOraId.ContainsKey(oid))
                        {
                            prodByOraId[oid] = Nz(c.ProdId);
                            partByOraId[oid] = Nz(c.PartNum);
                        }
                    }
                }
            }

            int learned = 0;
            foreach (var la in GetLocalAssetsForBygg(conn, bygg.bygg_sf_id).Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)))
            {
                string sfId = Nz(la.asset_sf_id);
                if (string.IsNullOrEmpty(sfId) || !sfById.ContainsKey(sfId))
                    continue;   // ikke frisk (asset_sf_id ikke i SF)
                string prod = prodByOraId.ContainsKey(Nz(la.asset_id)) ? prodByOraId[Nz(la.asset_id)] : "";
                string part = partByOraId.ContainsKey(Nz(la.asset_id)) ? partByOraId[Nz(la.asset_id)] : "";
                string pid = Nz(sfById[sfId].Product2Id);
                if (string.IsNullOrEmpty(prod) || string.IsNullOrEmpty(pid))
                    continue;

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"MERGE tbl_prodid_product2 AS tgt
 USING (SELECT @prod AS prod_id, @pid AS product2id, @part AS part_num, @name AS sample_name, 1 AS seen_count) AS src
 ON tgt.prod_id = src.prod_id
 WHEN MATCHED THEN UPDATE SET
     seen_count = tgt.seen_count + 1,
     conflict = CASE WHEN CAST(tgt.product2id AS VARCHAR(MAX)) <> CAST(src.product2id AS VARCHAR(MAX)) THEN 1 ELSE tgt.conflict END,
     updatedt = GETDATE()
 WHEN NOT MATCHED THEN INSERT (prod_id, product2id, part_num, sample_name, seen_count)
     VALUES (src.prod_id, src.product2id, src.part_num, src.sample_name, src.seen_count);";
                    cmd.Parameters.AddWithValue("@prod", prod);
                    cmd.Parameters.AddWithValue("@pid", pid);
                    cmd.Parameters.AddWithValue("@part", part);
                    cmd.Parameters.AddWithValue("@name", Nz(sfById[sfId].Name));
                    cmd.ExecuteNonQuery();
                }
                learned += 1;
            }
            if (learned > 0)
                LogHelper.WriteLine($"   Lært {learned} PROD_ID→Product2Id fra friske komponenter");

        }

        /// <summary>Slår opp lært Product2Id for en Oracle PROD_ID, eller "" om ukjent.</summary>
        private static string LookupLearnedProduct2(SqlConnection conn, string prodId)
        {
            if (string.IsNullOrWhiteSpace(prodId))
                return "";
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) product2id FROM tbl_prodid_product2 WHERE prod_id = @p;";
                cmd.Parameters.AddWithValue("@p", prodId);
                var v = cmd.ExecuteScalar();
                return v is null || ReferenceEquals(v, DBNull.Value) ? "" : v.ToString();
            }
        }

        /// <summary>
    /// FASE 2 — Komponentreconciliation for ett bygg. Bruker Fase 1-systemparingen (navn i bygg),
    /// replayer produktmappingen (ReplayProductName) for hver Oracle-komponent, og matcher mot
    /// SF-komponentene under systemet på produktnavn. Unikt navn → deterministisk; produktdublett
    /// (f.eks. flere «LEZ - Kondensator luft») → posisjonsmatch (Option A) + flagg.
    /// Selvvaliderer mot LOCAL-fasit der den finnes (systemer som allerede er mappet).
    /// Dry-run styrt av AppConfig.TechvaskMapWrite.
    /// </summary>
        private static void ReconcileComponentsForBygg(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl, ByggItem bygg, List<sfAssetsOracle.OracleSystemAsset> oracleSystems, List<SfAsset> sfAll)
        {

            LogHelper.WriteLine("--- FASE 2: Komponentreconciliation (lært PROD_ID → Product2Id, Option A) ---");
            LogHelper.WriteLine(AppConfig.TechvaskMapWrite ? "   (AppConfig.TechvaskMapWrite=True: skriver til tbl_sf_asset)" : "   (dry-run: rapporterer kun)");

            var sfSystems = sfAll.Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).ToList();
            var sfSysById = sfSystems.GroupBy(s => Nz(s.Id)).ToDictionary(g => g.Key, g => g.First());
            var sfSysByName = sfSystems.GroupBy(s => Nz(s.Name)).ToDictionary(g => g.Key, g => g.ToList());

            // Deterministisk systempar: oracle-system asset_id → SF-system id via LOCAL (unngår feil paring ved dublett-systemnavn)
            var sfSysIdByOraId = GetLocalAssetsForBygg(conn, bygg.bygg_sf_id).Where(x => string.Equals(x.Type__c, "System", StringComparison.OrdinalIgnoreCase)).Where(x => !string.IsNullOrWhiteSpace(x.asset_sf_id)).GroupBy(x => Nz(x.asset_id)).ToDictionary(g => g.Key, g => Nz(g.First().asset_sf_id));




            // Fasit fra LOCAL (asset_id → asset_sf_id) for selvvalidering
            var truth = GetLocalAssetsForBygg(conn, bygg.bygg_sf_id).Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase)).Where(x => !string.IsNullOrWhiteSpace(x.asset_id)).GroupBy(x => Nz(x.asset_id)).ToDictionary(g => g.Key, g => Nz(g.First().asset_sf_id));




            int nAssign = 0;
            int nDupPos = 0;
            int nNoSf = 0;
            int nExtraSf = 0;
            int nValOk = 0;
            int nValFail = 0;
            int nNoMap = 0;

            foreach (var oraSys in oracleSystems)
            {

                // Finn riktig SF-system: 1) via LOCAL (deterministisk), 2) via unikt navn, ellers hopp (dublett-navn uten local)
                SfAsset sfSys = null;
                string locSfId = sfSysIdByOraId.ContainsKey(Nz(oraSys.Asset_Row_ID)) ? sfSysIdByOraId[Nz(oraSys.Asset_Row_ID)] : "";
                if (!string.IsNullOrEmpty(locSfId) && sfSysById.ContainsKey(locSfId))
                {
                    sfSys = sfSysById[locSfId];
                }
                else
                {
                    // Fallback uten local: eksakt- eller systemnr-prefiks-match, kun hvis entydig
                    var nameCand = sfSystems.Where(s => SystemNameMatches(Nz(oraSys.Systemnr), Nz(s.Name))).ToList();
                    if (nameCand.Count == 1)
                        sfSys = nameCand[0];
                }

                if (sfSys is not null)
                {

                    // SF-komponenter under systemet, gruppert på Product2Id
                    var sfComps = sfAll.Where(x => string.Equals(x.Type__c, "Component", StringComparison.OrdinalIgnoreCase) && (Nz(x.ParentId) ?? "") == (Nz(sfSys.Id) ?? "")).ToList();
                    var sfByPid = new Dictionary<string, List<SfAsset>>();
                    foreach (var c in sfComps)
                    {
                        string k = Nz(c.Product2Id);
                        if (!sfByPid.ContainsKey(k))
                            sfByPid[k] = new List<SfAsset>();
                        sfByPid[k].Add(c);
                    }

                    var oraComps = sfAssetsOracle.GetAssetLevel2FromOracle(oracleConn, oraSys.Asset_Row_ID);
                    if (oraComps is null)
                        oraComps = new List<sfAssetsOracle.OracleComponentAsset>();

                    // Bucket Oracle-komponenter på forventet Product2Id (lært PROD_ID → Product2Id)
                    var oraByPid = new Dictionary<string, List<sfAssetsOracle.OracleComponentAsset>>();
                    foreach (var oc in oraComps)
                    {
                        string expected = Nz(LookupLearnedProduct2(conn, oc.ProdId));
                        if (string.IsNullOrEmpty(expected))
                        {
                            nNoMap += 1;
                            LogHelper.WriteLine($"      Component Oracle {oc.AssetLevel2RowId} '{oc.ProduktLevel2}' (PROD_ID {oc.ProdId}): ingen lært Product2Id ennå");
                        }
                        else
                        {
                            if (!oraByPid.ContainsKey(expected))
                                oraByPid[expected] = new List<sfAssetsOracle.OracleComponentAsset>();
                            oraByPid[expected].Add(oc);
                        }
                    }

                    int assignedSf = 0;

                    // Match pr. Product2Id-gruppe: 1:1 deterministisk, dublett → attributt-tiebreaker, ellers posisjon
                    foreach (var kv in oraByPid)
                    {
                        string pid = kv.Key;
                        var oList = kv.Value;
                        var sList = sfByPid.ContainsKey(pid) ? sfByPid[pid] : new List<SfAsset>();

                        foreach (var pr in PairComponents(oList, sList, oracleConn, sfToken, ocpKey, apiUrl))
                        {
                            string oid = Nz(pr.oc.AssetLevel2RowId);
                            if (pr.sf is null)
                            {
                                nNoSf += 1;
                                LogMappingResult(conn, bygg.bygg_sf_id, 1, "Component", oid, null, "MANGLER_I_SF", 0, 0);
                                LogHelper.WriteLine($"      Component Oracle {oid} '{pr.oc.ProduktLevel2}' → Product2Id {pid}: ingen ledig SF-komponent");
                            }
                            else
                            {
                                assignedSf += 1;
                                string note = pr.@method;
                                if (truth.ContainsKey(oid))
                                {
                                    if ((truth[oid] ?? "") == (Nz(pr.sf.Id) ?? ""))
                                    {
                                        nValOk += 1;
                                        note += " ✓validert";
                                    }
                                    else
                                    {
                                        nValFail += 1;
                                        note += $" ✗VALIDERING(fasit={truth[oid]})";
                                    }
                                }
                                var row = BuildRowFromSf(pr.sf, oid, "Component", sfSys.Id, 1, bygg.bygg_sf_id);
                                row.Name = pr.oc.ProduktLevel2;   // local lagrer Oracle-navnet
                                bool harLocal = truth.ContainsKey(oid);
                                WriteOrReportAssetRow(conn, row, $"{note} | Oracle '{pr.oc.ProduktLevel2}' → Product2Id {pid}", writeToLocal: !harLocal);
                                if (pr.uncertain)
                                    nDupPos += 1;
                                else
                                    nAssign += 1;
                            }
                        }
                    }

                    // SF-komponenter uten Oracle-motpart
                    nExtraSf += sfComps.Count - assignedSf;

                }
            }

            _sumMissingComp += nNoSf;
            _sumNoMap += nNoMap;
            _sumExtraComp += nExtraSf;
            LogHelper.WriteLine($"   Komponenter → tildelt:{nAssign} dublett-pos:{nDupPos} ingen_map:{nNoMap} ingen_SF:{nNoSf} ekstra_SF:{nExtraSf} | validering ✓{nValOk} ✗{nValFail}");

        }

        /// <summary>
    /// CSV over attributt-avvik (techinfo) for denne kjøringen: bygg, system, komponent,
    /// attributtnavn, avvikstype + Oracle-/local-/SF-verdi side om side. Klar til
    /// attributt-verdisynk-fasen. Read-only.
    /// </summary>
        private static void WriteAttributeDeviationsCsv(SqlConnection conn, string runId)
        {

            var lines = new List<string>() { "Bygg_RowId;Bygg_Navn;Bygg_Adresse;System;Komponent;Attributt;Avvikstype;Action;Oracle_Verdi;Local_Verdi;SF_Verdi;Errmsg" };

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT bygg_row_id, bygg_navn, bygg_adresse, system_name, component_name,
        attribute_name, reason, action, oracle_value, local_value, sf_value, errormsg
 FROM tbl_sf_cleanup_avvik
 WHERE run_id = @rid AND ISNULL(is_current,1) = 1 AND CAST(level AS VARCHAR(MAX)) = 'ATTRIBUTE'
 ORDER BY CAST(bygg_navn AS VARCHAR(MAX)), CAST(system_name AS VARCHAR(MAX)), CAST(component_name AS VARCHAR(MAX)), CAST(attribute_name AS VARCHAR(MAX));";
                cmd.Parameters.AddWithValue("@rid", runId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "bygg_row_id")), CsvCell(DbStr(r, "bygg_navn")), CsvCell(DbStr(r, "bygg_adresse")), CsvCell(DbStr(r, "system_name")), CsvCell(DbStr(r, "component_name")), CsvCell(DbStr(r, "attribute_name")), CsvCell(DbStr(r, "reason")), CsvCell(DbStr(r, "action")), CsvCell(DbStr(r, "oracle_value")), CsvCell(DbStr(r, "local_value")), CsvCell(DbStr(r, "sf_value")), CsvCell(DbStr(r, "errormsg")) }));
                }
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"AttributeDeviations-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Attributt-avvik CSV: {filePath} ({lines.Count - 1} avvik)");

        }

        /// <summary>
    /// Aggregert liste over produkter (komponent-/systemnavn) som har feilet fordi produktet
    /// ikke finnes i SF-katalogen (Product2). Utledet fra errmsg i tbl_sf_asset - distinkt per
    /// produkt, med antall assets og antall bygg som rammes. Read-only, hele basen.
    /// </summary>
        private static void WriteFailedProductsCsv(SqlConnection conn)
        {

            var lines = new List<string>() { "Type;Produkt;Antall_Assets;Antall_Bygg;Feilmelding" };

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT CAST(a.Type__c AS VARCHAR(MAX)) AS typ, CAST(a.Name AS VARCHAR(MAX)) AS produkt,
        COUNT(*) AS antall,
        COUNT(DISTINCT a.LocationId) AS antall_bygg,
        MIN(CAST(a.errmsg AS VARCHAR(MAX))) AS feil
 FROM tbl_sf_asset a
 WHERE CAST(a.errmsg AS VARCHAR(MAX)) IN ('Product Notfound', 'Compnent not found in products')
 GROUP BY CAST(a.Type__c AS VARCHAR(MAX)), CAST(a.Name AS VARCHAR(MAX))
 ORDER BY antall DESC;";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "typ")), CsvCell(DbStr(r, "produkt")), CsvCell(DbStr(r, "antall")), CsvCell(DbStr(r, "antall_bygg")), CsvCell(DbStr(r, "feil")) }));
                }
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"FailedProducts-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Produkter som feilet (mangler i SF-katalog) CSV: {filePath} ({lines.Count - 1} distinkte produkter)");

        }

        /// <summary>Slår opp UPN (bruker) for en Salesforce OwnerId via tbl_sf_user (sf_userid → upn).</summary>
        private static string LookupOwnerUpn(SqlConnection conn, string ownerId)
        {
            if (string.IsNullOrWhiteSpace(ownerId))
                return null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT TOP (1) upn FROM tbl_sf_user WHERE sf_userid = @id;";
                cmd.Parameters.AddWithValue("@id", ownerId);
                var v = cmd.ExecuteScalar();
                return v is null || ReferenceEquals(v, DBNull.Value) ? null : v.ToString();
            }
        }

        /// <summary>
    /// Skriver CSV over systemer som finnes i SF, men ikke har motpart i Oracle/local
    /// («ekstra i SF») — med eier (UPN) og CreatedBy/LastModifiedBy, så man ser om de er
    /// opprettet manuelt av en bruker (ikke API-brukeren) eller er rester fra tidligere.
    /// </summary>
        private static void WriteEkstraISfCsv(SqlConnection conn, string runId)
        {

            var lines = new List<string>() { "Bygg_RowId;Bygg_SfId;Bygg_Navn;Bygg_Adresse;System_Navn;System_SfId;Owner;CreatedBy;LastModifiedBy" };

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT bygg_row_id, bygg_sf_id, bygg_navn, bygg_adresse, system_name, system_sf_id, owner, created_by, last_modified_by
 FROM tbl_sf_cleanup_avvik
 WHERE run_id = @rid
   AND ISNULL(is_current,1) = 1
   AND CAST(level AS VARCHAR(MAX)) = 'SYSTEM'
   AND CAST(reason AS VARCHAR(MAX)) = 'SF system exists, but was not found in local repository'
 ORDER BY CAST(bygg_navn AS VARCHAR(MAX)), CAST(system_name AS VARCHAR(MAX));";
                cmd.Parameters.AddWithValue("@rid", runId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "bygg_row_id")), CsvCell(DbStr(r, "bygg_sf_id")), CsvCell(DbStr(r, "bygg_navn")), CsvCell(DbStr(r, "bygg_adresse")), CsvCell(DbStr(r, "system_name")), CsvCell(DbStr(r, "system_sf_id")), CsvCell(DbStr(r, "owner")), CsvCell(DbStr(r, "created_by")), CsvCell(DbStr(r, "last_modified_by")) }));
                }
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"EkstraISF-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Ekstra i SF (SF-only systemer) CSV: {filePath} ({lines.Count - 1} systemer)");

        }

        /// <summary>
    /// Skriver CSV over bygg (alle i tbl_sf_Bygg) som ikke er knyttet til noen avtale
    /// (ikke lokasjon på noen ContractLineItem).
    /// </summary>
        private static void WriteByggUtenAvtaleCsv(SqlConnection conn)
        {

            var lines = new List<string>() { "Bygg_RowId;Bygg_SfId;Bygg_Navn;StreetName;PostalCode;City;AccountId" };

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT b.bygg_row_id, b.bygg_sf_id, b.externalid, b.StreetName, b.PostalCode, b.City, b.accountid
 FROM tbl_sf_Bygg b
 WHERE b.bygg_sf_id IS NOT NULL AND TRIM(CAST(b.bygg_sf_id AS VARCHAR(MAX))) <> ''
   AND CAST(b.bygg_sf_id AS VARCHAR(MAX)) NOT IN (
        SELECT DISTINCT CAST(locationid AS VARCHAR(MAX)) FROM tbl_sf_ContractLineItems
        WHERE locationid IS NOT NULL AND TRIM(CAST(locationid AS VARCHAR(MAX))) <> ''
   )
 ORDER BY CAST(b.City AS VARCHAR(MAX)), CAST(b.StreetName AS VARCHAR(MAX));";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "bygg_row_id")), CsvCell(DbStr(r, "bygg_sf_id")), CsvCell(DbStr(r, "externalid")), CsvCell(DbStr(r, "StreetName")), CsvCell(DbStr(r, "PostalCode")), CsvCell(DbStr(r, "City")), CsvCell(DbStr(r, "accountid")) }));
                }
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"ByggUtenAvtale-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Bygg uten avtale CSV: {filePath} ({lines.Count - 1} bygg)");

        }

        /// <summary>
    /// Skriver CSV over local-assets som har feilmelding (errmsg) — typisk opprettelsesfeil i SF.
    /// Gjenspeiler nåværende tilstand i tbl_sf_asset (ikke run-scopet).
    /// </summary>
        private static void WriteAssetErrorsCsv(SqlConnection conn)
        {

            var lines = new List<string>() { "Type;Navn;Asset_Id_Oracle;Asset_Sf_Id;Bygg_SfId;Bygg_RowId;Bygg_Navn;ParentID;Errmsg" };

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT a.Type__c, a.Name, a.asset_id, a.asset_sf_id, a.LocationId,
        b.bygg_row_id, b.externalid, a.ParentID, a.errmsg
 FROM tbl_sf_asset a
 LEFT JOIN tbl_sf_Bygg b ON b.bygg_sf_id = a.LocationId
 WHERE a.errmsg IS NOT NULL AND TRIM(CAST(a.errmsg AS VARCHAR(MAX))) <> ''
 ORDER BY CAST(a.Type__c AS VARCHAR(MAX)), CAST(a.LocationId AS VARCHAR(MAX));";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lines.Add(string.Join(";", new[] { CsvCell(DbStr(r, "Type__c")), CsvCell(DbStr(r, "Name")), CsvCell(DbStr(r, "asset_id")), CsvCell(DbStr(r, "asset_sf_id")), CsvCell(DbStr(r, "LocationId")), CsvCell(DbStr(r, "bygg_row_id")), CsvCell(DbStr(r, "externalid")), CsvCell(DbStr(r, "ParentID")), CsvCell(DbStr(r, "errmsg")) }));
                }
            }

            if (lines.Count <= 1)
            {
                LogHelper.WriteLine("Asset-feil: ingen rader med errmsg (ingen CSV skrevet)");
                return;
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"AssetErrors-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));
            LogHelper.WriteLine($"Asset-feil CSV: {filePath} ({lines.Count - 1} assets med errmsg)");

        }

        /// <summary>
    /// Skriver CSV over bygg med inkomplette data (mangler i SF), og logger hvor mange bygg
    /// som kan fullføres 100 %: komplette + de som kun mangler i LOCAL (fyllbart) — mot de som
    /// mangler i SF (krever oppretting via UpdateSFAssets).
    /// </summary>
        private static void WriteIncompleteByggCsv(SqlConnection conn, string runId)
        {

            var lines = new List<string>() { "Bygg_RowId;Bygg_SfId;Bygg_Navn;Status;Mangler_Sys_SF;Mangler_Komp_SF;Mangler_Attr_SF;Mangler_Sys_Local;Mangler_Komp_Local" };
            int nOnlyLocal = 0;
            int nMissingSf = 0;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"WITH mr AS (
    SELECT CAST(bygg_sf_id AS VARCHAR(MAX)) AS bygg_sf_id,
        SUM(CASE WHEN CAST(type AS VARCHAR(MAX))='System'    AND CAST(note AS VARCHAR(MAX)) LIKE '%MANGLER_I_SF%' THEN 1 ELSE 0 END) AS m_sys,
        SUM(CASE WHEN CAST(type AS VARCHAR(MAX))='Component' AND CAST(note AS VARCHAR(MAX)) LIKE '%MANGLER_I_SF%' THEN 1 ELSE 0 END) AS m_comp,
        SUM(CASE WHEN fills_gap=1 AND CAST(type AS VARCHAR(MAX))='System'    THEN 1 ELSE 0 END) AS g_sys,
        SUM(CASE WHEN fills_gap=1 AND CAST(type AS VARCHAR(MAX))='Component' THEN 1 ELSE 0 END) AS g_comp
    FROM tbl_mapping_result WHERE CAST(run_id AS VARCHAR(MAX))=@rid GROUP BY CAST(bygg_sf_id AS VARCHAR(MAX))
),
dev AS (
    SELECT CAST(bygg_sf_id AS VARCHAR(MAX)) AS bygg_sf_id,
        SUM(CASE WHEN CAST(level AS VARCHAR(MAX))='ATTRIBUTE' AND (CAST(reason AS VARCHAR(MAX)) LIKE '%not found in SF%' OR CAST(reason AS VARCHAR(MAX)) LIKE '%but not in SF%' OR CAST(reason AS VARCHAR(MAX)) LIKE '%missing sf_tech_id%') THEN 1 ELSE 0 END) AS m_attr
    FROM tbl_sf_cleanup_avvik WHERE CAST(run_id AS VARCHAR(MAX))=@rid AND ISNULL(is_current,1)=1
    GROUP BY CAST(bygg_sf_id AS VARCHAR(MAX))
)
SELECT bs.bygg_row_id, bs.bygg_sf_id, bs.bygg_navn,
    ISNULL(mr.m_sys,0), ISNULL(mr.m_comp,0), ISNULL(dev.m_attr,0),
    ISNULL(mr.g_sys,0), ISNULL(mr.g_comp,0)
FROM tbl_sf_cleanup_bygg_status bs
LEFT JOIN mr  ON mr.bygg_sf_id = CAST(bs.bygg_sf_id AS VARCHAR(MAX))
LEFT JOIN dev ON dev.bygg_sf_id = CAST(bs.bygg_sf_id AS VARCHAR(MAX))
WHERE CAST(bs.run_id AS VARCHAR(MAX))=@rid
  AND (ISNULL(mr.m_sys,0)>0 OR ISNULL(mr.m_comp,0)>0 OR ISNULL(dev.m_attr,0)>0
       OR ISNULL(mr.g_sys,0)>0 OR ISNULL(mr.g_comp,0)>0)
ORDER BY ISNULL(mr.m_sys,0) DESC, ISNULL(mr.m_comp,0) DESC, ISNULL(dev.m_attr,0) DESC;";
                cmd.Parameters.AddWithValue("@rid", runId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int mSys = Convert.ToInt32(r.GetValue(3));
                        int mComp = Convert.ToInt32(r.GetValue(4));
                        int mAttr = Convert.ToInt32(r.GetValue(5));
                        int gSys = Convert.ToInt32(r.GetValue(6));
                        int gComp = Convert.ToInt32(r.GetValue(7));

                        string status;
                        if (mSys > 0)
                        {
                            status = "mangler_systemer_SF";
                        }
                        else if (mComp > 0)
                        {
                            status = "mangler_komponenter_SF";
                        }
                        else if (mAttr > 0)
                        {
                            status = "mangler_attributter_SF";
                        }
                        else
                        {
                            status = "kun_mangler_local";
                        }

                        // Kan fullføres 100 % nå = SF er komplett, kun local mangler (fyllbart)
                        if (mSys == 0 && mComp == 0 && mAttr == 0)
                        {
                            nOnlyLocal += 1;
                        }
                        else
                        {
                            nMissingSf += 1;
                        }

                        string byggRowId = r.IsDBNull(0) ? "" : r.GetValue(0).ToString();
                        string byggSfId = r.IsDBNull(1) ? "" : r.GetValue(1).ToString();
                        string byggNavn = r.IsDBNull(2) ? "" : r.GetValue(2).ToString();
                        lines.Add(string.Join(";", new[] { CsvCell(byggRowId), CsvCell(byggSfId), CsvCell(byggNavn), status, mSys.ToString(), mComp.ToString(), mAttr.ToString(), gSys.ToString(), gComp.ToString() }));
                    }
                }
            }

            string dir = AppConfig.ReportPath;
            Directory.CreateDirectory(dir);
            string filePath = Path.Combine(dir, $"IncompleteBygg-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllLines(filePath, lines, new UTF8Encoding(true));

            LogHelper.WriteLine($"Inkomplette bygg CSV: {filePath} ({lines.Count - 1} bygg)");
            LogHelper.WriteLine($"   Kan fullføres 100 % nå (kun local mangler, SF komplett): {nOnlyLocal}");
            LogHelper.WriteLine($"   Krever oppretting i SF (UpdateSFAssets) før 100 %:        {nMissingSf}");

        }

        // === FASE 3: attributt-tiebreaker for produktdubletter ===

        private class PairResult
        {
            public sfAssetsOracle.OracleComponentAsset oc;
            public SfAsset sf;
            public string @method;
            public bool uncertain;
        }

        /// <summary>
    /// Parer Oracle-komponenter mot SF-komponenter innen samme Product2Id.
    /// 1:1 → deterministisk. Dublett → attributt-tiebreaker (Oracle techinfo ↔ SF AssetAttribute),
    /// resten posisjonsmatch. sf=Nothing = ingen ledig SF.
    /// </summary>
        private static List<PairResult> PairComponents(List<sfAssetsOracle.OracleComponentAsset> oList, List<SfAsset> sList, OracleConnection oracleConn, string sfToken, string ocpKey, string apiUrl)
        {

            var res = new List<PairResult>();

            if (oList.Count == 1 && sList.Count == 1)
            {
                res.Add(new PairResult() { oc = oList[0], sf = sList[0], @method = "1:1", uncertain = false });
                return res;
            }

            if (sList.Count == 0)
            {
                foreach (var o in oList)
                    res.Add(new PairResult() { oc = o, sf = null, @method = "ingen SF", uncertain = false });
                return res;
            }

            // Dublett → hent signaturer og skår alle par
            var oSig = new Dictionary<int, Dictionary<string, string>>();
            for (int i = 0, loopTo = oList.Count - 1; i <= loopTo; i++)
                oSig[i] = TechInfoSignature(oracleConn, oList[i]);
            var sSig = new Dictionary<int, Dictionary<string, string>>();
            for (int j = 0, loopTo1 = sList.Count - 1; j <= loopTo1; j++)
                sSig[j] = SfAttrSignature(sfToken, ocpKey, apiUrl, sList[j]);

            var scored = new List<Tuple<int, int, int>>();
            for (int i = 0, loopTo2 = oList.Count - 1; i <= loopTo2; i++)
            {
                for (int j = 0, loopTo3 = sList.Count - 1; j <= loopTo3; j++)
                    scored.Add(Tuple.Create(i, j, AttrScore(oSig[i], sSig[j])));
            }
            scored = scored.OrderByDescending(t => t.Item3).ToList();

            // Godta attributt-match kun når vinneren er klart best: score >= MIN_SCORE og
            // minst MARGIN bedre enn nest-beste ledige alternativ (for både Oracle- og SF-siden).
            const int MIN_SCORE = 1;
            const int MARGIN = 2;
            var usedO = new HashSet<int>();
            var usedS = new HashSet<int>();
            foreach (var t in scored)
            {
                int oi = t.Item1;
                int sj = t.Item2;
                int s = t.Item3;
                if (s < MIN_SCORE)
                    break;
                if (usedO.Contains(oi) || usedS.Contains(sj))
                    continue;

                int altOi = 0;   // beste alternativ for denne Oracle mot annen ledig SF
                for (int j2 = 0, loopTo4 = sList.Count - 1; j2 <= loopTo4; j2++)
                {
                    if (j2 != sj && !usedS.Contains(j2))
                        altOi = Math.Max(altOi, AttrScore(oSig[oi], sSig[j2]));
                }
                int altSj = 0;   // beste alternativ for denne SF mot annen ledig Oracle
                for (int i2 = 0, loopTo5 = oList.Count - 1; i2 <= loopTo5; i2++)
                {
                    if (i2 != oi && !usedO.Contains(i2))
                        altSj = Math.Max(altSj, AttrScore(oSig[i2], sSig[sj]));
                }

                if (s - Math.Max(altOi, altSj) >= MARGIN)
                {
                    usedO.Add(oi);
                    usedS.Add(sj);
                    res.Add(new PairResult() { oc = oList[oi], sf = sList[sj], @method = $"attributt-match(score={s})", uncertain = false });
                }
                // ellers: for tvetydig → hopp, faller til posisjonsmatch under
            }

            // Resten: posisjonsmatch på gjenværende SF
            var remS = new Queue<int>(Enumerable.Range(0, sList.Count).Where(j => !usedS.Contains(j)));
            for (int i = 0, loopTo6 = oList.Count - 1; i <= loopTo6; i++)
            {
                if (usedO.Contains(i))
                    continue;
                if (remS.Count > 0)
                {
                    res.Add(new PairResult() { oc = oList[i], sf = sList[remS.Dequeue()], @method = "produktdublett → posisjonsmatch", uncertain = true });
                }
                else
                {
                    res.Add(new PairResult() { oc = oList[i], sf = null, @method = "ingen SF", uncertain = false });
                }
            }

            return res;
        }

        private static Dictionary<string, string> TechInfoSignature(OracleConnection oracleConn, sfAssetsOracle.OracleComponentAsset oc)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rows = Attribute.GetTechInfoFromOracle(oracleConn, oc.AssetLevel2RowId);
            if (rows is not null)
            {
                foreach (var r in rows)
                {
                    string k = CleanValue(r.name);
                    if (!string.IsNullOrEmpty(k) && !d.ContainsKey(k))
                        d[k] = CleanValue(r.desc);
                }
            }
            return d;
        }

        private static Dictionary<string, string> SfAttrSignature(string sfToken, string ocpKey, string apiUrl, SfAsset sf)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rows = GetSfAttributesForComponent(sfToken, ocpKey, apiUrl, sf.Id);
            if (rows is not null)
            {
                foreach (var r in rows)
                {
                    string k = CleanValue(r.AttributeName);
                    if (!string.IsNullOrEmpty(k) && !d.ContainsKey(k))
                        d[k] = CleanValue(r.AttributeValue);
                }
            }
            return d;
        }

        // Navnetreff = 1 poeng, navn+verditreff = 3 poeng
        private static int AttrScore(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            int score = 0;
            foreach (var kv in a)
            {
                if (b.ContainsKey(kv.Key))
                {
                    score += 1;
                    if (!string.IsNullOrEmpty(kv.Value) && string.Equals(kv.Value, b[kv.Key], StringComparison.OrdinalIgnoreCase))
                        score += 2;
                }
            }
            return score;
        }

        private static MapRow BuildRowFromSf(SfAsset sf, string asset_id, string typeName, string parentSfId, int lvl, string byggSfId)
        {
            return new MapRow()
            {
                asset_id = asset_id,
                asset_sf_id = sf.Id,
                Name = sf.Name,
                Type__c = typeName,
                SerialNumber = sf.SerialNumber,
                InstallDate = sf.InstallDate,
                OperatingHours__c = sf.OperatingHours__c,
                OwnerId = sf.OwnerId,
                LocationId = byggSfId,
                AccountId = sf.AccountId,
                Description = sf.Description,
                BusinessSegment__c = sf.BusinessSegment__c,
                Condition__c = sf.Condition__c,
                ConditionNote__c = sf.ConditionNote__c,
                Manufacturer__c = sf.Manufacturer__c,
                ServedArea__c = sf.ServedArea__c,
                ParentID = parentSfId,
                level = lvl
            };
        }

        private static void WriteOrReportAssetRow(SqlConnection conn, MapRow row, string matchNote, bool writeToLocal = true)
        {

            // Faktisk skriving skjer kun når MapWrite=True OG kalleren tillater det (writeToLocal).
            // writeToLocal=False brukes for komponenter som ALLEREDE har local-rad (fasit) → aldri overskriv.
            bool doWrite = AppConfig.TechvaskMapWrite && writeToLocal;

            // Per-rad detalj er svært mye støy på en full kjøring (tusenvis av linjer).
            // Skriv den kun når man feilsøker spesifikke bygg (DebugBygg satt);
            // ellers holder oppsummeringslinjen pr. bygg.
            if (!string.IsNullOrWhiteSpace(AppConfig.TechvaskDebugBygg))
            {
                string indent = row.Type__c == "Component" ? "      " : "   ";
                LogHelper.WriteLine($"{indent}{row.Type__c} '{row.Name}': SF {row.asset_sf_id} ⇄ Oracle asset_id {row.asset_id}  [{matchNote}]");
                LogHelper.WriteLine($"{indent}   → tbl_sf_asset: LocationId={row.LocationId}, ParentID={row.ParentID ?? "<null>"}, level={row.level}, AccountId={row.AccountId}, BusinessSegment__c={row.BusinessSegment__c}, Condition__c={row.Condition__c}");
            }

            // Egen mapping-logg (alltid, også i dry-run)
            LogMappingResult(conn, row.LocationId, row.level, row.Type__c, row.asset_id, row.asset_sf_id, matchNote, doWrite ? 1 : 0, writeToLocal ? 1 : 0);

            if (!doWrite)
                return;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"MERGE tbl_sf_asset AS tgt
USING (SELECT
    @asset_id AS asset_id, @asset_sf_id AS asset_sf_id, @Name AS Name, @Type__c AS Type__c, @SerialNumber AS SerialNumber, @InstallDate AS InstallDate, @OperatingHours__c AS OperatingHours__c,
    @OwnerId AS OwnerId, @LocationId AS LocationId, @AccountId AS AccountId, @Description AS Description, @BusinessSegment__c AS BusinessSegment__c, @Condition__c AS Condition__c,
    @ConditionNote__c AS ConditionNote__c, @Manufacturer__c AS Manufacturer__c, @ServedArea__c AS ServedArea__c, @ParentID AS ParentID, @level AS level, @errmsg AS errmsg
) AS src
ON tgt.asset_id = src.asset_id
WHEN MATCHED THEN UPDATE SET
    asset_sf_id = src.asset_sf_id,
    Name = src.Name,
    Type__c = src.Type__c,
    LocationId = src.LocationId,
    ParentID = src.ParentID,
    level = src.level
WHEN NOT MATCHED THEN INSERT (
    asset_id, asset_sf_id, Name, Type__c, SerialNumber, InstallDate, OperatingHours__c,
    OwnerId, LocationId, AccountId, Description, BusinessSegment__c, Condition__c,
    ConditionNote__c, Manufacturer__c, ServedArea__c, ParentID, level, errmsg
) VALUES (
    src.asset_id, src.asset_sf_id, src.Name, src.Type__c, src.SerialNumber, src.InstallDate, src.OperatingHours__c,
    src.OwnerId, src.LocationId, src.AccountId, src.Description, src.BusinessSegment__c, src.Condition__c,
    src.ConditionNote__c, src.Manufacturer__c, src.ServedArea__c, src.ParentID, src.level, src.errmsg
);";
                AddP(cmd, "@asset_id", row.asset_id);
                AddP(cmd, "@asset_sf_id", row.asset_sf_id);
                AddP(cmd, "@Name", row.Name);
                AddP(cmd, "@Type__c", row.Type__c);
                AddP(cmd, "@SerialNumber", row.SerialNumber);
                AddP(cmd, "@InstallDate", row.InstallDate);
                AddP(cmd, "@OperatingHours__c", row.OperatingHours__c);
                AddP(cmd, "@OwnerId", row.OwnerId);
                AddP(cmd, "@LocationId", row.LocationId);
                AddP(cmd, "@AccountId", row.AccountId);
                AddP(cmd, "@Description", row.Description);
                AddP(cmd, "@BusinessSegment__c", row.BusinessSegment__c);
                AddP(cmd, "@Condition__c", row.Condition__c);
                AddP(cmd, "@ConditionNote__c", row.ConditionNote__c);
                AddP(cmd, "@Manufacturer__c", row.Manufacturer__c);
                AddP(cmd, "@ServedArea__c", row.ServedArea__c);
                AddP(cmd, "@ParentID", row.ParentID);
                cmd.Parameters.AddWithValue("@level", row.level);
                AddP(cmd, "@errmsg", null);
                cmd.ExecuteNonQuery();
            }

        }

        /// <summary>Skriver én rad til tbl_mapping_result (brukes for tildelinger og «MANGLER_I_SF»).</summary>
        private static void LogMappingResult(SqlConnection conn, string byggSfId, int level, string typ, string oid, string sfid, string note, int written, int fillsGap)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"INSERT INTO tbl_mapping_result (run_id, bygg_sf_id, level, type, oracle_asset_id, sf_asset_id, note, written, fills_gap)
 VALUES (@run_id, @bygg, @level, @type, @oid, @sfid, @note, @written, @fills_gap);";
                AddP(cmd, "@run_id", _runId);
                AddP(cmd, "@bygg", byggSfId);
                cmd.Parameters.AddWithValue("@level", level);
                AddP(cmd, "@type", typ);
                AddP(cmd, "@oid", oid);
                AddP(cmd, "@sfid", sfid);
                AddP(cmd, "@note", note);
                cmd.Parameters.AddWithValue("@written", written);
                cmd.Parameters.AddWithValue("@fills_gap", fillsGap);
                cmd.ExecuteNonQuery();
            }
        }

        private static void AddP(SqlCommand cmd, string name, string value)
        {
            cmd.Parameters.AddWithValue(name, value is null ? global::System.DBNull.Value : value);
        }

        private static void EnsureColumn(SqlConnection conn, string tableName, string columnName, string columnDef)
        {

            // Sjekk om kolonnen finnes fra før, slik at vi unngår "duplicate column name"
            // (og støyen fra SQLite-loggeren) ved gjentatte kjøringer.
            if (ColumnExists(conn, tableName, columnName))
                return;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"IF COL_LENGTH('{tableName}','{columnName}') IS NULL ALTER TABLE {tableName} ADD {columnName} {columnDef};";
                cmd.ExecuteNonQuery();
            }

        }

        /// <summary>Sant hvis kolonnen finnes i tabellen. / True if the column exists in the table.</summary>
        private static bool ColumnExists(SqlConnection conn, string tableName, string columnName)
        {

            using (var cmd = conn.CreateCommand())
            {
                // SQL Server: INFORMATION_SCHEMA.COLUMNS (SQLite PRAGMA table_info ikke støttet)
                cmd.CommandText = $"SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = @tableName AND COLUMN_NAME = @columnName";
                cmd.Parameters.AddWithValue("@tableName", tableName);
                cmd.Parameters.AddWithValue("@columnName", columnName);
                var result = cmd.ExecuteScalar();
                return result is not null && !ReferenceEquals(result, DBNull.Value);
            }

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
            return value;
        }

        private static string DbStr(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name].ToString();
        }

        private static object DbObj(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return null;
            return r[name];
        }

        public static List<AvtaleItem> GetAvtalesWithBuilding(SqlConnection conn)
        {
            var result = new List<AvtaleItem>();

            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT sf_avtale_id, location_id, contact_id, owner_id, account_id " + "FROM tbl_sf_avtale_details " + "WHERE location_id IS NOT NULL AND contact_id IS NOT NULL " + "ORDER BY sf_avtale_id";

                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                            result.Add(new AvtaleItem()
                            {
                                sf_avtale_id = Nz(Conversions.ToString(r["sf_avtale_id"])),
                                location_id = Nz(Conversions.ToString(r["location_id"])),
                                contact_id = Nz(Conversions.ToString(r["contact_id"])),
                                owner_id = Nz(Conversions.ToString(r["owner_id"])),
                                account_id = Nz(Conversions.ToString(r["account_id"]))
                            });
                    }
                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine($"Error in GetAvtalesWithBuilding: {ex.Message}");
            }

            return result;
        }

        public class AvtaleItem
        {
            public string sf_avtale_id { get; set; }
            public string location_id { get; set; }
            public string contact_id { get; set; }
            public string owner_id { get; set; }
            public string account_id { get; set; }
        }

    }
}