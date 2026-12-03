using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using static MigrateFokusToSF.sfAssets;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MigrateFokusToSF
{

    public static class ContractLineItems
    {

        #region Models

        public class SfContractLineItemRow
        {
            public string LN_ROW_ID { get; set; }
            public string PROD_INT_ID { get; set; }
            public string OWNER_ASSET_NUM { get; set; }
            public string PART_NUM { get; set; }
            public string T13NAME { get; set; }
            public string MAPPED_TO { get; set; }
            public string ERRORMSG { get; set; }
            public decimal? COST { get; set; }
            public int? QTY { get; set; }
            public string DOC_AGREE_ID { get; set; }
            public string PROD_CATG_CD { get; set; }
            public string PER_ADDR_ID { get; set; }
            public string LineItemID { get; set; }
            public string pricebookentryId { get; set; }
            public string prodid { get; set; }
            public string locationid { get; set; }
            public string contractid { get; set; }
            public string assetid { get; set; }
        }

        public class SiebelAgreementItemCostRow
        {
            public string PAR_AGREE_ITEM_ID { get; set; }
            public decimal? costprassignment { get; set; }
            public decimal? totalcost { get; set; }
            public decimal? totalcost2 { get; set; }
            public string LN_ROW_ID { get; set; }
            public string ASSET_ID { get; set; }
            public string PO_NUM { get; set; }
            public string ROW_ID { get; set; }
            public string PART_NUM { get; set; }
            public string T13Name { get; set; }
            public string T13Type { get; set; }
            public string AGREE_ITM_CURCY_CD { get; set; }
            public string AGREE_ITM_EXCH_DT { get; set; }
            public string DESC_TEXT { get; set; }
            public int? QTY_REQ { get; set; }
            public string DOC_AGREE_ID { get; set; }
            public int? LN_NUM { get; set; }
            public string PROD_TYPE_CD { get; set; }
            public string PRODUCT_LEVEL { get; set; }
            public string BILLABLE_FLG { get; set; }
            public List<SiebelAgreementItemCostRow> costlinesLevel3 { get; set; }
        }

        public class SiebelAgreementItemRow
        {
            public string LN_ROW_ID { get; set; }
            public string PAR_AGREE_ITEM_ID { get; set; }
            public string LN_DICNT_SRC_CD { get; set; }
            public string PROMO_ITEM_FLG { get; set; }
            public string PROD_INT_ID { get; set; }
            public string OWNER_ASSET_NUM { get; set; }
            public string ASSET_ID { get; set; }
            public string PO_NUM { get; set; }
            public string PART_NUM { get; set; }
            public string T13Name { get; set; }
            public string T13Type { get; set; }
            public decimal? EST_REV_AMT { get; set; }
            public decimal? EST_COST_AMT { get; set; }
            public decimal? Costprice { get; set; }
            public string PER_ADDR_ID { get; set; }
            public decimal? ADJ_UNIT_PRI { get; set; }
            public decimal? DISCNT_AMT { get; set; }
            public decimal? DISCNT_PERCENT { get; set; }
            public string LN_CVRD_ITEM_PROD_ID { get; set; }
            public string CVRD_ITEM_ID { get; set; }
            public decimal? UNIT_PRI { get; set; }
            public string AGREE_ITM_CURCY_CD { get; set; }
            public string AGREE_ITM_EXCH_DT { get; set; }
            public string DESC_TEXT { get; set; }
            public int? QTY_REQ { get; set; }
            public string DOC_AGREE_ID { get; set; }
            public string FABRIC_CD { get; set; }
            public string t2name { get; set; }
            public string Prod_Catg_CD { get; set; }
            public int? LN_NUM { get; set; }
            public string BILLABLE_FLG { get; set; }
        }

        public class SfAvtaleRecord
        {
            public string avtaleid { get; set; }
            public string name { get; set; }
            public string AccountId { get; set; }
            public string ContactId { get; set; }
            public string CostCenterId__c { get; set; }
            public string OwnerID { get; set; }
            public string StartDate { get; set; }
            public string Term { get; set; }
            public string OrderNumber__c { get; set; }
            public string ContractID { get; set; }
            public string errmsg { get; set; }
            public string created { get; set; }
            public string updated { get; set; }
        }

        public class SfAssetRecord
        {
            public string asset_id { get; set; }
            public string asset_sf_id { get; set; }
            public string LocationId { get; set; }
        }

        #endregion

        #region Public API

        public static List<SfContractLineItemRow> GetSfContractLineItems(SqlConnection conn, string lnRowId = null)
        {

            var results = new List<SfContractLineItemRow>();
            using (var cmd = conn.CreateCommand())
            {

                if (string.IsNullOrWhiteSpace(lnRowId))
                {
                    cmd.CommandText = "SELECT * FROM tbl_sf_ContractLineItems";
                }
                else
                {
                    cmd.CommandText = "SELECT * FROM tbl_sf_ContractLineItems WHERE LN_ROW_ID = @LN_ROW_ID";
                    cmd.Parameters.AddWithValue("@LN_ROW_ID", lnRowId);
                }

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        results.Add(new SfContractLineItemRow()
                        {
                            LN_ROW_ID = GetString(reader, "LN_ROW_ID"),
                            PROD_INT_ID = GetString(reader, "PROD_INT_ID"),
                            OWNER_ASSET_NUM = GetString(reader, "OWNER_ASSET_NUM"),
                            PART_NUM = GetString(reader, "PART_NUM"),
                            T13NAME = GetString(reader, "T13NAME"),
                            MAPPED_TO = GetString(reader, "MAPPED_TO"),
                            ERRORMSG = GetString(reader, "ERRORMSG"),
                            COST = GetDecimalNullable(reader, "COST"),
                            QTY = GetIntNullable(reader, "QTY"),
                            DOC_AGREE_ID = GetString(reader, "DOC_AGREE_ID"),
                            PROD_CATG_CD = GetString(reader, "PROD_CATG_CD"),
                            PER_ADDR_ID = GetString(reader, "PER_ADDR_ID"),
                            LineItemID = GetString(reader, "LineItemID"),
                            pricebookentryId = GetString(reader, "pricebookentryId"),
                            prodid = GetString(reader, "prodid"),
                            locationid = GetString(reader, "locationid"),
                            contractid = GetString(reader, "contractid"),
                            assetid = GetString(reader, "assetid")
                        });
                }
            }

            return results;
        }

        public static SfContractLineItemRow GetSfContractLineItem(SqlConnection conn, string lnRowId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT * FROM tbl_sf_ContractLineItems WHERE LN_ROW_ID = @LN_ROW_ID";
                cmd.Parameters.AddWithValue("@LN_ROW_ID", lnRowId);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new SfContractLineItemRow()
                        {
                            LN_ROW_ID = GetString(reader, "LN_ROW_ID"),
                            PROD_INT_ID = GetString(reader, "PROD_INT_ID"),
                            OWNER_ASSET_NUM = GetString(reader, "OWNER_ASSET_NUM"),
                            PART_NUM = GetString(reader, "PART_NUM"),
                            T13NAME = GetString(reader, "T13NAME"),
                            MAPPED_TO = GetString(reader, "MAPPED_TO"),
                            ERRORMSG = GetString(reader, "ERRORMSG"),
                            COST = GetDecimalNullable(reader, "COST"),
                            QTY = GetIntNullable(reader, "QTY"),
                            DOC_AGREE_ID = GetString(reader, "DOC_AGREE_ID"),
                            PROD_CATG_CD = GetString(reader, "PROD_CATG_CD"),
                            PER_ADDR_ID = GetString(reader, "PER_ADDR_ID"),
                            LineItemID = GetString(reader, "LineItemID"),
                            pricebookentryId = GetString(reader, "pricebookentryId"),
                            prodid = GetString(reader, "prodid"),
                            locationid = GetString(reader, "locationid"),
                            contractid = GetString(reader, "contractid"),
                            assetid = GetString(reader, "assetid")
                        };
                    }
                }
            }

            return null;
        }


        public static List<SiebelAgreementItemCostRow> GetSiebelAgreementItemsCost(OracleConnection connection, IEnumerable<string> parAgreeItemIds)
        {

            List<SiebelAgreementItemCostRow> results = GetSiebelAgreementItemsCostFromOracle(connection, parAgreeItemIds);

            foreach(SiebelAgreementItemCostRow row in results)
            {
                row.costlinesLevel3 = GetSiebelAgreementItemsCostFromOracle(connection, new[] { row.LN_ROW_ID });
            }

            return results;
        }

        public static List<SiebelAgreementItemCostRow> GetSiebelAgreementItemsCostFromOracle(OracleConnection connection, IEnumerable<string> parAgreeItemIds)
        {
            var results = new List<SiebelAgreementItemCostRow>();
            var ids = (parAgreeItemIds ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => "'" + x.Replace("'", "''") + "'").ToList();

            if (ids.Count == 0)
                return results;

            string inClause = $"AI.PAR_AGREE_ITEM_ID in ({string.Join(",", ids)})";
            string oracleDate = DateTime.Today.ToString("MM/dd/yyyy 00:00:00");

            string query = $@"SELECT
    AI.PAR_AGREE_ITEM_ID,
    AI.ADJ_UNIT_PRI          AS costprassignment,
    AI.EST_REV_AMT           AS totalcost,
    AI.EST_COST_AMT          AS totalcost2,
    AI.ROW_ID                AS LN_ROW_ID,
    AI.ASSET_ID              AS ASSET_ID,
    AGR.PO_NUM,
    PROD.ROW_ID,
    PROD.PART_NUM,
    PROD.NAME                AS T13Name,
    PROD.TYPE                AS T13Type,
    AI.AGREE_ITM_CURCY_CD,
    AI.AGREE_ITM_EXCH_DT,
    AI.DESC_TEXT,
    AI.QTY_REQ,
    AI.DOC_AGREE_ID,
    AI.LN_NUM,
    ROOT_PROD.PROD_TYPE_CD,
    ROOT_PROD.PRODUCT_LEVEL,
    AI.BILLABLE_FLG

FROM SIEBEL.S_AGREE_ITEM AI
LEFT JOIN SIEBEL.S_PROD_INT PROD ON PROD.ROW_ID = AI.PROD_INT_ID
LEFT JOIN SIEBEL.S_DOC_AGREE AGR ON AGR.ROW_ID = AI.DOC_AGREE_ID
LEFT JOIN SIEBEL.S_AGREE_ITEM ROOT_AI ON ROOT_AI.ROW_ID = AI.ROOT_AGREE_ITEM_ID
LEFT JOIN SIEBEL.S_PROD_INT ROOT_PROD ON ROOT_PROD.ROW_ID = ROOT_AI.PROD_INT_ID
WHERE {inClause}
  AND
  (
      AI.PROD_INT_ID IS NULL

      OR EXISTS
      (
          SELECT 1 FROM SIEBEL.S_VOD VOD
          JOIN SIEBEL.S_VOD_VER VOD_VER ON VOD_VER.VOD_ID = VOD.ROW_ID
          JOIN SIEBEL.S_ISS_OBJ_DEF OBJ_DEF ON OBJ_DEF.VOD_ID = VOD.ROW_ID
          WHERE VOD.OBJECT_NUM = PROD.CFG_MODEL_ID
            AND VOD_VER.RELEASED_FLG = 'Y'
            AND VOD_VER.START_DT <= TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
            AND (
                VOD_VER.END_DT IS NULL OR VOD_VER.END_DT > TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
            )
            AND OBJ_DEF.FIRST_VERS <= VOD_VER.VER_NUM
            AND OBJ_DEF.LAST_VERS  >= VOD_VER.VER_NUM
      )
  )
ORDER BY AI.LN_NUM";

            using (var command = connection.CreateCommand())
            {
                command.CommandText = query;

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        results.Add(new SiebelAgreementItemCostRow()
                        {
                            PAR_AGREE_ITEM_ID = GetString(reader, "PAR_AGREE_ITEM_ID"),
                            costprassignment = GetDecimalNullable(reader, "costprassignment"),
                            totalcost = GetDecimalNullable(reader, "totalcost"),
                            totalcost2 = GetDecimalNullable(reader, "totalcost2"),
                            LN_ROW_ID = GetString(reader, "LN_ROW_ID"),
                            ASSET_ID = GetString(reader, "ASSET_ID"),
                            PO_NUM = GetString(reader, "PO_NUM"),
                            ROW_ID = GetString(reader, "ROW_ID"),
                            PART_NUM = GetString(reader, "PART_NUM"),
                            T13Name = GetString(reader, "T13Name"),
                            T13Type = GetString(reader, "T13Type"),
                            AGREE_ITM_CURCY_CD = GetString(reader, "AGREE_ITM_CURCY_CD"),
                            AGREE_ITM_EXCH_DT = GetString(reader, "AGREE_ITM_EXCH_DT"),
                            DESC_TEXT = GetString(reader, "DESC_TEXT"),
                            QTY_REQ = GetIntNullable(reader, "QTY_REQ"),
                            DOC_AGREE_ID = GetString(reader, "DOC_AGREE_ID"),
                            LN_NUM = GetIntNullable(reader, "LN_NUM"),
                            PROD_TYPE_CD = GetString(reader, "PROD_TYPE_CD"),
                            PRODUCT_LEVEL = GetString(reader, "PRODUCT_LEVEL"),
                            BILLABLE_FLG = GetString(reader, "BILLABLE_FLG")
                        });
                }
            }

            return results;
        }
        public static List<SiebelAgreementItemCostRow> GetSiebelAgreementItemsCostOneRow(OracleConnection connection, string agreeItemIds)
        {

            var results = new List<SiebelAgreementItemCostRow>();

            if (string.IsNullOrEmpty(agreeItemIds))
                return results;

            string inClause = $"AI.ROW_ID = '{agreeItemIds}'";
            string oracleDate = DateTime.Today.ToString("MM/dd/yyyy 00:00:00");

            string query = $@"SELECT
    AI.PAR_AGREE_ITEM_ID,
    AI.ADJ_UNIT_PRI          AS costprassignment,
    AI.EST_REV_AMT           AS totalcost,
    AI.EST_COST_AMT          AS totalcost2,
    AI.ROW_ID                AS LN_ROW_ID,
    AI.ASSET_ID              AS ASSET_ID,
    AGR.PO_NUM,
    PROD.ROW_ID,
    PROD.PART_NUM,
    PROD.NAME                AS T13Name,
    PROD.TYPE                AS T13Type,
    AI.AGREE_ITM_CURCY_CD,
    AI.AGREE_ITM_EXCH_DT,
    AI.DESC_TEXT,
    AI.QTY_REQ,
    AI.DOC_AGREE_ID,
    AI.LN_NUM,
    ROOT_PROD.PROD_TYPE_CD,
    ROOT_PROD.PRODUCT_LEVEL,
    AI.BILLABLE_FLG

FROM SIEBEL.S_AGREE_ITEM AI
LEFT JOIN SIEBEL.S_PROD_INT PROD ON PROD.ROW_ID = AI.PROD_INT_ID
LEFT JOIN SIEBEL.S_DOC_AGREE AGR ON AGR.ROW_ID = AI.DOC_AGREE_ID
LEFT JOIN SIEBEL.S_AGREE_ITEM ROOT_AI ON ROOT_AI.ROW_ID = AI.ROOT_AGREE_ITEM_ID
LEFT JOIN SIEBEL.S_PROD_INT ROOT_PROD ON ROOT_PROD.ROW_ID = ROOT_AI.PROD_INT_ID
WHERE {inClause}
  AND
  (
      AI.PROD_INT_ID IS NULL

      OR EXISTS
      (
          SELECT 1 FROM SIEBEL.S_VOD VOD
          JOIN SIEBEL.S_VOD_VER VOD_VER ON VOD_VER.VOD_ID = VOD.ROW_ID
          JOIN SIEBEL.S_ISS_OBJ_DEF OBJ_DEF ON OBJ_DEF.VOD_ID = VOD.ROW_ID
          WHERE VOD.OBJECT_NUM = PROD.CFG_MODEL_ID
            AND VOD_VER.RELEASED_FLG = 'Y'
            AND VOD_VER.START_DT <= TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
            AND (
                VOD_VER.END_DT IS NULL OR VOD_VER.END_DT > TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
            )
            AND OBJ_DEF.FIRST_VERS <= VOD_VER.VER_NUM
            AND OBJ_DEF.LAST_VERS  >= VOD_VER.VER_NUM
      )
  )
ORDER BY AI.LN_NUM";
            //            string query = $@"SELECT
            //    T27.PAR_AGREE_ITEM_ID,
            //    T27.ADJ_UNIT_PRI as costprassignment,
            //    T27.EST_REV_AMT as totalcost,
            //    T27.EST_COST_AMT as totalcost2,
            //    T27.ROW_ID as LN_ROW_ID,
            //    T2.ROW_ID as ASSET_ID,
            //    T23.PO_NUM,
            //    T13.ROW_ID,
            //    T13.PART_NUM,
            //    T13.NAME as T13Name,
            //    T13.TYPE as T13Type,
            //    T27.AGREE_ITM_CURCY_CD,
            //    T27.AGREE_ITM_EXCH_DT,
            //    T27.DESC_TEXT,
            //    T27.QTY_REQ,
            //    T27.DOC_AGREE_ID,
            //    T27.LN_NUM,
            //    T3.PROD_TYPE_CD,
            //    T3.PRODUCT_LEVEL,
            //    T27.BILLABLE_FLG
            //FROM SIEBEL.S_PROD_INT T1,
            //     SIEBEL.S_ASSET T2,
            //     SIEBEL.S_PROD_INT T3,
            //     SIEBEL.S_AGREEITM_TRMS T4,
            //     SIEBEL.S_VOD T5,
            //     SIEBEL.S_SRC_EVT_REG T6,
            //     SIEBEL.S_VOD_VER T7,
            //     SIEBEL.S_PAYMENT_PLAN T8,
            //     SIEBEL.S_RCRNG_SCHED T9,
            //     SIEBEL.S_AGREE_ITEM T10,
            //     SIEBEL.S_ASSET T11,
            //     SIEBEL.S_VDISCNT_ITEM T12,
            //     SIEBEL.S_PROD_INT T13,
            //     SIEBEL.S_ORG_EXT T14,
            //     SIEBEL.S_ADDR_PER T15,
            //     SIEBEL.S_AGREE_ITEM T16,
            //     SIEBEL.S_USGBLPLN T17,
            //     SIEBEL.S_AGREE_ITEM T18,
            //     SIEBEL.S_PRI_LST T19,
            //     SIEBEL.S_AGREE_ITM_PRI T20,
            //     SIEBEL.S_PROD_INT T21,
            //     SIEBEL.S_AGREE_ITM_REL T22,
            //     SIEBEL.S_DOC_AGREE T23,
            //     SIEBEL.S_RCRNG_SCHED T24,
            //     SIEBEL.S_ORG_EXT T25,
            //     SIEBEL.S_ISS_OBJ_DEF T26,
            //     SIEBEL.S_AGREE_ITEM T27
            //WHERE T27.CVRD_ITEM_ID = T18.ROW_ID(+)
            //  AND T27.PROD_INT_ID = T13.ROW_ID(+)
            //  AND T27.VOL_DISCNT_ITEM_ID = T12.ROW_ID(+)
            //  AND T2.PROD_ID = T1.ROW_ID(+)
            //  AND T27.CVRD_ITEM_PROD_ID = T21.ROW_ID(+)
            //  AND T27.ASSET_ID = T2.ROW_ID(+)
            //  AND T27.BL_OU_ID = T25.PAR_ROW_ID(+)
            //  AND T4.NRC_PAY_PLAN_ID = T8.ROW_ID(+)
            //  AND T4.USAGE_BL_PLAN_ID = T17.ROW_ID(+)
            //  AND T27.ROOT_AGREE_ITEM_ID = T16.ROW_ID(+)
            //  AND T27.DOC_AGREE_ID = T23.ROW_ID(+)
            //  AND T27.CRSE_REG_ID = T6.ROW_ID(+)
            //  AND T22.ASSET_ID = T11.ROW_ID(+)
            //  AND T16.PROD_INT_ID = T3.ROW_ID(+)
            //  AND T4.RC_SCHED_ID = T9.ROW_ID(+)
            //  AND T4.NRC_SCHED_ID = T24.ROW_ID(+)
            //  AND T23.ORG_INT_ID = T14.PAR_ROW_ID(+)
            //  AND T2.PER_ADDR_ID = T15.ROW_ID(+)
            //  AND T13.CFG_MODEL_ID = T5.OBJECT_NUM(+)
            //  AND T5.ROW_ID = T7.VOD_ID(+)
            //  AND T5.ROW_ID = T26.VOD_ID(+)
            //  AND T27.PRI_LST_ID = T19.ROW_ID(+)
            //  AND T27.CVRD_ITEM_ID = T10.ROW_ID(+)
            //  AND T27.CVRD_ASSET_ID = T22.ROW_ID(+)
            //  AND T27.ROW_ID = T20.PAR_ROW_ID(+)
            //  AND T27.ROW_ID = T4.PAR_ROW_ID(+)
            //  AND (
            //        T27.PROD_INT_ID IS NULL
            //        OR (
            //            T7.RELEASED_FLG = 'Y'
            //            AND T7.START_DT <= TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
            //            AND (T7.END_DT IS NULL OR T7.END_DT > TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS'))
            //            AND T26.FIRST_VERS <= T7.VER_NUM
            //            AND T26.LAST_VERS >= T7.VER_NUM
            //        )
            //      )
            //  AND T27.PAR_AGREE_ITEM_ID IN ({inClause})
            //ORDER BY T27.LN_NUM";

            using (var command = connection.CreateCommand())
            {
                command.CommandText = query;

                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        results.Add(new SiebelAgreementItemCostRow()
                        {
                            PAR_AGREE_ITEM_ID = GetString(reader, "PAR_AGREE_ITEM_ID"),
                            costprassignment = GetDecimalNullable(reader, "costprassignment"),
                            totalcost = GetDecimalNullable(reader, "totalcost"),
                            totalcost2 = GetDecimalNullable(reader, "totalcost2"),
                            LN_ROW_ID = GetString(reader, "LN_ROW_ID"),
                            ASSET_ID = GetString(reader, "ASSET_ID"),
                            PO_NUM = GetString(reader, "PO_NUM"),
                            ROW_ID = GetString(reader, "ROW_ID"),
                            PART_NUM = GetString(reader, "PART_NUM"),
                            T13Name = GetString(reader, "T13Name"),
                            T13Type = GetString(reader, "T13Type"),
                            AGREE_ITM_CURCY_CD = GetString(reader, "AGREE_ITM_CURCY_CD"),
                            AGREE_ITM_EXCH_DT = GetString(reader, "AGREE_ITM_EXCH_DT"),
                            DESC_TEXT = GetString(reader, "DESC_TEXT"),
                            QTY_REQ = GetIntNullable(reader, "QTY_REQ"),
                            DOC_AGREE_ID = GetString(reader, "DOC_AGREE_ID"),
                            LN_NUM = GetIntNullable(reader, "LN_NUM"),
                            PROD_TYPE_CD = GetString(reader, "PROD_TYPE_CD"),
                            PRODUCT_LEVEL = GetString(reader, "PRODUCT_LEVEL"),
                            BILLABLE_FLG = GetString(reader, "BILLABLE_FLG")
                        });
                }
            }

            return results;
        }
        public static List<SiebelAgreementItemRow> GetSiebelAgreementItems(string ponum, IDbConnection oracleConnection)
        {

            var results = new List<SiebelAgreementItemRow>();
            string oracleDate = DateTime.Today.ToString("MM/dd/yyyy 00:00:00");

            string query = $@"SELECT
    T27.ROW_ID as LN_ROW_ID,
    T27.PAR_AGREE_ITEM_ID,
    T27.DISCNT_SRC_CD as LN_DICNT_SRC_CD,
    T27.PROMO_ITEM_FLG,
    T16.PROD_INT_ID,
    T2.OWNER_ASSET_NUM,
    T2.ROW_ID as ASSET_ID,
    T23.PO_NUM,
    T13.PART_NUM,
    T13.NAME as T13Name,
    T13.TYPE as T13Type,
    T27.EST_REV_AMT,
    T27.EST_COST_AMT,
    T27.ADJ_UNIT_PRI as Costprice,
    T2.PER_ADDR_ID,
    T18.ADJ_UNIT_PRI,
    T18.DISCNT_AMT,
    T18.DISCNT_PERCENT,
    T27.CVRD_ITEM_PROD_ID as LN_CVRD_ITEM_PROD_ID,
    T27.CVRD_ITEM_ID,
    T18.UNIT_PRI,
    T27.AGREE_ITM_CURCY_CD,
    T27.AGREE_ITM_EXCH_DT,
    T27.DESC_TEXT,
    T27.QTY_REQ,
    T27.DOC_AGREE_ID,
    T13.FABRIC_CD,
    T2.NAME as t2name,
    T1.PROD_CATG_CD as Prod_Catg_CD,
    T27.LN_NUM,
    T27.BILLABLE_FLG
FROM SIEBEL.S_PROD_INT T1,
     SIEBEL.S_ASSET T2,
     SIEBEL.S_PROD_INT T3,
     SIEBEL.S_AGREEITM_TRMS T4,
     SIEBEL.S_VOD T5,
     SIEBEL.S_SRC_EVT_REG T6,
     SIEBEL.S_VOD_VER T7,
     SIEBEL.S_PAYMENT_PLAN T8,
     SIEBEL.S_RCRNG_SCHED T9,
     SIEBEL.S_AGREE_ITEM T10,
     SIEBEL.S_ASSET T11,
     SIEBEL.S_VDISCNT_ITEM T12,
     SIEBEL.S_PROD_INT T13,
     SIEBEL.S_ORG_EXT T14,
     SIEBEL.S_ADDR_PER T15,
     SIEBEL.S_AGREE_ITEM T16,
     SIEBEL.S_USGBLPLN T17,
     SIEBEL.S_AGREE_ITEM T18,
     SIEBEL.S_PRI_LST T19,
     SIEBEL.S_AGREE_ITM_PRI T20,
     SIEBEL.S_PROD_INT T21,
     SIEBEL.S_AGREE_ITM_REL T22,
     SIEBEL.S_DOC_AGREE T23,
     SIEBEL.S_RCRNG_SCHED T24,
     SIEBEL.S_ORG_EXT T25,
     SIEBEL.S_ISS_OBJ_DEF T26,
     SIEBEL.S_AGREE_ITEM T27
WHERE T27.CVRD_ITEM_ID = T18.ROW_ID(+)
  AND T27.PROD_INT_ID = T13.ROW_ID(+)
  AND T27.VOL_DISCNT_ITEM_ID = T12.ROW_ID(+)
  AND T2.PROD_ID = T1.ROW_ID(+)
  AND T27.CVRD_ITEM_PROD_ID = T21.ROW_ID(+)
  AND T27.ASSET_ID = T2.ROW_ID(+)
  AND T27.BL_OU_ID = T25.PAR_ROW_ID(+)
  AND T4.NRC_PAY_PLAN_ID = T8.ROW_ID(+)
  AND T4.USAGE_BL_PLAN_ID = T17.ROW_ID(+)
  AND T27.ROOT_AGREE_ITEM_ID = T16.ROW_ID(+)
  AND T27.DOC_AGREE_ID = T23.ROW_ID(+)
  AND T27.CRSE_REG_ID = T6.ROW_ID(+)
  AND T22.ASSET_ID = T11.ROW_ID(+)
  AND T16.PROD_INT_ID = T3.ROW_ID(+)
  AND T4.RC_SCHED_ID = T9.ROW_ID(+)
  AND T4.NRC_SCHED_ID = T24.ROW_ID(+)
  AND T23.ORG_INT_ID = T14.PAR_ROW_ID(+)
  AND T2.PER_ADDR_ID = T15.ROW_ID(+)
  AND T13.CFG_MODEL_ID = T5.OBJECT_NUM(+)
  AND T5.ROW_ID = T7.VOD_ID(+)
  AND T5.ROW_ID = T26.VOD_ID(+)
  AND T27.PRI_LST_ID = T19.ROW_ID(+)
  AND T27.CVRD_ITEM_ID = T10.ROW_ID(+)
  AND T27.CVRD_ASSET_ID = T22.ROW_ID(+)
  AND T27.ROW_ID = T20.PAR_ROW_ID(+)
  AND T27.ROW_ID = T4.PAR_ROW_ID(+)
  AND (
       T27.PROD_INT_ID IS NULL
       OR T7.RELEASED_FLG = 'Y'
          AND T7.START_DT <= TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS')
          AND (T7.END_DT IS NULL OR T7.END_DT > TO_DATE('{oracleDate}', 'MM/DD/YYYY HH24:MI:SS'))
          AND T26.FIRST_VERS <= T7.VER_NUM
          AND T26.LAST_VERS >= T7.VER_NUM
      )
  AND T23.ROW_ID = :ponum
  AND T27.PAR_AGREE_ITEM_ID IS NULL";

            using (var cmd = oracleConnection.CreateCommand())
            {
                cmd.CommandText = query;

                var @param = cmd.CreateParameter();
                @param.ParameterName = "ponum";
                @param.Value = ponum;
                cmd.Parameters.Add(@param);

                using (var adapter = new OracleDataAdapter((OracleCommand)cmd))
                {
                    var dataTable = new DataTable();
                    adapter.Fill(dataTable);

                    foreach (DataRow row in dataTable.Rows)
                        results.Add(new SiebelAgreementItemRow()
                        {
                            LN_ROW_ID = RowString(row, "LN_ROW_ID"),
                            PAR_AGREE_ITEM_ID = RowString(row, "PAR_AGREE_ITEM_ID"),
                            LN_DICNT_SRC_CD = RowString(row, "LN_DICNT_SRC_CD"),
                            PROMO_ITEM_FLG = RowString(row, "PROMO_ITEM_FLG"),
                            PROD_INT_ID = RowString(row, "PROD_INT_ID"),
                            OWNER_ASSET_NUM = RowString(row, "OWNER_ASSET_NUM"),
                            ASSET_ID = RowString(row, "ASSET_ID"),
                            PO_NUM = RowString(row, "PO_NUM"),
                            PART_NUM = RowString(row, "PART_NUM"),
                            T13Name = RowString(row, "T13Name"),
                            T13Type = RowString(row, "T13Type"),
                            EST_REV_AMT = RowDecimal(row, "EST_REV_AMT"),
                            EST_COST_AMT = RowDecimal(row, "EST_COST_AMT"),
                            Costprice = RowDecimal(row, "Costprice"),
                            PER_ADDR_ID = RowString(row, "PER_ADDR_ID"),
                            ADJ_UNIT_PRI = RowDecimal(row, "ADJ_UNIT_PRI"),
                            DISCNT_AMT = RowDecimal(row, "DISCNT_AMT"),
                            DISCNT_PERCENT = RowDecimal(row, "DISCNT_PERCENT"),
                            LN_CVRD_ITEM_PROD_ID = RowString(row, "LN_CVRD_ITEM_PROD_ID"),
                            CVRD_ITEM_ID = RowString(row, "CVRD_ITEM_ID"),
                            UNIT_PRI = RowDecimal(row, "UNIT_PRI"),
                            AGREE_ITM_CURCY_CD = RowString(row, "AGREE_ITM_CURCY_CD"),
                            AGREE_ITM_EXCH_DT = RowString(row, "AGREE_ITM_EXCH_DT"),
                            DESC_TEXT = RowString(row, "DESC_TEXT"),
                            QTY_REQ = RowInt(row, "QTY_REQ"),
                            DOC_AGREE_ID = RowString(row, "DOC_AGREE_ID"),
                            FABRIC_CD = RowString(row, "FABRIC_CD"),
                            t2name = RowString(row, "t2name"),
                            Prod_Catg_CD = RowString(row, "Prod_Catg_CD"),
                            LN_NUM = RowInt(row, "LN_NUM"),
                            BILLABLE_FLG = RowString(row, "BILLABLE_FLG")
                        });
                }
            }

            return results;
        }

        public static List<SfAvtaleRecord> GetAllSfAvtaleRecords(SqlConnection conn, string p_dep, string speciellAvtale = "")
        {
            var records = new List<SfAvtaleRecord>();

            using (var cmd = conn.CreateCommand())
            {
                if(!string.IsNullOrEmpty(speciellAvtale))
                {
                    speciellAvtale = "and avtaleid in (" + speciellAvtale + ")";
                }

                cmd.CommandText = $"SELECT * FROM tbl_sf_avtale WHERE ContractID IS NOT NULL and CostCenterId__c = {p_dep} {speciellAvtale}";

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        records.Add(new SfAvtaleRecord()
                        {
                            avtaleid = GetString(reader, "avtaleid"),
                            name = GetString(reader, "name"),
                            AccountId = GetString(reader, "AccountId"),
                            ContactId = GetString(reader, "ContactId"),
                            CostCenterId__c = GetString(reader, "CostCenterId__c"),
                            OwnerID = GetString(reader, "OwnerID"),
                            StartDate = GetString(reader, "StartDate"),
                            Term = GetString(reader, "Term"),
                            OrderNumber__c = GetString(reader, "OrderNumber__c"),
                            ContractID = GetString(reader, "ContractID"),
                            errmsg = GetString(reader, "errmsg"),
                            created = GetString(reader, "created"),
                            updated = GetString(reader, "updated")
                        });
                }
            }

            return records;
        }

        public static void SaveSfContractLineItem(SqlConnection conn, SfContractLineItemRow @record)
        {

            string sql = @"MERGE tbl_sf_ContractLineItems AS tgt
USING (SELECT
    @LN_ROW_ID AS LN_ROW_ID, @PROD_INT_ID AS PROD_INT_ID, @OWNER_ASSET_NUM AS OWNER_ASSET_NUM, @PART_NUM AS PART_NUM, @T13NAME AS T13NAME, @COST AS COST, @QTY AS QTY, @DOC_AGREE_ID AS DOC_AGREE_ID,
    @PROD_CATG_CD AS PROD_CATG_CD, @PER_ADDR_ID AS PER_ADDR_ID, @LineItemID AS LineItemID, @pricebookentryId AS pricebookentryId, @prodid AS prodid,
    @locationid AS locationid, @contractid AS contractid, @assetid AS assetid, @mapped_to AS mapped_to, @errormsg AS errormsg, @updated AS updated
) AS src(LN_ROW_ID, PROD_INT_ID, OWNER_ASSET_NUM, PART_NUM, T13NAME, COST, QTY, DOC_AGREE_ID, PROD_CATG_CD, PER_ADDR_ID, LineItemID, pricebookentryId, prodid, locationid, contractid, assetid, mapped_to, errormsg, updated)
ON tgt.LN_ROW_ID = src.LN_ROW_ID
WHEN MATCHED THEN UPDATE SET
    PROD_INT_ID = src.PROD_INT_ID,
    OWNER_ASSET_NUM = src.OWNER_ASSET_NUM,
    PART_NUM = src.PART_NUM,
    T13NAME = src.T13NAME,
    COST = src.COST,
    QTY = src.QTY,
    DOC_AGREE_ID = src.DOC_AGREE_ID,
    PROD_CATG_CD = src.PROD_CATG_CD,
    PER_ADDR_ID = src.PER_ADDR_ID,
    LineItemID = src.LineItemID,
    pricebookentryId = src.pricebookentryId,
    prodid = src.prodid,
    locationid = src.locationid,
    contractid = src.contractid,
    mapped_to = src.mapped_to,
    errormsg = src.errormsg,
    updated = src.updated,
    assetid = src.assetid
WHEN NOT MATCHED THEN INSERT (
    LN_ROW_ID, PROD_INT_ID, OWNER_ASSET_NUM, PART_NUM, T13NAME, COST, QTY, DOC_AGREE_ID,
    PROD_CATG_CD, PER_ADDR_ID, LineItemID, pricebookentryId, prodid,
    locationid, contractid, assetid, mapped_to, errormsg,updated
) VALUES (
    src.LN_ROW_ID, src.PROD_INT_ID, src.OWNER_ASSET_NUM, src.PART_NUM, src.T13NAME, src.COST, src.QTY, src.DOC_AGREE_ID,
    src.PROD_CATG_CD, src.PER_ADDR_ID, src.LineItemID, src.pricebookentryId, src.prodid,
    src.locationid, src.contractid, src.assetid, src.mapped_to, src.errormsg,src.updated
);";

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                cmd.Parameters.AddWithValue("@LN_ROW_ID", DbValue(@record.LN_ROW_ID));
                cmd.Parameters.AddWithValue("@PROD_INT_ID", DbValue(@record.PROD_INT_ID));
                cmd.Parameters.AddWithValue("@OWNER_ASSET_NUM", DbValue(@record.OWNER_ASSET_NUM));
                cmd.Parameters.AddWithValue("@PART_NUM", DbValue(@record.PART_NUM));
                cmd.Parameters.AddWithValue("@T13NAME", DbValue(@record.T13NAME));
                cmd.Parameters.AddWithValue("@COST", DbValue(@record.COST));
                cmd.Parameters.AddWithValue("@QTY", DbValue(@record.QTY));
                cmd.Parameters.AddWithValue("@DOC_AGREE_ID", DbValue(@record.DOC_AGREE_ID));
                cmd.Parameters.AddWithValue("@PROD_CATG_CD", DbValue(@record.PROD_CATG_CD));
                cmd.Parameters.AddWithValue("@PER_ADDR_ID", DbValue(@record.PER_ADDR_ID));
                cmd.Parameters.AddWithValue("@LineItemID", DbValue(@record.LineItemID));
                cmd.Parameters.AddWithValue("@pricebookentryId", DbValue(@record.pricebookentryId));
                cmd.Parameters.AddWithValue("@prodid", DbValue(@record.prodid));
                cmd.Parameters.AddWithValue("@locationid", DbValue(@record.locationid));
                cmd.Parameters.AddWithValue("@contractid", DbValue(@record.contractid));
                cmd.Parameters.AddWithValue("@assetid", DbValue(@record.assetid));
                cmd.Parameters.AddWithValue("@mapped_to", DbValue(@record.MAPPED_TO));
                cmd.Parameters.AddWithValue("@errormsg", DbValue(@record.ERRORMSG));
                cmd.Parameters.AddWithValue("@updated", DateTime.Now.ToString());
                cmd.ExecuteNonQuery();
            }
        }

        public static SfAssetRecord GetSfAssetRecord(SqlConnection conn, string assetId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT * FROM tbl_sf_asset WHERE asset_id = @asset_id";
                cmd.Parameters.AddWithValue("@asset_id", string.IsNullOrEmpty(assetId) ? global::System.DBNull.Value : assetId);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new SfAssetRecord()
                        {
                            asset_id = GetString(reader, "asset_id"),
                            asset_sf_id = GetString(reader, "asset_sf_id"),
                            LocationId = GetString(reader, "LocationId")
                        };
                    }
                }
            }

            return null;
        }

        public static string GetSfProductname(string productName, SqlConnection conn)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name1, name2 FROM tbl_sf_product where name1 = @product_name";
                cmd.Parameters.AddWithValue("@product_name", productName);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        return reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                    }
                }
            }

            return "n/a";
        }

        public static string GetSfProduct(string fkName, string fkCategory)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "561 Sentral driftskontroll|", "561 Sentral driftskontroll" }, { "lett vedlikehold|automatikk", "BA vedlikehold" }, { "tilsyn|automatikk", "BA tilsyn" }, { "rittal kjøl vedlikehold|kjøling", "Kjøl vedlikehold" }, { "vedlikehold|automatikk", "BA vedlikehold" }, { "bytte filter|kjøling", "Vent bytte filter" }, { "f-gass kontroll|kjøling", "F-gass" }, { "undervisningsbygg oslo kjøl vedlikehold|kjøling", "Kjøl vedlikehold" }, { "lett vedlikehold|kjøling", "Kjøl vedlikehold" }, { "rengjøring vent|kjøling", "Vent rengjøring" }, { "*vedlikeholdsservice kjøl, høy sats|kjøling", "Kjøl vedlikehold" }, { "oslobygg kjøl vedlikehold|", "Kjøl vedlikehold" }, { "kjøl vedlikehold, høy sats|kjøling", "Kjøl vedlikehold" }, { "kjøl vedlikehold, lav sats|kjøling", "Kjøl vedlikehold" }, { "rengjøring vent|", "Vent rengjøring" }, { "tilsyn|kjøling", "Kjøl tilsyn" }, { "*tilsynsservice kjøl, høy sats|kjøling", "Kjøl tilsyn" }, { "forebyggende vedlikehold|kjøling", "Kjøl vedlikehold" }, { "vedlikehold|kjøling", "Kjøl vedlikehold" }, { "bytte filter|vann", "Vent bytte filter" }, { "rengjøring vent|vann", "Vent rengjøring" }, { "tilsyn|vann", "Vann fordelingssystem tilsyn" }, { "vedlikehold|vann", "Vann fordelingssystem vedlikehold" }, { "*vedlikeholdsservice kjøl, høy sats|vann", "Kjøl vedlikehold" }, { "*vedlikeholdsservice kjøl, høy sats|ventilasjon", "Kjøl vedlikehold" }, { "vedlikehold|varme", "Vent vedlikehold" }, { "*lett vedlikehold vent, høy sats|ventilasjon", "Vent vedlikehold" }, { "kjøl lett vedlikehold, høy sats|kjøling", "Kjøl vedlikehold" }, { "bytte filter|ventilasjon", "Vent bytte filter" }, { "kjøl tilsyn, høy sats|kjøling", "Kjøl tilsyn" }, { "f_gass kontroll|", "F-gass" }, { "f_gass kontroll|kjøling", "F-gass" }, { "f-gass kontroll|ventilasjon", "F-gass" }, { "lett vedlikehold|ventilasjon", "Vent vedlikehold" }, { "rengjøring|ventilasjon", "Vent rengjøring" }, { "rengjøring,|ventilasjon", "Vent rengjøring" }, { "rengjøring vent|ventilasjon", "Vent rengjøring" }, { "tilsyn|ventilasjon", "Vent tilsyn" }, { "vedlikehold|ventilasjon", "Vent vedlikehold" }, { "*vedlikeholdsservice vent, høy sats|ventilasjon", "Vent vedlikehold" }, { "360 luftbehandling generelt|", "Vent vedlikehold" }, { "360 luftbehandling generelt|Ventilasjon", "Vent vedlikehold" }, { "365 luftbehandling|", "Vent vedlikehold" }, { "350 kulde og varmepumpe generelt|", "Kjøl vedlikehold" }, { "560 automatikk generelt|", "BA vedlikehold" }, { "832 prosjektledelse|", "Prosjektleder" }, { "830 servicetimer|", "Serviceleder" }, { "832 serviceledelse|", "Serviceleder" }, { "840 reise/overnatting/servicebil|", "Reise/overnatting" }, { "diett|", "Reise/overnatting" }, { "reise/overnatting|", "Reise/overnatting" }, { "reise / overnatting|", "Reise/overnatting" }, { "reise/overnatting lav sats|", "Reise/overnatting" }, { "reise/overnatting høy sats|", "Reise/overnatting" }, { "reise / overnatting|ventilasjon", "Reise/overnatting" }, { "apotek1 reise og overnatting|", "Reise/overnatting" }, { "serviceledelse|", "Serviceleder" }, { "320 varme generelt|vann", "320 Varme generelt" }, { "energivurdering|ventilasjon", "Energivurdering" }, { "f-gass kontroll|", "F-gass" }, { "fuktighetsmåling|kjøling", "Kjøl fuktighetsmåling" }, { "fuktighetsmåling|ventilasjon", "Kjøl fuktighetsmåling" }, { "underleverandør/utstyr.|", "Underleverandør/utstyr" }, { "underleverandør/utstyr.|vann", "Underleverandør/utstyr" }, { "bytte filter|", "Vent bytte filter" }, { "bytte forbruksmateriell|ventilasjon", "Vent bytte filter" }, { "filter inkl. i avtalen|", "Vent Filter inkl. i avtalen" }, { "filter inkl. i avtalen|ventilasjon", "Vent Filter inkl. i avtalen" }, { "kjøl vedlikehold, høy sats|", "Kjøl vedlikehold" }, { "kjøl lett vedlikehold, høy sats|", "Kjøl vedlikehold" }, { "kjøl vedlikehold, høy sats|vann", "Kjøl vedlikehold" }, { "reise/ overnatting lav sats|kjøling", "Reise/overnatting" }, { "[serviceledelse, lav sats|kjøling", "Serviceleder" }, { "vann fordelingssystem vedlikehold, høy sats|", "Vann fordelingssystem vedlikehold" }, { "kjøl tilsyn, høy sats|vann", "Kjøl tilsyn" }, { "Forebyggende vedlikehold Rittal|Kjøling", "Kjøl vedlikehold" }, { "Tilsynsservice|Kjøling", "Kjøl tilsyn" }, { "reise/overnatting lav sats|kjøling", "Reise/overnatting" }, { "serviceledelse, lav sats|kjøling", "Serviceleder" }, { "379 Kjøling, diverse|", "379 Kjøling, diverse" }, { "400 Elkraft generelt|", "400 Elkraft generelt" }, { "*lekkasjetest kjøleservice høy sats|kjøling", "F-gass" }, { "370 Kjøling generelt|", "370 Kjøling generelt" }, { "*Tilsynsservice kjøl, høy sats|Ventilasjon", "Kjøl tilsyn" }, { "Vent Driftstøtte, lav sats|Ventilasjon", "Vent driftstøtte" }, { "Driftsstøtte Vent|Ventilasjon", "Vent driftstøtte" }, { "Newsec TM Energivurdering|", "Energivurdering" }, { "310 Sanitær, generelt|Vann", "310 Sanitær, generelt" }, { "Energivurdering, lav sats|", "Energivurdering" }, { "Vent Lett Vedlikehold, lav sats|", "Vent vedlikehold" }, { "330 Brannslokking|Kjøling", "330 Brannslokking" }, { "Energivurdering|Kjøling", "Energivurdering" }, { "driftsstøtte vent|", "Vent driftstøtte" }, { "400 elkraft generelt|elektro", "400 Elkraft generelt" }, { "reise/overnatting høy sats|ventilasjon", "Reise/overnatting" }, { "vedlikehold|", "Vann fordelingssystem vedlikehold" }, { "tilsyn|", "Vann fordelingssystem tilsyn" }, { "f-gass kontroll|vann", "Kjøl vedlikehold" }, { "bytte filter|automatikk", "Vent Bytte filter" }, { "rengjøring vent|automatikk", "Vent rengjøring" }, { "serviceledelse|ventilasjon", "Serviceleder" }, { "Lett vedlikehold|Vann", "Vann fordelingssystem vedlikehold" } };

            string key = $"{NormalizeValue(fkName)}|{NormalizeValue(fkCategory)}";
            if (map.ContainsKey(key))
                return map[key];
            return "n/a";
        }

        #endregion

        #region Helpers

        private static string GetString(IDataRecord reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return null;
            return reader.GetValue(ordinal).ToString();
        }

        private static decimal? GetDecimalNullable(IDataRecord reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return default;
            return Convert.ToDecimal(reader.GetValue(ordinal));
        }

        private static int? GetIntNullable(IDataRecord reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ordinal))
                return default;
            return Convert.ToInt32(reader.GetValue(ordinal));
        }

        private static string RowString(DataRow row, string columnName)
        {
            if (row.IsNull(columnName))
                return null;
            return row[columnName].ToString();
        }

        private static decimal? RowDecimal(DataRow row, string columnName)
        {
            if (row.IsNull(columnName))
                return default;
            return Convert.ToDecimal(row[columnName]);
        }

        private static int? RowInt(DataRow row, string columnName)
        {
            if (row.IsNull(columnName))
                return default;
            return Convert.ToInt32(row[columnName]);
        }

        private static object DbValue(object value)
        {
            if (value is null)
                return DBNull.Value;
            return value;
        }

        private static string NormalizeValue(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";
            return value.Trim().ToLowerInvariant();
        }

        #endregion
        public class ContractLineItemReport
        {
            public string avtale { get; set; }
            public string ordrenr { get; set; }
            public string costcenter { get; set; }
            public string lv1_name { get; set; }
            public string lv1_asset { get; set; }
            public string lv1_ponum { get; set; }
            public string lv1_id { get; set; }
            public string lv1_partno { get; set; }
            public string lv1_fabric { get; set; }
            public string lv1_prodcat { get; set; }
            public string lv2_id { get; set; }
            public decimal? lv2_cost { get; set; }
            public decimal? lv2_totcost { get; set; }
            public string lv2_name { get; set; }
            public string lv2_partno { get; set; }
            public string lv2_ordrenr { get; set; }
            public int? lv2_qty { get; set; }
            public int? lv2_lnno { get; set; }
            public string lv2_desc { get; set; }
            public string errmsg { get; set; }
            public string status { get; set; }
        }
        private static int LenSafe(object value)
        {
            if (value is null)
                return 0;
            return value.ToString().Length;
        }

        public static void UpdateSfLineItems(SqlConnection conn, OracleConnection oracleConn, string ocpkey, string apiurl, string dep, string speciellAvtale = "")
        {

            string token = MigrateAccount.GetSalesforceTokenProd();
            var start = DateTime.UtcNow;

            var report = new List<ContractLineItemReport>();
            var contracts = GetAllSfAvtaleRecords(conn, dep, speciellAvtale);
            int ln2 = 0;
            int tot2 = contracts.Count;
            foreach (var contract in contracts.OrderBy(x => x.name))
            {
                ln2 += 1;

                //if (ln2 > 50)
                //{
                //    continue;
                //}

                // 🔄 Refresh Salesforce-token vart 25:e kontrakt
                if (ln2 % 25 == 0)
                {
                    token = MigrateAccount.GetSalesforceTokenProd();
                }

                LogHelper.WriteLine($"Contract: {ln2}/{tot2} -  {contract.name} {contract.OrderNumber__c}");
                List<ContractLineItemReport> contractReport = ProcessContract(conn, oracleConn, token, contract, ocpkey, apiurl);
                int ln = 0;
                foreach (var line in contractReport)
                {
                    LogHelper.WriteLine($"- {line.lv1_name} | {line.lv2_name} | {(string.IsNullOrEmpty(line.errmsg) ? " OK" : line.errmsg)}");
                }
                report.AddRange(contractReport);
                // End If

            }

            ExportReport(report);

        }
        public static void PatchSfLineItems(SqlConnection conn, OracleConnection oracleConn, string ocpkey, string apiurl, string dep, Func<string> getToken)
        {

            string token = getToken();
            var start = DateTime.UtcNow;

            var report = new List<ContractLineItemReport>();
            List<SfAvtaleRecord> contracts = GetAllSfAvtaleRecords(conn, dep);
            int ln2 = 0;
            int tot2 = contracts.Count;
            foreach (var contract in contracts.OrderBy(x => x.name))
            {
                ln2 += 1;
                if (DateTime.UtcNow - start > TimeSpan.FromSeconds(3590d))
                {
                    token = getToken();
                    start = DateTime.UtcNow;
                }

                if (contract.avtaleid == "1-3GK6QJ")
                {
                    token = token;
                }

                List<SiebelAgreementItemRow> lineItems = GetSiebelAgreementItems(contract.avtaleid, oracleConn);

                if (lineItems.Count == 0)
                {
                    report.Add(new ContractLineItemReport()
                    {
                        avtale = contract.name,
                        ordrenr = contract.OrderNumber__c,
                        costcenter = contract.CostCenterId__c,
                        status = "No match i Fokus"
                    });
                    LogHelper.WriteLine($"Contract: {ln2}/{tot2} -  {contract.name} {contract.OrderNumber__c} - Inga avtalslinjer");
                    continue;
                }

                foreach (SiebelAgreementItemRow lineItem in lineItems)
                {
                    List<SiebelAgreementItemCostRow> costLines = GetSiebelAgreementItemsCost(oracleConn, new[] { lineItem.LN_ROW_ID });

                    if (costLines.Count == 0)
                    {
                        //Testa och se om det är en föräldralös
                        costLines = GetSiebelAgreementItemsCostOneRow(oracleConn, lineItem.LN_ROW_ID);
                    }
                    else
                    {
                        //Kolla så att costLines har priser
                        if (costLines.Sum(x => x.totalcost) == 0 && costLines.Sum(x => x.costprassignment) == 0)
                        {
                            costLines[0].costprassignment = lineItem.Costprice;
                            costLines[0].totalcost = lineItem.EST_REV_AMT;
                        }
                    }

                    foreach (var cost in costLines)
                    {
                        SfContractLineItemRow sfLineItem = GetSfContractLineItem(conn, cost.LN_ROW_ID);

                        if (sfLineItem != null)
                        {
                            if(sfLineItem.assetid == null)
                            {
                                LogHelper.WriteLine($"Contract: {contract.name} {contract.OrderNumber__c} - Avtalslinje {cost.T13Name} har ingen Asset");
                                continue;
                            }

                            var asset = GetSfAssetRecord(conn, lineItem.ASSET_ID);
                            string assetId = asset.asset_sf_id;

                            if (assetId == null)
                            {   // - kan vi ta reda på det och uppdatera?
                                List<SalesforceAsset> sfassets = sfAssets.GetSalesforceAsset(lineItem.OWNER_ASSET_NUM, asset.LocationId, token, ocpkey, apiurl);
                                if (sfassets != null && sfassets.Count == 1)
                                {
                                    assetId = sfassets.First().Id;
                                    sfAssets.UpdateLocalAssetSalesForceId(conn, lineItem.ASSET_ID, assetId);
                                }
                            }

                            var bodyData = new Dictionary<string, object>
                        {
                            { "AssetId", assetId }
                        };

                            string res = PostUpdateServiceContractLineItem(token, ocpkey, apiurl, sfLineItem.LineItemID, bodyData);
                        }
                        else
                        {
                            LogHelper.WriteLine($"Contract: {contract.name} {contract.OrderNumber__c} - Avtalslinje {lineItem.LN_ROW_ID} finns inte i Salesforce");
                            continue;
                        }
                    }
                }


            }
        }

        public static List<string> DumpListAsAlignedTable<T>(List<T> list)
        {
            var result = new List<string>();

            if (list is null || list.Count == 0)
                return result;

            System.Reflection.PropertyInfo[] props = typeof(T).GetProperties().Where(p => p.GetIndexParameters().Length == 0).ToArray();

            // 🔢 Finn max bredde per kolonne
            var widths = new int[props.Length];

            for (int i = 0, loopTo = props.Length - 1; i <= loopTo; i++)
                // start med lengden på kolonnenavnet
                widths[i] = props[i].Name.Length;

            // sjekk alle rader
            foreach (var item in list)
            {
                for (int i = 0, loopTo1 = props.Length - 1; i <= loopTo1; i++)
                {
                    var val = props[i].GetValue(item, (object[])null);
                    string str = val is null ? "" : val.ToString().Replace("|", "/");

                    if (str.Length > widths[i])
                    {
                        widths[i] = str.Length;
                    }
                }
            }

            // 🧾 Header
            var headerParts = new List<string>();
            for (int i = 0, loopTo2 = props.Length - 1; i <= loopTo2; i++)
                headerParts.Add(props[i].Name.PadRight(widths[i]));
            result.Add(string.Join(" | ", headerParts));

            // ➖ separator (valgfritt, men ser bra ut)
            result.Add(string.Join("-+-", widths.Select(w => new string('-', w))));

            // 📊 Rader
            foreach (var item in list)
            {
                var rowParts = new List<string>();

                for (int i = 0, loopTo3 = props.Length - 1; i <= loopTo3; i++)
                {
                    var val = props[i].GetValue(item, (object[])null);
                    string str = val is null ? "" : val.ToString().Replace("|", "/");

                    rowParts.Add(str.PadRight(widths[i]));
                }

                result.Add(string.Join(" | ", rowParts));
            }

            return result;
        }
        public static List<string> DumpListAsTable<T>(List<T> list)
        {
            var result = new List<string>();

            if (list is null || list.Count == 0)
                return result;

            System.Reflection.PropertyInfo[] props = typeof(T).GetProperties();

            // 🚫 filtrer bort indexers
            props = props.Where(p => p.GetIndexParameters().Length == 0).ToArray();

            // 🧾 Header
            string header = string.Join(" | ", props.Select(p => p.Name));
            result.Add(header);

            // 📊 Rader
            foreach (var item in list)
            {
                var values = props.Select(p =>
                    {
                        var val = p.GetValue(item, (object[])null);
                        return val is null ? "" : val.ToString();
                    });

                result.Add(string.Join(" | ", values));
            }

            return result;
        }
        public static string DumpObjectAligned(object obj)
        {
            var parts = new List<string>();

            foreach (var p in obj.GetType().GetProperties())
            {

                // 🚫 Hopp over properties som krever parametre
                if (p.GetIndexParameters().Length > 0)
                    continue;

                object value = null;

                try
                {
                    value = p.GetValue(obj, (object[])null);
                }
                catch
                {
                    continue;
                }

                if (value is null)
                    continue;

                string name = p.Name.PadRight(20);
                string val = value.ToString().PadRight(15);

                parts.Add($"{name}: {val}");
            }

            return string.Join(" | ", parts);
        }
        private static List<ContractLineItemReport> ProcessContract(SqlConnection conn, OracleConnection oracleConn, string token, SfAvtaleRecord contract, string ocpkey, string apiurl)
        {

            var report = new List<ContractLineItemReport>();

            var lineItems = GetSiebelAgreementItems(contract.avtaleid, oracleConn);

            if (lineItems.Count == 0)
            {
                report.Add(new ContractLineItemReport()
                {
                    avtale = contract.name,
                    ordrenr = contract.OrderNumber__c,
                    costcenter = contract.CostCenterId__c,
                    status = "No match i Fokus"
                });
                return report;
            }

            foreach (var ln in lineItems)
                report.AddRange(ProcessAgreementLine(conn, oracleConn, token, contract, ln, ocpkey, apiurl));

            return report;

        }
        private static List<ContractLineItemReport> ProcessAgreementLine(SqlConnection conn, OracleConnection oracleConn, string token, SfAvtaleRecord contract, SiebelAgreementItemRow ln, string ocpkey, string apiurl)
        {

            var report = new List<ContractLineItemReport>();

            List<SiebelAgreementItemCostRow> costLines = GetSiebelAgreementItemsCost(oracleConn, new[] { ln.LN_ROW_ID });

            if(ln.LN_ROW_ID == "1-I7O93K")
            {
                ln.LN_ROW_ID = "1-I7O93K";
            }

            if (costLines.Count == 0)
            {
                //Testa och se om det är en föräldralös
                costLines = GetSiebelAgreementItemsCostOneRow(oracleConn, ln.LN_ROW_ID);
            }
            else if (ln.BILLABLE_FLG == "Y" && costLines.Count(c => c.BILLABLE_FLG == "Y") == 0)    //Det finns Avtalelinjer som ær BILLABLE=Y, men som inte har en enda linje som ær BILLABLE. Då måste vi skicka in ROOT-raden
            {
                costLines = GetSiebelAgreementItemsCostFromSiebelAgreementItemRow(ln);
            }
            else
            {
                //Kolla så att costLines har priser
                if(costLines.Sum(x => x.totalcost) == 0  && costLines.Sum(x => x.costprassignment) == 0)
                {
                    costLines[0].costprassignment = ln.Costprice;
                    costLines[0].totalcost = ln.EST_REV_AMT;
                }
            }

            if (costLines.Count == 0)
            {
                if (ln.BILLABLE_FLG == "Y")
                {
                    if (ln.QTY_REQ > 1)
                    {
                        //Vi ska inte ha med antal øver 1
                        ln.QTY_REQ = 1;
                    }

                    var existing = GetSfContractLineItems(conn, ln.LN_ROW_ID);
                    bool missingOrEmpty = existing.Count == 0 || string.IsNullOrEmpty(existing[0].LineItemID);

                    if (missingOrEmpty)
                    {
                        report.Add(CreateContractLineItem(conn, token, contract, ln, null, ocpkey, apiurl));
                        return report;
                    }
                    else
                    {
                        var tbl_sf_asset = sfAssets.GetSfAssetRecord(conn, ln.ASSET_ID);
                        string assetId = tbl_sf_asset?.asset_sf_id;

                        //string prodName2 = GetSfProduct(ln.T13Name, ln.Prod_Catg_CD);
                        string prodName2 = GetSfProductname($"{NormalizeValue(ln.T13Name)}|{NormalizeValue(ln.Prod_Catg_CD)}", conn);
                        var prodId = GetSFProduct2Id(prodName2, token, ocpkey, apiurl);

                        bool svar = CheckAndPatchContractLineItem(apiurl, token, ocpkey, existing[0].LineItemID, (decimal)ln.QTY_REQ, (decimal)ln.EST_REV_AMT, (decimal)ln.EST_COST_AMT, prodId.Id, assetId, true);
                        
                        if(svar)
                            Utilities.PostDataToSqlServer(conn, $"update tbl_sf_asset set asset_sf_id = {assetId} where asset_id = {ln.ASSET_ID}");

                    }
                    //string prodName = GetSfProduct(ln.T13Name, ln.Prod_Catg_CD);
                    string prodName = GetSfProductname($"{NormalizeValue(ln.T13Name)}|{NormalizeValue(ln.Prod_Catg_CD)}", conn);

                    if (prodName == "n/a")
                    {
                        report.Add(new ContractLineItemReport()
                        {
                            avtale = contract.name,
                            ordrenr = contract.OrderNumber__c,
                            costcenter = contract.CostCenterId__c,
                            lv1_id = ln.LN_ROW_ID,
                            lv1_ponum = ln.OWNER_ASSET_NUM,
                            lv1_asset = ln.ASSET_ID,
                            lv1_fabric = ln.FABRIC_CD,
                            lv1_name = ln.T13Name,
                            lv1_partno = ln.T13Type,
                            lv1_prodcat = ln.Prod_Catg_CD,
                            lv2_desc = $"{ln.T13Name}|{ln.Prod_Catg_CD}",
                            errmsg = $"Mapped to: {prodName}",
                            status = "Mapping not found"
                        });
                    }
                    else
                    {
                        report.Add(new ContractLineItemReport()
                        {
                            avtale = contract.name,
                            ordrenr = contract.OrderNumber__c,
                            costcenter = contract.CostCenterId__c,
                            lv1_id = ln.LN_ROW_ID,
                            lv1_asset = ln.ASSET_ID,
                            lv1_ponum = ln.OWNER_ASSET_NUM,
                            lv1_partno = ln.T13Type,
                            lv1_fabric = ln.FABRIC_CD,
                            lv1_name = ln.T13Name,
                            lv1_prodcat = ln.Prod_Catg_CD,
                            lv2_desc = $"{ln.T13Name}|{ln.Prod_Catg_CD}",
                            errmsg = $"Mapped to: {prodName}",
                            status = "Found"
                        });
                    }
                }

                else
                {
                    // report.Add(New ContractLineItemReport With {
                    // .avtale = contract.name,
                    // .status = "No GK Checked"
                    // })
                    return report;
                }
            }
            else
            {
                Debug.Print(ln.T13Name);
                if (ln.BILLABLE_FLG == "Y")
                {
                    foreach (var cost in costLines)
                    {
                        report.AddRange(ProcessAgreementCostLine(conn, token, contract, ln, cost, ocpkey, apiurl));

                        if (cost.costlinesLevel3 != null && cost.costlinesLevel3.Count > 0)
                        {
                            foreach (var costlineLevel3 in cost.costlinesLevel3)
                            {
                                report.AddRange(ProcessAgreementCostLine(conn, token, contract, ln, costlineLevel3, ocpkey, apiurl));
                            }
                        }
                    }
                }
            }

            return report;

        }

        private static List<SiebelAgreementItemCostRow> GetSiebelAgreementItemsCostFromSiebelAgreementItemRow(SiebelAgreementItemRow ln)
        {
            if (ln is null)
                return new List<SiebelAgreementItemCostRow>();

            return new List<SiebelAgreementItemCostRow>
            {
                new SiebelAgreementItemCostRow
                {
                    PAR_AGREE_ITEM_ID = ln.PAR_AGREE_ITEM_ID,
                    costprassignment = ln.Costprice,
                    totalcost = ln.EST_REV_AMT,
                    totalcost2 = ln.EST_COST_AMT,
                    LN_ROW_ID = ln.LN_ROW_ID,
                    ASSET_ID = ln.ASSET_ID,
                    PO_NUM = ln.PO_NUM,
                    ROW_ID = ln.PROD_INT_ID,
                    PART_NUM = ln.PART_NUM,
                    T13Name = ln.T13Name,
                    T13Type = ln.T13Type,
                    AGREE_ITM_CURCY_CD = ln.AGREE_ITM_CURCY_CD,
                    AGREE_ITM_EXCH_DT = ln.AGREE_ITM_EXCH_DT,
                    DESC_TEXT = ln.DESC_TEXT,
                    QTY_REQ = ln.QTY_REQ,
                    DOC_AGREE_ID = ln.DOC_AGREE_ID,
                    LN_NUM = ln.LN_NUM,
                    PROD_TYPE_CD = null,
                    PRODUCT_LEVEL = null,
                    BILLABLE_FLG = ln.BILLABLE_FLG
                }
            };
        }

        public static bool CheckAndPatchContractLineItem(string apiUrl, string sfToken, string ocpKey, string id, decimal quantity, decimal unitPrice, decimal costPrice, string productid, string assetId, bool productcheck)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                // ---------------------------------
                // 1 SOQL QUERY
                // ---------------------------------

                string soql = $"SELECT Quantity,UnitPrice,CostPrice__c,Product2Id,AssetId,ActualQuantity__c,ActualCost__c FROM ContractLineItem WHERE Id='{id}'";

                string url = $"{apiUrl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

                var response = client.GetAsync(url).GetAwaiter().GetResult();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    // Throw New Exception("ContractLineItem not found")
                    Debug.Print("ContractLineItem not found");
                    return false;
                }

                //Om Quantity > 1 så behøver vi kalkulera om Unit- och Costpriserna eftersom dom kommer som totalpriser
                //OBS!! Ska inte gøra længre
                //if (quantity > 1)
                //{
                //    unitPrice = unitPrice / quantity;
                //    costPrice = costPrice / quantity;
                //}

                var rec = obj["records"][0];

                decimal sfQuantity = rec["Quantity"].ToObject<decimal>();
                decimal sfUnitPrice = rec["UnitPrice"].ToObject<decimal>();
                decimal sfCostPrice = rec["CostPrice__c"].ToObject<decimal>();
                decimal sfActualQuantity = rec["ActualQuantity__c"]?.ToObject<decimal?>() ?? 0m;
                decimal sfActualCost = rec["ActualCost__c"]?.ToObject<decimal?>() ?? 0m;
                string sfProduct = rec["Product2Id"].ToObject<string>();
                string sfAssetId = rec["AssetId"].ToObject<string>();




                // ---------------------------------
                // 2 CHECK MISMATCH
                // ---------------------------------
                if (productcheck)
                {
                    if ((sfProduct ?? "") == (productid ?? ""))
                    {
                        return false;
                    }
                }
                else if (sfAssetId == assetId && sfQuantity == quantity && sfUnitPrice == unitPrice && (sfProduct ?? "") == (productid ?? "") && sfCostPrice == costPrice && sfActualQuantity == quantity && sfActualCost == costPrice)
                //else if (sfAssetId == assetId && sfQuantity == quantity && sfUnitPrice == unitPrice && (sfProduct ?? "") == (productid ?? "") && sfCostPrice == costPrice)
                {
                    return false;
                }

                if((sfProduct ?? "") != (productid ?? ""))
                    LogHelper.WriteLine($"Produkt ändrad från: {sfProduct} -> {productid}. Ändring av produkt är inte tillåtet. Ingen produktuppdatering av denna ContractLineItem kan göras.");

                // ---------------------------------
                // 3 COMPOSITE PATCH
                // ---------------------------------
                JObject compositeBody;
                if (productcheck)
                {
                    compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "PATCH"), new JProperty("url", $"/services/data/v62.0/sobjects/ContractLineItem/{id}"), new JProperty("referenceId", "updateCLI"), new JProperty("body", new JObject(new JProperty("Product2Id", productid)))))));
                }
                else
                {
                    compositeBody = new JObject(
                                             new JProperty("allOrNone", true)
                                             , new JProperty("compositeRequest" , new JArray(
                                                                    new JObject(
                                                                            new JProperty("method", "PATCH")
                                                                            , new JProperty("url", $"/services/data/v62.0/sobjects/ContractLineItem/{id}")
                                                                            , new JProperty("referenceId", "updateCLI")
                                                                            , new JProperty("body"
                                                                            , new JObject(
                                                                                      new JProperty("Quantity", quantity)
                                                                                      , new JProperty("ActualQuantity__c", quantity)
                                                                                      , new JProperty("UnitPrice", unitPrice)
                                                                                      , new JProperty("CostPrice__c", costPrice)
                                                                                      , new JProperty("AssetId", assetId)
                                                                                      , new JProperty("ActualCost__c", costPrice)
                                                                             )
                                                                     )
                                                                    )
                                                               )
                                                )
                                             );
                    string compositestring = compositeBody.ToString();
                }


                var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

                string patchUrl = $"{apiUrl}/salesforce/v1/composite";
                if (productcheck)
                {
                    LogHelper.WriteLine($"{id} | {sfProduct} = {productid}");
                }
                else
                {
                    LogHelper.WriteLine($"{sfQuantity} = {quantity} | {sfUnitPrice} = {unitPrice} | {sfCostPrice} = {costPrice}");
                }
                // LogHelper.WriteLine($"{sfQuantity} = {quantity} | {sfUnitPrice} = {unitPrice} | {sfCostPrice} = {costPrice}")
                // Return False
                var patchResponse = client.PostAsync(patchUrl, content).GetAwaiter().GetResult();

                if (!patchResponse.IsSuccessStatusCode)
                {
                    string err = patchResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    throw new Exception("Salesforce patch failed: " + err);
                }

                return true;

            }

        }

        private static List<ContractLineItemReport> ProcessAgreementCostLine(SqlConnection conn, string token, SfAvtaleRecord contract, SiebelAgreementItemRow ln, SiebelAgreementItemCostRow cost, string ocpkey, string apiurl)
        {

            var report = new List<ContractLineItemReport>();

            var existing = GetSfContractLineItems(conn, cost.LN_ROW_ID);

            if(cost.QTY_REQ > 1)
                cost.QTY_REQ = 1;

            if (existing.Count > 0 && !string.IsNullOrEmpty(existing[0].LineItemID))
            {
                Utilities.PostDataToSqlServer(conn, $"update tbl_sf_ContractLineItems set errormsg=null where LN_ROW_ID='{cost.LN_ROW_ID}'");

                report.Add(new ContractLineItemReport()
                {
                    avtale = contract.name,
                    costcenter = contract.CostCenterId__c,
                    ordrenr = contract.OrderNumber__c,
                    status = "Already exists",
                    lv1_asset = ln.ASSET_ID,
                    lv1_id = ln.LN_ROW_ID,
                    lv1_name = ln.T13Name,
                    lv1_partno = ln.T13Type,
                    lv1_ponum = ln.OWNER_ASSET_NUM,
                    lv1_prodcat = ln.Prod_Catg_CD,
                    lv1_fabric = ln.FABRIC_CD,
                    lv2_cost = cost.totalcost,
                    lv2_qty = 1, //cost.QTY_REQ,
                    lv2_totcost = cost.totalcost,
                    lv2_id = cost.ROW_ID,
                    lv2_name = cost.T13Name,
                    lv2_desc = $"{ln.T13Name}|{ln.Prod_Catg_CD}",
                    lv2_ordrenr = cost.PO_NUM
                });
                //string prodName2 = GetSfProduct(cost.T13Name, ln.Prod_Catg_CD);
                string prodName2 = GetSfProductname($"{NormalizeValue(cost.T13Name)}|{NormalizeValue(ln.Prod_Catg_CD)}", conn);
                if (prodName2 == "n/a")
                {
                    //prodName2 = GetSfProduct(ln.T13Name, ln.Prod_Catg_CD);
                    prodName2 = GetSfProductname($"{NormalizeValue(ln.T13Name)}|{NormalizeValue(ln.Prod_Catg_CD)}", conn);
                }

                //Get tbl_sf_asset
                var tbl_sf_asset = sfAssets.GetSfAssetRecord(conn, ln.ASSET_ID);
                string assetId = tbl_sf_asset?.asset_sf_id;

                var prodId = GetSFProduct2Id(prodName2, token, ocpkey, apiurl);
                Debug.Print($"LineItem: {ln.T13Name}|{ln.Prod_Catg_CD}|{cost.T13Name} -> ({cost.T13Name}|{ln.Prod_Catg_CD}) {prodName2} {prodId.Id} ");
                bool svar = CheckAndPatchContractLineItem(apiurl, token, ocpkey, existing[0].LineItemID, (decimal)cost.QTY_REQ, (decimal)cost.totalcost, (decimal)cost.costprassignment, prodId.Id, assetId, false);

                if (svar)
                    Utilities.PostDataToSqlServer(conn, $"update tbl_sf_ContractLineItems set assetid='{assetId}', locationId='{tbl_sf_asset.LocationId}', cost={cost.totalcost}, qty={cost.QTY_REQ} where LN_ROW_ID='{existing[0].LN_ROW_ID}'");
                return report;
            }

            //string prodName = GetSfProduct(cost.T13Name, ln.Prod_Catg_CD);
            string prodName = GetSfProductname($"{NormalizeValue(cost.T13Name)}|{NormalizeValue(ln.Prod_Catg_CD)}", conn);

            if (prodName is null)
            {
                if (ln.BILLABLE_FLG == "Y" && cost.BILLABLE_FLG == "Y")
                {
                    report.Add(HandleMissingProductMapping(conn, contract, ln, cost));
                }
                else
                {
                    report.Add(new ContractLineItemReport()
                    {
                        avtale = contract.name,
                        status = "Billing GK = N",
                        lv1_asset = ln.ASSET_ID,
                        lv1_id = ln.LN_ROW_ID,
                        lv1_name = ln.T13Name,
                        lv1_ponum = ln.OWNER_ASSET_NUM,
                        lv1_fabric = ln.T13Type,
                        lv2_cost = cost.totalcost,
                        lv2_qty = 1, //cost.QTY_REQ,
                        lv2_totcost = cost.totalcost2,
                        lv2_id = cost.ROW_ID,
                        lv2_name = cost.T13Name,
                        lv2_ordrenr = cost.PO_NUM,
                        lv2_desc = "No mapping"
                    });
                }
                return report;

            }

            report.Add(CreateContractLineItem(conn, token, contract, ln, cost, ocpkey, apiurl));

            return report;

        }
        private static ContractLineItemReport CreateContractLineItem(SqlConnection conn, string token, SfAvtaleRecord contract, SiebelAgreementItemRow ln, SiebelAgreementItemCostRow cost, string ocpkey, string apiurl)
        {

            var report = new ContractLineItemReport();

            report.avtale = contract.name;
            report.ordrenr = contract.OrderNumber__c;
            report.costcenter = contract.CostCenterId__c;

            string T13Name = "";
            double unitPrice = 0d;
            double listprice = 0d;
            int qty = 0;
            string PoNum = "";
            string RowID = "";
            string ProdCatCD = NormalizeValue(ln.Prod_Catg_CD);
            string BILLABLE_FLG = "";
            string prodName = "";
            if (cost is null)
            {
                if ((int)cost.QTY_REQ > 1)
                {
                    //OBS!! Hær ska inte antal få vara STØRRE æn 1. Kontrollera list- och unitPrice så att det visar totalresultatet
                    cost.QTY_REQ = cost.QTY_REQ;
                }
                listprice = (double)ln.Costprice;
                unitPrice = (double)ln.EST_REV_AMT;
                T13Name = ln.T13Name;
                qty = (int)ln.QTY_REQ;
                RowID = ln.LN_ROW_ID;
                PoNum = ln.PO_NUM;
                //ProdTypeCD = ln.PROD_INT_ID;
                BILLABLE_FLG = ln.BILLABLE_FLG;
                //prodName = GetSfProduct(ln.T13Name, ln.Prod_Catg_CD);
                prodName = GetSfProductname($"{NormalizeValue(ln.T13Name)}|{ln.Prod_Catg_CD}", conn);
                Debug.Print($"{ln.T13Name}|{ln.Prod_Catg_CD}");
            }
            else
            {
                if ((int)cost.QTY_REQ > 1)
                {
                    //OBS!! Hær ska inte antal få vara STØRRE æn 1. Kontrollera list- och unitPrice så att det visar totalresultatet
                    cost.QTY_REQ = cost.QTY_REQ;
                }    
                T13Name = cost.T13Name;
                listprice = (double)cost.costprassignment;
                unitPrice = (double)cost.totalcost;
                qty = (int)cost.QTY_REQ;
                RowID = cost.LN_ROW_ID;
                PoNum = cost.PO_NUM;
                //ProdTypeCD = cost.PROD_TYPE_CD;
                BILLABLE_FLG = cost.BILLABLE_FLG;
                if (BILLABLE_FLG == "Y")
                {
                    // Debug.Print("Ding")
                }
                //prodName = GetSfProduct(cost.T13Name, ln.Prod_Catg_CD);
                prodName = GetSfProductname($"{NormalizeValue(cost.T13Name)}|{ln.Prod_Catg_CD}", conn);
                Debug.Print($"{cost.T13Name}|{ln.Prod_Catg_CD}");
            }




            var prod = GetSFProduct2Id(prodName, token, ocpkey, apiurl);

            if (prod is null)
            {
                report.lv2_desc = "Product not found (" + ln.T13Name + ")";
                report.lv1_asset = ln.ASSET_ID;
                report.lv1_id = ln.LN_ROW_ID;
                report.lv1_name = ln.T13Name;
                report.lv1_ponum = ln.OWNER_ASSET_NUM;
                report.lv1_fabric = ln.T13Type;
                report.lv2_cost = (decimal?)unitPrice;
                report.lv2_qty = qty;
                report.lv2_totcost = (decimal?)listprice;
                report.lv2_id = RowID;
                report.lv2_name = T13Name;
                report.lv2_ordrenr = PoNum;
                report.status = "Not created";
                if (BILLABLE_FLG == "Y")
                {
                    SaveSfContractLineItem(conn, new SfContractLineItemRow()
                    {
                        LN_ROW_ID = RowID,
                        PROD_INT_ID = ln.PROD_INT_ID,
                        OWNER_ASSET_NUM = ln.OWNER_ASSET_NUM,
                        PART_NUM = ln.PART_NUM,
                        T13NAME = T13Name,
                        ERRORMSG = "Mapping has no match Key: [" + T13Name + "|" + ln.Prod_Catg_CD + "]",
                        MAPPED_TO = "n/a",
                        QTY = qty,
                        COST = (decimal?)unitPrice,
                        DOC_AGREE_ID = ln.DOC_AGREE_ID,
                        PROD_CATG_CD = ProdCatCD,
                        PER_ADDR_ID = ln.PER_ADDR_ID,
                        pricebookentryId = null,
                        prodid = null,
                        locationid = null,
                        assetid = null,
                        contractid = contract.ContractID,
                        LineItemID = null
                    });
                }
                return report;
            }


            var pricebook = GetSFPricebookEntryId(prod.Id, token, ocpkey, apiurl);
            var assetData = GetSfAssetRecord(conn, ln.ASSET_ID);
            if (BILLABLE_FLG == "Y")
            {
                var result = PostServiceContractLineItem(token, contract.ContractID, pricebook.Id, qty, (decimal?)unitPrice, (decimal?)listprice, ln.DESC_TEXT, assetData?.asset_sf_id, assetData?.LocationId, ocpkey, apiurl); // Asset
                                                                                                                                                                                                                                // Location

                if (result.HttpStatusCode == 201)
                {

                    report.lv2_desc = "Created linerecord";
                    // report.status = "Product not found (" & ln.T13Name & ")"
                    report.lv1_asset = ln.ASSET_ID;
                    report.lv1_id = ln.LN_ROW_ID;
                    report.lv1_name = ln.T13Name;
                    report.lv1_ponum = ln.OWNER_ASSET_NUM;
                    report.lv1_fabric = ln.T13Type;
                    report.lv2_cost = (decimal?)unitPrice;
                    report.lv2_qty = qty;
                    report.lv2_totcost = (decimal?)listprice;
                    report.lv2_id = RowID;
                    report.lv2_name = T13Name;
                    report.lv2_ordrenr = PoNum;
                    report.status = "Created";
                    SfContractLineItemRow @init = new SfContractLineItemRow();
                    SaveSfContractLineItem(conn, (@init.LN_ROW_ID = RowID, @init.PROD_INT_ID = ln.PROD_INT_ID, @init.OWNER_ASSET_NUM = ln.OWNER_ASSET_NUM, @init.PART_NUM = ln.PART_NUM, @init.T13NAME = T13Name, @init.MAPPED_TO = prodName, @init.QTY = qty, @init.COST = (decimal?)unitPrice, @init.DOC_AGREE_ID = ln.DOC_AGREE_ID, @init.PROD_CATG_CD = ProdCatCD, @init.PER_ADDR_ID = ln.PER_ADDR_ID, @init.pricebookentryId = pricebook.Id, @init.prodid = prod.Id, @init.locationid = assetData?.LocationId, @init.assetid = assetData?.asset_sf_id, @init.contractid = contract.ContractID, @init.LineItemID = result.Id, @init).@init);
                }

                else
                {
                    report.lv2_desc = "Error during creation";
                    report.errmsg = result.RawResponse;
                    // report.status = "Product not found (" & ln.T13Name & ")"
                    report.lv1_asset = ln.ASSET_ID;
                    report.lv1_id = ln.LN_ROW_ID;
                    report.lv1_name = ln.T13Name;
                    report.lv1_ponum = ln.OWNER_ASSET_NUM;
                    report.lv1_fabric = ln.T13Type;
                    report.lv2_cost = (decimal?)unitPrice;
                    report.lv2_qty = qty;
                    report.lv2_totcost = (decimal?)listprice;
                    report.lv2_id = RowID;
                    report.lv2_name = T13Name;
                    report.lv2_ordrenr = PoNum;
                    report.status = "error";
                    SfContractLineItemRow @init1 = new SfContractLineItemRow();
                    SaveSfContractLineItem(conn, (@init1.LN_ROW_ID = cost.LN_ROW_ID, @init1.PROD_INT_ID = ln.PROD_INT_ID, @init1.OWNER_ASSET_NUM = ln.OWNER_ASSET_NUM, @init1.PART_NUM = ln.PART_NUM, @init1.T13NAME = T13Name, @init1.MAPPED_TO = prodName, @init1.QTY = qty, @init1.ERRORMSG = result.RawResponse, @init1.COST = (decimal?)unitPrice, @init1.DOC_AGREE_ID = ln.DOC_AGREE_ID, @init1.PROD_CATG_CD = ProdCatCD, @init1.PER_ADDR_ID = ln.PER_ADDR_ID, @init1.pricebookentryId = pricebook.Id, @init1.prodid = prod.Id, @init1.locationid = assetData?.LocationId, @init1.assetid = assetData?.asset_sf_id, @init1.contractid = contract.ContractID, @init1.LineItemID = result.Id, @init1).@init1);
                }
            }
            else
            {
                report.status = "Not GK billing";
                report.errmsg = "";

                // report.status = "Product not found (" & ln.T13Name & ")"
                report.lv1_asset = ln.ASSET_ID;
                report.lv1_id = ln.LN_ROW_ID;
                report.lv1_name = ln.T13Name;
                report.lv1_ponum = ln.OWNER_ASSET_NUM;
                report.lv1_prodcat = ln.Prod_Catg_CD;
                report.lv1_fabric = ln.FABRIC_CD;
                report.lv2_cost = (decimal?)unitPrice;
                report.lv2_qty = qty;
                report.lv2_totcost = (decimal?)listprice;
                report.lv2_id = RowID;
                report.lv2_name = T13Name;
                report.lv2_ordrenr = PoNum;
            }
            return report;

        }
        public class SfAssetRecord22
        {
            public string AssetId { get; set; }
            public string AssetSfId { get; set; }
            public string LocationId { get; set; }
        }

        public static SfAssetRecord22 GetSfAssetRecord2(SqlConnection conn, string assetId)
        {

            string sql = @"SELECT asset_id, asset_sf_id, LocationId
         FROM tbl_sf_asset
         WHERE asset_id = @assetId";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@assetId", assetId);

                using (var r = cmd.ExecuteReader())
                {

                    if (r.Read())
                    {

                        return new SfAssetRecord22()
                        {
                            AssetId = r["asset_id"] is DBNull ? null : r["asset_id"].ToString(),
                            AssetSfId = r["asset_sf_id"] is DBNull ? null : r["asset_sf_id"].ToString(),
                            LocationId = r["LocationId"] is DBNull ? null : r["LocationId"].ToString()
                        };

                    }

                }

            }

            return null;

        }

        private static ContractLineItemReport HandleMissingProductMapping(SqlConnection conn, SfAvtaleRecord contract, SiebelAgreementItemRow ln, SiebelAgreementItemCostRow cost)
        {

            string key = $"{ln.T13Name?.ToLower()}|{ln.Prod_Catg_CD?.ToLower()}";

            var @record = new SfContractLineItemRow()
            {
                LN_ROW_ID = cost.LN_ROW_ID,
                PROD_INT_ID = ln.PROD_INT_ID,
                OWNER_ASSET_NUM = ln.OWNER_ASSET_NUM,
                PART_NUM = cost.ROW_ID,
                T13NAME = cost.T13Name,
                ERRORMSG = $"Mapping has no match Key: [{key}]",
                COST = cost.totalcost,
                QTY = cost.QTY_REQ,
                DOC_AGREE_ID = ln.DOC_AGREE_ID,
                PROD_CATG_CD = ln.Prod_Catg_CD,
                PER_ADDR_ID = ln.PER_ADDR_ID,
                contractid = contract.ContractID
            };

            SaveSfContractLineItem(conn, @record);

            return new ContractLineItemReport()
            {
                avtale = contract.name,
                ordrenr = contract.OrderNumber__c,
                costcenter = contract.CostCenterId__c,
                status = "Not Created linerecord",
                errmsg = @record.ERRORMSG
            };

        }
        public class SfIdResult
        {
            public string Id { get; set; }
        }
        private static SfPostResult PostServiceContractLineItem(string token, string serviceContractId, string pricebookEntryId, int? quantity, decimal? unitPrice, decimal? listPrice, string description, string assetId, string locationId, string ocpkey, string apiurl)
        {

            var body = new JObject(new JProperty("ServiceContractId", serviceContractId), new JProperty("PricebookEntryId", pricebookEntryId), new JProperty("Quantity", quantity), new JProperty("ActualQuantity__c", quantity), new JProperty("UnitPrice", unitPrice), new JProperty("CostPrice__c", listPrice), new JProperty("ActualCost__c", listPrice), new JProperty("Description", description), new JProperty("AssetId", assetId), new JProperty("LocationId", locationId));
            //var body = new JObject(new JProperty("ServiceContractId", serviceContractId), new JProperty("PricebookEntryId", pricebookEntryId), new JProperty("Quantity", quantity), new JProperty("UnitPrice", unitPrice), new JProperty("CostPrice__c", listPrice), new JProperty("Description", description), new JProperty("AssetId", assetId), new JProperty("LocationId", locationId));

            var composite = new JObject(new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "POST"), new JProperty("url", "/services/data/v62.0/sobjects/ContractLineItem"), new JProperty("referenceId", "newLineItem"), new JProperty("body", body)))));

            using (var http = new HttpClient())
            {

                http.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                http.DefaultRequestHeaders.Add("Authorization", token);

                var content = new StringContent(composite.ToString(), Encoding.UTF8, "application/json");

                var resp = http.PostAsync($"{apiurl}/salesforce/v1/composite", content).Result;

                string json = resp.Content.ReadAsStringAsync().Result;

                var doc = JsonDocument.Parse(json);

                string newId = null;

                JsonElement responses;

                if (doc.RootElement.TryGetProperty("compositeResponse", out responses) && responses.GetArrayLength() > 0)
                {

                    var first = responses[0];

                    JsonElement statusElem;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {

                        int status = statusElem.GetInt32();

                        if (status >= 200 && status < 300)
                        {

                            JsonElement bodyElem;

                            if (first.TryGetProperty("body", out bodyElem))
                            {

                                JsonElement idElem;

                                if (bodyElem.TryGetProperty("id", out idElem))
                                {
                                    newId = idElem.GetString();
                                }
                            }
                        }

                        return new SfPostResult()
                        {
                            HttpStatusCode = status,
                            Id = newId,
                            RawResponse = json
                        };

                    }

                }

                return new SfPostResult()
                {
                    HttpStatusCode = 500,
                    RawResponse = json
                };

            }

        }
        private static string PostUpdateServiceContractLineItem(string token, string ocpkey, string apiUrl, string contractLineItemId, Dictionary<string, object> bodyData)
        {
            // Bygga body från Dictionary
            var body = new JObject();
            foreach (var kvp in bodyData)
            {
                body[kvp.Key] = kvp.Value != null ? JToken.FromObject(kvp.Value) : null;
            }

            try
            {
                using (var client = new HttpClient())
                {

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                    client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

                    string sfUrl = $"/services/data/v62.0/sobjects/ContractLineItem/{contractLineItemId}";

                    string @method = "PATCH";

                    string referenceId = "updateContractLineItem";

                    var compositeBody = new JObject(new JProperty("allOrNone", false), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", @method), new JProperty("url", sfUrl), new JProperty("referenceId", referenceId), new JProperty("body", body)))));

                    var compositeContent = new StringContent(compositeBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                    var response = client.PostAsync($"{apiUrl}/salesforce/v1/composite", compositeContent).GetAwaiter().GetResult();

                    string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    if (!response.IsSuccessStatusCode)
                    {
                        return $"ERROR: {responseText}";
                    }

                    var root = JObject.Parse(responseText);
                    var comp = root["compositeResponse"]?[0];

                    if (comp is null)
                    {
                        return $"ERROR: Missing compositeResponse: {responseText}";
                    }

                    var status = comp["httpStatusCode"]?.Value<int>();

                    if (((status.HasValue ? status.Value >= 200 : (bool?)null) is var arg1 && arg1.HasValue && !arg1.Value ? false : !((status.HasValue ? status.Value < 300 : (bool?)null) is { } arg2) ? null : arg2 ? arg1 : false) == true)
                    {
                        return "OK";
                    }

                    return "OK";
                }
            }

            catch (System.Net.WebException ex)
            {
                LogHelper.WriteLine(ex.Message);
                return ex.Message;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.ToString());
                return ex.Message;
            }



        }

        public class SfPostResult
        {
            public int HttpStatusCode { get; set; }
            public string Id { get; set; }
            public string Err { get; set; }
            public string RawResponse { get; set; }
        }

        private static SfIdResult GetSFPricebookEntryId(string product2Id, string token, string ocpkey, string apiurl)
        {

            string soql = $"SELECT Id FROM PricebookEntry WHERE Product2Id = '{product2Id}' LIMIT 1";

            string url = $"{apiurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var http = new HttpClient())
            {

                http.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                http.DefaultRequestHeaders.Add("Authorization", token);

                var resp = http.GetAsync(url).Result;
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().Result;
                var obj = JObject.Parse(json);

                var rec = obj["records"]?.FirstOrDefault();

                if (rec is null)
                    return null;

                SfIdResult @init = new SfIdResult();
                return (@init.Id = rec["Id"]?.ToString(), @init).@init;

            }

        }

        public static SfIdResult GetSFProduct2Id(string productName, string token, string ocpkey, string apiurl)
        {

            string soql = $"SELECT Id FROM Product2 WHERE Name = '{productName}' LIMIT 1";

            string url = $"{apiurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            using (var http = new HttpClient())
            {

                http.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                http.DefaultRequestHeaders.Add("Authorization", token);

                var resp = http.GetAsync(url).Result;
                resp.EnsureSuccessStatusCode();

                string json = resp.Content.ReadAsStringAsync().Result;
                var obj = JObject.Parse(json);

                var rec = obj["records"]?.FirstOrDefault();

                if (rec is null)
                    return null;

                SfIdResult @init = new SfIdResult();
                return (@init.Id = rec["Id"]?.ToString(), @init).@init;

            }

        }
        private static void ExportReport(List<ContractLineItemReport> report)
        {

            if (report is null || report.Count == 0)
                return;

            string ts = DateTime.Now.ToString("yyyyMMddHHmmss");

            string path = System.IO.Path.Combine(LoggerFactory.ReportDirectory, $"lineitems_{ts}.csv");

            // hent alle properties i klassen
            System.Reflection.PropertyInfo[] props = typeof(ContractLineItemReport).GetProperties();

            using (var sw = new StreamWriter("path"))
            {

                // header
                sw.WriteLine(string.Join(";", props.Select(p => p.Name)));

                // rader
                foreach (var r in report)
                {

                    var values = props.Select(p =>
        {
            var v = p.GetValue(r);
            if (v is null)
                return "";
            return v.ToString();
        });

                    sw.WriteLine(string.Join(";", values));

                }

            }

        }


        private static void ExportReport2(List<ContractLineItemReport> report)
        {

            string ts = DateTime.Now.ToString("yyyyMMddHHmmss");

            string path = System.IO.Path.Combine(LoggerFactory.ReportDirectory, $"lineitems_{ts}.csv");

            using (var sw = new StreamWriter(path))
            {

                sw.WriteLine(string.Join(";", new[] { "avtale", "ordrenr", "costcenter", "lv1_name", "lv2_name", "status", "errmsg" }));

                foreach (var r in report)


                    sw.WriteLine(string.Join(";", new[] { r.avtale, r.ordrenr, r.costcenter, r.lv1_name, r.lv2_name, r.status, r.errmsg }));
            }

        }

    }
}