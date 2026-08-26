using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    static class MaintPlanType
    {
        public class MaintPlan
        {
            public string Title { get; set; }
            public string ServiceContractId { get; set; }
            public string LocationId { get; set; }
            public string ContactId { get; set; }
            public string OwnerID { get; set; }
            public string ServiceTerritory__c { get; set; }
            public string plandesc { get; set; }
        }

        public class MaintRule
        {
            public string ruledesc { get; set; }
            public string worktypeid { get; set; }
            public string OwnerID { get; set; }
            public string pattern { get; set; }
        }
        public class CompositeSubResponse2
        {
            public string referenceId { get; set; }
            public int httpStatusCode { get; set; }
            public JToken body { get; set; } // 🔥 IKKE JObject
        }
        public class PostAssetResult2
        {
            public List<CompositeSubResponse2> Name { get; set; }
            public string errmsg { get; set; }
            public string row_id { get; set; }
        }
        private static List<CompositeSubResponse2> ParseCompositeResponse(string responseText)
        {

            var results = new List<CompositeSubResponse2>();

            if (string.IsNullOrWhiteSpace(responseText))
            {
                return results;
            }

            JObject root;

            try
            {
                root = JObject.Parse(responseText);
            }
            catch (Exception ex)
            {
                // returner tom liste hvis JSON er invalid
                return results;
            }

            var arr = root["compositeResponse"];

            if (arr is null || arr.Type != JTokenType.Array)
            {
                return results;
            }

            foreach (var item in arr)
            {

                CompositeSubResponse2 @init = new CompositeSubResponse2();
                var subResp = (@init.referenceId = item["referenceId"]?.ToString(), @init.httpStatusCode = item["httpStatusCode"] is not null ? (int)item["httpStatusCode"] : 0, @init.body = item["body"], @init).@init; // 🔥 VIKTIG: JToken, ikke cast

                results.Add(subResp);

            }

            return results;

        }
        public class SfMaintPlan
        {
            public string fk_row_id { get; set; }
            public string sf_mainplan_id { get; set; }
            public string errormsg { get; set; }
            public string title { get; set; }
        }
        public static SfMaintPlan GetSfMaintPlanByPk(SqlConnection conn, string fk_row_id)
        {

            string sql = @"SELECT *
                          FROM tbl_sf_maintplan
                          WHERE fk_row_id = @fk_row_id;";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@fk_row_id", string.IsNullOrEmpty(fk_row_id) ? global::System.DBNull.Value : fk_row_id);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new SfMaintPlan()
                    {
                        fk_row_id = DbStr(reader, "fk_row_id"),
                        sf_mainplan_id = DbStr(reader, "sf_mainplan_id"),
                        errormsg = DbStr(reader, "errormsg"),
                        title = DbStr(reader, "title")
                    };

                }
            }

        }
        public class MaintPlanOracle
        {
            public string ROW_ID { get; set; }
            public string NAME { get; set; }
            public string DESC_TEXT { get; set; }
            public object CREATED { get; set; }
            public object LAST_UPD { get; set; }
            public string CREATED_BY { get; set; }
            public string LAST_UPD_BY { get; set; }
            public string LOGIN { get; set; }
            public string ACTIVE_FLG { get; set; }
        }
        public static List<MaintPlanOracle> GetMaintPlanFromOracle(OracleConnection connection, string avtaleId)
        {

            string sql = @"SELECT T2.CONFLICT_ID,
       T2.LAST_UPD,
       T2.CREATED,
       T2.LAST_UPD_BY,
       T2.CREATED_BY,
       T2.MODIFICATION_NUM,
       T2.ROW_ID,
       T2.PRIORITY_CD,
       T2.OPTIONAL_FLG,
       T2.RESET_TM_TRG_FLG,
       T2.NAME,
       T2.LAST_RUN_DT,
       T1.LOGIN,
       T2.TRIG_MIN_SR_CNT,
       T2.TRIG_LKBK_DAYS,
       T2.ACTIVE_FLG,
       T2.DESC_TEXT
  FROM SIEBEL.S_USER T1,
       SIEBEL.S_PM_PLNITM T2
 WHERE T2.CREATED_BY = T1.PAR_ROW_ID
   AND T2.X_DOC_AGREE_ID = :avtaleid";

            var result = new List<MaintPlanOracle>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;

                var @param = cmd.Parameters.Add("avtaleid", OracleDbType.Varchar2);
                @param.Value = avtaleId;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new MaintPlanOracle()
                        {
                            ROW_ID = DbStr(reader, "ROW_ID"),
                            NAME = DbStr(reader, "NAME"),
                            DESC_TEXT = DbStr(reader, "DESC_TEXT"),
                            CREATED = DbObj(reader, "CREATED"),
                            LAST_UPD = DbObj(reader, "LAST_UPD"),
                            CREATED_BY = DbStr(reader, "CREATED_BY"),
                            LAST_UPD_BY = DbStr(reader, "LAST_UPD_BY"),
                            LOGIN = DbStr(reader, "LOGIN"),
                            ACTIVE_FLG = DbStr(reader, "ACTIVE_FLG")

                        });

                }
            }

            return result;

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
        public class MaintPlanVisit
        {
            public string ROW_ID { get; set; }
            public string NAME { get; set; }
            public string PM_PLNITM_ID { get; set; }
            public int? TRIG_DAY_NUM { get; set; }
            public int? TRIG_MONTH_NUM { get; set; }
            public object PERIOD_START_VAL { get; set; }
            public object PERIOD_END_VAL { get; set; }
            public object CREATED { get; set; }
            public object LAST_UPD { get; set; }
            public string CREATED_BY { get; set; }
            public string LAST_UPD_BY { get; set; }
        }
        public static List<MaintPlanVisit> GetMaintPlanVisitsFromOracle(OracleConnection connection, string avtaleId)
        {

            string sql = @"SELECT T1.CONFLICT_ID,
       T1.LAST_UPD,
       T1.CREATED,
       T1.LAST_UPD_BY,
       T1.CREATED_BY,
       T1.MODIFICATION_NUM,
       T1.ROW_ID,
       T1.PERIOD_END_VAL,
       T1.TRIG_DAY_NUM,
       T1.TRIG_MONTH_NUM,
       T1.NAME,
       T1.PM_PLNITM_ID,
       T1.PERIOD_START_VAL
  FROM SIEBEL.S_PM_PLNITM_TRG T1
 WHERE T1.TRIG_TYPE_CD = 'Date'
   AND T1.PM_PLNITM_ID = :avtaleid
 ORDER BY T1.PM_PLNITM_ID,
          T1.PERIOD_START_VAL,
          T1.PERIOD_END_VAL";

            var result = new List<MaintPlanVisit>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;

                var @param = cmd.Parameters.Add("avtaleid", OracleDbType.Varchar2);
                @param.Value = avtaleId;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new MaintPlanVisit()
                        {
                            ROW_ID = DbStr(reader, "ROW_ID"),
                            NAME = DbStr(reader, "NAME"),
                            PM_PLNITM_ID = DbStr(reader, "PM_PLNITM_ID"),
                            TRIG_DAY_NUM = DbInt(reader, "TRIG_DAY_NUM"),
                            TRIG_MONTH_NUM = DbInt(reader, "TRIG_MONTH_NUM"),
                            PERIOD_START_VAL = DbObj(reader, "PERIOD_START_VAL"),
                            PERIOD_END_VAL = DbObj(reader, "PERIOD_END_VAL"),
                            CREATED = DbObj(reader, "CREATED"),
                            LAST_UPD = DbObj(reader, "LAST_UPD"),
                            CREATED_BY = DbStr(reader, "CREATED_BY"),
                            LAST_UPD_BY = DbStr(reader, "LAST_UPD_BY")

                        });

                }
            }

            return result;

        }
        private static int? DbInt(IDataRecord r, string name)
        {
            if (ReferenceEquals(r[name], DBNull.Value))
                return default;
            return Convert.ToInt32(r[name]);
        }
        public class MaintPlanRecord
        {
            public string PM_PLNITM_ID { get; set; }
            public string DESC_TEXT { get; set; }
            public string SR_TITLE { get; set; }
            public string BU_ID { get; set; }
            public string PR_SYMPTOM_CD { get; set; }
            public string SR_NUM { get; set; }
            public string SR_TYPE_CD { get; set; }
            public string SR_SEV_CD { get; set; }
            public string SR_STAT_ID { get; set; }
            public string SR_SUB_AREA { get; set; }
            public string SR_SUB_STAT_ID { get; set; }
            public string SR_AREA { get; set; }
            public string SR_PRIO_CD { get; set; }
        }
        public static List<MaintPlanRecord> GetMaintPlantTypeFromOracle(OracleConnection connection, string avtaleId)
        {

            string sql = @"SELECT T5.DESC_TEXT,
       T5.SR_TITLE,
       T5.BU_ID,
       T5.PR_SYMPTOM_CD,
       T5.SR_NUM,
       T5.SR_TYPE_CD,
       T5.SR_SEV_CD,
       T5.SR_STAT_ID,
       T5.SR_SUB_AREA,
       T5.SR_SUB_STAT_ID,
       T5.SR_AREA,
       T5.SR_PRIO_CD,
       T1.PM_PLNITM_ID
  FROM SIEBEL.S_PMITM_SRTMPL  T1,
       SIEBEL.S_USER          T2,
       SIEBEL.S_USER          T3,
       SIEBEL.S_CONTACT       T4,
       SIEBEL.S_SRV_REQ       T5
 WHERE T5.CREATED_BY   = T2.PAR_ROW_ID(+)
   AND T5.CREATED_BY   = T4.PAR_ROW_ID(+)
   AND T5.LAST_UPD_BY  = T3.PAR_ROW_ID(+)
   AND T1.SR_TMPL_ID   = T5.ROW_ID
   AND T5.TEMPLATE_FLG = 'Y'
   AND T1.PM_PLNITM_ID = :avtaleid";

            var result = new List<MaintPlanRecord>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;

                var @param = cmd.Parameters.Add("avtaleid", OracleDbType.Varchar2);
                @param.Value = avtaleId;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new MaintPlanRecord()
                        {
                            PM_PLNITM_ID = DbStr(reader, "PM_PLNITM_ID"),
                            DESC_TEXT = DbStr(reader, "DESC_TEXT"),
                            SR_TITLE = DbStr(reader, "SR_TITLE"),
                            BU_ID = DbStr(reader, "BU_ID"),
                            PR_SYMPTOM_CD = DbStr(reader, "PR_SYMPTOM_CD"),
                            SR_NUM = DbStr(reader, "SR_NUM"),
                            SR_TYPE_CD = DbStr(reader, "SR_TYPE_CD"),
                            SR_SEV_CD = DbStr(reader, "SR_SEV_CD"),
                            SR_STAT_ID = DbStr(reader, "SR_STAT_ID"),
                            SR_SUB_AREA = DbStr(reader, "SR_SUB_AREA"),
                            SR_SUB_STAT_ID = DbStr(reader, "SR_SUB_STAT_ID"),
                            SR_AREA = DbStr(reader, "SR_AREA"),
                            SR_PRIO_CD = DbStr(reader, "SR_PRIO_CD")

                        });

                }
            }

            return result;

        }
        public class SfMaintenanceWorkRule
        {
            public string fk_row_id { get; set; }
            public string sf_main_wr_id { get; set; }
            public string errormsg { get; set; }
            public string ruledesc { get; set; }
            public string worktypeid { get; set; }
            public string pattern { get; set; }
        }
        public static SfMaintenanceWorkRule GetSfMaintenanceWorkRuleByPk(SqlConnection conn, string fk_row_id)
        {

            string sql = @"SELECT *
  FROM tbl_sf_MaintenanceWorkRule
 WHERE fk_row_id = @fk_row_id;";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@fk_row_id", string.IsNullOrEmpty(fk_row_id) ? global::System.DBNull.Value : fk_row_id);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new SfMaintenanceWorkRule()
                    {
                        fk_row_id = DbStr(reader, "fk_row_id"),
                        sf_main_wr_id = DbStr(reader, "sf_main_wr_id"),
                        errormsg = DbStr(reader, "errormsg"),
                        ruledesc = DbStr(reader, "ruledesc"),
                        worktypeid = DbStr(reader, "worktypeid"),
                        pattern = DbStr(reader, "pattern")
                    };

                }
            }

        }
        public class MaintPlanSfAsset
        {
            public string asset_id { get; set; }
            public string asset_sf_id { get; set; }
            public string sf_row_id { get; set; }
            public int? nr { get; set; }
        }
        public class MaintPlanVilkaar
        {
            public string RowId { get; set; }
            public string City { get; set; }
            public string OwnerAssetNum { get; set; }
            public string PerAddrId { get; set; }
            public string ZipCode { get; set; }
            public string ProdIntId { get; set; }
            public string Name { get; set; }
            public string AgreeItemId { get; set; }
            public object EffStartDate { get; set; }
            public object EffEndDate { get; set; }
            public string Country { get; set; }
            public string PartNum { get; set; }
            public string AssetId { get; set; }
            public string Address { get; set; }
            public object InstallDate { get; set; }
            public string AssetNum { get; set; }
            public string PoNum { get; set; }
            public string ProdId { get; set; }
            public string PmPlanItemId { get; set; }
        }
        public static List<MaintPlanVilkaar> GetMaintPlanVilkaarFromOracle(OracleConnection connection, string avtaleid)
        {

            string sql = @"SELECT
    T10.ROW_ID,
    T9.CITY,
    T6.OWNER_ASSET_NUM,
    T6.PER_ADDR_ID,
    T9.ZIPCODE,
    T7.PROD_INT_ID,
    T1.NAME,
    T10.AGREE_ITEM_ID,
    T10.EFF_START_DT,
    T10.EFF_END_DT,
    T9.COUNTRY,
    T1.PART_NUM,
    T7.ASSET_ID,
    T9.ADDR,
    T6.INSTALL_DT,
    T6.ASSET_NUM,
    T5.PO_NUM,
    T6.PROD_ID,
    T4.PM_PLNITM_ID
FROM
    SIEBEL.S_PROD_INT       T1,
    SIEBEL.S_PROD_INT       T2,
    SIEBEL.S_ORG_EXT        T3,
    SIEBEL.S_ENTLMNT_PMITM  T4,
    SIEBEL.S_DOC_AGREE      T5,
    SIEBEL.S_ASSET          T6,
    SIEBEL.S_AGREE_ITEM     T7,
    SIEBEL.S_ORG_EXT        T8,
    SIEBEL.S_ADDR_PER       T9,
    SIEBEL.S_ENTLMNT        T10
WHERE
        T10.PAR_AGREE_ID = T5.ROW_ID(+)
    AND T7.ASSET_ID = T6.ROW_ID(+)
    AND T6.PER_ADDR_ID = T9.ROW_ID(+)
    AND T10.AGREE_ITEM_ID = T7.ROW_ID(+)
    AND T7.PROD_INT_ID = T1.ROW_ID(+)
    AND T5.TARGET_OU_ID = T3.PAR_ROW_ID(+)
    AND T3.MASTER_OU_ID = T8.PAR_ROW_ID(+)
    AND T6.PROD_ID = T2.ROW_ID(+)
    AND T4.ENTLMT_ID = T10.ROW_ID
    AND T4.PM_PLNITM_ID = :avtaleid";

            var result = new List<MaintPlanVilkaar>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.BindByName = true;

                var @param = cmd.CreateParameter();
                @param.ParameterName = "avtaleid";
                @param.Value = avtaleid;
                cmd.Parameters.Add(@param);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new MaintPlanVilkaar()
                        {
                            RowId = DbStr(reader, "ROW_ID"),
                            City = DbStr(reader, "CITY"),
                            OwnerAssetNum = DbStr(reader, "OWNER_ASSET_NUM"),
                            PerAddrId = DbStr(reader, "PER_ADDR_ID"),
                            ZipCode = DbStr(reader, "ZIPCODE"),
                            ProdIntId = DbStr(reader, "PROD_INT_ID"),
                            Name = DbStr(reader, "NAME"),
                            AgreeItemId = DbStr(reader, "AGREE_ITEM_ID"),
                            EffStartDate = DbObj(reader, "EFF_START_DT"),
                            EffEndDate = DbObj(reader, "EFF_END_DT"),
                            Country = DbStr(reader, "COUNTRY"),
                            PartNum = DbStr(reader, "PART_NUM"),
                            AssetId = DbStr(reader, "ASSET_ID"),
                            Address = DbStr(reader, "ADDR"),
                            InstallDate = DbObj(reader, "INSTALL_DT"),
                            AssetNum = DbStr(reader, "ASSET_NUM"),
                            PoNum = DbStr(reader, "PO_NUM"),
                            ProdId = DbStr(reader, "PROD_ID"),
                            PmPlanItemId = DbStr(reader, "PM_PLNITM_ID")

                        });

                }
            }

            return result;

        }
        public class SfAsset
        {
            public string asset_id { get; set; }
            public string asset_sf_id { get; set; }
            public string errormsg { get; set; }
            public string name { get; set; }
            public string product_id { get; set; }
        }
        public static SfAsset GetSfAssetRecord(SqlConnection conn, string asset_id)
        {

            string sql = "SELECT * FROM tbl_sf_asset WHERE asset_id = @asset_id";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@asset_id", string.IsNullOrEmpty(asset_id) ? global::System.DBNull.Value : asset_id);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new SfAsset()
                    {
                        asset_id = DbStr(reader, "asset_id"),
                        asset_sf_id = DbStr(reader, "asset_sf_id"),
                        errormsg = DbStr(reader, "errmsg"),
                        name = DbStr(reader, "name")
                    };
                    // .product_id = DbStr(reader, "product_id")
                }
            }

        }
        public static List<MaintPlanSfAsset> GetMaintPlanSfAssets(OracleConnection oracleConnection, SqlConnection conn, string avtaleId)
        {

            // 1) Hent assets fra Oracle
            var assets = GetMaintPlanVilkaarFromOracle(oracleConnection, avtaleId);

            if (assets is null || assets.Count == 0)
            {
                return new List<MaintPlanSfAsset>();
            }

            var result = new List<MaintPlanSfAsset>();
            int nr = 0;

            // 2) Slå opp SF asset pr asset_id
            foreach (var a in assets)
            {

                string assetId = a.AssetId;

                if (string.IsNullOrWhiteSpace(assetId))
                {
                    continue;
                }

                var sf = GetSfAssetRecord(conn, assetId);

                if (sf is not null)
                {

                    nr += 1;

                    result.Add(new MaintPlanSfAsset()
                    {
                        asset_id = assetId,
                        asset_sf_id = sf.asset_sf_id,
                        nr = nr
                    });
                }

                else
                {
                    // behold også de som ikke finnes i SF
                    result.Add(new MaintPlanSfAsset()
                    {
                        asset_id = assetId,
                        asset_sf_id = null,
                        sf_row_id = null
                    });
                }

            }

            // 3) Fjern tomme og duplikater
            var filtered = result.Where(x => !string.IsNullOrWhiteSpace(x.asset_sf_id) || !string.IsNullOrWhiteSpace(x.sf_row_id)).GroupBy(x => $"{x.asset_sf_id}|{x.sf_row_id}").Select(g => g.First()).ToList();

            return filtered;

        }
        public class SfMaintPlan2
        {
            public string fk_row_id { get; set; }
            public string ServiceContractId { get; set; }
            public string LocationId { get; set; }
            public string ContactId { get; set; }
            public string title { get; set; }
            public string ServiceTerritory__c { get; set; }
            public string plandesc { get; set; }
            public string errormsg { get; set; }
            public string sf_mainplan_id { get; set; }
            public string ownerid { get; set; }
        }
        public static void SaveSfMaintPlan(SqlConnection conn, SfMaintPlan2 row)
        {

            string sql = @"MERGE tbl_sf_maintplan AS tgt
USING (SELECT
    @fk_row_id AS fk_row_id, @ServiceContractId AS ServiceContractId, @LocationId AS LocationId, @ContactId AS ContactId, @title AS title,
    @ServiceTerritory__c AS ServiceTerritory__c, @plandesc AS plandesc, @errormsg AS errormsg, @sf_mainplan_id AS sf_mainplan_id, @ownerid AS ownerid
) AS src(fk_row_id, ServiceContractId, LocationId, ContactId, title, ServiceTerritory__c, plandesc, errormsg, sf_mainplan_id, ownerid)
ON tgt.fk_row_id = src.fk_row_id
WHEN MATCHED THEN UPDATE SET
    ServiceContractId   = src.ServiceContractId,
    LocationId          = src.LocationId,
    ContactId           = src.ContactId,
    title               = src.title,
    ServiceTerritory__c = src.ServiceTerritory__c,
    plandesc            = src.plandesc,
    errormsg            = src.errormsg,
    ownerid             = src.ownerid,
    sf_mainplan_id      = src.sf_mainplan_id
WHEN NOT MATCHED THEN INSERT (
    fk_row_id, ServiceContractId, LocationId, ContactId, title,
    ServiceTerritory__c, plandesc, errormsg, sf_mainplan_id, ownerid
) VALUES (
    src.fk_row_id, src.ServiceContractId, src.LocationId, src.ContactId, src.title,
    src.ServiceTerritory__c, src.plandesc, src.errormsg, src.sf_mainplan_id, src.ownerid
);";

            InvokeDbNonQuery(conn, sql, new Dictionary<string, object>() { { "fk_row_id", row.fk_row_id }, { "ServiceContractId", row.ServiceContractId }, { "LocationId", row.LocationId }, { "ContactId", row.ContactId }, { "title", row.title }, { "ServiceTerritory__c", row.ServiceTerritory__c }, { "plandesc", row.plandesc }, { "errormsg", row.errormsg }, { "sf_mainplan_id", row.sf_mainplan_id }, { "ownerid", row.ownerid } });

        }
        public static void InvokeDbNonQuery(SqlConnection conn, string sql, Dictionary<string, object> @params = null)
        {

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;

                if (@params is not null)
                {
                    foreach (var kvp in @params)
                    {
                        var p = cmd.CreateParameter();
                        p.ParameterName = "@" + kvp.Key;
                        p.Value = kvp.Value is null ? DBNull.Value : kvp.Value;
                        cmd.Parameters.Add(p);
                    }
                }

                cmd.ExecuteNonQuery();

            }

        }
        private static sfAssets.CompositeSubResponse GetCompositeResponseByRef(sfAssets.PostAssetResult result, string referenceId)
        {
            if (result is null || result.Name is null)
                return null;
            return result.Name.FirstOrDefault(x => string.Equals(x.referenceId, referenceId, StringComparison.OrdinalIgnoreCase));
        }

        private static string GetBodyId(JToken body)
        {
            if (body is null)
                return null;

            JObject obj = body as JObject;
            if (obj is null)
                return null;

            return obj["id"]?.ToString();
        }

        private static string GetBodyError(JToken body)
        {
            if (body is null)
                return null;

            JObject obj = body as JObject;
            if (obj is null)
                return body.ToString(Formatting.None);

            if (obj["errorCode"] is not null || obj["message"] is not null)
            {
                return obj["errorCode"]?.ToString() + " - " + obj["message"]?.ToString();
            }

            return obj.ToString(Formatting.None);
        }
        public static void CreateAllMainPlans(OracleConnection OracleConnection, string dep, SqlConnection conn, string sf_token, string apiurl, string ocpkey, string env, string ServiceTerritory__c)
        {
            try
            {
                var Avtaler = ContractLineItems.GetAllSfAvtaleRecords(conn, dep);

                foreach (var av in Avtaler)
                {
                    LogHelper.WriteLine($"Avtale {av.name}");
                    if (av.name == "Målselv Helsetun")
                    {
                        Debug.Print("ding");
                    }
                    var OraAvtale = GetOracleContactData.GetAvtalerNOfromOracleByAvtaleId(OracleConnection, av.avtaleid);
                    var location = new Locations1.ByggDto();
                    if (OraAvtale.Count > 0)
                    {
                        location = Locations1.GetByggRecord(conn, OraAvtale[0].BYGGID);
                    }
                    else
                    {
                        Debug.Print("Sing");
                    }

                    // If av.ContractID = "810UB00000FK7HdYAL" Then
                    string Contactid = null;
                    string billing = null;
                    string Contact = null;
                    if (Strings.InStr(av.ContactId, "003") == 0)
                    {
                        var Contacts = AvtaleContact.GetSfAvtaleContactDetails(conn, av.avtaleid);
                        Debug.Print("");
                        foreach (var rl in Contacts)
                        {
                            switch (rl.role ?? "")
                            {
                                case "contact":
                                    {
                                        Contact = rl.sf_contactid;
                                        break;
                                    }
                                case "billing":
                                    {
                                        billing = rl.sf_contactid;
                                        break;
                                    }
                            }
                        }
                        if (Strings.InStr(Contact, "003") == 0 && Strings.InStr(billing, "003") == 0)
                        {
                            Contactid = "003Sh00000nzX4TIAU";
                        }
                        else if (Strings.InStr(Contact, "003") > 0)
                        {
                            Contactid = Contact;
                        }
                        else
                        {
                            Contactid = billing;
                        }
                    }
                    else
                    {
                        Contactid = av.ContactId;
                    }
                    CreateOrUpdateMaintPlan(OracleConnection, av.ContractID, location.ByggSfId, Contactid, av.OwnerID, av.avtaleid, conn, sf_token, apiurl, ocpkey, env, ServiceTerritory__c);
                    // End If

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }

        }

        public static void CreateOrUpdateMaintPlan(OracleConnection OracleConnection, string ServiceContractId, string LocationId, string ContactId, string Ownerid, string AvtaleId, SqlConnection conn, string sf_token, string apiurl, string ocpkey, string env, string ServiceTerritory__c)
        {
            try
            {


                var WorkTypeMap = AppConfig.GetWorkTypeMap(env);

                // 1) Hent vedlikeholdsplan fra Oracle
                var rows = GetMaintPlanFromOracle(OracleConnection, AvtaleId);

                foreach (var rn in rows)
                {

                    var sf_row = GetSfMaintPlanByPk(conn, rn.ROW_ID);

                    if (sf_row is null || string.IsNullOrEmpty(sf_row.sf_mainplan_id))
                    {

                        // -----------------------------
                        // PLAN
                        // -----------------------------
                        string NewOwnerId = Ownerid;
                        if (env == "TEST")
                        {
                            NewOwnerId = "005Sh000005LzSDIA0"; // - GK Koordinator   Ändrad från: 005UB00000Gz6VhYAJ
                        }


                        var maintPlan = new MaintPlan()
                        {
                            ServiceContractId = ServiceContractId,
                            LocationId = LocationId,
                            ContactId = ContactId,
                            Title = rn.NAME,
                            OwnerID = NewOwnerId,
                            ServiceTerritory__c = ServiceTerritory__c,
                            plandesc = rn.NAME
                        };

                        int nr = 0;

                        // -----------------------------
                        // RULES
                        // -----------------------------
                        var Rules = GetMaintPlanVisitsFromOracle(OracleConnection, rn.ROW_ID);
                        var maintWork = new List<MaintRule>();
                        var SaveWork = new List<object>();

                        foreach (var rl in Rules)
                        {

                            var Vedlikehold = GetMaintPlantTypeFromOracle(OracleConnection, rn.ROW_ID);

                            string worktypeid;
                            if (env == "PROD")
                            {


                                if (Vedlikehold[0].SR_TITLE == "Vedlikehold Tekn. inst.")
                                {
                                    worktypeid = "08qSh0000000atmIAA";
                                }
                                else if (Vedlikehold[0].SR_TITLE == "Tilsyn Tekn. inst.")
                                {
                                    worktypeid = "08qSh0000000atnIAA";
                                }
                                else
                                {
                                    LogHelper.WriteLine("Ukjent Vedlikehold Mal");
                                    worktypeid = "08qSh0000000atmIAA";
                                }
                            }
                            else if (Vedlikehold[0].SR_TITLE == "Vedlikehold Tekn. inst.")
                            {
                                worktypeid = "08qSh0000000atCIAQ";
                                //worktypeid = "08qUB000000BXNFYA4";   Verkar inte finnas i SF
                            }
                            else if (Vedlikehold[0].SR_TITLE == "Tilsyn Tekn. inst.")
                            {
                                worktypeid = "08qSh0000000atCIAQ";
                                //worktypeid = "08qUB000000BXNFYA4";   Verkar inte finnas i SF
                            }
                            else
                            {
                                LogHelper.WriteLine("Ukjent Vedlikehold Mal");
                                worktypeid = "08qSh0000000atCIAQ";
                                //worktypeid = "08qUB000000BXNFYA4";   Verkar inte finnas i SF
                            }
                            var Rlraden = GetSfMaintenanceWorkRuleByPk(conn, rl.ROW_ID);

                            if (Rlraden is null || string.IsNullOrEmpty(Rlraden.sf_main_wr_id))
                            {

                                nr += 1;

                                var day = rl.TRIG_DAY_NUM;
                                var mnd = rl.TRIG_MONTH_NUM;

                                string ruleDesc = $"Vedlikehold {nr}";
                                string pattern = $"FREQ=YEARLY;BYMONTHDAY={day};BYMONTH={mnd};";

                                maintWork.Add(new MaintRule()
                                {
                                    ruledesc = ruleDesc,
                                    worktypeid = worktypeid,
                                    OwnerID = NewOwnerId,
                                    pattern = pattern
                                });

                                SaveWork.Add(new
                                {
                                    id = nr,
                                    ruledesc = ruleDesc,
                                    worktypeid,
                                    pattern,
                                    fk_row_id = rl.ROW_ID
                                });
                            }

                        }

                        // -----------------------------
                        // ASSETS
                        // -----------------------------
                        var assetene = GetMaintPlanSfAssets(OracleConnection, conn, rn.ROW_ID);

                        var assetIds = new List<string>();

                        foreach (var a in assetene)
                            assetIds.Add(a.asset_sf_id);

                        // -----------------------------
                        // POST
                        // -----------------------------
                        var svar = PostMaintPlan(sf_token, assetIds, maintWork, maintPlan, apiurl, ocpkey);

                        string sfMaintPlanId = null;

                        // -----------------------------
                        // HANDLE RESPONSE
                        // -----------------------------
                        foreach (var sv in svar.Name)
                        {

                            LogHelper.WriteLine(sv.referenceId);

                            // -----------------------------
                            // PLAN
                            // -----------------------------
                            if (sv.referenceId == "insertedMP")
                            {

                                var rowToSave = new SfMaintPlan2()
                                {
                                    fk_row_id = rn.ROW_ID,
                                    ServiceContractId = ServiceContractId,
                                    LocationId = LocationId,
                                    ContactId = ContactId,
                                    title = rn.NAME,
                                    ServiceTerritory__c = "0HhSh00000006jlKAA",
                                    plandesc = rn.DESC_TEXT,
                                    errormsg = GetBodyError(sv.body),
                                    sf_mainplan_id = GetBodyId(sv.body)
                                };

                                sfMaintPlanId = GetBodyId(sv.body);

                                SaveSfMaintPlan(conn, rowToSave);
                            }

                            // -----------------------------
                            // RULES
                            // -----------------------------
                            if (sv.referenceId.StartsWith("insertedMWR"))
                            {

                                string nummerStr = sv.referenceId.Replace("insertedMWR", "");
                                int nummer = int.Parse(nummerStr);

                                var rad = SaveWork.FirstOrDefault(x => Operators.ConditionalCompareObjectEqual(((dynamic)x).id, nummer, false));

                                if (rad is not null)
                                {

                                    var rowToSave2 = new SfMaintenanceWorkRule2()
                                    {
                                        fk_row_id = Conversions.ToString(((dynamic)rad).fk_row_id),
                                        ruledesc = Conversions.ToString(((dynamic)rad).ruledesc),
                                        worktypeid = Conversions.ToString(((dynamic)rad).worktypeid),
                                        pattern = Conversions.ToString(((dynamic)rad).pattern),
                                        sf_main_wr_id = GetBodyId(sv.body),
                                        errormsg = GetBodyError(sv.body),
                                        sf_maintplan_id = sfMaintPlanId
                                    };

                                    SaveSfMaintenanceWorkRule(conn, rowToSave2);
                                }
                            }

                            // -----------------------------
                            // ASSETS
                            // -----------------------------
                            if (sv.referenceId.StartsWith("ma"))
                            {

                                string nummerStr = sv.referenceId.Replace("ma", "");
                                int nummer = int.Parse(nummerStr);

                                var rad3 = assetene.FirstOrDefault(x => x.nr == nummer);

                                if (rad3 is not null)
                                {

                                    var rowToSave3 = new SfMaintenanceAsset()
                                    {
                                        fk_row_id = rad3.asset_id,
                                        sf_asset_id = rad3.asset_sf_id,
                                        errormsg = GetBodyError(sv.body),
                                        MaintenancePlanId = sfMaintPlanId,
                                        wk_asset_id = GetBodyId(sv.body)
                                    };

                                    SaveSfMaintenanceAsset(conn, rowToSave3);
                                }
                            }

                        }
                    }

                    else
                    {
                        LogHelper.WriteLine("Plan: " + rn.NAME + " already created");
                        var avtaleContact = AvtaleContact.GetSfAvtaleContactDetails(conn, AvtaleId).FirstOrDefault(x => string.Equals(x.role, "contact", StringComparison.OrdinalIgnoreCase));
                        if (avtaleContact is not null)
                        {
                            if (Strings.InStr(avtaleContact.sf_contactid, "003") == 0)
                            {
                                LogHelper.WriteLine(AvtaleContact.EnsureMaintenancePlanContactId(sf_row.sf_mainplan_id, ContactId, sf_token, apiurl, ocpkey));
                            }
                            else
                            {
                                LogHelper.WriteLine(AvtaleContact.EnsureMaintenancePlanContactId(sf_row.sf_mainplan_id, avtaleContact.sf_contactid, sf_token, apiurl, ocpkey));
                            }
                        }

                        else
                        {
                            LogHelper.WriteLine("Ingen contactid tilgjengelig");
                        }
                    }

                }
            }
            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }

        }
        public class SfMaintenanceAsset
        {
            public string fk_row_id { get; set; }
            public string sf_asset_id { get; set; }
            public string errormsg { get; set; }
            public string MaintenancePlanId { get; set; }
            public string wk_asset_id { get; set; }
        }
        public static void SaveSfMaintenanceAsset(SqlConnection conn, SfMaintenanceAsset row)
        {

            string sql = @"MERGE tbl_sf_MaintenanceAsset AS tgt
USING (SELECT
    @fk_row_id AS fk_row_id, @sf_asset_id AS sf_asset_id, @errormsg AS errormsg, @MaintenancePlanId AS MaintenancePlanId, @wk_asset_id AS wk_asset_id
) AS src(fk_row_id, sf_asset_id, errormsg, MaintenancePlanId, wk_asset_id)
ON tgt.fk_row_id = src.fk_row_id
WHEN MATCHED THEN UPDATE SET
    sf_asset_id        = src.sf_asset_id,
    errormsg           = src.errormsg,
    wk_asset_id        = src.wk_asset_id,
    MaintenancePlanId  = src.MaintenancePlanId
WHEN NOT MATCHED THEN INSERT (
    fk_row_id, sf_asset_id, errormsg, MaintenancePlanId, wk_asset_id
) VALUES (
    src.fk_row_id, src.sf_asset_id, src.errormsg, src.MaintenancePlanId, src.wk_asset_id
);";

            InvokeDbNonQuery(conn, sql, new Dictionary<string, object>() { { "fk_row_id", row.fk_row_id }, { "sf_asset_id", row.sf_asset_id }, { "errormsg", row.errormsg }, { "MaintenancePlanId", row.MaintenancePlanId }, { "wk_asset_id", row.wk_asset_id } });

        }
        public class SfMaintenanceWorkRule2
        {
            public string fk_row_id { get; set; }
            public string ruledesc { get; set; }
            public string worktypeid { get; set; }
            public string pattern { get; set; }
            public string sf_main_wr_id { get; set; }
            public string errormsg { get; set; }
            public string sf_maintplan_id { get; set; }
            public string ownerid { get; set; }
        }
        public static void SaveSfMaintenanceWorkRule(SqlConnection conn, SfMaintenanceWorkRule2 row)
        {

            string sql = @"MERGE tbl_sf_MaintenanceWorkRule AS tgt
USING (SELECT
    @fk_row_id AS fk_row_id, @ruledesc AS ruledesc, @worktypeid AS worktypeid, @pattern AS pattern, @sf_main_wr_id AS sf_main_wr_id, @errormsg AS errormsg, @sf_maintplan_id AS sf_maintplan_id, @ownerid AS ownerid
) AS src(fk_row_id, ruledesc, worktypeid, pattern, sf_main_wr_id, errormsg, sf_maintplan_id, ownerid)
ON tgt.fk_row_id = src.fk_row_id
WHEN MATCHED THEN UPDATE SET
    ruledesc        = src.ruledesc,
    worktypeid      = src.worktypeid,
    pattern         = src.pattern,
    sf_main_wr_id   = src.sf_main_wr_id,
    sf_maintplan_id = src.sf_maintplan_id,
    ownerid         = src.ownerid,
    errormsg        = src.errormsg
WHEN NOT MATCHED THEN INSERT (
    fk_row_id, ruledesc, worktypeid, pattern, sf_main_wr_id, errormsg, sf_maintplan_id, ownerid
) VALUES (
    src.fk_row_id, src.ruledesc, src.worktypeid, src.pattern, src.sf_main_wr_id, src.errormsg, src.sf_maintplan_id, src.ownerid
);";

            InvokeDbNonQuery(conn, sql, new Dictionary<string, object>() { { "fk_row_id", row.fk_row_id }, { "ruledesc", row.ruledesc }, { "worktypeid", row.worktypeid }, { "pattern", row.pattern }, { "sf_main_wr_id", row.sf_main_wr_id }, { "errormsg", row.errormsg }, { "sf_maintplan_id", row.sf_maintplan_id }, { "ownerid", row.ownerid } });

        }
        public static PostAssetResult2 PostMaintPlan(string sf_token, List<string> assetIds, List<MaintRule> maintRule, MaintPlan maintPlan, string apiurl, string ocpkey)
        {

            var allResponses = new List<CompositeSubResponse2>();

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Add("Authorization", sf_token);

                // ------------------------------------------------
                // 1. PLAN + RULES
                // ------------------------------------------------

                var composite = new List<object>();

                // PLAN
                composite.Add(new
                {
                    url = "/services/data/v62.0/sobjects/MaintenancePlan",
                    @method = "POST",
                    referenceId = "insertedMP",
                    body = new
                    {
                        MaintenancePlanTitle = maintPlan.Title,
                        maintPlan.ServiceContractId,
                        maintPlan.LocationId,
                        maintPlan.ContactId,
                        Ownerid = maintPlan.OwnerID,
                        maintPlan.ServiceTerritory__c,
                        Description = maintPlan.plandesc,
                        GenerationTimeframe = "1",
                        GenerationTimeframeType = "Years"
                    }
                });

                int idx = 1;
                int sort = 0;

                // RULES
                foreach (var mr in maintRule)
                {

                    sort += 1;

                    composite.Add(new
                    {
                        url = "/services/data/v62.0/sobjects/MaintenanceWorkRule",
                        @method = "POST",
                        referenceId = $"insertedMWR{idx}",
                        body = new
                        {
                            ParentMaintenancePlanId = "@{insertedMP.id}",
                            Description__c = mr.ruledesc,
                            WorkTypeId = mr.worktypeid,
                            Ownerid = mr.OwnerID,
                            SortOrder = sort,
                            ServiceAppointmentDuration__c = "3.5",
                            ServiceAppointmentDurationType__c = "Hours",
                            RecurrencePattern = mr.pattern
                        }
                    });

                    idx += 1;
                }

                string body = JsonConvert.SerializeObject(new
                {
                    allOrNone = true,
                    compositeRequest = composite
                });

                var response = client.PostAsync($"{apiurl}/salesforce/v1/composite", new StringContent(body, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var parsed = ParseCompositeResponse(responseText);
                allResponses.AddRange(parsed);

                // Hent planId
                var planItem = parsed.FirstOrDefault(x => x.referenceId == "insertedMP");

                string planId = null;

                if (planItem is not null && planItem.body is not null && planItem.body.Type == JTokenType.Object)
                {

                    planId = planItem.body["id"]?.ToString();
                }

                // ------------------------------------------------
                // 2. ASSETS (BATCHES)
                // ------------------------------------------------

                int batchSize = 25;

                for (int i = 0, loopTo = assetIds.Count - 1; batchSize >= 0 ? i <= loopTo : i >= loopTo; i += batchSize)
                {

                    var batch = assetIds.Skip(i).Take(batchSize).ToList();

                    composite = new List<object>();
                    idx = 1;

                    foreach (var assetId in batch)
                    {

                        composite.Add(new
                        {
                            url = "/services/data/v62.0/sobjects/MaintenanceAsset",
                            @method = "POST",
                            referenceId = $"ma{i + idx}",
                            body = new
                            {
                                MaintenancePlanId = planId,
                                AssetId = assetId
                            }
                        });

                        idx += 1;
                    }

                    body = JsonConvert.SerializeObject(new
                    {
                        allOrNone = true,
                        compositeRequest = composite
                    });

                    response = client.PostAsync($"{apiurl}/salesforce/v1/composite", new StringContent(body, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                    responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    parsed = ParseCompositeResponse(responseText);
                    allResponses.AddRange(parsed);

                }

            }

            // ------------------------------------------------
            // RETURN
            // ------------------------------------------------

            return new PostAssetResult2()
            {
                Name = allResponses,
                errmsg = null,
                row_id = null
            };

        }
    }
}
