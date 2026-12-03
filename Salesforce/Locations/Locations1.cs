using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static MigrateFokusToSF.FixTest;
using static MigrateFokusToSF.Locations1;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MigrateFokusToSF
{

    public static class Locations1
    {
        public class ByggDto
        {

            public string ByggRowId { get; set; }
            public string ByggAddr { get; set; }
            public string ByggCity { get; set; }
            public string ByggZipcode { get; set; }
            public string ByggCounty { get; set; }
            public string ByggCountry { get; set; }
            public string ByggCountryCode { get; set; }
            public decimal? ByggAreal { get; set; }
            public string ByggKategori { get; set; }
            public string ByggGeo { get; set; }

            public string ByggKontaktDepName { get; set; }
            public string ByggKontaktDepNo { get; set; }
            public string ByggKontakt { get; set; }

            public string ByggGNR { get; set; }
            public string ByggBNR { get; set; }
            public string Notater { get; set; }

            public string FP { get; set; }
            public string FP_RowId { get; set; }
            public string FP_Reskontro { get; set; }

            public decimal? Latitude { get; set; }
            public decimal? Longitude { get; set; }

            public int? AntallSystem { get; set; }
            public DateTime? Created { get; set; }
            public DateTime? CreateSystem { get; set; }
            public string ByggAlias { get; set; }

            // Salesforce
            public string ByggSfId { get; set; }
            public string ExternalId { get; set; }
            public string AccountId { get; set; }
            public string ErrMsg { get; set; }

        }

        public static ByggDto GetByggRecord(SqlConnection conn, string rowId)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = @"SELECT bygg_row_id, externalid, locationType, CountryCode,
                PostalCode, City, StreetName, latitude, longitude,
                errmsg, bygg_sf_id, ExternalID__c, accountid
         FROM tbl_sf_Bygg
         WHERE bygg_row_id = @row_id";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@row_id", string.IsNullOrEmpty(rowId) ? global::System.DBNull.Value : rowId);


                using (var reader = cmd.ExecuteReader())
                {

                    if (reader.Read())
                    {

                        int latOrdinal = reader.GetOrdinal("latitude");
                        int lonOrdinal = reader.GetOrdinal("longitude");


                        return new ByggDto()
                        {
                            ByggRowId = reader["bygg_row_id"].ToString(),
                            ExternalId = reader["externalid"].ToString(),
                            ByggCity = reader["City"].ToString(),
                            ByggAddr = reader["StreetName"].ToString(),
                            ByggCountryCode = reader["CountryCode"].ToString(),
                            ByggZipcode = reader["PostalCode"].ToString(),
                            Latitude = reader.IsDBNull(latOrdinal) ? default(decimal?) : Convert.ToDecimal(reader.GetDouble(latOrdinal)),
                            Longitude = reader.IsDBNull(lonOrdinal) ? default(decimal?) : Convert.ToDecimal(reader.GetDouble(lonOrdinal)),
                            ByggSfId = reader["bygg_sf_id"].ToString(),
                            ErrMsg = reader["errmsg"].ToString(),
                            AccountId = reader["accountid"].ToString()
                        };

                    }

                }
            }

            return null;

        }
        public static List<ByggDto> GetByggRecords(SqlConnection conn)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = @"SELECT bygg_row_id, externalid, locationType, CountryCode,
                PostalCode, City, StreetName, latitude, longitude,
                errmsg, bygg_sf_id, ExternalID__c, accountid
         FROM tbl_sf_Bygg
         Order by StreetName";

            var result = new List<ByggDto>();
            using (var cmd = new SqlCommand(sql, conn))
            {


                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        int latOrdinal = reader.GetOrdinal("latitude");
                        int lonOrdinal = reader.GetOrdinal("longitude");


                        var Rad = new ByggDto()
                        {
                            ByggRowId = reader["bygg_row_id"].ToString(),
                            ExternalId = reader["externalid"].ToString(),
                            ByggCity = reader["City"].ToString(),
                            ByggAddr = reader["StreetName"].ToString(),
                            ByggCountryCode = reader["CountryCode"].ToString(),
                            ByggZipcode = reader["PostalCode"].ToString(),
                            Latitude = reader.IsDBNull(latOrdinal) ? default(decimal?) : Convert.ToDecimal(reader.GetDouble(latOrdinal)),
                            Longitude = reader.IsDBNull(lonOrdinal) ? default(decimal?) : Convert.ToDecimal(reader.GetDouble(lonOrdinal)),
                            ByggSfId = reader["bygg_sf_id"].ToString(),
                            ErrMsg = reader["errmsg"].ToString(),
                            AccountId = reader["accountid"].ToString()
                        };
                        result.Add(Rad);

                    }

                }
            }

            return result;

        }
        public static void SaveByggRecord(SqlConnection conn, ByggDto @record)
        {

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = @"MERGE tbl_sf_Bygg AS tgt
        USING (SELECT
            @bygg_row_id AS bygg_row_id,
            @externalid AS externalid,
            @locationType AS locationType,
            @CountryCode AS CountryCode,
            @PostalCode AS PostalCode,
            @City AS City,
            @StreetName AS StreetName,
            @latitude AS latitude,
            @longitude AS longitude,
            @errmsg AS errmsg,
            @bygg_sf_id AS bygg_sf_id,
            @ExternalID__c AS ExternalID__c,
            @accountid AS accountid
        ) AS src(bygg_row_id, externalid, locationType, CountryCode, PostalCode, City, StreetName, latitude, longitude, errmsg, bygg_sf_id, ExternalID__c, accountid)
        ON tgt.bygg_row_id = src.bygg_row_id
        WHEN MATCHED THEN UPDATE SET
            externalid = src.externalid,
            locationType = src.locationType,
            CountryCode = src.CountryCode,
            PostalCode = src.PostalCode,
            City = src.City,
            StreetName = src.StreetName,
            latitude = src.latitude,
            longitude = src.longitude,
            errmsg = src.errmsg,
            bygg_sf_id = src.bygg_sf_id,
            ExternalID__c = src.ExternalID__c,
            accountid = src.accountid
        WHEN NOT MATCHED THEN INSERT (
            bygg_row_id,
            externalid,
            locationType,
            CountryCode,
            PostalCode,
            City,
            StreetName,
            latitude,
            longitude,
            errmsg,
            bygg_sf_id,
            ExternalID__c,
            accountid
        )
        VALUES (
            src.bygg_row_id,
            src.externalid,
            src.locationType,
            src.CountryCode,
            src.PostalCode,
            src.City,
            src.StreetName,
            src.latitude,
            src.longitude,
            src.errmsg,
            src.bygg_sf_id,
            src.ExternalID__c,
            src.accountid
        );";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(@record.ByggRowId) ? global::System.DBNull.Value : @record.ByggRowId);
                cmd.Parameters.AddWithValue("@externalid", string.IsNullOrEmpty(@record.ExternalId) ? global::System.DBNull.Value : @record.ExternalId);
                cmd.Parameters.AddWithValue("@locationType", string.IsNullOrEmpty(@record.ByggKategori) ? global::System.DBNull.Value : @record.ByggKategori);
                cmd.Parameters.AddWithValue("@CountryCode", string.IsNullOrEmpty(@record.ByggCountryCode) ? global::System.DBNull.Value : @record.ByggCountryCode);
                cmd.Parameters.AddWithValue("@PostalCode", string.IsNullOrEmpty(@record.ByggZipcode) ? global::System.DBNull.Value : @record.ByggZipcode);
                cmd.Parameters.AddWithValue("@City", string.IsNullOrEmpty(@record.ByggCity) ? global::System.DBNull.Value : @record.ByggCity);
                cmd.Parameters.AddWithValue("@StreetName", string.IsNullOrEmpty(@record.ByggAddr) ? global::System.DBNull.Value : @record.ByggAddr.Replace("'","''"));
                cmd.Parameters.AddWithValue("@latitude", (object)@record.Latitude ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@longitude", (object)@record.Longitude ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@errmsg", string.IsNullOrEmpty(@record.ErrMsg) ? global::System.DBNull.Value : @record.ErrMsg);
                cmd.Parameters.AddWithValue("@bygg_sf_id", string.IsNullOrEmpty(@record.ByggSfId) ? global::System.DBNull.Value : @record.ByggSfId);
                cmd.Parameters.AddWithValue("@ExternalID__c", string.IsNullOrEmpty(@record.ExternalId) ? global::System.DBNull.Value : @record.ExternalId);
                cmd.Parameters.AddWithValue("@accountid", string.IsNullOrEmpty(@record.AccountId) ? global::System.DBNull.Value : @record.AccountId);

                cmd.ExecuteNonQuery();

            }

        }

        private static string GetByggCountryCode(string country)
        {

            if (string.IsNullOrWhiteSpace(country))
            {
                return "NO";
            }

            switch (country.Trim().ToLower() ?? "")
            {
                case "norge":
                    {
                        return "NO";
                    }

                case "sverige":
                    {
                        return "SE";
                    }

                case "danmark":
                    {
                        return "DK";
                    }

                default:
                    {
                        return "NO";
                    }
            }

        }
        public static List<ByggDto> GetByggNOfromOracleByDep(OracleConnection connection, Domain.Models.AvtaleRow rad)
        {
            var result = new List<ByggDto>();

            using (var cmd = connection.CreateCommand())
            {

                cmd.CommandText = @"select a.*,b.antall as AntallSystem,b.Created As CreateSystem from 
  (SELECT 
         T15.ROW_ID as ByggRow,
         T15.ADDR as byggaddr,
         T15.CITY as byggcity,
         T15.ZIPCODE as byggzipcode,
         T15.COUNTY as byggcounty,
         T15.COUNTRY as byggcountry,
         T9.SQR_FEET as byggareal,
         T9.PREMISE_TYPE_CD as Byggkategori,
         T15.GEOCD_VALID_FLG as ByggGeo,
         T4.NAME as ByggKontakt_DepName,
         T4.DEPT_NUM Byggkontakt_depNo,
         T2.LOGIN as ByggKontakt,
         T9.PROVINCE as byggGNR,
         T9.THOROUGHFARE as byggBNR,
         T15.DESCRIPTOR as notater,
         T8.NAME as FP,
         T8.ROW_ID AS FP_ROW_ID,
         T8.OU_NUM_1 as FP_Reskontro,
         T8.X_AX_INTEGRATION_ID,
         T15.LAST_UPD,
         T15.CREATED,
         T15.LAST_UPD_BY,
         T15.ROW_ID as BYGG_ROW_ID,
         T15.LATITUDE,
         T15.LONGITUDE,
         T15.X_GK_ADDR_ALIAS as ByggAlias
    FROM SIEBEL.S_PRI_LST      T1,
         SIEBEL.S_CONTACT      T2,
         SIEBEL.S_CONTACT      T3,
         SIEBEL.S_ORG_EXT      T4,
         SIEBEL.S_ADDR_PER     T5,
         SIEBEL.S_PARTY        T6,
         SIEBEL.S_PRI_LST      T7,
         SIEBEL.S_ORG_EXT      T8,
         SIEBEL.S_ADDR_PER_CUTX T9,
         SIEBEL.S_POSTN        T10,
         SIEBEL.S_ORG_EXT      T11,
         SIEBEL.S_CON_ADDR     T12,
         SIEBEL.S_ORG_EXT      T13,
         SIEBEL.S_CONTACT      T14,
         SIEBEL.S_ADDR_PER     T15
   WHERE     T11.CURR_RATE_LST_ID = T1.ROW_ID(+)
         AND T10.OU_ID = T4.ROW_ID(+)
         AND T15.BILLACCT_ID = T8.ROW_ID(+)
         AND T15.X_OWNER_PER_ID = T2.ROW_ID(+)
         AND T8.PR_ADDR_ID = T5.ROW_ID(+)
         AND T8.PR_CON_ID = T14.PAR_ROW_ID(+)
         AND T11.CURR_PRI_LST_ID = T7.ROW_ID(+)
         AND T2.PR_HELD_POSTN_ID = T10.ROW_ID(+)
         AND T8.MASTER_OU_ID = T11.PAR_ROW_ID(+)
         AND T15.ROW_ID = T9.PAR_ROW_ID(+)
         AND T15.PER_ID = T3.ROW_ID(+)
         AND T15.BILLACCT_ID = T12.ACCNT_ID(+)
         AND T15.ROW_ID = T12.ADDR_PER_ID(+)
         AND T15.BILLACCT_ID = T6.ROW_ID(+)
         AND T15.BILLACCT_ID = T13.PAR_ROW_ID(+)
         AND (T15.PREMISE_FLG = 'Y' AND T15.X_GK_INACTIVE_FLG != 'Y')
        -- AND (NLS_UPPER (T15.COUNTRY, 'NLS_SORT=GENERIC_BASELETTER') LIKE
       --           NLS_UPPER ( 'Norge', 'NLS_SORT=GENERIC_BASELETTER'))
                 -- and T15.Row_ID = '1-83XPWM'
                 ) a,(
         SELECT /*+ ALL_ROWS */ distinct  
         count(*) as antall,max(T26.Created) as Created,
         T26.PER_ADDR_ID as BYGG_PER_ADDR_ID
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
         AND (    (    T26.PAR_ASSET_ID IS NULL
                   AND (T26.STATUS_CD NOT IN ( 'Liqudated') OR T26.STATUS_CD IS NULL))
              AND (T4.VER_NUM = 1))
         --AND (T26.PER_ADDR_ID = '1-83XPWM')
         group by T26.PER_ADDR_ID
         ) b
         where b.BYGG_PER_ADDR_ID(+) = a.BYGG_ROW_ID
          and a.byggrow  like '" + rad.BYGGID + @"'
          order by a.ByggAddr,a.ByggCity";

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        int antallOrdinal = reader.GetOrdinal("AntallSystem");

                        var bygg = new ByggDto()
                        {
                            ByggAddr = DbString(reader, "byggaddr"),
                            ByggCity = DbString(reader, "byggcity"),
                            ByggZipcode = DbString(reader, "byggzipcode"),
                            ByggCountry = DbString(reader, "byggcountry"),
                            ByggCountryCode = GetByggCountryCode(DbString(reader, "byggcountry")),
                            ByggKategori = DbString(reader, "byggkategori"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            FP_RowId = DbString(reader, "FP_ROW_ID"),
                            FP_Reskontro = DbString(reader, "FP_Reskontro"),
                            Latitude = DbNullableDecimal(reader, "LATITUDE"),
                            Longitude = DbNullableDecimal(reader, "LONGITUDE"),
                            AntallSystem = DbNullableInt(reader, antallOrdinal),
                            CreateSystem = DbNullableDate(reader, "CreateSystem")
                        };


                        result.Add(bygg);

                    }

                }
            }

            return result;
        }

        public static List<ByggDto> GetByggNOfromOracleByAvtale(OracleConnection connection, Domain.Models.AvtaleRow rad)
        {
            var result = new List<ByggDto>();
            string agreementId = rad.AVTALEID;

            using (var cmd = connection.CreateCommand())
            {

                string sql = @"SELECT
                                        address.ROW_ID             AS BYGG_ROW_ID,
                                        address.ADDR               AS byggaddr,
                                        address.CITY               AS byggcity,
                                        address.ZIPCODE            AS byggzipcode,
                                        address.COUNTRY            AS byggcountry,
                                        address_ext.PREMISE_TYPE_CD AS byggkategori,
                                        account.ROW_ID             AS FP_ROW_ID,
                                        account.OU_NUM_1           AS FP_Reskontro,
                                        address.LATITUDE,
                                        address.LONGITUDE
                                    FROM SIEBEL.S_ADDR_PER address
                                    LEFT JOIN SIEBEL.S_ADDR_PER_CUTX address_ext ON address_ext.PAR_ROW_ID = address.ROW_ID
                                    LEFT JOIN SIEBEL.S_ORG_EXT account ON account.ROW_ID = address.BILLACCT_ID
                                    WHERE address.ROW_ID = '" + rad.BYGGID + @"'";

                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var bygg = new ByggDto()
                        {
                            ByggAddr = DbString(reader, "byggaddr"),
                            ByggCity = DbString(reader, "byggcity"),
                            ByggZipcode = DbString(reader, "byggzipcode"),
                            ByggCountry = DbString(reader, "byggcountry"),
                            ByggCountryCode = GetByggCountryCode(DbString(reader, "byggcountry")),
                            ByggKategori = DbString(reader, "byggkategori"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            FP_RowId = DbString(reader, "FP_ROW_ID"),
                            FP_Reskontro = DbString(reader, "FP_Reskontro"),
                            Latitude = DbNullableDecimal(reader, "LATITUDE"),
                            Longitude = DbNullableDecimal(reader, "LONGITUDE")
                        };

                        result.Add(bygg);
                    }

                }
            }

            return result;
        }

        public static List<ByggDto> GetByggNOfromOracleByAddress(OracleConnection connection, string streetaddress, string postalcode, string city)
        {
            var result = new List<ByggDto>();

            using (var cmd = connection.CreateCommand())
            {

                string sql = @"SELECT
                                        address.ROW_ID             AS BYGG_ROW_ID,
                                        address.ADDR               AS byggaddr,
                                        address.CITY               AS byggcity,
                                        address.ZIPCODE            AS byggzipcode,
                                        address.COUNTRY            AS byggcountry,
                                        address_ext.PREMISE_TYPE_CD AS byggkategori,
                                        account.ROW_ID             AS FP_ROW_ID,
                                        account.OU_NUM_1           AS FP_Reskontro,
                                        address.LATITUDE,
                                        address.LONGITUDE
                                    FROM SIEBEL.S_ADDR_PER address
                                    LEFT JOIN SIEBEL.S_ADDR_PER_CUTX address_ext ON address_ext.PAR_ROW_ID = address.ROW_ID
                                    LEFT JOIN SIEBEL.S_ORG_EXT account ON account.ROW_ID = address.BILLACCT_ID
                                    WHERE Replace(address.ADDR, '''', '') = '" + streetaddress.Replace("'", "") + @"' 
                                    AND address.ZIPCODE = '" + postalcode + @"' 
                                    AND address.CITY = '" + city + @"'";

                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var bygg = new ByggDto()
                        {
                            ByggAddr = DbString(reader, "byggaddr"),
                            ByggCity = DbString(reader, "byggcity"),
                            ByggZipcode = DbString(reader, "byggzipcode"),
                            ByggCountry = DbString(reader, "byggcountry"),
                            ByggCountryCode = GetByggCountryCode(DbString(reader, "byggcountry")),
                            ByggKategori = DbString(reader, "byggkategori"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            FP_RowId = DbString(reader, "FP_ROW_ID"),
                            FP_Reskontro = DbString(reader, "FP_Reskontro"),
                            Latitude = DbNullableDecimal(reader, "LATITUDE"),
                            Longitude = DbNullableDecimal(reader, "LONGITUDE")
                        };

                        result.Add(bygg);
                    }

                }
            }

            return result;
        }

        public static List<ByggDto> GetByggNOfromOracleByByggId(OracleConnection connection, string byggId)
        {
            List<ByggDto> bygg = new List<ByggDto>();

            if(string.IsNullOrEmpty(byggId))
            {
                return null;
            }

            using (var cmd = connection.CreateCommand())
            {

                string sql = @"SELECT
                                        address.ROW_ID             AS BYGG_ROW_ID,
                                        address.ADDR               AS byggaddr,
                                        address.CITY               AS byggcity,
                                        address.ZIPCODE            AS byggzipcode,
                                        address.COUNTRY            AS byggcountry,
                                        address_ext.PREMISE_TYPE_CD AS byggkategori,
                                        account.ROW_ID             AS FP_ROW_ID,
                                        account.OU_NUM_1           AS FP_Reskontro,
                                        address.LATITUDE,
                                        address.LONGITUDE
                                    FROM SIEBEL.S_ADDR_PER address
                                    LEFT JOIN SIEBEL.S_ADDR_PER_CUTX address_ext ON address_ext.PAR_ROW_ID = address.ROW_ID
                                    LEFT JOIN SIEBEL.S_ORG_EXT account ON account.ROW_ID = address.BILLACCT_ID
                                    WHERE address.ROW_ID = '" + byggId + @"'";

                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        bygg.Add(new ByggDto()
                        {
                            ByggAddr = DbString(reader, "byggaddr"),
                            ByggCity = DbString(reader, "byggcity"),
                            ByggZipcode = DbString(reader, "byggzipcode"),
                            ByggCountry = DbString(reader, "byggcountry"),
                            ByggCountryCode = GetByggCountryCode(DbString(reader, "byggcountry")),
                            ByggKategori = DbString(reader, "byggkategori"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            FP_RowId = DbString(reader, "FP_ROW_ID"),
                            FP_Reskontro = DbString(reader, "FP_Reskontro"),
                            Latitude = DbNullableDecimal(reader, "LATITUDE"),
                            Longitude = DbNullableDecimal(reader, "LONGITUDE")
                        });
                    }

                }
            }

            return bygg;
        }

        public static List<ByggDto> GetByggNOfromOracleById(OracleConnection connection, string byggID)
        {

            var result = new List<ByggDto>();

            using (var cmd = connection.CreateCommand())
            {

                cmd.CommandText = @"select a.*,b.antall as AntallSystem,b.Created As CreateSystem from 
  (SELECT 
         T15.ROW_ID as ByggRow,
         T15.ADDR as byggaddr,
         T15.CITY as byggcity,
         T15.ZIPCODE as byggzipcode,
         T15.COUNTY as byggcounty,
         T15.COUNTRY as byggcountry,
         T9.SQR_FEET as byggareal,
         T9.PREMISE_TYPE_CD as Byggkategori,
         T15.GEOCD_VALID_FLG as ByggGeo,
         T4.NAME as ByggKontakt_DepName,
         T4.DEPT_NUM Byggkontakt_depNo,
         T2.LOGIN as ByggKontakt,
         T9.PROVINCE as byggGNR,
         T9.THOROUGHFARE as byggBNR,
         T15.DESCRIPTOR as notater,
         T8.NAME as FP,
         T8.ROW_ID AS FP_ROW_ID,
         T8.OU_NUM_1 as FP_Reskontro,
         T8.X_AX_INTEGRATION_ID,
         T15.LAST_UPD,
         T15.CREATED,
         T15.LAST_UPD_BY,
         T15.ROW_ID as BYGG_ROW_ID,
         T15.LATITUDE,
         T15.LONGITUDE,
         T15.X_GK_ADDR_ALIAS as ByggAlias
    FROM SIEBEL.S_PRI_LST      T1,
         SIEBEL.S_CONTACT      T2,
         SIEBEL.S_CONTACT      T3,
         SIEBEL.S_ORG_EXT      T4,
         SIEBEL.S_ADDR_PER     T5,
         SIEBEL.S_PARTY        T6,
         SIEBEL.S_PRI_LST      T7,
         SIEBEL.S_ORG_EXT      T8,
         SIEBEL.S_ADDR_PER_CUTX T9,
         SIEBEL.S_POSTN        T10,
         SIEBEL.S_ORG_EXT      T11,
         SIEBEL.S_CON_ADDR     T12,
         SIEBEL.S_ORG_EXT      T13,
         SIEBEL.S_CONTACT      T14,
         SIEBEL.S_ADDR_PER     T15
   WHERE     T11.CURR_RATE_LST_ID = T1.ROW_ID(+)
         AND T10.OU_ID = T4.ROW_ID(+)
         AND T15.BILLACCT_ID = T8.ROW_ID(+)
         AND T15.X_OWNER_PER_ID = T2.ROW_ID(+)
         AND T8.PR_ADDR_ID = T5.ROW_ID(+)
         AND T8.PR_CON_ID = T14.PAR_ROW_ID(+)
         AND T11.CURR_PRI_LST_ID = T7.ROW_ID(+)
         AND T2.PR_HELD_POSTN_ID = T10.ROW_ID(+)
         AND T8.MASTER_OU_ID = T11.PAR_ROW_ID(+)
         AND T15.ROW_ID = T9.PAR_ROW_ID(+)
         AND T15.PER_ID = T3.ROW_ID(+)
         AND T15.BILLACCT_ID = T12.ACCNT_ID(+)
         AND T15.ROW_ID = T12.ADDR_PER_ID(+)
         AND T15.BILLACCT_ID = T6.ROW_ID(+)
         AND T15.BILLACCT_ID = T13.PAR_ROW_ID(+)
         AND (T15.PREMISE_FLG = 'Y' AND T15.X_GK_INACTIVE_FLG != 'Y')
        -- AND (NLS_UPPER (T15.COUNTRY, 'NLS_SORT=GENERIC_BASELETTER') LIKE
       --           NLS_UPPER ( 'Norge', 'NLS_SORT=GENERIC_BASELETTER'))
                 -- and T15.Row_ID = '1-83XPWM'
                 ) a,(
         SELECT /*+ ALL_ROWS */ distinct  
         count(*) as antall,max(T26.Created) as Created,
         T26.PER_ADDR_ID as BYGG_PER_ADDR_ID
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
         AND (    (    T26.PAR_ASSET_ID IS NULL
                   AND (T26.STATUS_CD NOT IN ( 'Liqudated') OR T26.STATUS_CD IS NULL))
              AND (T4.VER_NUM = 1))
         --AND (T26.PER_ADDR_ID = '1-83XPWM')
         group by T26.PER_ADDR_ID
         ) b
         where b.BYGG_PER_ADDR_ID(+) = a.BYGG_ROW_ID
          and a.byggrow  like '" + byggID + @"'
         order by a.ByggAddr,a.ByggCity";

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        int antallOrdinal = reader.GetOrdinal("AntallSystem");

                        var bygg = new ByggDto()
                        {
                            ByggAddr = DbString(reader, "byggaddr"),
                            ByggCity = DbString(reader, "byggcity"),
                            ByggZipcode = DbString(reader, "byggzipcode"),
                            ByggCountry = DbString(reader, "byggcountry"),
                            ByggCountryCode = GetByggCountryCode(DbString(reader, "byggcountry")),
                            ByggKategori = DbString(reader, "byggkategori"),
                            ByggRowId = DbString(reader, "BYGG_ROW_ID"),
                            FP_RowId = DbString(reader, "FP_ROW_ID"),
                            FP_Reskontro = DbString(reader, "FP_Reskontro"),
                            Latitude = DbNullableDecimal(reader, "LATITUDE"),
                            Longitude = DbNullableDecimal(reader, "LONGITUDE"),
                            AntallSystem = DbNullableInt(reader, antallOrdinal),
                            CreateSystem = DbNullableDate(reader, "CreateSystem")
                        };


                        result.Add(bygg);

                    }

                }
            }

            return result;

        }
        private static string DbString(IDataRecord reader, string col)
        {
            int ord = reader.GetOrdinal(col);
            if (reader.IsDBNull(ord))
                return null;
            string s = Convert.ToString(reader.GetValue(ord));
            if (string.IsNullOrWhiteSpace(s))
                return null;
            return s.Trim();
        }

        private static decimal? DbNullableDecimal(IDataRecord reader, string col)
        {
            int ord = reader.GetOrdinal(col);
            if (reader.IsDBNull(ord))
                return default;

            var v = reader.GetValue(ord);

            // SQLite kan gi Double / Int64 / String avhengig av hvordan feltet er lagret
            if (v is decimal)
                return (decimal)v;
            if (v is double)
                return (decimal)(double)v;
            if (v is float)
                return (decimal)(float)v;
            if (v is int)
                return (int)v;
            if (v is long)
                return (long)v;

            string s = Convert.ToString(v);
            decimal d;
            if (decimal.TryParse(s, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d))
            {
                return d;
            }
            if (decimal.TryParse(s, out d))
            {
                return d;
            }

            return default;
        }

        private static DateTime? DbNullableDate(IDataRecord reader, string col)
        {
            int ord = reader.GetOrdinal(col);
            if (reader.IsDBNull(ord))
                return default;

            var v = reader.GetValue(ord);

            if (v is DateTime)
                return (DateTime)v;

            string s = Convert.ToString(v);
            DateTime dt;

            // prøv både invariant og lokal
            if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeLocal, out dt))
            {
                return dt;
            }
            if (DateTime.TryParse(s, out dt))
            {
                return dt;
            }

            return default;
        }

        private static int? DbNullableInt(IDataRecord reader, object colOrOrdinal)
        {
            int ord = colOrOrdinal is int ? Conversions.ToInteger(colOrOrdinal) : reader.GetOrdinal(Conversions.ToString(colOrOrdinal));

            if (reader.IsDBNull(ord))
                return default;
            return Convert.ToInt32(reader.GetValue(ord));
        }

        public static List<ByggDto> GetByggNOfromOracle(OracleConnection connection)
        {

            var result = new List<ByggDto>();

            using (var cmd = connection.CreateCommand())
            {

                cmd.CommandText = @"select a.*,b.antall as AntallSystem,b.Created As CreateSystem from 
  (SELECT 
         T15.ADDR as byggaddr,
         T15.CITY as byggcity,
         T15.ZIPCODE as byggzipcode,
         T15.COUNTY as byggcounty,
         T15.COUNTRY as byggcountry,
         T9.SQR_FEET as byggareal,
         T9.PREMISE_TYPE_CD as Byggkategori,
         T15.GEOCD_VALID_FLG as ByggGeo,
         T4.NAME as ByggKontakt_DepName,
         T4.DEPT_NUM Byggkontakt_depNo,
         T2.LOGIN as ByggKontakt,
         T9.PROVINCE as byggGNR,
         T9.THOROUGHFARE as byggBNR,
         T15.DESCRIPTOR as notater,
         T8.NAME as FP,
         T8.ROW_ID AS FP_ROW_ID,
         T8.OU_NUM_1 as FP_Reskontro,
         T8.X_AX_INTEGRATION_ID,
         T15.LAST_UPD,
         T15.CREATED,
         T15.LAST_UPD_BY,
         T15.ROW_ID as BYGG_ROW_ID,
         T15.LATITUDE,
         T15.LONGITUDE,
         T15.X_GK_ADDR_ALIAS as ByggAlias
    FROM SIEBEL.S_PRI_LST      T1,
         SIEBEL.S_CONTACT      T2,
         SIEBEL.S_CONTACT      T3,
         SIEBEL.S_ORG_EXT      T4,
         SIEBEL.S_ADDR_PER     T5,
         SIEBEL.S_PARTY        T6,
         SIEBEL.S_PRI_LST      T7,
         SIEBEL.S_ORG_EXT      T8,
         SIEBEL.S_ADDR_PER_CUTX T9,
         SIEBEL.S_POSTN        T10,
         SIEBEL.S_ORG_EXT      T11,
         SIEBEL.S_CON_ADDR     T12,
         SIEBEL.S_ORG_EXT      T13,
         SIEBEL.S_CONTACT      T14,
         SIEBEL.S_ADDR_PER     T15
   WHERE     T11.CURR_RATE_LST_ID = T1.ROW_ID(+)
         AND T10.OU_ID = T4.ROW_ID(+)
         AND T15.BILLACCT_ID = T8.ROW_ID(+)
         AND T15.X_OWNER_PER_ID = T2.ROW_ID(+)
         AND T8.PR_ADDR_ID = T5.ROW_ID(+)
         AND T8.PR_CON_ID = T14.PAR_ROW_ID(+)
         AND T11.CURR_PRI_LST_ID = T7.ROW_ID(+)
         AND T2.PR_HELD_POSTN_ID = T10.ROW_ID(+)
         AND T8.MASTER_OU_ID = T11.PAR_ROW_ID(+)
         AND T15.ROW_ID = T9.PAR_ROW_ID(+)
         AND T15.PER_ID = T3.ROW_ID(+)
         AND T15.BILLACCT_ID = T12.ACCNT_ID(+)
         AND T15.ROW_ID = T12.ADDR_PER_ID(+)
         AND T15.BILLACCT_ID = T6.ROW_ID(+)
         AND T15.BILLACCT_ID = T13.PAR_ROW_ID(+)
         AND (T15.PREMISE_FLG = 'Y' AND T15.X_GK_INACTIVE_FLG != 'Y')
         AND (NLS_UPPER (T15.COUNTRY, 'NLS_SORT=GENERIC_BASELETTER') LIKE
                  NLS_UPPER ( 'Norge', 'NLS_SORT=GENERIC_BASELETTER'))
                 -- and T15.Row_ID = '1-83XPWM'
                 ) a,(
         SELECT /*+ ALL_ROWS */ distinct  
         count(*) as antall,max(T26.Created) as Created,
         T26.PER_ADDR_ID as BYGG_PER_ADDR_ID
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
         AND (    (    T26.PAR_ASSET_ID IS NULL
                   AND (T26.STATUS_CD NOT IN ( 'Liqudated') OR T26.STATUS_CD IS NULL))
              AND (T4.VER_NUM = 1))
         group by T26.PER_ADDR_ID
         ) b
         where b.BYGG_PER_ADDR_ID = a.BYGG_ROW_ID
         order by a.ByggAddr,a.ByggCity";

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        int antallOrdinal = reader.GetOrdinal("AntallSystem");

                        var bygg = new ByggDto()
                        {
                            ByggAddr = reader["byggaddr"].ToString(),
                            ByggCity = reader["byggcity"].ToString(),
                            ByggZipcode = reader["byggzipcode"].ToString(),
                            ByggCountry = reader["byggcountry"].ToString(),
                            ByggCountryCode = GetByggCountryCode(reader["byggcountry"].ToString()),
                            ByggKategori = reader["Byggkategori"].ToString(),
                            ByggRowId = reader["BYGG_ROW_ID"].ToString(),
                            FP_RowId = reader["FP_ROW_ID"].ToString(),
                            FP_Reskontro = reader["FP_Reskontro"].ToString(),
                            Latitude = reader["LATITUDE"] is DBNull ? default : (decimal?)reader["LATITUDE"],
                            Longitude = reader["LONGITUDE"] is DBNull ? default : (decimal?)reader["LONGITUDE"],
                            AntallSystem = reader.IsDBNull(antallOrdinal) ? default(int?) : Convert.ToInt32(reader.GetValue(antallOrdinal)),
                            CreateSystem = reader["CreateSystem"] is DBNull ? default : (DateTime?)reader["CreateSystem"]
                        };

                        result.Add(bygg);

                    }

                }
            }

            return result;

        }

        public static List<ByggDto> GetByggNOfromOracleForAktiveAvtaler(OracleConnection connection)
        {

            var result = new List<ByggDto>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = @"SELECT distinct
                                    A.ADDR                AS ByggAddr,   
                                    A.CITY                AS ByggCity,   
                                    A.ZIPCODE             AS ByggZipcode,
                                    A.COUNTY              AS ByggCounty,
                                    A.COUNTRY             AS ByggCountry,
                                    A.GEOCD_VALID_FLG     AS ByggGeo,
                                    A.DESCRIPTOR          AS Notater,
                                    A.ROW_ID              AS BYGG_ROW_ID,
                                    A.LATITUDE,
                                    A.LONGITUDE,
                                    A.X_GK_ADDR_ALIAS     AS ByggAlias,
                                    A.LAST_UPD,
                                    A.CREATED,
                                    A.LAST_UPD_BY
                                    FROM SIEBEL.s_doc_agree D
                                    JOIN SIEBEL.S_ADDR_PER A on d.ship_to_addr_id = A.row_id
                                    WHERE D.BU_ID = '1-1SUL'
                                    AND UPPER(d.stat_cd) = 'ACTIVE'
                                    ORDER BY A.ADDR";

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        var bygg = new ByggDto()
                        {
                            ByggAddr = reader["byggaddr"].ToString(),
                            ByggCity = reader["byggcity"].ToString(),
                            ByggZipcode = reader["byggzipcode"].ToString(),
                            ByggCountry = reader["byggcountry"].ToString(),
                            ByggCountryCode = GetByggCountryCode(reader["byggcountry"].ToString()),
                            //ByggKategori = reader["Byggkategori"].ToString(),
                            ByggRowId = reader["BYGG_ROW_ID"].ToString(),
                            //FP_RowId = reader["FP_ROW_ID"].ToString(),
                            //FP_Reskontro = reader["FP_Reskontro"].ToString(),
                            Latitude = reader["LATITUDE"] is DBNull ? default : (decimal?)reader["LATITUDE"],
                            Longitude = reader["LONGITUDE"] is DBNull ? default : (decimal?)reader["LONGITUDE"],
                            Created = reader["CREATED"] is DBNull ? default : (DateTime?)reader["CREATED"]
                        };

                        result.Add(bygg);
                    }

                }
            }
            return result;
        }

        private readonly static HttpClient client = new HttpClient();
        public async static Task<bool> CheckLocationType(string apiUrl, string sfToken, string ocpKey, string locationId, string expectedLocationType)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                string soql = $"SELECT Id, LocationType FROM Location WHERE Id = '{locationId}'";

                string url = apiUrl + "/query?q=" + Uri.EscapeDataString(soql);

                var resp = await client.GetAsync(url);

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception("Salesforce query failed");
                }

                string json = await resp.Content.ReadAsStringAsync();
                var obj = JObject.Parse(json);

                if (obj["totalSize"].ToObject<int>() == 0)
                {
                    return false; // finnes ikke
                }

                var rec = obj["records"][0];

                string sfLocationType = rec["LocationType"]?.ToString();

                // sammenlign
                return string.Equals(sfLocationType, expectedLocationType, StringComparison.OrdinalIgnoreCase);

            }

        }
        public static string GetByggCategoryName(string value)
        {

            if (value is null)
            {
                return null;
            }

            switch (value ?? "")
            {

                case "0 - Bolig":
                    {
                        return "Residential";
                    }

                case "1 - Kontorbygg":
                    {
                        return "Office";
                    }

                case "2 - Forretningsbygg":
                    {
                        return "Commercial";
                    }

                case "3 - Undervisning":
                    {
                        return "Education";
                    }

                case "4 - Helse":
                    {
                        return "Health";
                    }

                case "5 - Hotell/Restaurant":
                    {
                        return "HotelRestaurant";
                    }

                case "6 - Industri":
                    {
                        return "Industry";
                    }

                case "7 - Idrettsanlegg":
                    {
                        return "SportsFacility";
                    }

                case "8 - Fjellanlegg":
                    {
                        return "MountainFacility";
                    }

                case "9 - Annet":
                    {
                        return "Other";
                    }

                case "10 - Offshore":
                    {
                        return "Offshore";
                    }

                default:
                    {
                        return "Other";
                    }

            }

        }

        public async static Task<CompositeResponse> PostBuildingAsync(string sfToken, ByggDto @record, string buildOwnerId, string ocpKey, string envurl)
        {

            string url = envurl + "/salesforce/v1/composite";

            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);

            var payload = new
            {
                compositeRequest = new object[] {
                new
                    {
                    @method = "GET",
                    url = $"/services/data/v62.0/query/?q=SELECT+id+FROM+User+WHERE+id='{buildOwnerId}'",
                    referenceId = "refOwner"
                },
                new
                    {
                    @method = "POST",
                    url = "/services/data/v62.0/sobjects/Location",
                    referenceId = "refLocation",
                    body = new
                        {
                        Name = @record.ByggAddr + ", " + @record.ByggZipcode + " " + @record.ByggCity,
                        LocationType = GetByggCategoryName(@record.ByggKategori),
                        Address__CountryCode__s = @record.ByggCountryCode,
                        Address__Street__s = @record.ByggAddr,
                        Address__PostalCode__s = @record.ByggZipcode,
                        Address__City__s = @record.ByggCity,
                        IsActive__c = true,
                        RecordTypeID = "012Sh000003G1PpIAK",
                        OwnerId = "@{refOwner.records[0].Id}"
                    }
                }
            }
            };

            string json = System.Text.Json.JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await client.PostAsync(url, content);
            string responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(responseBody);
            }

            return System.Text.Json.JsonSerializer.Deserialize<CompositeResponse>(responseBody);

        }
        public static string EnsureLocationType(string accessToken, string apiUrl, string ocpKey, string locationId, string newLocationType)
        {

            string currentType = GetLocationType(accessToken, apiUrl, ocpKey, locationId);

            if ((currentType ?? "") == (newLocationType ?? ""))
            {
                return "No Change"; // ingen endring
            }

            return PatchLocationType(accessToken, apiUrl, ocpKey, locationId, newLocationType);

        }
        public static string GetLocationType(string accessToken, string apiUrl, string ocpKey, string locationId)
        {

            string soql = $"SELECT LocationType FROM Location WHERE Id='{locationId}'";

            string url = $"{apiUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);

                if (doc["records"].Count() == 0)
                {
                    return null;
                }

                return doc["records"][0]["LocationType"]?.ToString();

            }

        }
        public static string GetLocationExternalID(string accessToken, string apiUrl, string ocpKey, string locationId)
        {

            string soql = $"SELECT ExternalID__c FROM Location WHERE Id='{locationId}'";

            string url = $"{apiUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.GetAsync(url).GetAwaiter().GetResult();

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JObject.Parse(json);

                if (doc["records"].Count() == 0)
                {
                    return null;
                }

                return doc["records"][0]["ExternalID__c"]?.ToString();

            }

        }
        public static string PatchLocationType(string accessToken, string apiUrl, string ocpKey, string locationId, string locationType)
        {

            string body = JsonConvert.SerializeObject(new { LocationType = locationType });

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

                var resp = client.PatchAsync($"{apiUrl}/salesforce/v1/sobjects/Location/{locationId}", new StringContent(body, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                return resp.StatusCode.ToString();

            }

        }




        public class CompositeResponse
        {
            public List<CompositeItem> compositeResponse { get; set; }
        }

        public class CompositeItem
        {
            public JsonElement body { get; set; }
            public int httpStatusCode { get; set; }
            public string referenceId { get; set; }
        }

        private static bool ShouldCreateBygg(SqlConnection conn, string rowId, string accountId = null)
        {
            const string sql = @"SELECT TOP (1) bygg_sf_id, accountid
                                 FROM tbl_sf_Bygg
                                 WHERE bygg_row_id = @bygg_row_id";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(rowId) ? global::System.DBNull.Value : rowId);

                using var reader = cmd.ExecuteReader();

                // Hvis bygget ikke finnes → skal opprettes
                if (!reader.Read())
                {
                    return true;
                }

                string sfId = reader.IsDBNull(0) ? null : reader.GetString(0);
                // Hvis tom eller ikke starter med 131 → skal opprettes
                if (string.IsNullOrEmpty(sfId) || !sfId.StartsWith("131"))
                {
                    return true;
                }

                //Om accountId er oppgitt, sjekk om den eksisterende accountId er forskjellig fra den nye. Hvis de er forskjellige, oppdater accountId i databasen.
                string existingAccountId = reader.IsDBNull(1) ? null : reader.GetString(1);

                //DUMMY account: '001Sh00000g69YPIAY'
                if (!string.IsNullOrEmpty(accountId) && !string.Equals(existingAccountId, accountId, StringComparison.Ordinal) && existingAccountId == "001Sh00000g69YPIAY")
                {
                    reader.Close();

                    using var updateCommand = new SqlCommand(@"UPDATE tbl_sf_Bygg
                                                               SET accountid = @accountid
                                                               WHERE bygg_row_id = @bygg_row_id", conn);
                    updateCommand.Parameters.AddWithValue("@accountid", accountId);
                    updateCommand.Parameters.AddWithValue("@bygg_row_id", string.IsNullOrEmpty(rowId) ? global::System.DBNull.Value : rowId);
                    updateCommand.ExecuteNonQuery();
                }
                else
                {
                    reader.Close();
                }
                // Starter med 131 → skal IKKE opprettes
                return false;
            }
        }

        private static bool ShouldCreateBygg2(SqlConnection conn, ByggDto sfRow)
        {

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"SELECT TOP(1) bygg_sf_id
                                    FROM tbl_sf_Bygg
                                    WHERE bygg_sf_id = @bygg_sf_id
                                       OR(@StreetAddress IS NOT NULL AND concat(@StreetAddress, '|', @City) = concat(StreetName, '|', City))
                                    ORDER BY CASE WHEN bygg_sf_id = @bygg_sf_id THEN 0 ELSE 1 END";
                cmd.Parameters.AddWithValue("@bygg_sf_id", sfRow.ByggRowId);
                cmd.Parameters.AddWithValue("@StreetAddress", DbValue(sfRow.ByggAddr));
                cmd.Parameters.AddWithValue("@City", DbValue(sfRow.ByggCity));

                var result = cmd.ExecuteScalar();

                // Hvis bygget ikke finnes → skal opprettes
                if (result is null || ReferenceEquals(result, DBNull.Value))
                {
                    return true;
                }

                string sfId = result.ToString();

                // Hvis tom eller ikke starter med 131 → skal opprettes
                if (string.IsNullOrEmpty(sfId) || !sfId.StartsWith("131"))
                {
                    return true;
                }

                // Starter med 131 → skal IKKE opprettes
                return false;

            }
        }

        public static object fixBuilding(SqlConnection sqliteConn, OracleConnection oracleConn, string sfToken, string ocpKey, string envurl)
        {
            var byggliste = GetByggNOfromOracle(oracleConn);
            foreach (var Bygg in byggliste)
            {
                var Bygget = GetByggRecord(sqliteConn, Bygg.ByggRowId);
                if (Bygget is null)
                {
                }
                // LogHelper.WriteLine(" Bygg: " & Bygg.ByggAddr & ", " & Bygg.ByggZipcode & " " & Bygg.ByggCity & " is not created")
                else
                {
                    Console.Write(" Bygg: " + Bygg.ByggAddr + ", " + Bygg.ByggZipcode + " " + Bygg.ByggCity + " ");
                    string locationType = GetByggCategoryName(Bygg.ByggKategori);
                    string svar = EnsureLocationType(sfToken, envurl, ocpKey, Bygget.ByggSfId, locationType);
                    if (svar != "No Change")
                    {
                        LogHelper.WriteLine($" Updated ({svar})");
                    }
                    else
                    {
                        LogHelper.WriteLine(" Not updated");
                    }

                }

            }

            return default;
        }

        public static List<SfContactModule.SfResult> RunByggSyncAsync(SqlConnection sqliteConn, OracleConnection oracleConn, string sfToken, string ocpKey, string envurl, Domain.Models.AvtaleRow rad)
        {

            var byggeneRes = new List<SfContactModule.SfResult>();

            // LogHelper.WriteLine("Henter bygg fra Oracle...")
            var byggliste = new List<ByggDto>();
            if (rad is null)
            {
                byggliste = GetByggNOfromOracle(oracleConn);
            }
            else
            {
                byggliste = GetByggNOfromOracleByAvtale(oracleConn, rad);
            }
            // Dim byggListe = GetByggNOfromOracle(oracleConn)

            // LogHelper.WriteLine($"Antall bygg: {byggliste.Count}")

            // Loghel.WriteLine("Henter accounts fra SQLite...")
            //var accounts = localAccount.GetAccountsByIdPrefix(sqliteConn, "001");
            var account = localAccount.GetAccountsByCustomerNumber(sqliteConn, rad.RESKONTRO);

            // LogHelper.WriteLine($"Antall accounts: {accounts.Count}")

            // Lag rask lookup
            //var accountLookup = accounts.Where(a => a.CustomerID__c == rad.RESKONTRO && !string.IsNullOrEmpty(a.CustomerID__c)).ToDictionary(a => a.CustomerID__c);

            // LogHelper.WriteLine("Starter sync...")

            foreach (var bygg in byggliste)
            {
                var ByggRes = new SfContactModule.SfResult();
                //localAccount.SfAccountLocal account = null;

                if (rad is null)
                {
                    if (new DateTime(2020, 12, 31) is var arg1 && bygg.CreateSystem is { } arg2 && arg2 > arg1)
                    {
                        if (ShouldCreateBygg(sqliteConn, bygg.ByggRowId, account != null ? account.Id : (string)null))
                        {

                            //if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && accountLookup.ContainsKey(bygg.FP_Reskontro))
                            if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && account != null)
                            {

                                //account = accountLookup[bygg.FP_Reskontro];

                            }


                            var svar = UpdateSfByggAsync(sqliteConn, new List<ByggDto>() { bygg }, account, sfToken, ocpKey, envurl);
                            ByggRes.SfId = svar[0].ByggSfID;
                            byggeneRes.Add(ByggRes);
                        }

                        else
                        {
                            var Bygget = new List<string>();
                            var ByggData = GetByggRecord(sqliteConn, bygg.ByggRowId);
                            Bygget.Add(ByggData.ByggSfId.ToString());
                            ByggRes.SfId = ByggData.ByggSfId;
                            byggeneRes.Add(ByggRes);
                            SyncBatchAsync(sqliteConn, Bygget, sfToken, ocpKey, envurl);
                        }
                    }
                }
                else
                {
                    var Billing = localSFContact.GetContactByRowId(sqliteConn, rad.billing_id);
                    var Contact = localSFContact.GetContactByRowId(sqliteConn, rad.contact_id);
                    if (ShouldCreateBygg(sqliteConn, bygg.ByggRowId, account != null ? account.Id : (string)null))
                    {
                        //localAccount.SfAccountLocal account = null;

                        //if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && accountLookup.ContainsKey(bygg.FP_Reskontro))
                        if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && account != null)
                        {

                            //account = accountLookup[bygg.FP_Reskontro];

                        }


                        var Res = UpdateSfByggAsync(sqliteConn, new List<ByggDto>() { bygg }, account, sfToken, ocpKey, envurl);
                        ByggRes.SfId = Res[0].ByggSfID;
                        byggeneRes.Add(ByggRes);
                        if (Billing is not null)
                        {
                            if (string.IsNullOrEmpty(Billing.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Billing.SfContactId, locationId: Res[0].ByggSfID, ocpkey: ocpKey, apiurl: envurl, role: "Invoice", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        if (Contact is not null)
                        {
                            if (string.IsNullOrEmpty(Contact.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Contact.SfContactId, locationId: Res[0].ByggSfID, ocpkey: ocpKey, apiurl: envurl, role: "Building", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();

                                // LogHelper.WriteLine(result.Status)
                                // LogHelper.WriteLine(result.Id)
                            }
                        }
                    }
                    else
                    {
                        // Dim Billing = GetContactByRowId(sqliteConn, rad.billing_id)
                        // Dim Contact = GetContactByRowId(sqliteConn, rad.contact_id)
                        var Bygget = new List<string>();
                        var ByggData = GetByggRecord(sqliteConn, bygg.ByggRowId);
                        ByggRes.SfId = ByggData.ByggSfId;
                        byggeneRes.Add(ByggRes);
                        if (Billing is not null)
                        {
                            if (string.IsNullOrEmpty(Billing.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Billing.SfContactId, locationId: ByggData.ByggSfId, ocpkey: ocpKey, apiurl: envurl, role: "Invoice", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        if (Contact is not null)
                        {
                            if (string.IsNullOrEmpty(Contact.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Contact.SfContactId, locationId: ByggData.ByggSfId, ocpkey: ocpKey, apiurl: envurl, role: "Building", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        Bygget.Add(ByggData.ByggSfId.ToString());
                        SyncBatchAsync(sqliteConn, Bygget, sfToken, ocpKey, envurl);
                    }
                }
            }

            // LogHelper.WriteLine("Sync ferdig.")
            return byggeneRes;
        }
        public static List<SfContactModule.SfResult> RunByggSyncByggIdAsync(SqlConnection sqliteConn, OracleConnection oracleConn, string sfToken, string ocpKey, string envurl, Domain.Models.AvtaleRow rad)
        {

            var byggeneRes = new List<SfContactModule.SfResult>();

            // LogHelper.WriteLine("Henter bygg fra Oracle...")
            var byggliste = new List<ByggDto>();
            if (rad is null)
            {
                byggliste = GetByggNOfromOracle(oracleConn);
            }
            else
            {
                byggliste = GetByggNOfromOracleByAvtale(oracleConn, rad);
            }
            // Dim byggListe = GetByggNOfromOracle(oracleConn)

            // LogHelper.WriteLine($"Antall bygg: {byggliste.Count}")

            // Loghel.WriteLine("Henter accounts fra SQLite...")
            //var accounts = localAccount.GetAccountsByIdPrefix(sqliteConn, "001");
            var account = localAccount.GetAccountsByCustomerNumber(sqliteConn, rad.RESKONTRO);

            // LogHelper.WriteLine($"Antall accounts: {accounts.Count}")

            // Lag rask lookup
            //var accountLookup = accounts.Where(a => a.CustomerID__c == rad.RESKONTRO && !string.IsNullOrEmpty(a.CustomerID__c)).ToDictionary(a => a.CustomerID__c);

            // LogHelper.WriteLine("Starter sync...")

            foreach (var bygg in byggliste)
            {
                var ByggRes = new SfContactModule.SfResult();
                //localAccount.SfAccountLocal account = null;

                if (rad is null)
                {
                    if (new DateTime(2020, 12, 31) is var arg1 && bygg.CreateSystem is { } arg2 && arg2 > arg1)
                    {
                        if (ShouldCreateBygg(sqliteConn, bygg.ByggRowId, account != null ? account.Id : (string)null))
                        {

                            //if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && accountLookup.ContainsKey(bygg.FP_Reskontro))
                            if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && account != null)
                            {

                                //account = accountLookup[bygg.FP_Reskontro];

                            }


                            var svar = UpdateSfByggAsync(sqliteConn, new List<ByggDto>() { bygg }, account, sfToken, ocpKey, envurl);
                            ByggRes.SfId = svar[0].ByggSfID;
                            byggeneRes.Add(ByggRes);
                        }

                        else
                        {
                            var Bygget = new List<string>();
                            var ByggData = GetByggRecord(sqliteConn, bygg.ByggRowId);
                            Bygget.Add(ByggData.ByggSfId.ToString());
                            ByggRes.SfId = ByggData.ByggSfId;
                            byggeneRes.Add(ByggRes);
                            SyncBatchAsync(sqliteConn, Bygget, sfToken, ocpKey, envurl);
                        }
                    }
                }
                else
                {
                    var Billing = localSFContact.GetContactByRowId(sqliteConn, rad.billing_id);
                    var Contact = localSFContact.GetContactByRowId(sqliteConn, rad.contact_id);
                    if (ShouldCreateBygg(sqliteConn, bygg.ByggRowId, account != null ? account.Id : (string)null))
                    {
                        //localAccount.SfAccountLocal account = null;

                        //if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && accountLookup.ContainsKey(bygg.FP_Reskontro))
                        if (!string.IsNullOrEmpty(bygg.FP_Reskontro) && account != null)
                        {

                            //account = accountLookup[bygg.FP_Reskontro];

                        }


                        var Res = UpdateSfByggAsync(sqliteConn, new List<ByggDto>() { bygg }, account, sfToken, ocpKey, envurl);
                        ByggRes.SfId = Res[0].ByggSfID;
                        byggeneRes.Add(ByggRes);
                        if (Billing is not null)
                        {
                            if (string.IsNullOrEmpty(Billing.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Billing.SfContactId, locationId: Res[0].ByggSfID, ocpkey: ocpKey, apiurl: envurl, role: "Invoice", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        if (Contact is not null)
                        {
                            if (string.IsNullOrEmpty(Contact.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Contact.SfContactId, locationId: Res[0].ByggSfID, ocpkey: ocpKey, apiurl: envurl, role: "Building", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();

                                // LogHelper.WriteLine(result.Status)
                                // LogHelper.WriteLine(result.Id)
                            }
                        }
                    }
                    else
                    {
                        // Dim Billing = GetContactByRowId(sqliteConn, rad.billing_id)
                        // Dim Contact = GetContactByRowId(sqliteConn, rad.contact_id)
                        var Bygget = new List<string>();
                        var ByggData = GetByggRecord(sqliteConn, bygg.ByggRowId);
                        ByggRes.SfId = ByggData.ByggSfId;
                        byggeneRes.Add(ByggRes);
                        if (Billing is not null)
                        {
                            if (string.IsNullOrEmpty(Billing.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Billing.SfContactId, locationId: ByggData.ByggSfId, ocpkey: ocpKey, apiurl: envurl, role: "Invoice", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        if (Contact is not null)
                        {
                            if (string.IsNullOrEmpty(Contact.SfContactId) == false)
                            {
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sfToken, contactId: Contact.SfContactId, locationId: ByggData.ByggSfId, ocpkey: ocpKey, apiurl: envurl, role: "Building", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                        }
                        Bygget.Add(ByggData.ByggSfId.ToString());
                        SyncBatchAsync(sqliteConn, Bygget, sfToken, ocpKey, envurl);
                    }
                }
            }

            // LogHelper.WriteLine("Sync ferdig.")
            return byggeneRes;
        }
        public static ResultBygg SkapaNyttByggISalesforce(SqlConnection sqlConn, string sfToken, string ocpKey, string envurl, ByggDto bygg)
        {
            return CreateSalesforceBygg(sqlConn, bygg, sfToken, ocpKey, envurl);
        }

        public static List<SfContactModule.SfResult> RunByggSync_Oppdater_Savnede_Bygg(SqlConnection sqlConn, OracleConnection oracleConn, string sfToken, string ocpKey, string envurl, Domain.Models.AvtaleRow rad)
        {
            var byggeneRes = new List<SfContactModule.SfResult>();

            if(string.IsNullOrEmpty(rad.BYGGID))
            {
                return null;
            }

            var byggliste = GetByggNOfromOracleByAvtale(oracleConn, rad);

            //var account = localAccount.GetAccountsByCustomerNumber(sqlConn, rad.RESKONTRO);

            foreach (var bygg in byggliste)
            {
                var ByggRes = new SfContactModule.SfResult();

                var Res = CreateOrUpdateSfByggAsync(sqlConn, new List<ByggDto>() { bygg }, null, sfToken, ocpKey, envurl);
                if(Res.Count > 0)
                {
                    ByggRes.SfId = Res[0].ByggSfID;
                    byggeneRes.Add(ByggRes);
                }
            }

            return byggeneRes;
        }

        public static void UppdateraTbl_Sf_Bygg_MedOracleData(SqlConnection conn, OracleConnection oracleConn)
        {
            List<JObject> byggListe = Utilities.GetDataFromSqlServer(conn, "SELECT bygg_row_id FROM Tbl_Sf_Bygg where errmsg = 'READ IN AGAIN'");
            foreach (var bygg in byggListe)
            {
                string byggRowId = bygg["bygg_row_id"]?.ToString();
                if (!string.IsNullOrEmpty(byggRowId))
                {
                    ByggDto byggData = GetByggNOfromOracleByByggId(oracleConn, byggRowId).FirstOrDefault();
                    if (byggData != null)
                    {
                        SaveByggRecord(conn, byggData);
                    }
                }
            }
        }

        public static List<SfContactModule.SfResult> RunByggSync_Oppdater_Savnet_Bygg(SqlConnection sqlConn, OracleConnection oracleConn, string sfToken, string ocpKey, string envurl, string byggId)
        {
            var byggeneRes = new List<SfContactModule.SfResult>();

            if (string.IsNullOrEmpty(byggId))
            {
                return null;
            }

            var byggliste = GetByggNOfromOracleByByggId(oracleConn, byggId);

            if(byggliste == null || byggliste.Count == 0)
            {
                LogHelper.WriteLine($"Ingen bygg funnet for ByggId: {byggId}");
                return null;
            }
            else if (byggliste.Count > 1)
            {
                LogHelper.WriteLine($"Flere bygg funnet for ByggId: {byggId}. Antall: {byggliste.Count}");
                return null;
            }

            foreach (var bygg in byggliste)
            {
                var ByggRes = new SfContactModule.SfResult();

                var Res = CreateOrUpdateSfByggAsync(sqlConn, new List<ByggDto>() { bygg }, null, sfToken, ocpKey, envurl);
                ByggRes.SfId = Res[0].ByggSfID;
                byggeneRes.Add(ByggRes);
            }

            return byggeneRes;
        }
        public static object SyncBatchAsync(SqlConnection sqliteConn, List<string> idBatch, string sfToken, string ocpkey, string envUrl)
        {

            string idList = string.Join(",", idBatch.Select(x => $"'{x}'"));

            string soql = $@"SELECT Id, ExternalID__c FROM Location  WHERE Id IN ({idList})";

            string url = envUrl + $"/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";



            string requestUrl = url;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);


                var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();

                response.EnsureSuccessStatusCode();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JsonDocument.Parse(json);

                var records = doc.RootElement.GetProperty("records");

                using (var transaction = sqliteConn.BeginTransaction())
                {

                    foreach (var @record in records.EnumerateArray())
                    {

                        var cmd = new SqlCommand(@"UPDATE tbl_sf_Bygg SET externalid = @externalid, ExternalID__c = @ExternalID__c WHERE bygg_sf_id = @bygg_sf_id", sqliteConn, transaction);

                        string idValue = @record.GetProperty("Id").GetString();
                        string extIdValue = @record.GetProperty("ExternalID__c").GetString();

                        cmd.Parameters.AddWithValue("@bygg_sf_id", string.IsNullOrEmpty(idValue) ? global::System.DBNull.Value : idValue);
                        cmd.Parameters.AddWithValue("@ExternalID__c", string.IsNullOrEmpty(extIdValue) ? global::System.DBNull.Value : extIdValue);
                        cmd.Parameters.AddWithValue("@externalid", string.IsNullOrEmpty(extIdValue) ? global::System.DBNull.Value : extIdValue);
                        // Nullable lat/lon
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }
            }

            return default;
        }
        public static string SyncByggAsync(SqlConnection sqliteConn, string oracle_bygg_id, string sfToken, string ocpkey, string envUrl)
        {
            string soql = $@"SELECT Id, ExternalID__c FROM Location WHERE Id='{oracle_bygg_id}'";

            string url = envUrl + $"/salesforce/v1/query?q={Uri.EscapeDataString(soql)}";



            string requestUrl = url;

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sfToken);


                var response = client.GetAsync(requestUrl).GetAwaiter().GetResult();

                response.EnsureSuccessStatusCode();

                string json = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var doc = JsonDocument.Parse(json);

                var records = doc.RootElement.GetProperty("records");

                string extIdValue = null;

                using (var transaction = sqliteConn.BeginTransaction())
                {

                    foreach (var @record in records.EnumerateArray())
                    {

                        var cmd = new SqlCommand(@"UPDATE tbl_sf_Bygg SET
 ExternalID__c = @ExternalID__c
 WHERE bygg_sf_id = @bygg_sf_id", sqliteConn, transaction);

                        string idValue = @record.GetProperty("Id").GetString();
                        extIdValue = @record.GetProperty("ExternalID__c").GetString();

                        cmd.Parameters.AddWithValue("@bygg_sf_id", string.IsNullOrEmpty(idValue) ? global::System.DBNull.Value : idValue);
                        cmd.Parameters.AddWithValue("@ExternalID__c", string.IsNullOrEmpty(extIdValue) ? global::System.DBNull.Value : extIdValue);
                        // Nullable lat/lon
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }

                return extIdValue;
            }

            return default;
        }

        public class ResultBygg
        {
            public string ByggSfID { get; set; }
            public string ErrMsg { get; set; }

        }
        public static List<ResultBygg> UpdateSfByggAsync(SqlConnection conn, List<ByggDto> oracleRows, localAccount.SfAccountLocal account, string sfToken, string ocpKey, string envurl)
        {
            string buildOwnerId;
            string envStr = "Test";
            if (envurl == "https://gk-api.azure-api.net")
            {
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "PROD";
            }
            else
            {
                // buildOwnerId = "005UB00000Gz6VhYAJ"
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "TEST";
            }
            var byggene = new List<ResultBygg>();
            var byggRes = new ResultBygg();
            foreach (var b in oracleRows)
            {


                LogHelper.WriteLine($" Creating : - {b.ByggAddr} - {b.FP}");

                // Sjekk om allerede finnes
                var existing = GetByggRecord(conn, b.ByggRowId);

                if (existing is not null && !string.IsNullOrEmpty(existing.ByggSfId))
                {
                    // Dim byggRes As ResultBygg = New ResultBygg
                    byggRes.ErrMsg = null;
                    byggRes.ByggSfID = existing.ByggSfId;
                    // Return byggRes
                    byggene.Add(byggRes);
                    continue;
                }



                if (account is null)
                {
                    if (envStr == "TEST")
                    {
                        b.AccountId = "001UB00000XSQ7rYAH";
                        b.ExternalId = "A-030502";
                    }
                    else
                    {
                        b.AccountId = "001Sh00000g69YPIAY";
                        b.ExternalId = "A-013039";
                    }
                }
                // b.ErrMsg = "Account not found"
                // SaveByggRecord(conn, b)
                // Continue For
                else
                {
                    b.AccountId = account.Id;
                    b.ExternalId = account.ExternalID__c;
                }

                try
                {

                    var response = PostBuildingAsync(sfToken, b, buildOwnerId, ocpKey, envurl).GetAwaiter().GetResult();

                    var locationItem = response.compositeResponse.FirstOrDefault(x => x.referenceId == "refLocation");

                    // If locationItem IsNot Nothing Then
                    // Dim id = locationItem.body.GetProperty("id").GetString()
                    // b.ByggSfId = id
                    // End If

                    // b.AccountId = account.Id
                    // b.ExternalId = account.ExternalID__c
                    // b.ErrMsg = Nothing
                    if (locationItem is not null)
                    {

                        // ✅ Sjekk HTTP-status per subrequest
                        if (locationItem.httpStatusCode >= 200 && locationItem.httpStatusCode < 300)
                        {

                            JsonElement idProp;

                            if (locationItem.body.TryGetProperty("id", out idProp))
                            {
                                b.ByggSfId = idProp.GetString();
                                b.ErrMsg = null;
                                byggRes.ByggSfID = b.ByggSfId;
                                byggRes.ErrMsg = null;
                                byggene.Add(byggRes);
                            }
                        }

                        else
                        {
                            // ❌ Salesforce returnerte feil (f.eks 400)
                            string errorMsg = $"SF feil ({locationItem.httpStatusCode})";

                            if (locationItem.body.ValueKind == JsonValueKind.Array && locationItem.body.GetArrayLength() > 0)
                            {

                                var firstError = locationItem.body[0];
                                JsonElement msgProp;

                                if (firstError.TryGetProperty("message", out msgProp))
                                {
                                    errorMsg += ": " + msgProp.GetString();
                                }
                            }

                            b.ErrMsg = errorMsg;
                            byggRes.ByggSfID = null;
                            byggRes.ErrMsg = b.ErrMsg;
                            byggene.Add(byggRes);
                        }
                    }
                    else
                    {
                        b.ErrMsg = "Composite response mangler refLocation";
                    }
                }

                catch (Exception ex)
                {
                    b.ErrMsg = ex.Message;
                }

                SaveByggRecord(conn, b);

            }
            return byggene;
        }

        public static ResultBygg UpdateSfByggAsync2(SqlConnection conn, ByggDto oracleBygg, localAccount.SfAccountLocal account, string sfToken, string ocpKey, string envurl)
        {
            string buildOwnerId;
            string envStr = "Test";
            if (envurl == "https://gk-api.azure-api.net")
            {
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "PROD";
            }
            else
            {
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "TEST";
            }
            var byggene = new List<ResultBygg>();
            var byggRes = new ResultBygg();

            LogHelper.WriteLine($" Creating : - {oracleBygg.ByggAddr} - {oracleBygg.FP}");

            // Sjekk om allerede finnes
            var existing = GetByggRecord(conn, oracleBygg.ByggRowId);

            if (existing is not null && !string.IsNullOrEmpty(existing.ByggSfId))
            {
                byggRes.ErrMsg = null;
                byggRes.ByggSfID = existing.ByggSfId;
                return byggRes;
            }

            if (account is null)
            {
                if (envStr == "TEST")
                {
                    oracleBygg.AccountId = "001UB00000XSQ7rYAH";
                    oracleBygg.ExternalId = "A-030502";
                }
                else
                {
                    oracleBygg.AccountId = "001Sh00000g69YPIAY";
                    oracleBygg.ExternalId = "A-013039";
                }
            }
            else
            {
                oracleBygg.AccountId = account.Id;
                oracleBygg.ExternalId = account.ExternalID__c;
            }

            try
            {
                var response = PostBuildingAsync(sfToken, oracleBygg, buildOwnerId, ocpKey, envurl).GetAwaiter().GetResult();
                var locationItem = response.compositeResponse.FirstOrDefault(x => x.referenceId == "refLocation");

                if (locationItem is not null)
                {
                    if (locationItem.httpStatusCode >= 200 && locationItem.httpStatusCode < 300)
                    {
                        JsonElement idProp;

                        if (locationItem.body.TryGetProperty("id", out idProp))
                        {
                            oracleBygg.ByggSfId = idProp.GetString();
                            oracleBygg.ErrMsg = null;
                            byggRes.ByggSfID = oracleBygg.ByggSfId;
                            byggRes.ErrMsg = null;
                        }
                    }
                    else
                    {
                        // ❌ Salesforce returnerte feil (f.eks 400)
                        string errorMsg = $"SF feil ({locationItem.httpStatusCode})";

                        if (locationItem.body.ValueKind == JsonValueKind.Array && locationItem.body.GetArrayLength() > 0)
                        {
                            var firstError = locationItem.body[0];
                            JsonElement msgProp;

                            if (firstError.TryGetProperty("message", out msgProp))
                            {
                                errorMsg += ": " + msgProp.GetString();
                            }
                        }

                        oracleBygg.ErrMsg = errorMsg;
                        byggRes.ByggSfID = null;
                        byggRes.ErrMsg = oracleBygg.ErrMsg;
                    }
                }
                else
                {
                    oracleBygg.ErrMsg = "Composite response mangler refLocation";
                }
            }

            catch (Exception ex)
            {
                oracleBygg.ErrMsg = ex.Message;
            }

            SaveByggRecord(conn, oracleBygg);
            
            return byggRes;
        }

        public static List<ResultBygg> CreateOrUpdateSfByggAsync(SqlConnection conn, List<ByggDto> oracleRows, localAccount.SfAccountLocal account, string sfToken, string ocpKey, string envurl)
        {
            string buildOwnerId;
            string envStr = "Test";
            if (envurl == "https://gk-api.azure-api.net")
            {
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "PROD";
            }
            else
            {
                // buildOwnerId = "005UB00000Gz6VhYAJ"
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "TEST";
            }
            var byggene = new List<ResultBygg>();
            var byggRes = new ResultBygg();
            foreach (var b in oracleRows)
            {
                // Sjekk om allerede finnes
                var existing = GetByggRecord(conn, b.ByggRowId);

                if (existing is not null && !string.IsNullOrEmpty(existing.ByggSfId))
                {
                    JObject sfBygg = Utilities.GetDataFromSalesforceById("Location", existing.ByggSfId, sfToken, ocpKey, envurl);

                    if (sfBygg == null)
                    {
                        //Bygget finns ändå inte i Salesforce. Kolla med adressen
                        List<JObject> sfByggByAddress = Utilities.GetDataFromSalesforce($"select Id, ExternalId__c from Location where Name='{b.ByggAddr.Trim()}, {b.ByggZipcode.Trim()} {b.ByggCity.Trim()}'", sfToken, ocpKey, envurl);
                        if (sfByggByAddress.Count > 0)
                        {
                            //Bygget finns i Salesforce med samma adress. Uppdatera Bygg_sf_id
                            Utilities.PostDataToSqlServer(conn, $"update tbl_sf_bygg set Bygg_sf_id='{sfByggByAddress[0]["Id"].ToString()}', ExternalId__c='{sfByggByAddress[0]["ExternalId__c"].ToString()}' where Bygg_row_id='{b.ByggRowId}'");
                            existing.ByggSfId = sfByggByAddress[0]["Id"].ToString();
                        }
                        else
                        {
                            //Bygget finns inte i Salesforce. Skapa nytt
                            Utilities.PostDataToSqlServer(conn, $"update tbl_sf_bygg set errmsg='Bygget saknas i Salesforce trots att det finns i tbl_sf_bygg', Bygg_sf_id=null, ExternalId__c=null where Bygg_row_id='{b.ByggRowId}'");
                        }
                        continue;
                    }
                    else if (sfBygg["Address__Street__s"]?.ToString() != b.ByggAddr.Trim().Replace("  ", " ") || sfBygg["Address__City__s"]?.ToString() != b.ByggCity.Trim().Replace("  ", " ") || sfBygg["Address__PostalCode__s"]?.ToString() != b.ByggZipcode.Replace("  ", " "))
                    {
                        Dictionary<string, string> updateFields = new Dictionary<string, string>
                        {
                            { "Address__Street__s", b.ByggAddr.Trim().Replace("  ", " ") },
                            { "Address__City__s", b.ByggCity.Trim().Replace("  ", " ") },
                            { "Address__PostalCode__s", b.ByggZipcode.Trim().Replace("  ", " ") }
                        };

                        //LogHelper.WriteLine($"Redan uppdaterad, men med andra uppgifter. I SalesForce: '{sfBygg["Address__Street__s"]?.ToString()}. {sfBygg["Address__PostalCode__s"]?.ToString()} {sfBygg["Address__City__s"]?.ToString()}'. I Fokus: '{b.ByggAddr}, {b.ByggZipcode} {b.ByggCity}'. SKA VI UPPDATERA?");
                        //Utilities.PatchDataToSalesForce("Location", existing.ByggSfId, updateFields, sfToken, envurl, ocpKey);
                    }


                    // Dim byggRes As ResultBygg = New ResultBygg
                    byggRes.ErrMsg = $"Redan uppdaterad, men med andra uppgifter. I SalesForce: '{sfBygg["Address__Street__s"]?.ToString()}. {sfBygg["Address__PostalCode__s"]?.ToString()} {sfBygg["Address__City__s"]?.ToString()}'. I Fokus: '{b.ByggAddr}, {b.ByggZipcode} {b.ByggCity}'. SKA VI UPPDATERA?";
                    byggRes.ByggSfID = existing.ByggSfId;
                    // Return byggRes
                    byggene.Add(byggRes);
                    continue;
                }

                //LogHelper.WriteLine($" Creating : - {b.ByggAddr} - {b.FP}");


                if (account is null)
                {
                    if (envStr == "TEST")
                    {
                        b.AccountId = "001UB00000XSQ7rYAH";
                        b.ExternalId = "A-030502";
                    }
                    else
                    {
                        b.AccountId = "001Sh00000g69YPIAY";
                        b.ExternalId = "A-013039";
                    }
                }
                // b.ErrMsg = "Account not found"
                // SaveByggRecord(conn, b)
                // Continue For
                else
                {
                    b.AccountId = account.Id;
                    b.ExternalId = account.ExternalID__c;
                }

                try
                {
                    LogHelper.WriteLine($"Nytt bygg i Salesforce: {b.ByggAddr}, {b.ByggZipcode} {b.ByggCity}");
                    //continue;


                    var response = PostBuildingAsync(sfToken, b, buildOwnerId, ocpKey, envurl).GetAwaiter().GetResult();

                    var locationItem = response.compositeResponse.FirstOrDefault(x => x.referenceId == "refLocation");

                    if (locationItem is not null)
                    {
                        // ✅ Sjekk HTTP-status per subrequest
                        if (locationItem.httpStatusCode >= 200 && locationItem.httpStatusCode < 300)
                        {

                            JsonElement idProp;

                            if (locationItem.body.TryGetProperty("id", out idProp))
                            {
                                b.ByggSfId = idProp.GetString();
                                b.ErrMsg = null;
                                byggRes.ByggSfID = b.ByggSfId;
                                byggRes.ErrMsg = null;
                                byggene.Add(byggRes);
                            }
                        }

                        else
                        {
                            // ❌ Salesforce returnerte feil (f.eks 400)
                            string errorMsg = $"SF feil ({locationItem.httpStatusCode})";

                            if (locationItem.body.ValueKind == JsonValueKind.Array && locationItem.body.GetArrayLength() > 0)
                            {

                                var firstError = locationItem.body[0];
                                JsonElement msgProp;

                                if (firstError.TryGetProperty("message", out msgProp))
                                {
                                    errorMsg += ": " + msgProp.GetString();
                                }
                            }

                            b.ErrMsg = errorMsg;
                            byggRes.ByggSfID = null;
                            byggRes.ErrMsg = b.ErrMsg;
                            byggene.Add(byggRes);
                        }
                    }
                    else
                    {
                        b.ErrMsg = "Composite response mangler refLocation";
                    }
                }

                catch (Exception ex)
                {
                    b.ErrMsg = ex.Message;
                }

                SaveByggRecord(conn, b);
            }
            return byggene;
        }

        public static ResultBygg CreateSalesforceBygg(SqlConnection conn, ByggDto bygg, string sfToken, string ocpKey, string envurl)
        {
            string buildOwnerId;
            string envStr = "Test";
            if (envurl == "https://gk-api.azure-api.net")
            {
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "PROD";
            }
            else
            {
                // buildOwnerId = "005UB00000Gz6VhYAJ"
                buildOwnerId = "005Sh000005LzSDIA0";
                envStr = "TEST";
            }
            var byggRes = new ResultBygg();

            //Account ær null hær eftersom vi inte migrerat avtalet som bygget tillhør. Vi må derfor sätta default account och externalid för bygget.
            if (envStr == "TEST")
            {
                bygg.AccountId = "001UB00000XSQ7rYAH";
                bygg.ExternalId = "A-030502";
            }
            else
            {
                bygg.AccountId = "001Sh00000g69YPIAY";
                bygg.ExternalId = "A-013039";
            }

            try
            {
                LogHelper.WriteLine($"Nytt bygg i Salesforce: {bygg.ByggAddr}, {bygg.ByggZipcode} {bygg.ByggCity}");

                var response = PostBuildingAsync(sfToken, bygg, buildOwnerId, ocpKey, envurl).GetAwaiter().GetResult();

                var locationItem = response.compositeResponse.FirstOrDefault(x => x.referenceId == "refLocation");

                if (locationItem is not null)
                {
                    // ✅ Sjekk HTTP-status per subrequest
                    if (locationItem.httpStatusCode >= 200 && locationItem.httpStatusCode < 300)
                    {
                        JsonElement idProp;

                        if (locationItem.body.TryGetProperty("id", out idProp))
                        {
                            bygg.ByggSfId = idProp.GetString();
                            bygg.ErrMsg = null;
                            byggRes.ByggSfID = bygg.ByggSfId;
                            byggRes.ErrMsg = null;
                        }
                    }
                    else
                    {
                        LogHelper.WriteLine($"Feil ved oppretting av bygg i Salesforce: {bygg.ByggAddr}, {bygg.ByggZipcode} {bygg.ByggCity}. HTTP-status: {locationItem.httpStatusCode}");
                        // ❌ Salesforce returnerte feil (f.eks 400)
                        string errorMsg = $"SF feil ({locationItem.httpStatusCode})";

                        if (locationItem.body.ValueKind == JsonValueKind.Array && locationItem.body.GetArrayLength() > 0)
                        {
                            var firstError = locationItem.body[0];
                            JsonElement msgProp;

                            if (firstError.TryGetProperty("message", out msgProp))
                            {
                                errorMsg += ": " + msgProp.GetString();
                            }
                        }

                        bygg.ErrMsg = errorMsg;
                        byggRes.ByggSfID = null;
                        byggRes.ErrMsg = bygg.ErrMsg;
                    }
                }
                else
                {
                    bygg.ErrMsg = "Composite response mangler refLocation";
                }
            }

            catch (Exception ex)
            {
                bygg.ErrMsg = ex.Message;
            }

            SaveByggRecord(conn, bygg);

            return byggRes;
        }

        private static object DbValue(object value)
        {
            return value is null || value is string text && string.IsNullOrWhiteSpace(text)
                ? DBNull.Value
                : value;
        }


    }
}
