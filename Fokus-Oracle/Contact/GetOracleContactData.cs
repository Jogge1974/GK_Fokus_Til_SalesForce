using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-13-V — nyeste kode; verifiser mot siste git-commit ===
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using MigrateFokusToSF.Domain.Models;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using static MigrateFokusToSF.SfContactModule;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using Microsoft.IdentityModel.Tokens.Experimental;
using static MigrateFokusToSF.Avtale;

namespace MigrateFokusToSF
{


    public static class GetOracleContactData
    {

        private static string BuildOracleInList(IEnumerable<string> depList)
        {
            return string.Join(",", depList.Select(d => "'" + d.Replace("'", "''") + "'"));
        }

        public static List<Domain.Models.AvtaleRow> GetAvtalerNOfromOracle(OracleConnection connection, string dep, bool allDepartments = false, string speciellAvtale = "")
        {

            var result = new List<Domain.Models.AvtaleRow>();

            var depParams = new List<string>();
            int index = 0;

            //// allDepartments=True (brukt av prestage) henter ALLE avdelinger – dropper dept-filteret.
            //// Eksisterende kallere (allDepartments=False) beholder dept-avgrensningen uendret.
            //string deptClause = "";

            //if (!allDepartments)
            //{
            //    deptClause = "AND T36.DEPT_NUM in (" + BuildOracleInList(depList) + ")";
            //}

            string deptClause = dep != null ? $"AND T36.DEPT_NUM in ({dep})" : "";


            if (!string.IsNullOrEmpty(speciellAvtale))
            {
                speciellAvtale = " AND T44.ROW_ID in (" + speciellAvtale + ")";
            }


            string sql = @"SELECT T44.CREATED,
       T44.ROW_ID as AVTALEID,
       T37.LOGIN as KAM4,
       T32.LOGIN as KAM3,
       T17.LOGIN as KAM2,
       T20.LOGIN as KAM1,
       T44.BU_ID as Selskapid,
       T44.NAME as AvtaleNavn,
       T5.NAME as FP,
       T5.ROW_ID as FP_ROW_ID,
       T5.INTEGRATION_ID,
       T5.OU_NUM as ORGNO,
       T5.OU_NUM_1 as RESKONTRO, 
       T44.SERVICE_FLG,
       T44.VALID_FLG,
       T44.EFF_DATE,
       T44.EFF_END_DT,
       T44.EFF_START_DT,
       T44.PO_NUM,
       T44.AMENDMENT,
       T44.BILL_TO_CON_ID,
       T44.CON_PER_ID,
       T44.BL_CURCY_CD,
       T44.DISCNT_PERCENT,
       T44.AGREE_EXCH_DT,
       T44.AGREE_NUM,
       T31.ROW_ID as contact_id,
       T31.LAST_NAME as contact_last_name,
       T31.FST_NAME as contact_first_name,
       T31.EMAIL_ADDR as contact_email_addr,
       T31.PR_DEPT_OU_ID as contact_pr_dep_ou_id,
       T31.WORK_PH_NUM as contact_work_ph_num,
       T31.JOB_TITLE as contact_job_title,
       T31.CELL_PH_NUM as contact_cell_phone,
       T31.CUST_STAT_CD	as contact_cust_stat_cd,
       T44.X_SOLD_BY,
       T27.OU_NUM as GK_SELSKAP,
       T21.ROW_ID As BYGGID,
       T21.ADDR as BYGG,
       T21.CITY AS BYGG_POSTSTED,
       T21.ZIPCODE as BYGG_POSTNR,
       T29.NAME as HovedFP,
       T24.PR_EMP_ID,
       T17.LOGIN as KAM5,
       T35.ROW_ID as billing_id,
       T35.FST_NAME as billingfirstname,
       T35.LAST_NAME as billinglastname,
       T35.EMAIL_ADDR as billing_email_addr,
       T35.PR_DEPT_OU_ID as billing_pr_dep_ou_id,
       T35.WORK_PH_NUM as billing_work_ph_num,
       T35.JOB_TITLE as billing_job_title,
       T35.CUST_STAT_CD	as billing_cust_stat_cd,
       T35.CELL_PH_NUM as billing_cell_phone,
       T15.PR_DEPT_OU_ID,
       T44.ALL_PROD_FLG as PrePaid,
       T14.PR_DEPT_OU_ID,
       T44.X_AREA_COVERED,
       T36.DEPT_NUM as DEPNO,
       T44.ALL_CON_FLG as PriceType,
       T36.NAME as DEPNAME,
       T44.DESC_TEXT as Notat,
       T44.AWARD_STAT_CD as AvtaleType,
       T44.CUST_RFP_NUM	 as PrixIndex,
       T44.PO_AMT as PrixProc,
       T44.TURN_AMT as AntFakturaer,
       T4.FRGHT_TERMS_CD as levbet,
       T44.SIGNATURE_DT,
       T44.VAL_ADD_PROG,
       T44.SIGNATURE_NAME as FPReferanse,
       T44.AGREE_CD
  FROM SIEBEL.S_DOC_AGREE_BU   T1,
       SIEBEL.S_POSTN          T2,
       SIEBEL.S_BU             T3,
       SIEBEL.S_AGREE_TERMS    T4,
       SIEBEL.S_ORG_EXT        T5,
       SIEBEL.S_CONTACT        T6,
       SIEBEL.S_PARTY          T7,
       SIEBEL.S_ORG_EXT        T8,
       SIEBEL.S_ADDR_PER       T9,
       SIEBEL.S_PRI_LST        T10,
       SIEBEL.S_SRV_REGN       T11,
       SIEBEL.S_ADDR_PER_CUTX  T12,
       SIEBEL.S_DOC_QUOTE      T13,
       SIEBEL.S_CONTACT        T14,
       SIEBEL.S_CONTACT        T15,
       SIEBEL.S_ADDR_PER       T16,
       SIEBEL.S_USER           T17,
       SIEBEL.S_ORG_EXT        T18,
       SIEBEL.S_DOC_AGREE      T19,
       SIEBEL.S_USER           T20,
       SIEBEL.S_ADDR_PER       T21,
       SIEBEL.S_ORG_EXT        T22,
       SIEBEL.S_ORG_EXT        T23,
       SIEBEL.S_POSTN          T24,
       SIEBEL.S_POSTN          T25,
       SIEBEL.S_POSTN          T26,
       SIEBEL.S_ORG_EXT        T27,
       SIEBEL.S_ADDR_PER       T28,
       SIEBEL.S_ORG_EXT        T29,
       SIEBEL.S_PARTY          T30,
       SIEBEL.S_CONTACT        T31,
       SIEBEL.S_USER           T32,
       SIEBEL.S_EMP_PER        T33,
       SIEBEL.S_CONTACT        T34,
       SIEBEL.S_CONTACT        T35,
       SIEBEL.S_ORG_EXT        T36,
       SIEBEL.S_USER           T37,
       SIEBEL.S_SRV_REGN       T38,
       SIEBEL.S_PARTY          T39,
       SIEBEL.CX_CUST_AGREE    T40,
       SIEBEL.S_ADDR_PER       T41,
       SIEBEL.S_AGREE_POSTN    T42,
       SIEBEL.S_OPTY           T43,
       SIEBEL.S_DOC_AGREE      T44
 WHERE     T44.SUBMIT_TO_POSTN_ID = T26.PAR_ROW_ID(+)
       AND T26.PR_EMP_ID = T20.PAR_ROW_ID(+)
       AND T44.SALES_REP_POSTN_ID = T24.PAR_ROW_ID
       AND T24.PR_EMP_ID = T17.PAR_ROW_ID
       AND T44.OPTY_ID = T43.ROW_ID(+)
       AND T22.MASTER_OU_ID = T29.PAR_ROW_ID(+)
       AND T44.CON_PER_ID = T31.PAR_ROW_ID(+)
       AND T44.PAR_AGREE_ID = T19.ROW_ID(+)
       AND T44.SHIP_TO_CON_ID = T14.PAR_ROW_ID(+)
       AND T22.PR_ADDR_ID = T16.ROW_ID(+)
       AND T44.X_SOLD_BY = T37.PAR_ROW_ID(+)
       AND T44.X_CUST_AGREE_ID = T40.ROW_ID(+)
       AND T44.X_SRV_REGN_ID = T11.ROW_ID(+)
       AND T2.OU_ID = T8.PAR_ROW_ID(+)
       AND T24.PR_EMP_ID = T6.PAR_ROW_ID
       AND T34.PR_HELD_POSTN_ID = T2.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T12.ROW_ID(+)
       AND T44.ORG_INT_ID = T36.PAR_ROW_ID(+)
       AND T44.LEGAL_CON_ID = T15.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T21.ROW_ID(+)
       AND T44.AGREE_ADDR_ID = T41.ROW_ID(+)
       AND T24.PR_EMP_ID = T33.PAR_ROW_ID(+)
       AND T33.SRV_REGN_ID = T38.ROW_ID(+)
       AND T44.PRI_LST_ID = T10.ROW_ID(+)
       AND T44.SVC_PROVIDER_ID = T23.PAR_ROW_ID(+)
       AND T44.BILL_TO_CON_ID = T35.PAR_ROW_ID(+)
       AND T44.QUOTE_ID = T13.ROW_ID(+)
       AND T44.BU_ID = T27.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T28.ROW_ID(+)
       AND T13.BU_ID = T3.PAR_ROW_ID(+)
       AND T44.CREATED_BY = T34.PAR_ROW_ID(+)
       AND T44.TARGET_OU_ID = T22.PAR_ROW_ID(+)
       AND T44.ROW_ID = T4.PAR_ROW_ID(+)
       AND T44.SALES_REP_POSTN_ID = T42.POSTN_ID
       AND T44.ROW_ID = T42.AGREE_ID
       AND T42.POSTN_ID = T39.ROW_ID
       AND T42.POSTN_ID = T25.PAR_ROW_ID(+)
       AND T25.PR_EMP_ID = T32.PAR_ROW_ID(+)
       AND T44.AGREE_ADDR_ID = T9.ROW_ID(+)
       AND T44.TARGET_OU_ID = T30.ROW_ID(+)
       AND T44.TARGET_OU_ID = T5.PAR_ROW_ID(+)
       AND T1.BU_ID = '1-1SUL'
       AND T44.ROW_ID = T1.AGREEMENT_ID
       AND T1.BU_ID = T7.ROW_ID
       AND T44.STAT_CD = 'Active'
       " + deptClause + @"
       " + speciellAvtale + @"
AND T1.BU_ID = T18.PAR_ROW_ID(+)
       AND ((T44.TEST_AGREE_FLG = 'N') AND (T44.CONTRACT_FLG = 'N'))
       order by T36.DEPT_NUM,T44.NAME
";
            //AND T44.ROW_ID = '1-FGGQEC'
            //AND T44.ROW_ID in ('1-2G8PJD', '1-5G8Q6H', '1-6Y9OVW', '1-DDRS1N', '1-GREA8X')

            using (var cmd = new OracleCommand(sql, connection))
            {

                int i = 0;
                // For Each dep In depList
                // cmd.Parameters.Add(New OracleParameter(depParams(i), dep))
                // i += 1
                // Next

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var row = new Domain.Models.AvtaleRow()
                        {
                            CREATED = reader["CREATED"] is DBNull ? default : Conversions.ToDate(reader["CREATED"]),
                            AVTALEID = reader["AVTALEID"].ToString(),
                            KAM1 = reader["KAM1"].ToString(),
                            KAM2 = reader["KAM2"].ToString(),
                            KAM3 = reader["KAM3"].ToString(),
                            KAM4 = reader["KAM4"].ToString(),
                            KAM5 = reader["KAM5"].ToString(),
                            Selskapid = reader["Selskapid"].ToString(),
                            AvtaleNavn = reader["AvtaleNavn"].ToString(),
                            FP = reader["FP"].ToString(),
                            FP_ROW_ID = reader["FP_ROW_ID"].ToString(),
                            INTEGRATION_ID = reader["INTEGRATION_ID"].ToString(),
                            ORGNO = reader["ORGNO"].ToString(),
                            RESKONTRO = reader["RESKONTRO"].ToString(),
                            contact_id = reader["contact_id"].ToString(),
                            contact_first_name = reader["contact_first_name"].ToString(),
                            contact_last_name = reader["contact_last_name"].ToString(),
                            contact_email_addr = reader["contact_email_addr"].ToString(),
                            billing_id = reader["billing_id"].ToString(),
                            billingfirstname = reader["billingfirstname"].ToString(),
                            billinglastname = reader["billinglastname"].ToString(),
                            billing_email_addr = reader["billing_email_addr"].ToString(),
                            GK_SELSKAP = reader["GK_SELSKAP"].ToString(),
                            DEPNO = reader["DEPNO"].ToString(),
                            DEPNAME = reader["DEPNAME"].ToString(),
                            BYGGID = reader["BYGGID"].ToString(),
                            BYGG_ADRESSE = reader["BYGG"].ToString(),
                            BYGG_POSTSTED = reader["BYGG_POSTSTED"].ToString(),
                            BYGG_POSTNR = reader["BYGG_POSTNR"].ToString(),
                            billing_work_ph_num = reader["billing_work_ph_num"].ToString(),
                            contact_work_ph_num = reader["contact_work_ph_num"].ToString(),
                            billing_cell_phone = reader["billing_cell_phone"].ToString(),
                            contact_cell_phone = reader["contact_cell_phone"].ToString(),
                            PriceType = reader["PriceType"] is DBNull ? "N" : reader["PriceType"].ToString(),
                            PrePaid = reader["PrePaid"] is DBNull ? "N" : reader["PrePaid"].ToString(),
                            PO_NUM = reader["PO_NUM"].ToString(),
                            Notat = reader["NOTAT"].ToString(),
                            AvtaleType = reader["Avtaletype"].ToString(),
                            PrixIndex = reader["PrixIndex"].ToString(),
                            PrixProc = reader["PrixProc"].ToString(),
                            AntFakturaer = reader["AntFakturaer"].ToString(),
                            levbet = reader["levbet"].ToString(),
                            KONTRAKT_DT = reader["signature_dt"].ToString(),
                            PDANOTAT = reader["VAL_ADD_PROG"].ToString(),
                            FPReferanse = reader["FPReferanse"].ToString(),
                            SERVICE_FLG = reader["SERVICE_FLG"].ToString(),
                            VALID_FLG = reader["VALID_FLG"].ToString(),
                            AMENDMENT = reader["AMENDMENT"].ToString(),
                            AGREE_NUM = reader["AGREE_NUM"].ToString(),
                            EFF_DATE = reader["EFF_DATE"] is DBNull ? default : Conversions.ToDate(reader["EFF_DATE"]),
                            EFF_START_DT = reader["EFF_START_DT"] is DBNull ? default : Conversions.ToDate(reader["EFF_START_DT"]),
                            EFF_END_DT = reader["EFF_END_DT"] is DBNull ? default : Conversions.ToDate(reader["EFF_END_DT"]),
                            contact_job_title = reader["contact_job_title"].ToString(),
                            contact_cust_stat_cd = reader["contact_cust_stat_cd"].ToString(),
                            billing_job_title = reader["billing_job_title"].ToString(),
                            billing_cust_stat_cd = reader["billing_cust_stat_cd"].ToString(),
                            AGREE_CD = reader["AGREE_CD"].ToString()
                        };

                        result.Add(row);
                    }
                }
            }

            return result;
        }
        public static List<Domain.Models.AvtaleRow> GetAvtalerNOfromOracleByAvtaleId(OracleConnection connection, string avtaleid)
        {

            var result = new List<Domain.Models.AvtaleRow>();

            var depParams = new List<string>();
            int index = 0;


            // Dim deps = BuildOracleInList(depList)


            string sql = @"SELECT T44.CREATED,
       T44.ROW_ID as AVTALEID,
       T37.LOGIN as KAM4,
       T32.LOGIN as KAM3,
       T17.LOGIN as KAM2,
       T20.LOGIN as KAM1,
       T44.BU_ID as Selskapid,
       T44.NAME as AvtaleNavn,
       T5.NAME as FP,
       T5.ROW_ID as FP_ROW_ID,
       T5.INTEGRATION_ID,
       T5.OU_NUM as ORGNO,
       T5.OU_NUM_1 as RESKONTRO, 
       T44.SERVICE_FLG,
       T44.VALID_FLG,
       T44.EFF_DATE,
       T44.EFF_END_DT,
       T44.EFF_START_DT,
       T44.PO_NUM,
       T44.AMENDMENT,
       T44.BILL_TO_CON_ID,
       T44.CON_PER_ID,
       T44.BL_CURCY_CD,
       T44.DISCNT_PERCENT,
       T44.AGREE_EXCH_DT,
       T44.AGREE_NUM,
       T31.ROW_ID as contact_id,
       T31.LAST_NAME as contact_last_name,
       T31.FST_NAME as contact_first_name,
       T31.EMAIL_ADDR as contact_email_addr,
       T31.PR_DEPT_OU_ID as contact_pr_dep_ou_id,
       T31.WORK_PH_NUM as contact_work_ph_num,
       T31.JOB_TITLE as contact_job_title,
       T31.CUST_STAT_CD	as contact_cust_stat_cd,
       T31.CELL_PH_NUM as contact_cell_phone,
       T44.X_SOLD_BY,
       T27.OU_NUM as GK_SELSKAP,
       T21.ROW_ID As BYGGID,
       T21.ADDR as BYGG,
       T21.CITY AS BYGG_POSTSTED,
       T21.ZIPCODE as BYGG_POSTNR,
       T29.NAME as HovedFP,
       T24.PR_EMP_ID,
       T17.LOGIN as KAM5,
       T35.ROW_ID as billing_id,
       T35.FST_NAME as billingfirstname,
       T35.LAST_NAME as billinglastname,
       T35.EMAIL_ADDR as billing_email_addr,
       T35.PR_DEPT_OU_ID as billing_pr_dep_ou_id,
       T35.WORK_PH_NUM as billing_work_ph_num,
       T35.JOB_TITLE as billing_job_title,
       T35.CUST_STAT_CD	as billing_cust_stat_cd,
       T35.CELL_PH_NUM as billing_cell_phone,
       T15.PR_DEPT_OU_ID,
       T44.ALL_PROD_FLG as PrePaid,
       T14.PR_DEPT_OU_ID,
       T44.X_AREA_COVERED,
       T36.DEPT_NUM as DEPNO,
       T36.NAME as DEPNAME,
       T44.DESC_TEXT as Notat,
       T44.AWARD_STAT_CD as AvtaleType,
       T44.CUST_RFP_NUM	 as PrixIndex,
       T44.PO_AMT as PrixProc,
       T44.TURN_AMT as AntFakturaer,
       T4.FRGHT_TERMS_CD as levbet,
       T44.SIGNATURE_DT,
       T44.VAL_ADD_PROG,
       T44.SIGNATURE_NAME as FPReferanse,
       T44.ALL_CON_FLG as PriceType,
        T44.AGREE_CD
  FROM SIEBEL.S_DOC_AGREE_BU   T1,
       SIEBEL.S_POSTN          T2,
       SIEBEL.S_BU             T3,
       SIEBEL.S_AGREE_TERMS    T4,
       SIEBEL.S_ORG_EXT        T5,
       SIEBEL.S_CONTACT        T6,
       SIEBEL.S_PARTY          T7,
       SIEBEL.S_ORG_EXT        T8,
       SIEBEL.S_ADDR_PER       T9,
       SIEBEL.S_PRI_LST        T10,
       SIEBEL.S_SRV_REGN       T11,
       SIEBEL.S_ADDR_PER_CUTX  T12,
       SIEBEL.S_DOC_QUOTE      T13,
       SIEBEL.S_CONTACT        T14,
       SIEBEL.S_CONTACT        T15,
       SIEBEL.S_ADDR_PER       T16,
       SIEBEL.S_USER           T17,
       SIEBEL.S_ORG_EXT        T18,
       SIEBEL.S_DOC_AGREE      T19,
       SIEBEL.S_USER           T20,
       SIEBEL.S_ADDR_PER       T21,
       SIEBEL.S_ORG_EXT        T22,
       SIEBEL.S_ORG_EXT        T23,
       SIEBEL.S_POSTN          T24,
       SIEBEL.S_POSTN          T25,
       SIEBEL.S_POSTN          T26,
       SIEBEL.S_ORG_EXT        T27,
       SIEBEL.S_ADDR_PER       T28,
       SIEBEL.S_ORG_EXT        T29,
       SIEBEL.S_PARTY          T30,
       SIEBEL.S_CONTACT        T31,
       SIEBEL.S_USER           T32,
       SIEBEL.S_EMP_PER        T33,
       SIEBEL.S_CONTACT        T34,
       SIEBEL.S_CONTACT        T35,
       SIEBEL.S_ORG_EXT        T36,
       SIEBEL.S_USER           T37,
       SIEBEL.S_SRV_REGN       T38,
       SIEBEL.S_PARTY          T39,
       SIEBEL.CX_CUST_AGREE    T40,
       SIEBEL.S_ADDR_PER       T41,
       SIEBEL.S_AGREE_POSTN    T42,
       SIEBEL.S_OPTY           T43,
       SIEBEL.S_DOC_AGREE      T44
 WHERE     T44.SUBMIT_TO_POSTN_ID = T26.PAR_ROW_ID(+)
       AND T26.PR_EMP_ID = T20.PAR_ROW_ID(+)
       AND T44.SALES_REP_POSTN_ID = T24.PAR_ROW_ID
       AND T24.PR_EMP_ID = T17.PAR_ROW_ID
       AND T44.OPTY_ID = T43.ROW_ID(+)
       AND T22.MASTER_OU_ID = T29.PAR_ROW_ID(+)
       AND T44.CON_PER_ID = T31.PAR_ROW_ID(+)
       AND T44.PAR_AGREE_ID = T19.ROW_ID(+)
       AND T44.SHIP_TO_CON_ID = T14.PAR_ROW_ID(+)
       AND T22.PR_ADDR_ID = T16.ROW_ID(+)
       AND T44.X_SOLD_BY = T37.PAR_ROW_ID(+)
       AND T44.X_CUST_AGREE_ID = T40.ROW_ID(+)
       AND T44.X_SRV_REGN_ID = T11.ROW_ID(+)
       AND T2.OU_ID = T8.PAR_ROW_ID(+)
       AND T24.PR_EMP_ID = T6.PAR_ROW_ID
       AND T34.PR_HELD_POSTN_ID = T2.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T12.ROW_ID(+)
       AND T44.ORG_INT_ID = T36.PAR_ROW_ID(+)
       AND T44.LEGAL_CON_ID = T15.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T21.ROW_ID(+)
       AND T44.AGREE_ADDR_ID = T41.ROW_ID(+)
       AND T24.PR_EMP_ID = T33.PAR_ROW_ID(+)
       AND T33.SRV_REGN_ID = T38.ROW_ID(+)
       AND T44.PRI_LST_ID = T10.ROW_ID(+)
       AND T44.SVC_PROVIDER_ID = T23.PAR_ROW_ID(+)
       AND T44.BILL_TO_CON_ID = T35.PAR_ROW_ID(+)
       AND T44.QUOTE_ID = T13.ROW_ID(+)
       AND T44.BU_ID = T27.PAR_ROW_ID(+)
       AND T44.SHIP_TO_ADDR_ID = T28.ROW_ID(+)
       AND T13.BU_ID = T3.PAR_ROW_ID(+)
       AND T44.CREATED_BY = T34.PAR_ROW_ID(+)
       AND T44.TARGET_OU_ID = T22.PAR_ROW_ID(+)
       AND T44.ROW_ID = T4.PAR_ROW_ID(+)
       AND T44.SALES_REP_POSTN_ID = T42.POSTN_ID
       AND T44.ROW_ID = T42.AGREE_ID
       AND T42.POSTN_ID = T39.ROW_ID
       AND T42.POSTN_ID = T25.PAR_ROW_ID(+)
       AND T25.PR_EMP_ID = T32.PAR_ROW_ID(+)
       AND T44.AGREE_ADDR_ID = T9.ROW_ID(+)
       AND T44.TARGET_OU_ID = T30.ROW_ID(+)
       AND T44.TARGET_OU_ID = T5.PAR_ROW_ID(+)
       AND T1.BU_ID = '1-1SUL'
       AND T44.ROW_ID = T1.AGREEMENT_ID
       AND T1.BU_ID = T7.ROW_ID
       AND T44.STAT_CD = 'Active'
       AND T44.ROW_ID in ('" + avtaleid + @"')
       AND T1.BU_ID = T18.PAR_ROW_ID(+)
       AND ((T44.TEST_AGREE_FLG = 'N') AND (T44.CONTRACT_FLG = 'N'))
       order by T36.DEPT_NUM,T44.NAME
";

            using (var cmd = new OracleCommand(sql, connection))
            {

                int i = 0;
                // For Each dep In depList
                // cmd.Parameters.Add(New OracleParameter(depParams(i), dep))
                // i += 1
                // Next

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var row = new Domain.Models.AvtaleRow()
                        {
                            CREATED = reader["CREATED"] is DBNull ? default : Conversions.ToDate(reader["CREATED"]),
                            AVTALEID = reader["AVTALEID"].ToString(),
                            KAM1 = reader["KAM1"].ToString(),
                            KAM2 = reader["KAM2"].ToString(),
                            KAM3 = reader["KAM3"].ToString(),
                            KAM4 = reader["KAM4"].ToString(),
                            KAM5 = reader["KAM5"].ToString(),
                            Selskapid = reader["Selskapid"].ToString(),
                            AvtaleNavn = reader["AvtaleNavn"].ToString(),
                            FP = reader["FP"].ToString(),
                            FP_ROW_ID = reader["FP_ROW_ID"].ToString(),
                            INTEGRATION_ID = reader["INTEGRATION_ID"].ToString(),
                            ORGNO = reader["ORGNO"].ToString(),
                            RESKONTRO = reader["RESKONTRO"].ToString(),
                            contact_id = reader["contact_id"].ToString(),
                            contact_first_name = reader["contact_first_name"].ToString(),
                            contact_last_name = reader["contact_last_name"].ToString(),
                            contact_email_addr = reader["contact_email_addr"].ToString(),
                            billing_id = reader["billing_id"].ToString(),
                            billingfirstname = reader["billingfirstname"].ToString(),
                            billinglastname = reader["billinglastname"].ToString(),
                            billing_email_addr = reader["billing_email_addr"].ToString(),
                            billing_cell_phone = reader["billing_cell_phone"].ToString(),
                            billing_work_ph_num = reader["billing_work_ph_num"].ToString(),
                            contact_work_ph_num = reader["contact_work_ph_num"].ToString(),
                            contact_cell_phone = reader["contact_cell_phone"].ToString(),
                            GK_SELSKAP = reader["GK_SELSKAP"].ToString(),
                            DEPNO = reader["DEPNO"].ToString(),
                            DEPNAME = reader["DEPNAME"].ToString(),
                            BYGGID = reader["BYGGID"].ToString(),
                            PO_NUM = reader["PO_NUM"].ToString(),
                            Notat = reader["NOTAT"].ToString(),
                            AvtaleType = reader["Avtaletype"].ToString(),
                            PrixIndex = reader["PrixIndex"].ToString(),
                            PrixProc = reader["PrixProc"].ToString(),
                            AntFakturaer = reader["AntFakturaer"].ToString(),
                            levbet = reader["levbet"].ToString(),
                            KONTRAKT_DT = reader["signature_dt"].ToString(),
                            PDANOTAT = reader["VAL_ADD_PROG"].ToString(),
                            FPReferanse = reader["FPReferanse"].ToString(),
                            EFF_DATE = Conversions.ToDate(reader["EFF_DATE"].ToString()),
                            PrePaid = reader["PrePaid"] is DBNull ? "N" : reader["PrePaid"].ToString(),
                            PriceType = reader["PriceType"] is DBNull ? "N" : reader["PriceType"].ToString(),
                            AGREE_CD = reader["AGREE_CD"].ToString()
                        };

                        result.Add(row);
                    }
                }
            }

            return result;
        }
        private static List<MigrateAccount.SfAccount> LoadAllSfAccounts(SqlConnection conn)
        {

            var list = new List<MigrateAccount.SfAccount>();

            string sql = @"Select a.Id,a.Name,a.CustomerID__c,a.CompanyRegistrationNumber__c,a.errormsg,a.createdt,
                                a.updatedt,a.dp_row_id,a.fk_row_id,a.ExternalID__c,a.costcenterno,a.dpid, s.IsPersonAccount
                            FROM tbl_sf_accounts a
                            LEFT JOIN tbl_temp_salesforceaccount s on a.CustomerID__c=s.CustomerID__c
                            where a.id like '00%'";

            using (var cmd = new SqlCommand(sql, conn))
            {

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(new MigrateAccount.SfAccount()
                        {
                            Id = r["Id"].ToString(),
                            Name = r["Name"].ToString(),
                            CustomerID__c = r["CustomerID__c"].ToString(),
                            CompanyRegistrationNumber__c = r["CompanyRegistrationNumber__c"].ToString(),
                            errormsg = r["errormsg"].ToString(),
                            CreatedDt = r["createdt"] is DBNull ? default : Conversions.ToDate(r["createdt"]),
                            UpdatedDt = r["updatedt"] is DBNull ? default : Conversions.ToDate(r["updatedt"]),
                            DpRowId = r["dp_row_id"].ToString(),
                            FkRowId = r["fk_row_id"].ToString(),
                            ExternalID__c = r["ExternalID__c"].ToString(),
                            costcenterno = r["costcenterno"].ToString(),
                            dpid = r["dpid"].ToString(),
                            IsPersonAccount = r["IsPersonAccount"] is DBNull ? null : r["IsPersonAccount"].ToString()
                        });
                }
            }

            return list;
        }
        private static List<Domain.Models.ContactRow> LoadAllFkContacts(SqlConnection conn)
        {

            var list = new List<Domain.Models.ContactRow>();

            using (var cmd = new SqlCommand("SELECT fk_rowid, firstname, lastname, email FROM tbl_fk_contact", conn))
            {
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(new Domain.Models.ContactRow()
                        {
                            FkRowId = r["fk_rowid"].ToString(),
                            FirstName = r["firstname"].ToString(),
                            LastName = r["lastname"].ToString(),
                            Email = r["email"].ToString()
                        });
                }
            }

            return list;
        }




        public static List<Domain.Models.SfContactRow> LoadAllSfContacts(SqlConnection conn)
        {
            var list = new List<Domain.Models.SfContactRow>();

            using (var cmd = new SqlCommand(@"
        SELECT
            row_id,
            sf_contactid,
            firstname,
            lastname,
            sf_accountid,
            description,
            errormsg,
            fk_rowid,
            ownerid,
            costcenterno,
            billing,
            contact,
            email
        FROM tbl_sf_contact
    ", conn))
            {

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(new Domain.Models.SfContactRow()
                        {
                            RowId = r["row_id"].ToString(),
                            SfContactId = r["sf_contactid"].ToString(),
                            FirstName = r["firstname"].ToString(),
                            LastName = r["lastname"].ToString(),
                            SfAccountId = r["sf_accountid"].ToString(),
                            Description = r["description"].ToString(),
                            ErrorMsg = r["errormsg"].ToString(),
                            FkRowId = r["fk_rowid"].ToString(),
                            OwnerId = r["ownerid"].ToString(),
                            Billing = r["billing"] is DBNull ? default(int?) : Convert.ToInt32(r["billing"]),
                            Contact = r["contact"] is DBNull ? default(int?) : Convert.ToInt32(r["contact"]),
                            CostCenterNo = r["costcenterno"].ToString(),
                            Email = r["email"].ToString()
                        });
                }
            }

            return list;
        }

        private static Dictionary<string, Domain.Models.SfContactRow> IndexSfContactsByFkRowId(List<Domain.Models.SfContactRow> rows)
        {

            return rows.Where(x => !string.IsNullOrEmpty(x.FkRowId)).GroupBy(x => x.FkRowId).ToDictionary(g => g.Key, g => g.First());
        }
        private static string Norm(string value)
        {
            if (value is null)
                return "";
            return value.Trim();
        }
        private static MigrateAccount.SfAccount MapSfAccount(SqlDataReader r)
        {
            return new MigrateAccount.SfAccount()
            {
                Id = r["Id"].ToString(),
                Name = r["Name"].ToString(),
                CustomerID__c = r["CustomerID__c"].ToString(),
                CompanyRegistrationNumber__c = r["CompanyRegistrationNumber__c"].ToString(),
                errormsg = r["errormsg"].ToString(),
                CreatedDt = r["createdt"] is DBNull ? default : Conversions.ToDate(r["createdt"]),
                UpdatedDt = r["updatedt"] is DBNull ? default : Conversions.ToDate(r["updatedt"]),
                DpRowId = r["dp_row_id"].ToString(),
                FkRowId = r["fk_row_id"].ToString(),
                ExternalID__c = r["ExternalID__c"].ToString(),
                costcenterno = r["costcenterno"].ToString(),
                dpid = r["dpid"].ToString()
            };
        }
        private static MigrateAccount.SfAccount LoadSfAccount(SqlConnection conn, string reskontro, string orgno)
        {

            // --- 1. Prøv eksakt match: RESKONTRO + ORGNO ---
            using (var cmd = new SqlCommand(@"
        SELECT TOP (1)
            Id,
            Name,
            CustomerID__c,
            CompanyRegistrationNumber__c,
            errormsg,
            createdt,
            updatedt,
            dp_row_id,
            fk_row_id,
            ExternalID__c,
            costcenterno,
            dpid
            
        FROM tbl_sf_accounts
        WHERE TRIM(CustomerID__c) = TRIM(@reskontro)
          AND TRIM(CompanyRegistrationNumber__c) = TRIM(@orgno)
    ", conn))
            {

                cmd.Parameters.AddWithValue("@reskontro", string.IsNullOrEmpty(reskontro) ? global::System.DBNull.Value : reskontro);
                cmd.Parameters.AddWithValue("@orgno", string.IsNullOrEmpty(orgno) ? global::System.DBNull.Value : orgno);

                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        return MapSfAccount(r);
                    }
                }
            }

            // --- 2. Fallback: kun RESKONTRO ---
            using (var cmd = new SqlCommand(@"
        SELECT TOP (1)
            Id,
            Name,
            CustomerID__c,
            CompanyRegistrationNumber__c,
            errormsg,
            createdt,
            updatedt,
            dp_row_id,
            fk_row_id,
            ExternalID__c,
            costcenterno,
            dpid
        FROM tbl_sf_accounts
        WHERE TRIM(CustomerID__c) = TRIM(@reskontro)
    ", conn))
            {

                cmd.Parameters.AddWithValue("@reskontro", string.IsNullOrEmpty(reskontro) ? global::System.DBNull.Value : reskontro);

                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        return MapSfAccount(r);
                    }
                }
            }

            return null;
        }
        public static string ExtractDigits(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            return Regex.Replace(input, @"[^\d]", "");
        }
        private static string SfDateOrNothing(object value)
        {
            if (value is null || ReferenceEquals(value, DBNull.Value))
                return null;

            string s = value.ToString().Trim();
            if (string.IsNullOrWhiteSpace(s))
                return null;

            DateTime dt;
            if (DateTime.TryParse(s, out dt))
            {
                return dt.ToString("yyyy-MM-dd");
            }

            return null;
        }
        public static void ProcessAvtaler(SqlConnection conn, OracleConnection oracleConn, string dep, OAuthConfig CustKeys, string ocpkey, string apiurl, int totalComponents, string speciellAvtale = "")
        {

            var startTime = DateTime.Now;
            var tokenStart = DateTime.UtcNow;
            string sfToken = MigrateAccount.GetSalesforceTokenProd();

            int componentIndex = 0;

            // 🔹 Slå opp én gang
            var sfContacts = LoadAllSfContacts(conn);
            var sfContactsByFk = sfContacts.Where(c => !string.IsNullOrEmpty(c.FkRowId)).GroupBy(c => c.FkRowId).ToDictionary(g => g.Key, g => g.First());

            var accounts = LoadAllSfAccounts(conn);

            // 🔹 Hent avtaler fra Oracle
            var avtaler = GetAvtalerNOfromOracle(oracleConn, dep, speciellAvtale: speciellAvtale).OrderBy(a => a.AvtaleNavn).ToList();

            // For Each rad In avtaler.Where(Function(x) x.AvtaleNavn = "Nesveien 29, Moss Jesu Kristi Kirke")
            int nr = 0;
            int tot = avtaler.Count;

            foreach (AvtaleRow rad in avtaler)
            {
                nr += 1;


                //if (nr > 50)
                //    continue;

                if (rad.AvtaleNavn == "BIOS, Serviceavtale" || rad.AvtaleNavn == "Havnelageret, serviceavtale")
                {
                    Debug.Print("Debug");
                }
                componentIndex += 1;
                LogHelper.WriteLine($"Avtale: {nr}/{tot} {rad.PO_NUM} - {rad.AvtaleNavn}");

                // Progress / timing (enkelt, uten Write-Progress)
                var elapsed = DateTime.Now - startTime;
                // LogHelper.WriteLine(
                // $"Component {componentIndex}/{totalComponents} | Elapsed {elapsed:hh\:mm\:ss}"
                // )

                //// 🔄 Refresh Salesforce-token ca hver time
                //if (DateTime.UtcNow - tokenStart >= TimeSpan.FromSeconds(3590d))
                //{
                //    sfToken = MigrateAccount.GetSalesforceTokenProd();
                //    tokenStart = DateTime.UtcNow;
                //}
                // 🔄 Refresh Salesforce-token vart 50:e avtal
                if (nr % 50 == 0)
                {
                    sfToken = MigrateAccount.GetSalesforceTokenProd();
                    tokenStart = DateTime.UtcNow;
                }


                // 🔹 Finn konto (først presis, så fallback)
                MigrateAccount.SfAccount account = accounts.FirstOrDefault(a => a.CustomerID__c == rad.RESKONTRO && a.CompanyRegistrationNumber__c == rad.ORGNO); 
                if(account == null)
                    account = accounts.FirstOrDefault(a => a.CustomerID__c == rad.RESKONTRO);

                if (account is null)
                {
                    string PoNum = "";
                    if (rad.PO_NUM is null)
                    {
                        PoNum = "";
                    }
                    else
                    {
                        PoNum = rad.PO_NUM.Replace("2-", "");
                    }
                    LogHelper.WriteLine("  -- ⚠ Ingen konto funnet for avtale");
                    var @record = new Avtale.SfAvtaleRecord()
                    {
                        AvtaleId = rad.AVTALEID,
                        Name = rad.AvtaleNavn,
                        AccountId = null,
                        ContactId = null,
                        CostCenterId__c = rad.DEPNO,
                        OwnerId = MigrateAccount.Get_SFUser(rad.KAM2, conn).Sf_UserId,
                        OrderNumber__c = PoNum,
                        ContractID = null,
                        ErrMsg = "  -- No account found for agreement",
                        ByggId = rad.BYGGID
                    };
                    Avtale.SaveSfAvtaleRecord(conn, @record).GetAwaiter().GetResult();
                    continue;
                }

                // 🔹 Finn eksisterende kontakter (lokal DB)
                Domain.Models.SfContactRow existingContact = null;
                if (!string.IsNullOrEmpty(rad.contact_id))
                {
                    sfContactsByFk.TryGetValue(rad.contact_id, out existingContact);
                }

                Domain.Models.SfContactRow existingBilling = null;
                if (!string.IsNullOrEmpty(rad.billing_id))
                {
                    sfContactsByFk.TryGetValue(rad.billing_id, out existingBilling);
                }

                // 🔹 Bygg payloads fra Oracle-data
                var contactPayload = MapOracleToContact(rad, isBilling: false);
                var billingPayload = MapOracleToContact(rad, isBilling: true);
                string Kam = "";
                if (rad.KAM1 is null | string.IsNullOrEmpty(rad.KAM1) || Strings.InStr(rad.KAM1, "_EXP") > 0)
                {
                    Kam = rad.KAM2;
                }
                else
                {
                    Kam = rad.KAM1;
                }
                var upn = GetUsers.GetDpUser(ExtractDigits(Kam), conn);
                string username = null;

                if (upn is not null && !string.IsNullOrWhiteSpace(upn.UserPrincipalName))
                {
                    int atIndex = upn.UserPrincipalName.IndexOf('@');
                    if (atIndex > 0)
                    {
                        username = upn.UserPrincipalName.Substring(0, atIndex);
                    }
                    else
                    {
                        username = upn.UserPrincipalName;
                    }
                }
                else
                {
                    // User not found for KAM - log and use dummy
                    LogHelper.WriteLine($"⚠️ ProcessAvtaler: KAM '{Kam}' not found in system, using dummy user");
                    username = "dummy@gk.no";
                }
                var OwnerId = MigrateAccount.Get_SFUser(username, conn);

                // 🔹 Sett konto-relasjon
                if (contactPayload is not null)
                {
                    contactPayload.AccountId = account.Id;
                    contactPayload.OwnerId = OwnerId.Sf_UserId;
                    contactPayload.Contact = 1;
                }

                if (billingPayload is not null)
                {
                    billingPayload.AccountId = account.Id;
                    billingPayload.OwnerId = OwnerId.Sf_UserId;
                    billingPayload.Billing = 1;
                }

                // 🔹 Samle alt i ÉN ContactPair
                var pair = new Domain.Models.ContactPair()
                {
                    ExistingContact = existingContact,
                    ExistingBilling = existingBilling,
                    ContactPayload = contactPayload,
                    BillingPayload = billingPayload
                };
                if (existingBilling is not null && !string.IsNullOrEmpty(existingBilling.SfContactId))
                {
                    var obj = new SfContactAccount()
                    {
                        RowId = existingBilling.RowId,
                        SfContactId = existingBilling.SfContactId,
                        SfAccountId = account.Id,
                        FkRowId = existingBilling.FkRowId
                    };
                    SaveSfContactAccount(obj, conn);
                }
                else if(existingBilling is not null)
                {
                    //Kan jag uppdatera kontaktens Sf_id här?

                }
                if (existingContact is not null && !string.IsNullOrEmpty(existingContact.SfContactId))
                {
                    var obj2 = new SfContactAccount()
                    {
                        RowId = existingContact.RowId,
                        SfContactId = existingContact.SfContactId,
                        SfAccountId = account.Id,
                        FkRowId = existingContact.FkRowId
                    };
                    SaveSfContactAccount(obj2, conn);
                }

                if (existingBilling is null & existingContact is null)
                {
                    Debug.Print("dummy");
                }

                // 🔹 Prosesser (én inngang)
                string LocationId = "";
                string ServiceContractId = "";
                string Accountid = account.Id;
                string ContactID = "";
                var conresult = ProcessContacts(conn, pair, ocpkey, apiurl, sfToken);
                if (conresult is null)
                {
                    LogHelper.WriteLine("Avtale: " + rad.AvtaleNavn + " mangler contact.");
                    ContactID = "";
                }
                else
                {
                    ContactID = conresult.SfId;
                }

                var LocResult = Locations1.RunByggSyncAsync(conn, oracleConn, sfToken, ocpkey, apiurl, rad);
                if (LocResult.Count == 0)
                {
                    LogHelper.WriteLine("Avtale: " + rad.AvtaleNavn + " mangler bygg.");
                    LocationId = "";
                }

                else
                {
                    LocationId = LocResult[0].SfId;
                }



                var AgreeResut = Avtale.UpdateSFAvtaleAsync(conn, oracleConn, rad, apiurl, ocpkey, "", account, sfToken, ContactID);
                ServiceContractId = AgreeResut.SfId;
                var AvtaleDetails = new SfAvtaleContactDetail();
                if (existingContact is not null)
                {
                    AvtaleDetails.avtale_row_id = rad.AVTALEID;
                    AvtaleDetails.contact_row_id = existingContact.RowId;
                    AvtaleDetails.sf_contactid = existingContact.SfContactId;
                    AvtaleDetails.sf_avtaleid = ServiceContractId;
                    AvtaleDetails.sf_locationid = LocationId;
                    AvtaleDetails.sf_accountid = account.Id;
                    AvtaleDetails.role = "contact";
                    AvtaleDetails.location_row_id = "contact";
                    AvtaleContact.SaveSfAvtaleContactDetail(conn, AvtaleDetails);
                }
                if (existingBilling is not null)
                {
                    AvtaleDetails = new SfAvtaleContactDetail();
                    AvtaleDetails.avtale_row_id = rad.AVTALEID;
                    AvtaleDetails.contact_row_id = existingBilling.RowId;
                    AvtaleDetails.sf_contactid = existingBilling.SfContactId;
                    AvtaleDetails.sf_avtaleid = ServiceContractId;
                    AvtaleDetails.sf_locationid = LocationId;
                    AvtaleDetails.sf_accountid = account.Id;
                    AvtaleDetails.role = "billing";
                    AvtaleDetails.location_row_id = "billing";
                    AvtaleContact.SaveSfAvtaleContactDetail(conn, AvtaleDetails);
                }
                if (Strings.LCase(account.Id) != "n/a")
                {
                    if (!string.IsNullOrEmpty(LocationId) && !string.IsNullOrEmpty(ServiceContractId))
                    {
                        LogHelper.Write("  -- Add ServiceContract->Locations Relations : ");
                        var svar3 = EnsureSfServiceContractLocationRelationCompositeAsync(sfToken, ServiceContractId, LocationId, apiurl, ocpkey).GetAwaiter().GetResult();
                        if (svar3.Action.ToString() == "NOOP")
                        {
                            LogHelper.WriteLine(svar3.Note);
                        }
                        else if (Strings.InStr(svar3.RawResponse.ToString(), "httpStatusCode\":201") > 0)
                        {
                            LogHelper.WriteLine(svar3.Note);
                        }
                        else
                        {
                            LogHelper.WriteLine(svar3.RawResponse);

                        }
                    }
                    if (!string.IsNullOrEmpty(LocationId) && !string.IsNullOrEmpty(Accountid) && (account.IsPersonAccount == null || account.IsPersonAccount?.ToLower() == "false"))
                    {
                        LogHelper.Write("  -- Add Associated->Locations Relations : ");
                        var svar3 = EnsureSfAssociatedLocationCompositeAsync(sfToken, Accountid, LocationId, apiurl, ocpkey).GetAwaiter().GetResult();
                        if (svar3.Action.ToString() == "NOOP")
                        {
                            LogHelper.WriteLine(svar3.Note);
                        }
                        else if (Strings.InStr(svar3.RawResponse.ToString(), "httpStatusCode\":201") > 0)
                        {
                            LogHelper.WriteLine(svar3.Note);
                        }
                        else
                        {
                            LogHelper.WriteLine(svar3.RawResponse);

                        }
                    }
                    List<AvtaleRow> avtaleUpdate = GetAvtalerNOfromOracleByAvtaleId(oracleConn, rad.AVTALEID);

                    var FagMap = new Dictionary<string, string>() { { "Automatikk", "BuildingAutomation" }, { "Energi", "BuildingAutomation" }, { "Ventilasjon", "Ventilation" }, { "Rondering", "Ventilation" }, { "Vann", "Pipes" }, { "Varme", "Pipes" }, { "Elektro", "Electro" }, { "Kjøling", "Cooling" } };

                    var fag = GetAvtaleFagFromOracle(avtaleUpdate[0].AVTALEID, oracleConn);
                    // Dim buseg = ConvertAvtalefagToEnglishString(fag, FagMap)

                    // --- 2️⃣ Merge description fields ---
                    string mergedText = string.Join(Environment.NewLine + Environment.NewLine, new[] { avtaleUpdate[0].Notat, avtaleUpdate[0].PDANOTAT }.Where(x => !string.IsNullOrWhiteSpace(x)));


                    // --- 3️⃣ Business segment ---
                    string buseg = ConvertAvtalefagToEnglishString(fag, FagMap);

                    // --- 4️⃣ First update ---
                    string upd1 = "";

                    //StartDato ska hæntes fra Dataplattformen
                    List <DpProject> dpProjects = GetDpProjects(conn, rad.PO_NUM.Replace("2-", ""), rad.GK_SELSKAP);
                    if (dpProjects != null && dpProjects.Count > 1)
                    {
                        LogHelper.WriteLine($"  -- For mange Dataplattformprosjekter er funnet for Avtale {avtaleUpdate[0].AVTALEID}, {avtaleUpdate[0].AvtaleNavn}. Ingen Update 4 genomført.");
                    }
                    else if (dpProjects == null || dpProjects.Count == 0)
                    {
                        LogHelper.WriteLine($"  -- ⚠️ Ingen DpProject funnet for Avtale {avtaleUpdate[0].AVTALEID}, {avtaleUpdate[0].AvtaleNavn}. Ingen Update 4 genomført.");
                    }
                    else
                    {
                        string startDato = SfDateOrNothing(dpProjects.First().DateFrom);
                        if (string.IsNullOrEmpty(startDato))
                        {
                            LogHelper.WriteLine("  -- Kontraktdato er null {");
                        }
                        else
                        {
                            LogHelper.WriteLine($"  -- Kontraktdato er {startDato}.");
                        }

                        var fields1 = new Dictionary<string, object>() { { "Name", rad.AvtaleNavn }, { "ContactId", ContactID }, { "AccountId", Accountid }, { "BusinessSegment__c", buseg?.ToString() }, { "Term", 360 }, { "StartDate", startDato }, { "ContractType__c", "Service Contract" }, { "OrderNumber__c", avtaleUpdate[0].PO_NUM.Replace("2-", "") }, { "InvoiceFrequency__c", avtaleUpdate[0].AntFakturaer.ToString() }, { "CustomerReference__c", avtaleUpdate[0].FPReferanse }, { "Description", mergedText }, { "LastPriceAdjustmentDate__c", SfDateOrNothing(avtaleUpdate[0].EFF_DATE) } };
                        // 
                        var svar1 = UpdateSfServiceContractCompositeAsync(sfToken, ServiceContractId, apiurl, ocpkey, fields1, allOrNone: true);

                        if (svar1.HttpStatus.ToString() == "400")
                        {
                            LogHelper.WriteLine($"  -- Update1: {svar1.HttpStatus} - {svar1.RawResponse}");
                        }
                        else
                        {
                            LogHelper.WriteLine($"  -- Update1: {svar1.HttpStatus} - Ok");
                        }

                        upd1 = svar1.HttpStatus.ToString() + " - " + svar1.ReferenceId;
                    }

                    // --- 5️⃣ Second update ---
                    var fields2 = new Dictionary<string, object>() { { "DeliveryTerms__c", avtaleUpdate[0].levbet?.ToString() }, { "Location__c", LocationId } };
                    // 

                    var svar2 = UpdateSfServiceContractCompositeAsync(sfToken, ServiceContractId, apiurl, ocpkey, fields2, allOrNone: true);

                    if (svar2.HttpStatus.ToString() == "400")
                    {
                        // Debug.Print("Patch error")
                        LogHelper.WriteLine($"  -- Update2: {svar2.HttpStatus} - {svar2.RawResponse}");
                    }
                    else
                    {
                        LogHelper.WriteLine($"  -- Update2: {svar2.HttpStatus} - Ok");
                    }

                    string upd2 = svar2.HttpStatus.ToString() + " - " + svar2.ReferenceId;


                    // --- 6️⃣ PriceAdjustmentShare handling ---
                    decimal prisProc = 0m;

                    if (!string.IsNullOrWhiteSpace(avtaleUpdate[0].PrixProc))
                    {
                        decimal.TryParse(avtaleUpdate[0].PrixProc.ToString(), out prisProc);
                    }

                    var indeksMap = new Dictionary<string, string>() { { "SSB3AA", "BKIBustadblokkIAlt" }, { "SSB3C3", "BKIBustadblokkRoerIAlt" }, { "08655EL", "BKIBustadblokkElektroIAlt" }, { "KPIN", "Konsumprisindeksen" }, { "SSB04534_Kontor", "BKIRoerKontorOgForretning" }, { "UKJENT", "BKIBustaderIAlt" } };
                    string ssbSerie;
                    if (indeksMap.ContainsKey(avtaleUpdate[0].PrixIndex))
                    {
                        ssbSerie = indeksMap[avtaleUpdate[0].PrixIndex];
                    }
                    else
                    {
                        ssbSerie = "Konsumprisindeksen";
                    }
                    var dato = DateTime.Now;
                    string CustomField = "";
                    CustomField = $"Migrert Dato:   {dato:dd.MM.yyyy}{Environment.NewLine}" + $"Index: {ssbSerie}{Environment.NewLine}" + $"Andel prisjustering: {prisProc}";

                    // --- 7️⃣ Third update ---
                    // Dim fields3 As New Dictionary(Of String, Object) From {
                    // {"PriceAdjustmentShare__c", prisProc},
                    // {"Index__c", ssbSerie}
                    // }
                    var fields3 = new Dictionary<string, object>() { { "SpecialTerms", CustomField } };

                    var svar4 = UpdateSfServiceContractCompositeAsync(sfToken, ServiceContractId, apiurl, ocpkey, fields3, allOrNone: true);

                    if (svar4.HttpStatus.ToString() == "400")
                    {
                        // Debug.Print("Patch error")
                        LogHelper.WriteLine($"  -- Update3: {svar4.HttpStatus} - {svar4.RawResponse}");
                    }
                    else
                    {
                        LogHelper.WriteLine($"  -- Update3: {svar4.HttpStatus} - Ok");
                    }

                    // Dim upd3 As String = svar4.HttpStatus.ToString() & " - " & svar4.ReferenceId
                    string upd3 = "Paused";

                    // --- 8️⃣ Log object (tilsvarer PSCustomObject) ---
                    var ln = new AvtaleUpdateLog()
                    {
                        Avtale = rad.AvtaleNavn,
                        Update1 = upd1,
                        Update2 = upd2,
                        Update3 = upd3
                    };
                }
                // rp.Add(ln)
            }
        }
        public static void UppdateraByggId(SqlConnection conn, OracleConnection oracleConn, string dep, string speciellAvtale = "")
        {
            // 🔹 Hent avtaler fra Oracle
            var avtaler = GetAvtalerNOfromOracle(oracleConn, dep, speciellAvtale: speciellAvtale).OrderBy(a => a.AvtaleNavn).ToList();

            // For Each rad In avtaler.Where(Function(x) x.AvtaleNavn = "Nesveien 29, Moss Jesu Kristi Kirke")
            int nr = 0;
            int tot = avtaler.Count;

            foreach (AvtaleRow rad in avtaler)
            {
                nr += 1;
                Utilities.PostDataToSqlServer(conn, $"UPDATE tbl_sf_avtale SET byggid='{rad.BYGGID}', term='newByggId' WHERE avtaleid='{rad.AVTALEID}' and byggid is null");

                if(nr > 0 && nr % 100 == 0)
                {
                    LogHelper.WriteLine($"Updated byggid for {nr}/{tot} avtaler.");
                }
            }
                
            LogHelper.WriteLine($"Updated byggid for {nr}/{tot} avtaler.");
        }
        public static void ProcessAvtalerFix(SqlConnection conn, OracleConnection oracleConn, string dep, OAuthConfig CustKeys, string ocpkey, string apiurl, int totalComponents)
        {

            var startTime = DateTime.Now;
            var tokenStart = DateTime.UtcNow;
            string sfToken = MigrateAccount.GetSalesforceTokenProd();

            int componentIndex = 0;

            // 🔹 Slå opp én gang
            var sfContacts = LoadAllSfContacts(conn);
            var sfContactsByFk = sfContacts.Where(c => !string.IsNullOrEmpty(c.FkRowId)).GroupBy(c => c.FkRowId).ToDictionary(g => g.Key, g => g.First());

            var accounts = LoadAllSfAccounts(conn);

            // 🔹 Hent avtaler fra Oracle
            var avtaler = GetAvtalerNOfromOracle(oracleConn, dep).OrderBy(a => a.AvtaleNavn).ToList();

            foreach (var rad in avtaler)
            {

                if (rad.AvtaleNavn == "Oppvekstsenter Vest - vedlikehold" || rad.AvtaleNavn == "Leiringen 5 -vedlikehold")
                {
                    Debug.Print("Debug");
                }
                componentIndex += 1;
                LogHelper.WriteLine("Avtale: " + rad.AvtaleNavn);

                // Progress / timing (enkelt, uten Write-Progress)
                var elapsed = DateTime.Now - startTime;
                // LogHelper.WriteLine(
                // $"Component {componentIndex}/{totalComponents} | Elapsed {elapsed:hh\:mm\:ss}"
                // )

                // 🔄 Refresh Salesforce-token ca hver time
                if (DateTime.UtcNow - tokenStart >= TimeSpan.FromSeconds(3590d))
                {
                    sfToken = MigrateAccount.GetSalesforceTokenProd();
                    tokenStart = DateTime.UtcNow;
                }

                // 🔹 Prosesser (én inngang)

                string ServiceContractId = "";

                // Dim AgreeResut = UpdateSFAvtaleAsync(conn, oracleConn, rad.AVTALEID, apiurl, ocpkey, "", account, sfToken, ContactID)
                var existing = Avtale.GetSfAvtaleRecord(conn, rad.AVTALEID);
                ServiceContractId = existing.ContractID;
                var avtaleUpdate = GetAvtalerNOfromOracleByAvtaleId(oracleConn, rad.AVTALEID);




                // --- 6️⃣ PriceAdjustmentShare handling ---
                decimal prisProc = 0m;

                if (!string.IsNullOrWhiteSpace(avtaleUpdate[0].PrixProc))
                {
                    decimal.TryParse(avtaleUpdate[0].PrixProc.ToString(), out prisProc);
                }

                var indeksMap = new Dictionary<string, string>() { { "SSB3AA", "BKIBustadblokkIAlt" }, { "SSB3C3", "BKIBustadblokkRoerIAlt" }, { "08655EL", "BKIBustadblokkElektroIAlt" }, { "KPIN", "Konsumprisindeksen" }, { "SSB04534_Kontor", "BKIRoerKontorOgForretning" }, { "UKJENT", "BKIBustaderIAlt" } };
                string ssbSerie;
                if (indeksMap.ContainsKey(avtaleUpdate[0].PrixIndex))
                {
                    ssbSerie = indeksMap[avtaleUpdate[0].PrixIndex];
                }
                else
                {
                    ssbSerie = "Konsumprisindeksen";
                }
                var dato = DateTime.Now;
                string CustomField = "";
                CustomField = $"Migrert Dato: {dato:dd.MM.yyyy}{Environment.NewLine}" + $"Index: {ssbSerie}{Environment.NewLine}" + $"Andel prisjustering: {prisProc}";

                // --- 7️⃣ Third update ---
                // Dim fields3 As New Dictionary(Of String, Object) From {
                // {"PriceAdjustmentShare__c", prisProc},
                // {"Index__c", ssbSerie}
                // }
                var fields3 = new Dictionary<string, object>() { { "SpecialTerms", CustomField } };

                var svar4 = UpdateSfServiceContractCompositeAsync(sfToken, ServiceContractId, apiurl, ocpkey, fields3, allOrNone: true);

                if (svar4.HttpStatus.ToString() == "400")
                {
                    Debug.Print("Patch error");
                }

                // Dim upd3 As String = svar4.HttpStatus.ToString() & " - " & svar4.ReferenceId
                string upd3 = "Paused";

                // --- 8️⃣ Log object (tilsvarer PSCustomObject) ---
                var ln = new AvtaleUpdateLog()
                {
                    Avtale = rad.AvtaleNavn,
                    Update1 = "",
                    Update2 = "",
                    Update3 = upd3
                };
                // rp.Add(ln)
            }
        }

        private static List<DpProject> GetDpProjects(SqlConnection conn, string projectId, string companyId)
        {
            List<DpProject> projects = new List<DpProject>();   

            string sql = $"SELECT * FROM tbl_dp_projects WHERE projectId = '{projectId}' AND companyId = '{companyId}'";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    projects.Add(new DpProject()
                    {
                        ProjectId = GetSafeString(reader, "projectId"),
                        Name = GetSafeString(reader, "name"),
                        Type = GetSafeString(reader, "type"),
                        ParentProjectId = GetSafeString(reader, "parentProjectId"),
                        CostCentreId = GetSafeString(reader, "costCentreId"),
                        Category1Id = GetSafeString(reader, "category1Id"),
                        ProductType = GetSafeString(reader, "productType"),
                        CompanyId = GetSafeString(reader, "companyId"),
                        ProjectManagerEmployeeNr = GetSafeString(reader, "projectManagerEmployeeNr"),
                        SellerId = GetSafeString(reader, "sellerId"),
                        ProjectDurationCreatedAt = GetSafeString(reader, "projectDuration_createdAt"),
                        DateFrom = GetSafeString(reader, "dateFrom"),
                        DateTo = GetSafeString(reader, "dateTo"),
                        CompletedDate = GetSafeString(reader, "completedDate"),
                        CustomerInfoId = GetSafeString(reader, "customerInfoId"),
                        CustomerReference = GetSafeString(reader, "customerReference"),
                        Status = GetSafeString(reader, "status"),
                        BuildingId = GetSafeString(reader, "buildingId")
                    });

                    return projects;

                }
            }

        }

        private static string GetSafeString(SqlDataReader reader, string columnName)
        {

            int ordinal = reader.GetOrdinal(columnName);

            if (reader.IsDBNull(ordinal))
            {
                return null;
            }

            string value = reader.GetString(ordinal).Trim();

            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value;

        }

        public class AvtaleUpdateLog
        {
            public string Avtale { get; set; }
            public string Update1 { get; set; }
            public string Update2 { get; set; }
            public string Update3 { get; set; }
        }

        private static void AddCleanValue(List<string> list, string value)
        {

            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string[] lines = value.Split(new[] { Constants.vbCrLf, Constants.vbLf }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var ln in lines)
            {
                string t = ln.Trim();

                if (string.IsNullOrWhiteSpace(t))
                    continue;
                if (t.Equals("AVTALEFAG", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (t.All(c => c == '-'))
                    continue;

                list.Add(t);
            }

        }

        public static string ConvertAvtalefagToEnglishString(object inputObject, Dictionary<string, string> mapping)
        {

            var items = new List<string>();

            if (inputObject is null)
            {
                return null;
            }

            // Hvis liste
            if (inputObject is IEnumerable<string>)
            {
                foreach (var v in (IEnumerable<string>)inputObject)
                    AddCleanValue(items, v);
            }
            else
            {
                AddCleanValue(items, inputObject.ToString());
            }

            // Map + distinct
            var mapped = items.Where(x => !string.IsNullOrWhiteSpace(x)).Select(f => { if (mapping.ContainsKey(f)) { return mapping[f]; } else { return f; } }).Distinct().OrderBy(x => x);

            return string.Join(";", mapped).Trim();

        }

        public static List<string> GetAvtaleFagFromOracle(string ponum, IDbConnection oracleConnection)
        {

            string oracleDate = DateTime.Today.ToString("MM/dd/yyyy 00:00:00");

            string query = @"
SELECT distinct T16.PROD_CATG_CD
    FROM SIEBEL.S_PROD_INT  T1,
         SIEBEL.S_ORG_EXT_X T2,
         SIEBEL.S_ASSET_OM  T3,
         SIEBEL.S_VOD_VER   T4,
         SIEBEL.S_ASSET_BU  T5,
         SIEBEL.S_CTLG_CAT  T6,
         SIEBEL.S_ASSET_OM  T7,
         SIEBEL.S_ASSET     T8,
         SIEBEL.S_ORG_EXT   T9,
         SIEBEL.S_VOD       T10,
         SIEBEL.S_PROD_INT  T11,
         SIEBEL.S_PROD_LN   T12,
         SIEBEL.S_PARTY     T13,
         SIEBEL.S_PROJ      T14,
         SIEBEL.S_CTLG_CAT  T15,
         SIEBEL.S_PROD_INT  T16,
         SIEBEL.S_ORG_EXT   T17,
         SIEBEL.S_PARTY     T18,
         SIEBEL.S_ASSET     T19,
         SIEBEL.S_DOC_AGREE T20,
         SIEBEL.S_AGREE_ITEM T21,
         SIEBEL.S_ASSET     T22
   WHERE     T22.PAR_ASSET_ID = T8.ROW_ID(+)
         AND T22.CUR_AGREE_ID = T20.ROW_ID(+)
         AND T16.CG_PR_CTLG_CAT_ID = T6.ROW_ID(+)
         AND T6.PAR_CAT_ID = T15.ROW_ID(+)
         AND T10.ROW_ID = T4.VOD_ID
         AND T16.CFG_MODEL_ID = T10.OBJECT_NUM
         AND T22.ROOT_ASSET_ID = T7.PAR_ROW_ID(+)
         AND T8.PROD_ID = T11.ROW_ID(+)
         AND T22.PR_DRVR_ID = T14.ROW_ID(+)
         AND T9.ROW_ID = T2.ROW_ID(+)
         AND T22.OWNER_ACCNT_ID = T9.PAR_ROW_ID(+)
         AND T22.PROD_ID = T16.ROW_ID
         AND T16.PR_PROD_LN_ID = T12.ROW_ID(+)
         AND T22.ROOT_ASSET_ID = T19.ROW_ID(+)
         AND T19.PROD_ID = T1.ROW_ID(+)
         AND T22.ROW_ID = T3.PAR_ROW_ID(+)
         AND T22.PR_CON_ID = T18.ROW_ID(+)
         AND T22.BU_ID = T5.BU_ID(+)
         AND T22.ROW_ID = T5.ASSET_ID(+)
         AND T5.BU_ID = T13.ROW_ID(+)
         AND T5.BU_ID = T17.PAR_ROW_ID(+)
         AND T21.ASSET_ID = T22.ROOT_ASSET_ID
         AND ((T22.PAR_ASSET_ID IS NULL) AND (T4.VER_NUM = 1))
         AND (T21.DOC_AGREE_ID = '" + ponum + @"')
ORDER BY T16.PROD_CATG_CD";

            try
            {
                using (var cmd = oracleConnection.CreateCommand())
                {
                    cmd.CommandText = query;

                    var @param = cmd.CreateParameter();
                    @param.ParameterName = "ponum";
                    @param.Value = ponum;
                    cmd.Parameters.Add(@param);

                    var results = new List<string>();

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (!reader.IsDBNull(0))
                            {
                                results.Add(reader.GetString(0).Trim());
                            }
                        }
                    }

                    return results;
                }
            }

            catch (Exception ex)
            {
                LogHelper.WriteLine("Oracle error: " + ex.Message);
                return null;
            }

        }

        public static SfServiceContractUpdateResult UpdateSfServiceContractCompositeAsync(string accessToken, string serviceContractId, string apiurl, string ocpkey, Dictionary<string, object> fields, string apiVersion = "62.0", bool allOrNone = false)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            string[] allowed = new[] { "Name", "ContactId", "AccountId", "StartDate", "BusinessSegment__c", "ContractType__c", "InvoicingMethod__c", "PaymentMethod__c", "CustomerReference__c", "InvoiceFrequency__c", "DeliveryTerms__c", "PriceAdjustmentShare__c", "Index__c", "Description", "LastPriceAdjustmentDate__c", "Term", "OrderNumber__c", "Location__c", "SpecialTerms" };

            // Filtrer whitelist
            var body = new Dictionary<string, object>();

            foreach (var key in allowed)
            {
                if (fields.ContainsKey(key))
                {
                    body[key] = fields[key];
                }
            }

            if (body.Count == 0)
            {
                throw new Exception("Ingen gyldige felter å oppdatere.");
            }

            string payload = JsonSerializer.Serialize(new
            {
                allOrNone,
                compositeRequest = new[] {
            new
                    {
                @method = "PATCH",
                referenceId = "patchSC",
                url = $"/services/data/v{apiVersion}/sobjects/ServiceContract/{serviceContractId}",
                body
            }
        }
            });

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                // client.DefaultRequestHeaders.Add("Accept", "application/json")

                var response = client.PostAsync(compositeUrl, new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var doc = JsonDocument.Parse(json);

                var r0 = doc.RootElement.GetProperty("compositeResponse")[0];

                var result = new SfServiceContractUpdateResult()
                {
                    Action = "PATCH(composite)",
                    ServiceContractId = serviceContractId,
                    HttpStatus = r0.GetProperty("httpStatusCode").GetInt32(),
                    ReferenceId = r0.GetProperty("referenceId").GetString(),
                    UpdatedFields = body,
                    RawResponse = json
                };

                // If r0.GetProperty("body").TryGetProperty("errorCode", Nothing) Then
                // result.Errors =
                // r0.GetProperty("body").
                // GetProperty("errors").ToString()
                // End If

                var bodyElement = r0.GetProperty("body");

                if (bodyElement.ValueKind == JsonValueKind.Array)
                {

                    // Salesforce returnerer feil som array
                    var errors = new List<string>();

                    foreach (var Err2 in bodyElement.EnumerateArray())
                    {

                        string message = "";
                        string errorCode = "";

                        JsonElement argvalue = default;
                        if (Err2.TryGetProperty("message", out argvalue))
                        {
                            message = Err2.GetProperty("message").GetString();
                        }

                        JsonElement argvalue1 = default;
                        if (Err2.TryGetProperty("errorCode", out argvalue1))
                        {
                            errorCode = Err2.GetProperty("errorCode").GetString();
                            LogHelper.WriteLine(payload);
                        }

                        errors.Add($"{errorCode}: {message}");

                    }

                    result.Errors = string.Join(" | ", errors);
                }

                else if (bodyElement.ValueKind == JsonValueKind.Object)
                {

                    // Success response
                    JsonElement argvalue2 = default;
                    if (bodyElement.TryGetProperty("errors", out argvalue2))
                    {
                        result.Errors = bodyElement.GetProperty("errors").ToString();
                    }

                }


                return result;

            }

        }

        public static SfServiceContractUpdateResult UpdateSfWorkOrderCompositeAsync(string accessToken, string workOrderId, string apiurl, string ocpkey, Dictionary<string, object> fields, string apiVersion = "62.0", bool allOrNone = false)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            string[] allowed = new[] { "StartDate" };   //Kan endast uppdatera StartDate på WorkOrder via composite nu. Vill du ha fler - lägg till properties i listan

            // Filtrer whitelist
            var body = new Dictionary<string, object>();

            foreach (var key in allowed)
            {
                if (fields.ContainsKey(key))
                {
                    body[key] = fields[key];
                }
            }

            if (body.Count == 0)
            {
                throw new Exception("Ingen gyldige felter å oppdatere.");
            }

            string payload = JsonSerializer.Serialize(new
            {
                allOrNone,
                compositeRequest = new[] {
            new
                    {
                @method = "PATCH",
                referenceId = "patchSC",
                url = $"/services/data/v{apiVersion}/sobjects/WorkOrder/{workOrderId}",
                body
            }
        }
            });

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                // client.DefaultRequestHeaders.Add("Accept", "application/json")

                var response = client.PostAsync(compositeUrl, new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var doc = JsonDocument.Parse(json);

                var r0 = doc.RootElement.GetProperty("compositeResponse")[0];

                var result = new SfServiceContractUpdateResult()
                {
                    Action = "PATCH(composite)",
                    ServiceContractId = workOrderId,
                    HttpStatus = r0.GetProperty("httpStatusCode").GetInt32(),
                    ReferenceId = r0.GetProperty("referenceId").GetString(),
                    UpdatedFields = body,
                    RawResponse = json
                };

                // If r0.GetProperty("body").TryGetProperty("errorCode", Nothing) Then
                // result.Errors =
                // r0.GetProperty("body").
                // GetProperty("errors").ToString()
                // End If

                var bodyElement = r0.GetProperty("body");

                if (bodyElement.ValueKind == JsonValueKind.Array)
                {

                    // Salesforce returnerer feil som array
                    var errors = new List<string>();

                    foreach (var Err2 in bodyElement.EnumerateArray())
                    {

                        string message = "";
                        string errorCode = "";

                        JsonElement argvalue = default;
                        if (Err2.TryGetProperty("message", out argvalue))
                        {
                            message = Err2.GetProperty("message").GetString();
                        }

                        JsonElement argvalue1 = default;
                        if (Err2.TryGetProperty("errorCode", out argvalue1))
                        {
                            errorCode = Err2.GetProperty("errorCode").GetString();
                            LogHelper.WriteLine(payload);
                        }

                        errors.Add($"{errorCode}: {message}");

                    }

                    result.Errors = string.Join(" | ", errors);
                }

                else if (bodyElement.ValueKind == JsonValueKind.Object)
                {

                    // Success response
                    JsonElement argvalue2 = default;
                    if (bodyElement.TryGetProperty("errors", out argvalue2))
                    {
                        result.Errors = bodyElement.GetProperty("errors").ToString();
                    }

                }


                return result;

            }

        }

        public class SfServiceContractUpdateResult
        {
            public string Action { get; set; }
            public string ServiceContractId { get; set; }
            public int HttpStatus { get; set; }
            public string ReferenceId { get; set; }
            public string Errors { get; set; }
            public Dictionary<string, object> UpdatedFields { get; set; }
            public string RawResponse { get; set; }
        }

        public async static Task<SfRelationResult> EnsureSfServiceContractLocationRelationCompositeAsync(string accessToken, string serviceContractId, string locationId, string apiurl, string ocpkey, string apiVersion = "v62.0", bool failIfMultiple = false)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                client.DefaultRequestHeaders.Add("Accept", "application/json");

                // 1️⃣ Lookup
                string soql = $"SELECT Id FROM ServiceContractLocationRelation__c " + $"WHERE ServiceContract__c = '{serviceContractId}' " + $"AND Location__c = '{locationId}' LIMIT 2";

                string q = Uri.EscapeDataString(soql);

                string lookupPayload = JsonSerializer.Serialize(new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                new
                        {
                    @method = "GET",
                    referenceId = "sclr",
                    url = $"/services/data/{apiVersion}/query/?q={q}"
                }
            }
                });

                var resp = await client.PostAsync(compositeUrl, new StringContent(lookupPayload, Encoding.UTF8, "application/json"));

                string json = await resp.Content.ReadAsStringAsync();
                var doc = JsonDocument.Parse(json);

                var body = doc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body");

                int totalSize = body.GetProperty("totalSize").GetInt32();

                if (totalSize > 1 && failIfMultiple)
                {
                    throw new Exception("Multiple ServiceContractLocationRelation found.");
                }

                if (totalSize >= 1)
                {
                    return new SfRelationResult()
                    {
                        Action = "NOOP",
                        Id = body.GetProperty("records")[0].GetProperty("Id").GetString(),
                        ParentId = serviceContractId,
                        LocationId = locationId,
                        Note = "Already exists."
                    };
                }

                // 2️⃣ Create
                string createPayload = JsonSerializer.Serialize(new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                new
                        {
                    @method = "POST",
                    referenceId = "createSclr",
                    url = $"/services/data/{apiVersion}/sobjects/ServiceContractLocationRelation__c",
                    body = new
                            {
                        ServiceContract__c = serviceContractId,
                        Location__c = locationId
                    }
                }
            }
                });

                var createResp = await client.PostAsync(compositeUrl, new StringContent(createPayload, Encoding.UTF8, "application/json"));

                string createJson = await createResp.Content.ReadAsStringAsync();
                var createDoc = JsonDocument.Parse(createJson);

                string newId = null;
                string errorMsg = null;

                JsonElement responses;
                // Dim body As JsonElement

                if (createDoc.RootElement.TryGetProperty("compositeResponse", out responses) && responses.GetArrayLength() > 0)
                {

                    var first = responses[0];

                    JsonElement statusElem;
                    int statusCode = 0;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {
                        statusCode = statusElem.GetInt32();
                    }



                    if (first.TryGetProperty("body", out body))
                    {

                        if (statusCode >= 200 && statusCode < 300)
                        {

                            JsonElement idElem;
                            if (body.TryGetProperty("id", out idElem))
                            {
                                newId = idElem.GetString();
                            }
                        }


                        else if (body.ValueKind == JsonValueKind.Array && body.GetArrayLength() > 0)
                        {

                            var err = body[0];

                            JsonElement msgElem;
                            JsonElement codeElem;

                            string msg = null;
                            string code = null;

                            if (err.TryGetProperty("message", out msgElem))
                            {
                                msg = msgElem.GetString();
                            }

                            if (err.TryGetProperty("errorCode", out codeElem))
                            {
                                code = codeElem.GetString();
                            }

                            errorMsg = $"{code}: {msg}";
                            LogHelper.WriteLine(createPayload);
                        }

                        else
                        {
                            errorMsg = body.ToString();
                            LogHelper.WriteLine(createPayload);

                        }

                    }

                }


                return new SfRelationResult()
                {
                    Action = "POST(composite)",
                    Id = newId,
                    ParentId = serviceContractId,
                    LocationId = locationId,
                    Note = errorMsg is null ? "Created." : errorMsg,
                    RawResponse = createJson
                };

            }

        }
        public static string DeleteAssociatedLocationsByAccountId(string baseurl, string ocpkey, string accountId)
        {

            var http = new HttpClient();
            string token = MigrateAccount.GetSalesforceTokenProd();

            // 1. Finn AssociatedLocation records
            string soql = $"SELECT Id FROM AssociatedLocation WHERE ParentRecordId  = '{accountId}'";

            string queryUrl = $"{baseurl}/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";

            var req = new HttpRequestMessage(HttpMethod.Get, queryUrl);
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            req.Headers.Add("Ocp-apim-subscription-key", ocpkey);

            var resp = http.SendAsync(req).Result;
            resp.EnsureSuccessStatusCode();

            string json = resp.Content.ReadAsStringAsync().Result;
            var obj = JObject.Parse(json);

            if (obj["records"] is null || obj["records"].Count() == 0)
            {
                return "No AssociatedLocation found";
            }

            // 2. Lag composite delete requests
            var compositeRequests = new JArray();
            int i = 0;

            foreach (var rec in obj["records"])
            {

                string id = rec["Id"]?.ToString();
                if (string.IsNullOrEmpty(id))
                    continue;

                compositeRequests.Add(new JObject(new JProperty("method", "DELETE"), new JProperty("url", $"/services/data/v62.0/sobjects/AssociatedLocation/{id}"), new JProperty("referenceId", $"deleteLoc{i}")));

                i += 1;
            }

            var compositeBody = new JObject(new JProperty("compositeRequest", compositeRequests));

            var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

            string compositeUrl = $"{baseurl}/salesforce/v1/composite";

            var deleteReq = new HttpRequestMessage(HttpMethod.Post, compositeUrl);
            deleteReq.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            deleteReq.Headers.Add("Ocp-apim-subscription-key", ocpkey);
            deleteReq.Content = content;

            var deleteResp = http.SendAsync(deleteReq).Result;
            deleteResp.EnsureSuccessStatusCode();

            return deleteResp.Content.ReadAsStringAsync().Result;

        }

        public async static Task<SfRelationResult> EnsureSfAssociatedLocationCompositeAsync(string accessToken, string parentRecordId, string locationId, string apiurl, string ocpkey, string apiVersion = "v62.0", bool failIfMultiple = false, bool allOrNone = true)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                client.DefaultRequestHeaders.Add("Accept", "application/json");

                // 1️⃣ Lookup
                string soql = $"SELECT Id FROM AssociatedLocation " + $"WHERE ParentRecordId = '{parentRecordId}' " + $"AND LocationId = '{locationId}' LIMIT 2";

                string q = Uri.EscapeDataString(soql);

                string lookupPayload = JsonSerializer.Serialize(new
                {
                    allOrNone,
                    compositeRequest = new[] {
                new
                        {
                    @method = "GET",
                    referenceId = "al",
                    url = $"/services/data/{apiVersion}/query/?q={q}"
                }
            }
                });

                var resp = await client.PostAsync(compositeUrl, new StringContent(lookupPayload, Encoding.UTF8, "application/json"));

                string json = await resp.Content.ReadAsStringAsync();
                var doc = JsonDocument.Parse(json);

                var body = doc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body");

                int totalSize = body.GetProperty("totalSize").GetInt32();

                if (totalSize > 1 && failIfMultiple)
                {
                    throw new Exception("Multiple AssociatedLocation found.");
                }

                if (totalSize >= 1)
                {
                    return new SfRelationResult()
                    {
                        Action = "NOOP",
                        Id = body.GetProperty("records")[0].GetProperty("Id").GetString(),
                        ParentId = parentRecordId,
                        LocationId = locationId,
                        Note = "Already exists."
                    };
                }

                // 2️⃣ Create
                string createPayload = JsonSerializer.Serialize(new
                {
                    allOrNone,
                    compositeRequest = new[] {
                new
                        {
                    @method = "POST",
                    referenceId = "createAL",
                    url = $"/services/data/{apiVersion}/sobjects/AssociatedLocation",
                    body = new
                            {
                        ParentRecordId = parentRecordId,
                        LocationId = locationId
                    }
                }
            }
                });

                var createResp = await client.PostAsync(compositeUrl, new StringContent(createPayload, Encoding.UTF8, "application/json"));

                string createJson = await createResp.Content.ReadAsStringAsync();
                var createDoc = JsonDocument.Parse(createJson);

                string newId = null;
                string errorMsg = null;

                JsonElement responses;

                if (createDoc.RootElement.TryGetProperty("compositeResponse", out responses) && responses.ValueKind == JsonValueKind.Array && responses.GetArrayLength() > 0)
                {

                    var first = responses[0];

                    // status code
                    JsonElement statusElem;
                    int statusCode = 0;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {
                        statusCode = statusElem.GetInt32();
                    }

                    // body
                    // Dim body As JsonElement
                    if (first.TryGetProperty("body", out body))
                    {

                        if (statusCode >= 200 && statusCode < 300)
                        {

                            JsonElement idElem;
                            if (body.TryGetProperty("id", out idElem))
                            {
                                newId = idElem.GetString();
                            }
                        }

                        // Salesforce errors returneres ofte som array
                        else if (body.ValueKind == JsonValueKind.Array && body.GetArrayLength() > 0)
                        {

                            var err = body[0];

                            JsonElement msgElem;
                            JsonElement codeElem;

                            string msg = null;
                            string code = null;

                            if (err.TryGetProperty("message", out msgElem))
                            {
                                msg = msgElem.GetString();
                            }

                            if (err.TryGetProperty("errorCode", out codeElem))
                            {
                                code = codeElem.GetString();
                            }

                            errorMsg = $"{code}: {msg}";
                            LogHelper.WriteLine(createPayload);
                        }
                        else
                        {
                            errorMsg = body.ToString();
                            LogHelper.WriteLine(createPayload);

                        }

                    }

                }


                return new SfRelationResult()
                {
                    Action = "POST(composite)",
                    Id = newId,
                    ParentId = parentRecordId,
                    LocationId = locationId,
                    Note = errorMsg is null ? "Created." : errorMsg,
                    RawResponse = createJson
                };


            }

        }

        public async static Task<SfRelationResult> EnsureSfAssociatedPrivLocationCompositeAsync(string accessToken, string parentRecordId, string locationId, string apiurl, string ocpkey, string Role, string apiVersion = "v62.0", bool failIfMultiple = false, bool allOrNone = true)
        {

            string compositeUrl = $"{apiurl}/salesforce/v1/composite";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                client.DefaultRequestHeaders.Add("Accept", "application/json");

                // 1️⃣ Lookup
                string soql = $"SELECT Id,Contact__c,Location__c FROM ContactLocation__c " + $"WHERE Contact__c = '{parentRecordId}' " + $"AND Location__c = '{locationId}' LIMIT 2";

                string q = Uri.EscapeDataString(soql);

                string lookupPayload = JsonSerializer.Serialize(new
                {
                    allOrNone,
                    compositeRequest = new[] {
                new
                        {
                    @method = "GET",
                    referenceId = "al",
                    url = $"/services/data/{apiVersion}/query/?q={q}"
                }
            }
                });

                var resp = await client.PostAsync(compositeUrl, new StringContent(lookupPayload, Encoding.UTF8, "application/json"));

                string json = await resp.Content.ReadAsStringAsync();
                var doc = JsonDocument.Parse(json);

                var body = doc.RootElement.GetProperty("compositeResponse")[0].GetProperty("body");

                int totalSize = body.GetProperty("totalSize").GetInt32();

                if (totalSize > 1 && failIfMultiple)
                {
                    throw new Exception("Multiple AssociatedLocation found.");
                }

                if (totalSize >= 1)
                {
                    return new SfRelationResult()
                    {
                        Action = "NOOP",
                        Id = body.GetProperty("records")[0].GetProperty("Id").GetString(),
                        ParentId = parentRecordId,
                        LocationId = locationId,
                        Note = "Already exists."
                    };
                }

                // 2️⃣ Create
                string createPayload = JsonSerializer.Serialize(new
                {
                    allOrNone,
                    compositeRequest = new[] {
                new
                        {
                    @method = "POST",
                    referenceId = "createAL",
                    url = $"/services/data/{apiVersion}/sobjects/ContactLocation__c",
                    body = new
                            {
                        Contact__c = parentRecordId,
                        Location__c = locationId,
                        Role__c = Role
                    }
                }
            }
                });

                var createResp = await client.PostAsync(compositeUrl, new StringContent(createPayload, Encoding.UTF8, "application/json"));

                string createJson = await createResp.Content.ReadAsStringAsync();
                var createDoc = JsonDocument.Parse(createJson);

                string newId = null;
                string errorMsg = null;

                JsonElement responses;

                if (createDoc.RootElement.TryGetProperty("compositeResponse", out responses) && responses.ValueKind == JsonValueKind.Array && responses.GetArrayLength() > 0)
                {

                    var first = responses[0];

                    // status code
                    JsonElement statusElem;
                    int statusCode = 0;

                    if (first.TryGetProperty("httpStatusCode", out statusElem))
                    {
                        statusCode = statusElem.GetInt32();
                    }

                    // body
                    // Dim body As JsonElement
                    if (first.TryGetProperty("body", out body))
                    {

                        if (statusCode >= 200 && statusCode < 300)
                        {

                            JsonElement idElem;
                            if (body.TryGetProperty("id", out idElem))
                            {
                                newId = idElem.GetString();
                            }
                        }

                        // Salesforce errors returneres ofte som array
                        else if (body.ValueKind == JsonValueKind.Array && body.GetArrayLength() > 0)
                        {

                            var err = body[0];

                            JsonElement msgElem;
                            JsonElement codeElem;

                            string msg = null;
                            string code = null;

                            if (err.TryGetProperty("message", out msgElem))
                            {
                                msg = msgElem.GetString();
                            }

                            if (err.TryGetProperty("errorCode", out codeElem))
                            {
                                code = codeElem.GetString();
                            }

                            errorMsg = $"{code}: {msg}";
                        }

                        else
                        {
                            errorMsg = body.ToString();

                        }

                    }

                }


                return new SfRelationResult()
                {
                    Action = "POST(composite)",
                    Id = newId,
                    ParentId = parentRecordId,
                    LocationId = locationId,
                    Note = errorMsg is null ? "Created." : errorMsg,
                    RawResponse = createJson
                };


            }

        }



        public class SfRelationResult
        {
            public string Action { get; set; }
            public string Id { get; set; }
            public string ParentId { get; set; }
            public string LocationId { get; set; }
            public string Note { get; set; }
            public string RawResponse { get; set; }
        }
        public class SfContactAccount
        {

            public string RowId { get; set; }
            public string SfContactId { get; set; }
            public string SfAccountId { get; set; }
            public string FkRowId { get; set; }

        }
        public static void SaveSfContactAccount(SfContactAccount item, SqlConnection conn)
        {

            string sql = @"MERGE tbl_sf_contact_accounts AS tgt
         USING (SELECT @row_id AS row_id, @sf_contactid AS sf_contactid, @sf_accountid AS sf_accountid, @fk_rowid AS fk_rowid) AS src(row_id, sf_contactid, sf_accountid, fk_rowid)
         ON tgt.sf_contactid = src.sf_contactid AND tgt.sf_accountid = src.sf_accountid
         WHEN NOT MATCHED THEN INSERT (row_id, sf_contactid, sf_accountid, fk_rowid) VALUES (src.row_id, src.sf_contactid, src.sf_accountid, src.fk_rowid);";

            // Using conn As New SqlConnection(connectionString)
            // conn.Open()

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@row_id", string.IsNullOrEmpty(item.RowId) ? global::System.DBNull.Value : item.RowId);
                cmd.Parameters.AddWithValue("@sf_contactid", string.IsNullOrEmpty(item.SfContactId) ? global::System.DBNull.Value : item.SfContactId);
                cmd.Parameters.AddWithValue("@sf_accountid", string.IsNullOrEmpty(item.SfAccountId) ? global::System.DBNull.Value : item.SfAccountId);
                cmd.Parameters.AddWithValue("@fk_rowid", string.IsNullOrEmpty(item.FkRowId) ? global::System.DBNull.Value : item.FkRowId);
                cmd.ExecuteNonQuery();
            }
            // End Using

        }
        public static void ProcessAvtaler2(SqlConnection conn, OracleConnection oracleConn, string dep, OAuthConfig CustKeys, string ocpkey, string apiurl, int totalComponents)
        {
            var startTime = DateTime.Now;
            var tokenStart = DateTime.UtcNow;
            string sfToken = SFToken.GetSalesforceToken(CustKeys);

            int componentIndex = 0;

            // 🔹 Slå opp én gang
            var sfContacts = LoadAllSfContacts(conn);
            var sfContactsByFk = IndexSfContactsByFkRowId(sfContacts);
            var accounts = LoadAllSfAccounts(conn);

            var avtaler = GetAvtalerNOfromOracle(oracleConn, dep).OrderBy(a => a.AvtaleNavn).ToList();

            foreach (var rad in avtaler)
            {

                componentIndex += 1;
                LogHelper.WriteLine("Avtale: " + rad.AvtaleNavn);

                var elapsed = DateTime.Now - startTime;
                LogHelper.WriteLine($"Component {componentIndex}/{totalComponents} | Elapsed {elapsed:hh\\:mm\\:ss}");

                // 🔄 Refresh token
                if (DateTime.UtcNow - tokenStart >= TimeSpan.FromSeconds(3590d))
                {
                    sfToken = SFToken.GetSalesforceToken(CustKeys);
                    tokenStart = DateTime.UtcNow;

                    // 🔄 Re-load accounts hvis token byttes
                    accounts = LoadAllSfAccounts(conn);
                }

                // Finn relevante kontakter
                var relevantContacts = sfContacts.Where(c => (c.FkRowId ?? "") == (rad.contact_id ?? "") || (c.FkRowId ?? "") == (rad.billing_id ?? "")).ToList();

                // Finn konto
                var account = accounts.FirstOrDefault(a => (a.CustomerID__c ?? "") == (rad.RESKONTRO ?? "") && (a.CompanyRegistrationNumber__c ?? "") == (rad.ORGNO ?? ""));

                if (account is null)
                {
                    account = accounts.FirstOrDefault(a => a.CustomerID__c == rad.RESKONTRO);
                }

                if (account is null)
                {
                    LogHelper.WriteLine("⚠ Ingen konto funnet");
                    continue;
                }

                // Bygg ContactPair
                var pair = new Domain.Models.ContactPair()
                {
                    ExistingContact = string.IsNullOrEmpty(rad.contact_id) ? null : sfContactsByFk.GetValueOrDefault(rad.contact_id),
                    ExistingBilling = string.IsNullOrEmpty(rad.billing_id) ? null : sfContactsByFk.GetValueOrDefault(rad.billing_id),
                    ContactPayload = MapOracleToContact(rad, Conversions.ToBoolean("CONTACT")),
                    BillingPayload = MapOracleToContact(rad, Conversions.ToBoolean("BILLING"))
                };


                ProcessContacts(conn, pair, ocpkey, apiurl, sfToken);

            }
        }
        public static Domain.Models.SfContactRow MapOracleToContact(Domain.Models.AvtaleRow rad, bool isBilling)
        {

            if (isBilling)
            {
                if (string.IsNullOrEmpty(rad.billing_id))
                    return null;

                return new Domain.Models.SfContactRow()
                {
                    FkRowId = rad.billing_id,
                    FirstName = rad.billingfirstname,
                    LastName = rad.billinglastname,
                    Email = rad.billing_email_addr,
                    Phone = rad.billing_work_ph_num,
                    CellPhone = rad.billing_cell_phone,
                    Title = rad.billing_job_title,
                    RowId = rad.billing_id,
                    Description = ""
                };
            }
            else
            {
                if (string.IsNullOrEmpty(rad.contact_id))
                    return null;

                return new Domain.Models.SfContactRow()
                {
                    FkRowId = rad.contact_id,
                    RowId = rad.contact_id,
                    FirstName = rad.contact_first_name,
                    LastName = rad.contact_last_name,
                    Email = rad.contact_email_addr,
                    Phone = rad.contact_work_ph_num,
                    CellPhone = rad.contact_cell_phone,
                    Title = rad.contact_job_title,
                    Description = ""
                };
            }

        }



    }
}
