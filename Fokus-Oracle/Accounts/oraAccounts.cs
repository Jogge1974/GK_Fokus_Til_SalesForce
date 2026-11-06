using System;
using System.Collections.Generic;
using Microsoft.VisualBasic;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    public static class oraAccounts
    {
        public class OracleCustomer
        {
            public string CUST_STAT_CD { get; set; }
            public string LAST_UPD { get; set; }
            public string CREATED { get; set; }
            public string PO_PAY_CURCY_CD { get; set; }
            public string F_ID { get; set; }
            public string K_ID { get; set; }
            public string Forrentningspartner { get; set; }
            public string Kundenavn { get; set; }
            public string MAIN_PH_NUM { get; set; }
            public string ADDR { get; set; }
            public string COAddr { get; set; }
            public string ZIPCODE { get; set; }
            public string CITY { get; set; }
            public string COUNTRY { get; set; }
            public string CUST_SINCE_DT { get; set; }
            public string Hovedkunde { get; set; }
            public string TilknyttetHovedkunde { get; set; }
            public string HovedReskontro { get; set; }
            public string HovedOrgNo { get; set; }
            public string Hjemmeside { get; set; }
            public string MAIN_EMAIL_ADDR { get; set; }
            public string Reskontro { get; set; }
            public string OrgNo { get; set; }
            public string Foretak { get; set; }
            public string KredittRating { get; set; }
            public string FPType { get; set; }
            public string FPGruppe { get; set; }
            public string KAM { get; set; }
            public string KAM_SENT_KOSTNO { get; set; }
            public string KAM_SENT_KOSTNAVN { get; set; }
            public string CLIENT_FLG { get; set; }
            public string FACILITY_FLG { get; set; }
            public string NN_NR { get; set; }
            public string PartOfParent { get; set; }
            public string HovedRowID { get; set; }

        }

        private static string Nvl(object value, string defaultValue)
        {
            if (value is null || ReferenceEquals(value, DBNull.Value))
            {
                return defaultValue;
            }
            return value.ToString();
        }
        public static List<OracleCustomer> GetCustomersFromOracleById(OracleConnection connection, string orgNo, string reskNo)
        {

            var result = new List<OracleCustomer>();

            try
            {
                string query = $@"
SELECT DISTINCT
    T34.CUST_STAT_CD,
    T34.LAST_UPD,
    T34.CREATED,
    T34.PO_PAY_CURCY_CD,
    T4.ROW_ID AS F_ID,
    T34.ROW_ID AS K_ID,
    T4.NAME AS Forrentningspartner,
    T34.NAME AS kundenavn,
    T34.MAIN_PH_NUM,
    T32.ADDR,
    T32.ADDR_LINE_2 AS COAddr,
    T32.ZIPCODE,
    T32.CITY,
    T32.COUNTRY,
    T34.CUST_SINCE_DT,
    T2.NAME AS Hovedkunde,
    T34.X_LARGE_ACCNT AS TilknyttetHovedkunde,
    T19.OU_NUM_1 AS HovedReskontro,
    T34.URL AS hjemmeside,
    T34.MAIN_EMAIL_ADDR,
    REPLACE(T34.OU_NUM_1, ' ', '') AS Reskontro,
    REPLACE(T34.OU_NUM, ' ', '') AS OrgNo,
    T26.NAME AS Foretak,
    T3.ATTRIB_35 AS KredittRating,
    T2.OU_TYPE_CD AS FPType,
    T3.ATTRIB_05 AS FPGruppe,
    T23.LOGIN AS KAM,
    T8.DEPT_NUM AS KAM_SENT_KOSTNO,
    T8.NAME AS KAM_SENT_KOSTNAVN,
    T34.CLIENT_FLG,
    T34.FACILITY_FLG,
    T34.INTEGRATION_ID AS nn_nr,
    T34.X_PART_LARGE_ACCNT as PartOfParent,
    T2.ROW_ID as HovedRowID
FROM SIEBEL.S_ORG_BU T1,
       SIEBEL.S_ORG_EXT T2,
       SIEBEL.S_ORG_EXT_X T3,
       SIEBEL.S_PARTY T4,
       SIEBEL.S_PRI_LST T5,
       SIEBEL.S_FN_RELTN T6,
       SIEBEL.S_PRI_LST T7,
       SIEBEL.S_ORG_EXT T8,
       SIEBEL.S_PARTY T9,
       SIEBEL.S_ADDR_PER T10,
       SIEBEL.S_CON_ADDR T11,
       SIEBEL.S_INV_PROF T12,
       SIEBEL.S_POSTN T13,
       SIEBEL.S_CON_ADDR T14,
       SIEBEL.S_POSTN T15,
       SIEBEL.S_ORG_EXT_FNX T16,
       SIEBEL.S_ORG_EXT T17,
       SIEBEL.S_PARTY T18,
       SIEBEL.S_ORG_EXT T19,
       SIEBEL.S_PRI_LST T20,
       SIEBEL.S_ADDR_PER T21,
       SIEBEL.S_CONTACT T22,
       SIEBEL.S_USER T23,
       SIEBEL.S_ORG_EXT_SS T24,
       SIEBEL.S_ACCNT_POSTN T25,
       SIEBEL.S_ORG_EXT T26,
       SIEBEL.S_DQ_ORG_KEY T27,
       SIEBEL.S_ORG_EXT_LSX T28,
       SIEBEL.S_PRI_LST T29,
       SIEBEL.S_ADDR_PER T30,
       SIEBEL.S_ADDR_PER T31,
       SIEBEL.S_ADDR_PER T32,
       SIEBEL.S_CON_ADDR T33,
       SIEBEL.S_ORG_EXT T34
   WHERE
      T2.CURR_PRI_LST_ID = T29.ROW_ID (+) AND
      T2.CURR_RATE_LST_ID = T7.ROW_ID (+) AND
      T34.PR_POSTN_ID = T13.ROW_ID (+) AND
      T13.OU_ID = T8.ROW_ID (+) AND
      T34.PR_ADDR_ID = T32.ROW_ID (+) AND
      T34.PR_CON_ID = T22.PAR_ROW_ID (+) AND
      T34.MASTER_OU_ID = T2.PAR_ROW_ID AND
      T34.REL_ID = T6.ROW_ID (+) AND
      T34.TAX_LIST_ID = T20.ROW_ID (+) AND
      T4.ROW_ID = T27.ACCNT_ID (+) AND
      T34.PAR_OU_ID = T19.PAR_ROW_ID (+) AND
      T34.CURR_PRI_LST_ID = T5.ROW_ID (+) AND
      T34.BU_ID = T17.PAR_ROW_ID (+) AND
      
        T4.ROW_ID = T28.PAR_ROW_ID (+) AND
      T4.ROW_ID = T34.PAR_ROW_ID AND
      T4.ROW_ID = T16.PAR_ROW_ID (+) AND
      T4.ROW_ID = T24.PAR_ROW_ID (+) AND
      T4.ROW_ID = T3.PAR_ROW_ID (+) AND
      
T34.PR_POSTN_ID = T25.POSITION_ID AND T34.ROW_ID = T25.OU_EXT_ID AND
      T25.POSITION_ID = T18.ROW_ID AND
      T25.POSITION_ID = T15.PAR_ROW_ID (+) AND
      T15.PR_EMP_ID = T23.PAR_ROW_ID (+) AND
      T34.PR_ADDR_ID = T11.ADDR_PER_ID (+) AND T34.ROW_ID = T11.ACCNT_ID (+) AND
      T34.PR_ADDR_ID = T10.ROW_ID (+) AND
      T34.PR_SHIP_ADDR_ID = T33.ADDR_PER_ID (+) AND T34.ROW_ID = T33.ACCNT_ID (+) AND
      T34.PR_SHIP_ADDR_ID = T30.ROW_ID (+) AND
      T34.PR_ADDR_ID = T21.ROW_ID (+) AND
      T34.PR_BL_ADDR_ID = T14.ADDR_PER_ID (+) AND T34.ROW_ID = T14.ACCNT_ID (+) AND
      T34.PR_BL_ADDR_ID = T31.ROW_ID (+) AND
      T34.PR_BILL_PRFL_ID = T12.ROW_ID (+) AND
      T34.BU_ID = T1.BU_ID (+) AND T34.ROW_ID = T1.ORG_ID (+) AND
      T1.BU_ID = T9.ROW_ID (+) AND
      T1.BU_ID = T26.PAR_ROW_ID (+) 
      AND
      --((T34.CUST_STAT_CD NOT IN ( :1 ) AND T34.CUST_STAT_CD NOT IN ( :2 )) AND
      --((T34.INT_ORG_FLG != 'Y' OR T34.PRTNR_FLG != 'N') AND T34.ACCNT_FLG != 'N' AND (T34.OU_TYPE_CD != :3 OR T34.OU_TYPE_CD IS NULL))) AND
      (T34.CUST_STAT_CD IN ( 'Aktiv'))
{(string.IsNullOrWhiteSpace(reskNo) ? "" : "    AND T34.OU_NUM_1 = '" + reskNo + "'" + Constants.vbCrLf + "    AND (T34.OU_NUM = '" + orgNo + "' or T34.OU_NUM is null) ")}
ORDER BY T8.DEPT_NUM, T34.NAME, OrgNo, Reskontro
";

                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = query;

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            result.Add(new OracleCustomer()
                            {
                                CUST_STAT_CD = reader["CUST_STAT_CD"].ToString(),
                                LAST_UPD = reader["LAST_UPD"].ToString(),
                                CREATED = reader["CREATED"].ToString(),
                                PO_PAY_CURCY_CD = Nvl(reader["PO_PAY_CURCY_CD"], ""),
                                F_ID = reader["F_ID"].ToString(),
                                K_ID = reader["K_ID"].ToString(),
                                Forrentningspartner = reader["Forrentningspartner"].ToString(),
                                Kundenavn = reader["kundenavn"].ToString(),
                                MAIN_PH_NUM = reader["MAIN_PH_NUM"].ToString(),
                                ADDR = reader["ADDR"].ToString(),
                                COAddr = reader["COAddr"].ToString(),
                                ZIPCODE = reader["ZIPCODE"].ToString(),
                                CITY = reader["CITY"].ToString(),
                                COUNTRY = reader["COUNTRY"].ToString(),
                                CUST_SINCE_DT = reader["CUST_SINCE_DT"].ToString(),
                                Hovedkunde = reader["Hovedkunde"].ToString(),
                                TilknyttetHovedkunde = reader["TilknyttetHovedkunde"].ToString(),
                                HovedReskontro = reader["HovedReskontro"].ToString(),
                                Hjemmeside = reader["hjemmeside"].ToString(),
                                MAIN_EMAIL_ADDR = reader["MAIN_EMAIL_ADDR"].ToString(),
                                Reskontro = reader["Reskontro"].ToString(),
                                OrgNo = reader["OrgNo"].ToString(),
                                Foretak = reader["Foretak"].ToString(),
                                KredittRating = reader["KredittRating"].ToString(),
                                FPType = reader["FPType"].ToString(),
                                FPGruppe = reader["FPGruppe"].ToString(),
                                KAM = reader["KAM"].ToString(),
                                KAM_SENT_KOSTNO = reader["KAM_SENT_KOSTNO"].ToString(),
                                KAM_SENT_KOSTNAVN = reader["KAM_SENT_KOSTNAVN"].ToString(),
                                CLIENT_FLG = reader["CLIENT_FLG"].ToString(),
                                FACILITY_FLG = reader["FACILITY_FLG"].ToString(),
                                NN_NR = reader["nn_nr"].ToString(),
                                PartOfParent = reader["PartOfParent"].ToString(),
                                HovedRowID = reader["HovedRowID"].ToString()
                            });
                    }
                }

                return result;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
                return new List<OracleCustomer>();
            }

        }

        public static List<OracleCustomer> GetCustomersFromOracleByIdAndRowID(OracleConnection connection, string k_id)
        {

            var result = new List<OracleCustomer>();

            try
            {
                string query = $@"
SELECT DISTINCT
    T34.CUST_STAT_CD,
    T34.LAST_UPD,
    T34.CREATED,
    T34.PO_PAY_CURCY_CD,
    T4.ROW_ID AS F_ID,
    T34.ROW_ID AS K_ID,
    T4.NAME AS Forrentningspartner,
    T34.NAME AS kundenavn,
    T34.MAIN_PH_NUM,
    T32.ADDR,
    T32.ADDR_LINE_2 AS COAddr,
    T32.ZIPCODE,
    T32.CITY,
    T32.COUNTRY,
    T34.CUST_SINCE_DT,
    T2.NAME AS Hovedkunde,
    T34.X_LARGE_ACCNT AS TilknyttetHovedkunde,
    T2.OU_NUM_1 AS HovedReskontro,
    T2.OU_NUM AS HovedOrgNo,
    T34.URL AS hjemmeside,
    T34.MAIN_EMAIL_ADDR,
    REPLACE(T34.OU_NUM_1, ' ', '') AS Reskontro,
    REPLACE(T34.OU_NUM, ' ', '') AS OrgNo,
    T26.NAME AS Foretak,
    T3.ATTRIB_35 AS KredittRating,
    T2.OU_TYPE_CD AS FPType,
    T3.ATTRIB_05 AS FPGruppe,
    T23.LOGIN AS KAM,
    T8.DEPT_NUM AS KAM_SENT_KOSTNO,
    T8.NAME AS KAM_SENT_KOSTNAVN,
    T34.CLIENT_FLG,
    T34.FACILITY_FLG,
    T34.INTEGRATION_ID AS nn_nr,
    T34.X_PART_LARGE_ACCNT as PartOfParent,
    T2.ROW_ID as HovedRowID
FROM SIEBEL.S_ORG_BU T1,
       SIEBEL.S_ORG_EXT T2,
       SIEBEL.S_ORG_EXT_X T3,
       SIEBEL.S_PARTY T4,
       SIEBEL.S_PRI_LST T5,
       SIEBEL.S_FN_RELTN T6,
       SIEBEL.S_PRI_LST T7,
       SIEBEL.S_ORG_EXT T8,
       SIEBEL.S_PARTY T9,
       SIEBEL.S_ADDR_PER T10,
       SIEBEL.S_CON_ADDR T11,
       SIEBEL.S_INV_PROF T12,
       SIEBEL.S_POSTN T13,
       SIEBEL.S_CON_ADDR T14,
       SIEBEL.S_POSTN T15,
       SIEBEL.S_ORG_EXT_FNX T16,
       SIEBEL.S_ORG_EXT T17,
       SIEBEL.S_PARTY T18,
       SIEBEL.S_ORG_EXT T19,
       SIEBEL.S_PRI_LST T20,
       SIEBEL.S_ADDR_PER T21,
       SIEBEL.S_CONTACT T22,
       SIEBEL.S_USER T23,
       SIEBEL.S_ORG_EXT_SS T24,
       SIEBEL.S_ACCNT_POSTN T25,
       SIEBEL.S_ORG_EXT T26,
       SIEBEL.S_DQ_ORG_KEY T27,
       SIEBEL.S_ORG_EXT_LSX T28,
       SIEBEL.S_PRI_LST T29,
       SIEBEL.S_ADDR_PER T30,
       SIEBEL.S_ADDR_PER T31,
       SIEBEL.S_ADDR_PER T32,
       SIEBEL.S_CON_ADDR T33,
       SIEBEL.S_ORG_EXT T34
   WHERE
      T2.CURR_PRI_LST_ID = T29.ROW_ID (+) AND
      T2.CURR_RATE_LST_ID = T7.ROW_ID (+) AND
      T34.PR_POSTN_ID = T13.ROW_ID (+) AND
      T13.OU_ID = T8.ROW_ID (+) AND
      T34.PR_ADDR_ID = T32.ROW_ID (+) AND
      T34.PR_CON_ID = T22.PAR_ROW_ID (+) AND
      T34.MASTER_OU_ID = T2.PAR_ROW_ID AND
      T34.REL_ID = T6.ROW_ID (+) AND
      T34.TAX_LIST_ID = T20.ROW_ID (+) AND
      T4.ROW_ID = T27.ACCNT_ID (+) AND
      T34.PAR_OU_ID = T19.PAR_ROW_ID (+) AND
      T34.CURR_PRI_LST_ID = T5.ROW_ID (+) AND
      T34.BU_ID = T17.PAR_ROW_ID (+) AND
      T4.ROW_ID = T28.PAR_ROW_ID (+) AND
      T4.ROW_ID = T34.PAR_ROW_ID AND
      T4.ROW_ID = T16.PAR_ROW_ID (+) AND
      T4.ROW_ID = T24.PAR_ROW_ID (+) AND
      T4.ROW_ID = T3.PAR_ROW_ID (+) AND
      T34.PR_POSTN_ID = T25.POSITION_ID AND T34.ROW_ID = T25.OU_EXT_ID AND
      T25.POSITION_ID = T18.ROW_ID AND
      T25.POSITION_ID = T15.PAR_ROW_ID (+) AND
      T15.PR_EMP_ID = T23.PAR_ROW_ID (+) AND
      T34.PR_ADDR_ID = T11.ADDR_PER_ID (+) AND T34.ROW_ID = T11.ACCNT_ID (+) AND
      T34.PR_ADDR_ID = T10.ROW_ID (+) AND
      T34.PR_SHIP_ADDR_ID = T33.ADDR_PER_ID (+) AND T34.ROW_ID = T33.ACCNT_ID (+) AND
      T34.PR_SHIP_ADDR_ID = T30.ROW_ID (+) AND
      T34.PR_ADDR_ID = T21.ROW_ID (+) AND
      T34.PR_BL_ADDR_ID = T14.ADDR_PER_ID (+) AND T34.ROW_ID = T14.ACCNT_ID (+) AND
      T34.PR_BL_ADDR_ID = T31.ROW_ID (+) AND
      T34.PR_BILL_PRFL_ID = T12.ROW_ID (+) AND
      T34.BU_ID = T1.BU_ID (+) AND T34.ROW_ID = T1.ORG_ID (+) AND
      T1.BU_ID = T9.ROW_ID (+) AND
      T1.BU_ID = T26.PAR_ROW_ID (+) 
      AND (T34.CUST_STAT_CD IN ( 'Aktiv'))
    AND T34.ROW_ID = '{k_id}'
ORDER BY T8.DEPT_NUM, T34.NAME, OrgNo, Reskontro
";

                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = query;
                    // LogHelper.WriteLine(query)
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            result.Add(new OracleCustomer()
                            {
                                CUST_STAT_CD = reader["CUST_STAT_CD"].ToString(),
                                LAST_UPD = reader["LAST_UPD"].ToString(),
                                CREATED = reader["CREATED"].ToString(),
                                PO_PAY_CURCY_CD = Nvl(reader["PO_PAY_CURCY_CD"], ""),
                                F_ID = reader["F_ID"].ToString(),
                                K_ID = reader["K_ID"].ToString(),
                                Forrentningspartner = reader["Forrentningspartner"].ToString(),
                                Kundenavn = reader["kundenavn"].ToString(),
                                MAIN_PH_NUM = reader["MAIN_PH_NUM"].ToString(),
                                ADDR = reader["ADDR"].ToString(),
                                COAddr = reader["COAddr"].ToString(),
                                ZIPCODE = reader["ZIPCODE"].ToString(),
                                CITY = reader["CITY"].ToString(),
                                COUNTRY = reader["COUNTRY"].ToString(),
                                CUST_SINCE_DT = reader["CUST_SINCE_DT"].ToString(),
                                Hovedkunde = reader["Hovedkunde"].ToString(),
                                TilknyttetHovedkunde = reader["TilknyttetHovedkunde"].ToString(),
                                HovedReskontro = reader["HovedReskontro"].ToString(),
                                Hjemmeside = reader["hjemmeside"].ToString(),
                                MAIN_EMAIL_ADDR = reader["MAIN_EMAIL_ADDR"].ToString(),
                                Reskontro = reader["Reskontro"].ToString(),
                                OrgNo = reader["OrgNo"].ToString(),
                                Foretak = reader["Foretak"].ToString(),
                                KredittRating = reader["KredittRating"].ToString(),
                                FPType = reader["FPType"].ToString(),
                                FPGruppe = reader["FPGruppe"].ToString(),
                                KAM = reader["KAM"].ToString(),
                                KAM_SENT_KOSTNO = reader["KAM_SENT_KOSTNO"].ToString(),
                                KAM_SENT_KOSTNAVN = reader["KAM_SENT_KOSTNAVN"].ToString(),
                                CLIENT_FLG = reader["CLIENT_FLG"].ToString(),
                                FACILITY_FLG = reader["FACILITY_FLG"].ToString(),
                                NN_NR = reader["nn_nr"].ToString(),
                                PartOfParent = reader["PartOfParent"].ToString(),
                                HovedRowID = reader["HovedRowID"].ToString(),
                                HovedOrgNo = reader["HovedOrgNo"].ToString()
                            });
                    }
                }

                return result;
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
                return new List<OracleCustomer>();
            }

        }


    }
}