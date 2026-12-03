using System.Collections.Generic;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using System.Linq;

namespace MigrateFokusToSF
{

    public static class sfAssetsOracle
    {

        #region CONFIG / MODELS

        public class SfAssetsConfig
        {
            public string CompositeUrl { get; set; }
            public string SubscriptionKey { get; set; }
            public string BuildOwnerId { get; set; } = "005Sh000005LzSDIA0";
            public string DummyAccountId { get; set; } = "001Sh00000g69YPIAY";
            public string BlockedAccountId { get; set; } = "001UB00000XSbhkYAD";
            public string ApiVersion { get; set; } = "v62.0";
            public int TokenRefreshMinutes { get; set; } = 59;
        }

        public class BuildingInfo
        {
            public string ByggRowId { get; set; }
            public string ByggSfId { get; set; }
            public string StreetName { get; set; }
            public string PostalCode { get; set; }
            public string City { get; set; }
        }

        public class OracleSystemAsset
        {
            public string AssetRowId { get; set; }
            public string Betjener { get; set; }
            public string Systemnr { get; set; }
            public string OwnerAccntId { get; set; }
            public string ByggAddr { get; set; }
            public string ByggRowId { get; set; }
            public string ByggPoststed { get; set; }
            public string ByggPostnr { get; set; }
            public string Produkt { get; set; }
            public string ProdId { get; set; }
            public string AccountOrgNo { get; set; }
            public string AccountReskontro { get; set; }
            public string AccountName { get; set; }
            public string TG { get; set; }
            public string PROD_CATG_CD { get; set; }
            public string Opprettet { get; set; }
            public string Systembeskrivelse2 { get; set; }
            public string Asset_Row_ID { get; set; }
        }

        public class OracleComponentAsset
        {
            public string AssetLevel2RowId { get; set; }
            public string ParentAssetId { get; set; }
            public string ParentAssetNum { get; set; }
            public string ProduktLevel2 { get; set; }
            public string PartNum { get; set; }
            public string ProdId { get; set; }
        }

        public class OracleAsset
        {
            public string RowId { get; set; }
            public string Name { get; set; }
            public string Systemnr { get; set; }
            public string ByggRowId { get; set; }
            public string Description { get; set; }
            public string Parent_Row_id { get; set; }
            public string Root_Row_id { get; set; }
            public int Level { get; set; }
            public string Type__c { get; set; }
            public string Produkt { get; set; }
            public string Status_cd { get; set; }
        }
        public class CustomerInfo
        {
            public string Id { get; set; }
            public string CustomerId { get; set; }
            public string Name { get; set; }
            public string CompanyRegistrationNumber { get; set; }
            public string PaymentStatus { get; set; }
        }

        public class SfAccountInfo
        {
            public string Id { get; set; }
        }

        public class ProductInfo
        {
            public string Id { get; set; }
            public string BusinessSegment { get; set; }
        }

        public class LocalSfAssetRecord
        {
            public string AssetId { get; set; }
            public string AssetSfId { get; set; }
            public string Name { get; set; }
            public string Type__c { get; set; }
            public string ParentId { get; set; }
            public int? Level { get; set; }
            public string ErrMsg { get; set; }
        }



        #endregion

        #region ORACLE

        public static List<OracleComponentAsset> GetAssetLevel2FromOracle(OracleConnection connection, string parentAssetId)
        {

            var list = new List<OracleComponentAsset>();

            // 🔴 LIM INN DIN SQL 1:1 HER
            string sql = @"
        SELECT 
         T21.ROW_ID as AssetLevel2RowID,
         T16.PROD_TYPE_CD,
         T21.OWNER_ASSET_NUM as ParentAssetNum,
         T21.PAR_ASSET_ID as ParentAssetID,
         T21.PER_ADDR_ID as Bygg_row_id,
         T21.TYPE_CD as ProduktType,
         T16.TYPE as ProduktType2,
         T21.DESC_TEXT,
         T21.EXCH_DATE,	        
         T21.BU_ID,
         T16.NAME as ProduktLevel2,
         T21.PROD_ID,
         T21.BASE_CURRENCY_CD,
         T21.ASSET_VAL_EXCH_DT,
         T21.QTY,
         T21.ASSET_NUM,
         T16.PROD_CATG_CD,
         T21.STATUS_CD,
         T16.PART_NUM,
         T16.ORDER_CST_CURCY_CD
    FROM SIEBEL.S_PROD_INT T1,
         SIEBEL.S_ORG_EXT_X T2,
         SIEBEL.S_ASSET_OM T3,
         SIEBEL.S_VOD_VER  T4,
         SIEBEL.S_ASSET_BU T5,
         SIEBEL.S_CTLG_CAT T6,
         SIEBEL.S_ASSET_OM T7,
         SIEBEL.S_ASSET    T8,
         SIEBEL.S_ORG_EXT  T9,
         SIEBEL.S_VOD      T10,
         SIEBEL.S_PROD_INT T11,
         SIEBEL.S_PROD_LN  T12,
         SIEBEL.S_PARTY    T13,
         SIEBEL.S_PROJ     T14,
         SIEBEL.S_CTLG_CAT T15,
         SIEBEL.S_PROD_INT T16,
         SIEBEL.S_ORG_EXT  T17,
         SIEBEL.S_PARTY    T18,
         SIEBEL.S_ASSET    T19,
         SIEBEL.S_DOC_AGREE T20,
         SIEBEL.S_ASSET    T21
   WHERE     T21.PAR_ASSET_ID = T8.ROW_ID(+)
         AND T21.CUR_AGREE_ID = T20.ROW_ID(+)
         AND T16.CG_PR_CTLG_CAT_ID = T6.ROW_ID(+)
         AND T6.PAR_CAT_ID = T15.ROW_ID(+)
         AND T10.ROW_ID = T4.VOD_ID
         AND T16.CFG_MODEL_ID = T10.OBJECT_NUM
         AND T21.ROOT_ASSET_ID = T7.PAR_ROW_ID(+)
         AND T8.PROD_ID = T11.ROW_ID(+)
         AND T21.PR_DRVR_ID = T14.ROW_ID(+)
         AND T9.ROW_ID = T2.ROW_ID(+)
         AND T21.OWNER_ACCNT_ID = T9.PAR_ROW_ID(+)
         AND T21.PROD_ID = T16.ROW_ID
         AND T16.PR_PROD_LN_ID = T12.ROW_ID(+)
         AND T21.ROOT_ASSET_ID = T19.ROW_ID(+)
         AND T19.PROD_ID = T1.ROW_ID(+)
         AND T21.ROW_ID = T3.PAR_ROW_ID(+)
         AND T21.PR_CON_ID = T18.ROW_ID(+)
         AND T21.BU_ID = T5.BU_ID(+)
         AND T21.ROW_ID = T5.ASSET_ID(+)
         AND T5.BU_ID = T13.ROW_ID(+)
         AND T5.BU_ID = T17.PAR_ROW_ID(+)
         AND ((T21.PAR_ASSET_ID IS NOT NULL) AND (T4.VER_NUM = 1))
         AND (T21.PAR_ASSET_ID = :parentAssetID)
ORDER BY T19.OWNER_ASSET_NUM,
         T11.NAME,
         T21.PAR_ASSET_ID,
         T16.NAME
        ";

            using (var cmd = new OracleCommand(sql, connection))
            {
                cmd.Parameters.Add(":parentAssetId", OracleDbType.Varchar2).Value = parentAssetId;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {

                        var item = new OracleComponentAsset()
                        {
                            AssetLevel2RowId = sfAssets.DbStr(reader, "ASSETLEVEL2ROWID"),
                            ParentAssetId = sfAssets.DbStr(reader, "PARENTASSETID"),
                            ParentAssetNum = sfAssets.DbStr(reader, "PARENTASSETNUM"),
                            ProduktLevel2 = sfAssets.DbStr(reader, "PRODUKTLEVEL2"),
                            PartNum = sfAssets.DbStr(reader, "PART_NUM"),
                            ProdId = sfAssets.DbStr(reader, "PROD_ID")
                        };

                        list.Add(item);
                    }
                }
            }

            return list;

        }


        public static DataTable GetSiebelProductBundle(OracleConnection connection, string partNum)
        {

            var dt = new DataTable();

            // 🔴 LIM INN DIN SQL 1:1 HER
            string sql = @"
        SELECT d.ROW_ID,
       d.NAME AS navn,
       d.PART_NUM,
       d.PROD_TYPE_CD,
       d.TYPE,
       d.ORDER_CST_CURCY_CD
  FROM siebel.s_prod_int d
 WHERE d.PROD_TYPE_CD = 'Bundle'
   AND d.PRODUCT_LEVEL = 2
   AND d.PART_NUM = :part_num
 ORDER BY d.PART_NUM
        ";

            using (var cmd = new OracleCommand(sql, connection))
            {
                cmd.Parameters.Add(":partNum", OracleDbType.Varchar2).Value = partNum;

                using (var da = new OracleDataAdapter(cmd))
                {
                    da.Fill(dt);
                }
            }

            return dt;

        }



        public static List<OracleSystemAsset> GetAssetLevel1FromOracle(OracleConnection conn, string perAddrID)
        {
            return GetAssetLevel1FromOracleCore(conn, "T26.PER_ADDR_ID = :perAddrID", "perAddrID", perAddrID, false);
        }

        public static List<OracleSystemAsset> GetAssetLevel1FromOracleByAgreement(OracleConnection conn, string agreementId)
        {
            return GetAssetLevel1FromOracleCore(conn, "T9.DOC_AGREE_ID = :agreementId", "agreementId", agreementId, true);
        }

        private static List<OracleSystemAsset> GetAssetLevel1FromOracleCore(OracleConnection conn, string filter, string parameterName, string parameterValue, bool distinctResults)
        {

            var results = new List<OracleSystemAsset>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = $@"
 SELECT /*+ ALL_ROWS */{(distinctResults ? " DISTINCT" : string.Empty)}
       T26.ROW_ID as ASSET_ROW_ID,
       T26.NAME as Betjener,
       T26.OWNER_ASSET_NUM as Systemnr,
       T26.OWNER_ACCNT_ID,
       T23.ADDR as BYGG_ADDR,
       T26.PER_ADDR_ID as BYGG_ROW_ID,
       T23.CITY as BYGG_POSTSTED,
       T23.ZIPCODE as BYGG_POSTNR,
       T10.OU_NUM as KORGNO,
       T19.DESC_TEXT as SystemBeskrivelse,
       T26.EXTD_QTY,
       T26.BU_ID,
       T26.DESC_TEXT as SystemBeskrivelse2,
       T19.NAME as Produkt,
       T26.PROD_ID,
       T26.QTY,
       COALESCE(T26.install_dt, T26.REGISTERED_DT, T26.CREATED) as Opprettet,
       T10.INTEGRATION_ID,
       T26.EFFICIENCY_RATING,
       T10.NAME as Kunde,
       T26.ASSET_NUM as AssetNum,
       T11.ROW_ID,
       T22.INTEGRATION_ID,
       T10.OU_NUM_1,
       T10.ROW_ID,
       T26.STATUS_CHG_DT,
       T10.LOC,
       T19.PROD_CATG_CD,
       T26.STATUS_CD,
       T26.X_AFF_CODE,
       T12.NAME	as AvtaleName,
       T12.ROW_ID as AvtaleID,
       T10.OU_NUM as AccountOrgNo,
       T10.OU_NUM_1 as AccountReskontro,
       T10.NAME as AccountName,
       T26.X_ASSET_STATE_GRD as TG,
        T22.OWNER_ASSET_NUM as ROOT_SYSTEMNR,
       T13.NAME as PARENT_PRODUKT,
       T26.PAR_ASSET_ID as PARENT_ASSET_ID
FROM SIEBEL.S_PROD_INT   T1,
     SIEBEL.S_ORG_EXT_X  T2,
     SIEBEL.S_ASSET_OM   T3,
     SIEBEL.S_VOD_VER    T4,
     SIEBEL.S_ASSET_BU   T5,
     SIEBEL.S_CTLG_CAT   T6,
     SIEBEL.S_ASSET_OM   T7,
     SIEBEL.S_ASSET      T8,
     SIEBEL.S_AGREE_ITEM T9,
     SIEBEL.S_ORG_EXT    T10,
     SIEBEL.S_VOD        T11,
     SIEBEL.S_DOC_AGREE  T12,
     SIEBEL.S_PROD_INT   T13,
     SIEBEL.S_PROD_LN    T14,
     SIEBEL.S_ISS_OBJ_DEF T15,
     SIEBEL.S_PARTY      T16,
     SIEBEL.S_PROJ       T17,
     SIEBEL.S_CTLG_CAT   T18,
     SIEBEL.S_PROD_INT   T19,
     SIEBEL.S_ORG_EXT    T20,
     SIEBEL.S_PARTY      T21,
     SIEBEL.S_ASSET      T22,
     SIEBEL.S_ADDR_PER   T23,
     SIEBEL.S_DOC_AGREE  T24,
     SIEBEL.S_ASSET_X    T25,
     SIEBEL.S_ASSET      T26
WHERE     T26.PAR_ASSET_ID = T8.ROW_ID(+)
      AND T26.CUR_AGREE_ID = T24.ROW_ID(+)
      AND T19.CG_PR_CTLG_CAT_ID = T6.ROW_ID(+)
      AND T6.PAR_CAT_ID = T18.ROW_ID(+)
      AND T11.ROW_ID = T4.VOD_ID
      AND T19.CFG_MODEL_ID = T11.OBJECT_NUM
      AND T26.ROOT_ASSET_ID = T7.PAR_ROW_ID(+)
      AND T8.PROD_ID = T13.ROW_ID(+)
      AND T9.DOC_AGREE_ID = T12.ROW_ID(+)
      AND T26.PR_DRVR_ID = T17.ROW_ID(+)
      AND T26.ROW_ID = T9.ASSET_ID(+)
      AND T10.ROW_ID = T2.ROW_ID(+)
      AND T11.ROW_ID = T15.VOD_ID(+)
      AND T15.LAST_VERS(+) = 0
      AND T26.PER_ADDR_ID = T23.ROW_ID(+)
      AND T26.OWNER_ACCNT_ID = T10.PAR_ROW_ID(+)
      AND T26.PROD_ID = T19.ROW_ID
      AND T19.PR_PROD_LN_ID = T14.ROW_ID(+)
      AND T26.ROOT_ASSET_ID = T22.ROW_ID(+)
      AND T22.PROD_ID = T1.ROW_ID(+)
      AND T26.ROW_ID = T3.PAR_ROW_ID(+)
      AND T26.ROW_ID = T25.PAR_ROW_ID(+)
      AND T26.PR_CON_ID = T21.ROW_ID(+)
      AND T26.BU_ID = T5.BU_ID(+)
      AND T26.ROW_ID = T5.ASSET_ID(+)
      AND T5.BU_ID = T16.ROW_ID(+)
      AND T5.BU_ID = T20.PAR_ROW_ID(+)
      AND ((T26.PAR_ASSET_ID IS NULL
             AND (T26.STATUS_CD NOT IN ('Liquidated') OR T26.STATUS_CD IS NULL))
             AND (T4.VER_NUM = 1))
       AND ({filter})
ORDER BY T22.OWNER_ASSET_NUM,
         T13.NAME,
         T26.PAR_ASSET_ID,
         T19.NAME";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.Add(parameterName, OracleDbType.Varchar2).Value = parameterValue;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new OracleSystemAsset()
                        {
                            AssetRowId = DbString(reader, "ASSET_ROW_ID"),
                            Betjener = DbString(reader, "Betjener"),
                            Systemnr = DbString(reader, "Systemnr"),
                            OwnerAccntId = DbString(reader, "OWNER_ACCNT_ID"),
                            ByggAddr = DbString(reader, "BYGG_ADDR"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            ByggPoststed = DbString(reader, "BYGG_POSTSTED"),
                            ByggPostnr = DbString(reader, "BYGG_POSTNR"),
                            Produkt = DbString(reader, "Produkt"),
                            ProdId = DbString(reader, "PROD_ID"),
                            AccountOrgNo = DbString(reader, "AccountOrgNo"),
                            AccountReskontro = DbString(reader, "AccountReskontro"),
                            AccountName = DbString(reader, "AccountName"),
                            TG = DbString(reader, "TG"),
                            PROD_CATG_CD = DbString(reader, "PROD_CATG_CD"),
                            Opprettet = DbString(reader, "Opprettet"),
                            Asset_Row_ID = DbString(reader, "ASSET_ROW_ID"),
                            Systembeskrivelse2 = DbString(reader, "Systembeskrivelse2")
                        };

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<OracleAsset> GetAssetsFromOracle(OracleConnection conn, int level, string costCenter)
        {

            var results = new List<OracleAsset>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string levelfilter = level == 0 ? " AND a.PAR_ASSET_ID IS NULL" : " AND a.PAR_ASSET_ID IS NOT NULL";
            string costCenterfilter = !string.IsNullOrEmpty(costCenter) ? $" AND org.DEPT_NUM IN ({costCenter})" : "";

            string sql = $@"SELECT
                            a.ROW_ID,
                            a.NAME,
                            a.OWNER_ASSET_NUM AS Systemnr,
                            a.PER_ADDR_ID AS BYGG_ROW_ID,
                            a.PAR_ASSET_ID,
                            a.ROOT_ASSET_ID,
                            a.DESC_TEXT,
                            p.NAME AS Produkt
                        FROM SIEBEL.S_ASSET a
                        JOIN SIEBEL.S_PROD_INT p ON a.PROD_ID = p.ROW_ID
                        WHERE a.PER_ADDR_ID IN (
                            SELECT DISTINCT aa.PER_ADDR_ID
                            FROM SIEBEL.S_ASSET aa
                            JOIN SIEBEL.S_AGREE_ITEM ai
                                ON aa.ROW_ID = ai.ASSET_ID
                            JOIN SIEBEL.S_DOC_AGREE agr
                                ON ai.DOC_AGREE_ID = agr.ROW_ID
                            JOIN SIEBEL.S_ORG_EXT org
                                ON agr.ORG_INT_ID = org.PAR_ROW_ID
                            WHERE agr.STAT_CD = 'Active'
                                AND agr.TEST_AGREE_FLG = 'N'
                                AND agr.CONTRACT_FLG = 'N'
                                " + costCenterfilter + @"
                                AND aa.PER_ADDR_ID IS NOT NULL
                        )
                        AND (a.STATUS_CD NOT IN ('Liquidated') OR a.STATUS_CD IS NULL) 
                        " + levelfilter;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var item = new OracleAsset()
                        {
                            RowId = DbString(reader, "ROW_ID"),
                            Name = DbString(reader, "NAME"),
                            Systemnr = DbString(reader, "Systemnr"),
                            Parent_Row_id = DbString(reader, "PAR_ASSET_ID"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            Root_Row_id = DbString(reader, "ROOT_ASSET_ID"),
                            Description = DbString(reader, "DESC_TEXT"),
                            Level = level + 1,
                            Type__c = level == 0 ? "System" : "Component",
                            Produkt = DbString(reader, "Produkt")
                        };

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static List<OracleAsset> GetSpecialAssetsFromOracle(OracleConnection conn, int level, List<string> assets)
        {

            var results = new List<OracleAsset>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string assetlist = string.Join(",", assets.Select(a => $"'{a}'"));
            string assetfilter = (assets != null && assets.Count > 0) ? $" WHERE a.ROW_ID IN ({assetlist})" : "";

            string sql = $@"SELECT
                            a.ROW_ID,
                            a.NAME,
                            a.OWNER_ASSET_NUM AS Systemnr,
                            a.PER_ADDR_ID AS BYGG_ROW_ID,
                            a.PAR_ASSET_ID,
                            a.ROOT_ASSET_ID,
                            a.DESC_TEXT,
                            p.NAME AS Produkt,
                            a.Status_cd
                        FROM SIEBEL.S_ASSET a
                        JOIN SIEBEL.S_PROD_INT p ON a.PROD_ID = p.ROW_ID
                        " + assetfilter;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var item = new OracleAsset()
                        {
                            RowId = DbString(reader, "ROW_ID"),
                            Name = DbString(reader, "NAME"),
                            Systemnr = DbString(reader, "Systemnr"),
                            Parent_Row_id = DbString(reader, "PAR_ASSET_ID"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            Root_Row_id = DbString(reader, "ROOT_ASSET_ID"),
                            Description = DbString(reader, "DESC_TEXT"),
                            Level = level + 1,
                            Type__c = level == 0 ? "System" : "Component",
                            Produkt = DbString(reader, "Produkt"),
                            Status_cd = DbString(reader, "Status_cd")
                        };

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        private static string DbString(IDataRecord reader, string columnName)
        {

            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            return reader.GetValue(ordinal).ToString();

        }
        #endregion

    }
}