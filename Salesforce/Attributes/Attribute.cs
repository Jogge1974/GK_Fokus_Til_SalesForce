using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using static MigrateFokusToSF.sfAssets;

namespace MigrateFokusToSF
{

    static class Attribute
    {
        public class TechInfoRow
        {
            public string row_id { get; set; }
            public string asset_num { get; set; }
            public string desc { get; set; }
            public string owner_accnt_id { get; set; }
            public string parent_id { get; set; }
            public string pr_postn_id { get; set; }
            public string uom_cd { get; set; }
            public string typen { get; set; }
            public string type_cd { get; set; }
            public string root_asset_id { get; set; }
            public object qty { get; set; }
            public string part_num_ { get; set; }
            public string name { get; set; }
            public string prodid { get; set; }
            public string status_cd { get; set; }

            // brukes senere i pipeline
            public string sf_parent_assetid { get; set; }
            public string AttributeDefinitionId { get; set; }
            public string sf_tech_id { get; set; }
            public string errormsg { get; set; }
            public string refId { get; set; }
            public int? antal_lika { get; set; }
            public string row_ids { get; set; }
        }

        public class TechInfoResult
        {
            public string row_id { get; set; }
            public string sf_tech_id { get; set; }
            public string error { get; set; }
            public string refId { get; set; }
        }
        public class SfComponent
        {
            public string avtaleId { get; set; }
            public string byggId { get; set; }
            public string asset_id { get; set; }
            public string name { get; set; }
            public string @type { get; set; }
            public string serialnumber { get; set; }
            public object installdate { get; set; }
            public object operatinghours { get; set; }
            public string ownerid { get; set; }
            public string locationid { get; set; }
            public string accountid { get; set; }
            public string description { get; set; }
            public string businesssegment { get; set; }
            public string condition { get; set; }
            public string conditionnote { get; set; }
            public string manufacturer { get; set; }
            public string servedarea { get; set; }
            public string parentid { get; set; }
            public string level { get; set; }
            public string asset_sf_id { get; set; }
            public string errmsg { get; set; }
        }
        public static List<SfComponent> GetSfComponents(SqlConnection conn, string dep, string speciellAvtale)
        {
            if (!string.IsNullOrEmpty(speciellAvtale))
            {
                speciellAvtale = $" and a.avtaleid in ({speciellAvtale}) ";
            }

            string sql = @"SELECT a.avtaleid, a.byggId, comp.asset_id,comp.Name,comp.Type__c,comp.SerialNumber,comp.InstallDate,comp.OperatingHours__c
                        ,comp.OwnerId,comp.LocationId,comp.AccountId,comp.Description,comp.BusinessSegment__c,comp.Condition__c,comp.ConditionNote__c
                        ,comp.Manufacturer__c,comp.ServedArea__c,comp.ParentID,comp.level,comp.asset_sf_id,comp.errmsg
                        from tbl_sf_avtale a
                        left join tbl_sf_Bygg b on b.bygg_row_id=a.byggId
                        left join (select * from tbl_sf_asset where level=0) syst on syst.LocationId=b.bygg_sf_id
                        join (select * from tbl_sf_asset where level=1) comp on comp.ParentID=syst.asset_sf_id
                        where 
                        a.CostCenterId__c='" + dep + @"'
                        " + speciellAvtale + @"
                        and syst.asset_sf_id is not null
                        order by a.avtaleid, comp.ParentID, comp.Name";

            //            string sql = @"SELECT
            //    s.asset_id,
            //    s.Name,
            //    s.Type__c,
            //    s.SerialNumber,
            //    s.InstallDate,
            //    s.OperatingHours__c,
            //    s.OwnerId,
            //    s.LocationId,
            //    s.AccountId,
            //    s.Description,
            //    s.BusinessSegment__c,
            //    s.Condition__c,
            //    s.ConditionNote__c,
            //    s.Manufacturer__c,
            //    s.ServedArea__c,
            //    s.ParentID,
            //    s.level,
            //    s.asset_sf_id,
            //    s.errmsg
            //from tbl_sf_avtale a 
            //join tbl_sf_asset s on a.AccountId=s.AccountId
            //WHERE s.Type__c = 'Component'
            //and a.CostCenterId__c='" + dep + @"'
            //and s.asset_sf_id is not null
            //ORDER BY s.ParentID, s.Name";
            //            //and a.avtaleid = '1-H21JRF'
            //            //and asset_id = '1-3GK6OU'

            var result = new List<SfComponent>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        if(DbStr(reader, "byggId") == null)
                        {
                            LogHelper.WriteLine($"⚠️ Avtal {DbStr(reader, "avtaleId")} saknar ByggId.");
                            continue;
                        }

                        result.Add(new SfComponent()
                        {
                            byggId = DbStr(reader, "byggId"),
                            avtaleId = DbStr(reader, "avtaleId"),
                            asset_id = DbStr(reader, "asset_id"),
                            name = DbStr(reader, "Name"),
                            @type = DbStr(reader, "Type__c"),
                            serialnumber = DbStr(reader, "SerialNumber"),
                            installdate = DbObj(reader, "InstallDate"),
                            operatinghours = DbObj(reader, "OperatingHours__c"),
                            ownerid = DbStr(reader, "OwnerId"),
                            locationid = DbStr(reader, "LocationId"),
                            accountid = DbStr(reader, "AccountId"),
                            description = DbStr(reader, "Description"),
                            businesssegment = DbStr(reader, "BusinessSegment__c"),
                            condition = DbStr(reader, "Condition__c"),
                            conditionnote = DbStr(reader, "ConditionNote__c"),
                            manufacturer = DbStr(reader, "Manufacturer__c"),
                            servedarea = DbStr(reader, "ServedArea__c"),
                            parentid = DbStr(reader, "ParentID"),
                            level = DbStr(reader, "level"),
                            asset_sf_id = DbStr(reader, "asset_sf_id"),
                            errmsg = DbStr(reader, "errmsg")

                        });
                    }
                }
            }

            return result;

        }
        public static List<SfComponent> GetSfComponentsNy(SqlConnection conn, string asset_sf_id)
        {

            string sql = @"SELECT asset_id,Name,Type__c,SerialNumber,InstallDate,OperatingHours__c
                        ,OwnerId,LocationId,AccountId,Description,BusinessSegment__c,Condition__c,ConditionNote__c
                        ,Manufacturer__c,ServedArea__c,ParentID,level,asset_sf_id,errmsg
                        from tbl_sf_asset where level=1 and parentid = '" + asset_sf_id + @"'
                        order by asset_sf_id, Name";

            var result = new List<SfComponent>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(new SfComponent()
                        {
                            asset_id = DbStr(reader, "asset_id"),
                            name = DbStr(reader, "Name"),
                            @type = DbStr(reader, "Type__c"),
                            serialnumber = DbStr(reader, "SerialNumber"),
                            installdate = DbObj(reader, "InstallDate"),
                            operatinghours = DbObj(reader, "OperatingHours__c"),
                            ownerid = DbStr(reader, "OwnerId"),
                            locationid = DbStr(reader, "LocationId"),
                            accountid = DbStr(reader, "AccountId"),
                            description = DbStr(reader, "Description"),
                            businesssegment = DbStr(reader, "BusinessSegment__c"),
                            condition = DbStr(reader, "Condition__c"),
                            conditionnote = DbStr(reader, "ConditionNote__c"),
                            manufacturer = DbStr(reader, "Manufacturer__c"),
                            servedarea = DbStr(reader, "ServedArea__c"),
                            parentid = DbStr(reader, "ParentID"),
                            level = DbStr(reader, "level"),
                            asset_sf_id = DbStr(reader, "asset_sf_id"),
                            errmsg = DbStr(reader, "errmsg")
                        });
                    }
                }
            }

            return result;

        }
        public static List<SfComponent> GetSfSystems(SqlConnection conn, string byggId)
        {

            string sql = @"SELECT s.asset_id, s.asset_sf_id, s.name
                        from tbl_sf_Bygg b
                        join (select * from tbl_sf_asset where level=0) s on s.LocationId=b.bygg_sf_id
                        where 
                        b.bygg_row_id = '" + byggId + @"'
                        and s.asset_sf_id is not null
                        order by s.asset_id";

            var result = new List<SfComponent>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        result.Add(new SfComponent()
                        {
                            asset_id = DbStr(reader, "asset_id"),
                            asset_sf_id = DbStr(reader, "asset_sf_id"),
                            name = DbStr(reader, "name")
                        });
                    }
                }
            }

            return result;

        }
        public static List<SfComponent> GetBygg(SqlConnection conn, string dep, string speciellAvtale)
        {
            if(!string.IsNullOrEmpty(speciellAvtale))
            {
                speciellAvtale = $" and a.avtaleid in ({speciellAvtale}) ";
            }

            string sql = @"SELECT a.avtaleid, a.byggId
                        from tbl_sf_avtale a
                        left join tbl_sf_Bygg b on b.bygg_row_id=a.byggId
                        where 
                        a.CostCenterId__c in (" + dep + @")
                        " + speciellAvtale + @"
                        order by a.avtaleid, a.byggId";

            var result = new List<SfComponent>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {
                        if (DbStr(reader, "byggId") == null)
                        {
                            LogHelper.WriteLine($"⚠️ Avtal {DbStr(reader, "avtaleId")} saknar ByggId.");
                            continue;
                        }

                        result.Add(new SfComponent()
                        {
                            byggId = DbStr(reader, "byggId"),
                            avtaleId = DbStr(reader, "avtaleId"),
                        });
                    }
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
        public static List<TechInfoRow> GetTechInfoFromOracle(OracleConnection connection, string asset_id)
        {
            //Ny SQL som grupperar dubbletter
            string sql = @"WITH assets AS
(
    SELECT DISTINCT
        T4.ROW_ID,
        T4.ASSET_NUM,
        T4.DESC_TEXT,
        T4.OWNER_ACCNT_ID,
        T4.PAR_ASSET_ID,
        T4.PR_POSTN_ID,
        T1.UOM_CD,
        T1.TYPE,
        T4.TYPE_CD,
        T4.ROOT_ASSET_ID,
        T4.QTY,
        T1.PART_NUM,
        T1.NAME,
        T4.PROD_ID,
        T4.STATUS_CD
    FROM
        SIEBEL.S_PROD_INT     T1,
        SIEBEL.S_ADDR_PER     T2,
        SIEBEL.S_PROD_CFGVER  T3,
        SIEBEL.S_ASSET        T4
    WHERE
            T4.PER_ADDR_ID = T2.ROW_ID(+)
        AND T4.PROD_ID = T3.PRODUCT_ID(+)
        AND T4.PROD_ID = T1.ROW_ID
        AND (T1.SUB_TYPE = 'Begge' OR T1.SUB_TYPE = 'Service')
        AND T4.PAR_ASSET_ID IS NOT NULL
        AND T4.PAR_ASSET_ID = :assetid
)

SELECT
    MIN(ROW_ID) ROW_ID,
    MIN(ASSET_NUM) ASSET_NUM,
    PAR_ASSET_ID,
    NAME,
    ROOT_ASSET_ID,
    OWNER_ACCNT_ID,
    PR_POSTN_ID,
    PART_NUM,
    PROD_ID,
    STATUS_CD,

    LISTAGG(DESC_TEXT, ' / ')
        WITHIN GROUP (ORDER BY ASSET_NUM) AS DESC_TEXT,

    LISTAGG(DISTINCT UOM_CD, ' / ')
        WITHIN GROUP (ORDER BY UOM_CD) AS UOM_CD,

    LISTAGG(DISTINCT Type, ' / ')
        WITHIN GROUP (ORDER BY Type) AS TYPE,

    LISTAGG(DISTINCT Type, ' / ')
        WITHIN GROUP (ORDER BY Type_CD) AS TYPE_CD,

    SUM(QTY) AS QTY,

    LISTAGG(DISTINCT ROW_ID, ', ')
        WITHIN GROUP (ORDER BY ROW_ID) AS ROW_IDs,

    COUNT(*) AS ANTAL

FROM assets

GROUP BY
    PAR_ASSET_ID,
    ROOT_ASSET_ID,
    NAME,
    OWNER_ACCNT_ID,
    PR_POSTN_ID,
    PART_NUM,
    PROD_ID,
    STATUS_CD
    
ORDER BY
    PAR_ASSET_ID,
    NAME";

//            string sql = @"SELECT distinct
//    T4.ROW_ID,
//    T4.ASSET_NUM,
//    T4.DESC_TEXT,
//    T4.OWNER_ACCNT_ID,
//    T4.PAR_ASSET_ID,
//    T4.PR_POSTN_ID,
//    T1.UOM_CD,
//    T1.TYPE,
//    T4.TYPE_CD,
//    T4.ROOT_ASSET_ID,
//    T4.QTY,
//    T1.PART_NUM,
//    T1.NAME,
//    T4.PROD_ID,
//    T4.STATUS_CD
//FROM
//    SIEBEL.S_PROD_INT    T1,
//    SIEBEL.S_ADDR_PER   T2,
//    SIEBEL.S_PROD_CFGVER T3,
//    SIEBEL.S_ASSET      T4
//WHERE
//        T4.PER_ADDR_ID = T2.ROW_ID(+)
//    AND T4.PROD_ID = T3.PRODUCT_ID(+)
//    AND T4.PROD_ID = T1.ROW_ID
//    AND (
//            (T1.SUB_TYPE = 'Begge' OR T1.SUB_TYPE = 'Service')
//        AND T4.PAR_ASSET_ID IS NOT NULL
//        )
//    AND T4.PAR_ASSET_ID = :assetid
//ORDER BY
//    T4.PAR_ASSET_ID,
//    T4.ASSET_NUM";

            var result = new List<TechInfoRow>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.BindByName = true;

                var p = cmd.CreateParameter();
                p.ParameterName = "assetid";
                p.Value = asset_id;
                cmd.Parameters.Add(p);

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new TechInfoRow()
                        {
                            row_id = DbStr(reader, "ROW_ID"),
                            asset_num = DbStr(reader, "ASSET_NUM"),
                            desc = DbStr(reader, "DESC_TEXT"),
                            owner_accnt_id = DbStr(reader, "OWNER_ACCNT_ID"),
                            parent_id = DbStr(reader, "PAR_ASSET_ID"),
                            pr_postn_id = DbStr(reader, "PR_POSTN_ID"),
                            uom_cd = DbStr(reader, "UOM_CD"),
                            typen = DbStr(reader, "TYPE"),
                            type_cd = DbStr(reader, "TYPE_CD"),
                            root_asset_id = DbStr(reader, "ROOT_ASSET_ID"),
                            qty = DbObj(reader, "QTY"),
                            part_num_ = DbStr(reader, "PART_NUM"),
                            name = DbStr(reader, "NAME"),
                            prodid = DbStr(reader, "PROD_ID"),
                            status_cd = DbStr(reader, "STATUS_CD"),
                            antal_lika = reader["ANTAL"] == DBNull.Value ? null : Convert.ToInt32(reader["ANTAL"]),
                            row_ids = DbStr(reader, "ROW_IDs")
                        });

                }
            }

            return result;

        }
        public static List<TechInfoRow> GetTechInfoFromOracle2(OracleConnection connection, string row_ids)
        {

            string sql = @"SELECT distinct
                        T4.ROW_ID,
                        T4.ASSET_NUM,
                        T4.DESC_TEXT,
                        T4.OWNER_ACCNT_ID,
                        T4.PAR_ASSET_ID,
                        T4.PR_POSTN_ID,
                        T1.UOM_CD,
                        T1.TYPE,
                        T4.TYPE_CD,
                        T4.ROOT_ASSET_ID,
                        T4.QTY,
                        T1.PART_NUM,
                        T1.NAME,
                        T4.PROD_ID,
                        T4.STATUS_CD
                    FROM
                        SIEBEL.S_PROD_INT    T1,
                        SIEBEL.S_ADDR_PER   T2,
                        SIEBEL.S_PROD_CFGVER T3,
                        SIEBEL.S_ASSET      T4
                    WHERE
                            T4.PER_ADDR_ID = T2.ROW_ID(+)
                        AND T4.PROD_ID = T3.PRODUCT_ID(+)
                        AND T4.PROD_ID = T1.ROW_ID
                        AND (
                                (T1.SUB_TYPE = 'Begge' OR T1.SUB_TYPE = 'Service')
                            AND T4.PAR_ASSET_ID IS NOT NULL
                            )
                        AND T4.ROW_ID in (" + row_ids + @")
                    ORDER BY
                        T4.PAR_ASSET_ID,
                        T4.ASSET_NUM";

            var result = new List<TechInfoRow>();

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.BindByName = true;

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())

                        result.Add(new TechInfoRow()
                        {
                            row_id = DbStr(reader, "ROW_ID"),
                            asset_num = DbStr(reader, "ASSET_NUM"),
                            desc = DbStr(reader, "DESC_TEXT"),
                            owner_accnt_id = DbStr(reader, "OWNER_ACCNT_ID"),
                            parent_id = DbStr(reader, "PAR_ASSET_ID"),
                            pr_postn_id = DbStr(reader, "PR_POSTN_ID"),
                            uom_cd = DbStr(reader, "UOM_CD"),
                            typen = DbStr(reader, "TYPE"),
                            type_cd = DbStr(reader, "TYPE_CD"),
                            root_asset_id = DbStr(reader, "ROOT_ASSET_ID"),
                            qty = DbObj(reader, "QTY"),
                            part_num_ = DbStr(reader, "PART_NUM"),
                            name = DbStr(reader, "NAME"),
                            prodid = DbStr(reader, "PROD_ID"),
                            status_cd = DbStr(reader, "STATUS_CD")

                        });

                }
            }

            return result;

        }
        public static string EnsureAttributeDefinition(TechInfoRow row, string sf_token, SqlConnection conn, string apiVersion = "v62.0")
        {

            // 1️⃣ Sjekk lokal cache
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = $"SELECT sf_id, datatype FROM tbl_Sf_AttributeDefinition WHERE name = '{row.name}'";

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        string datatype = DbStr(reader, "datatype");

                        if(datatype == "Number" && row.name.ToLower().Contains("kuldemed") && !string.IsNullOrEmpty(row.desc) && !int.TryParse(row.desc, out _))
                        {
                            return null;
                        }
                        else if (datatype == "Number" && row.name.ToLower().Contains("total tilluftsmengde") && !string.IsNullOrEmpty(row.desc) && !int.TryParse(row.desc, out _))
                        {
                            return null;
                        }
                        else if (datatype == "Number" && row.name.ToLower().Contains("total avtrekksmengde") && !string.IsNullOrEmpty(row.desc) && !int.TryParse(row.desc, out _))
                        {
                            return null;
                        }
                        else if (datatype == "Number" && row.name.ToLower().Contains("avtrekk innregulert") && !string.IsNullOrEmpty(row.desc) && !int.TryParse(row.desc, out _))
                        {
                            return null;
                        }
                        return ReferenceEquals(reader["sf_id"], DBNull.Value) ? "" : reader["sf_id"].ToString();
                    }

                }
            }

            // Hvis ikke funnet
            return "";

        }
        public class AssetAttributeResult
        {
            public string row_id { get; set; }
            public string sf_tech_id { get; set; }
            public string error { get; set; }
        }
        public static List<TechInfoResult> UpsertAssetAttributesBulk(List<TechInfoRow> rows, string sf_token, string apiurl, string ocpkey, string apiVersion = "v62.0")
        {

            string baseUrl = $"{apiurl}/salesforce/v1";

            var requests = new List<object>();
            var refMap = new Dictionary<string, string>();

            int i = 1;

            // -----------------------------
            // Build composite
            // -----------------------------
            foreach (var row in rows)
            {

                row.refId = $"r{i}";
                refMap[row.refId] = row.row_id;

                requests.Add(new
                {
                    @method = "POST",
                    referenceId = row.refId,
                    url = "/services/data/v62.0/sobjects/AssetAttribute",
                    body = new
                    {
                        AttributeName = row.name,
                        AttributeValue = row.desc,
                        row.AttributeDefinitionId,
                        AssetId = row.sf_parent_assetid
                    }
                });

                i += 1;
            }

            if (requests.Count == 0)
            {
                return new List<TechInfoResult>();
            }

            string payload = JsonConvert.SerializeObject(new
            {
                allOrNone = false,
                compositeRequest = requests
            });

            var results = new List<TechInfoResult>();

            try
            {
                using (var client = new HttpClient())
                {

                    // 🔥 Øk timeout (valgfritt)
                    client.Timeout = TimeSpan.FromMinutes(5d);

                    client.DefaultRequestHeaders.Clear();
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                    client.DefaultRequestHeaders.Add("Authorization", sf_token);

                     var response = client.PostAsync($"{baseUrl}/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                    string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                    List<CompositeSubResponse> parsed = sfAssets.ParseCompositeResponse(responseText);

                    // -----------------------------
                    // Normalize response
                    // -----------------------------
                    foreach (var resp in parsed)
                    {

                        string rowId = null;

                        if (refMap.ContainsKey(resp.referenceId))
                        {
                            rowId = refMap[resp.referenceId];
                        }

                        if (resp.httpStatusCode >= 200 && resp.httpStatusCode < 300)
                        {

                            results.Add(new TechInfoResult()
                            {
                                row_id = rowId,
                                sf_tech_id = GetBodyId((JObject)resp.body),
                                error = null,
                                refId = resp.referenceId
                            });
                        }
                        else if (resp.httpStatusCode == 400 && resp.body[0]?["errorCode"]?.ToString() == "DUPLICATE_VALUE")
                        {
                            var currentRow = rows.FirstOrDefault(r => r.refId == resp.referenceId);
                            string soql = $"SELECT Id FROM AssetAttribute WHERE AttributeDefinitionId='{currentRow.AttributeDefinitionId}' and assetId='{currentRow.sf_parent_assetid}' limit 1";
                            var sf_id = Utilities.GetDataFromSalesforce(soql, sf_token, ocpkey, apiurl);

                            if(sf_id.Count == 1)
                            {
                                results.Add(new TechInfoResult()
                                {
                                    row_id = rowId,
                                    sf_tech_id = sf_id[0]?["Id"]?.ToString(),
                                    error = null,
                                    refId = resp.referenceId

                                });
                            }
                            else
                            {
                                results.Add(new TechInfoResult()
                                {
                                    row_id = rowId,
                                    sf_tech_id = "",
                                    error = GetBodyError(resp.body),
                                    refId = resp.referenceId

                                });
                            }
                        }
                        else if (resp.httpStatusCode == 400 && resp.body[0]?["errorCode"]?.ToString() == "INSUFFICIENT_ACCESS_OR_READONLY")
                        {
                            var currentRow = rows.FirstOrDefault(r => r.refId == resp.referenceId);
                            string soql = $"SELECT Id FROM AssetAttribute WHERE AttributeDefinitionId='{currentRow.AttributeDefinitionId}' and assetId='{currentRow.sf_parent_assetid}' limit 1";
                            var sf_id = Utilities.GetDataFromSalesforce(soql, sf_token, ocpkey, apiurl);

                            if (sf_id.Count == 1)
                            {
                                results.Add(new TechInfoResult()
                                {
                                    row_id = rowId,
                                    sf_tech_id = sf_id[0]?["Id"]?.ToString(),
                                    error = null,
                                    refId = resp.referenceId

                                });
                            }
                            else
                            {
                                results.Add(new TechInfoResult()
                                {
                                    row_id = rowId,
                                    sf_tech_id = "",
                                    error = GetBodyError(resp.body),
                                    refId = resp.referenceId

                                });
                            }
                        }
                        else
                        {

                            results.Add(new TechInfoResult()
                            {
                                row_id = rowId,
                                sf_tech_id = "",
                                error = GetBodyError(resp.body),
                                refId = resp.referenceId

                            });

                        }

                    }

                }
            }

            catch (TaskCanceledException ex)
            {
                // 🔥 TIMEOUT
                LogHelper.WriteLine($"⏱️ Timeout mot Salesforce composite API: {ex.Message}");

                foreach (var row in rows)
                    results.Add(new TechInfoResult()
                    {
                        row_id = row.row_id,
                        sf_tech_id = null,
                        error = "Timeout calling Salesforce API"
                    });
            }

            catch (HttpRequestException ex)
            {
                // 🔥 HTTP FEIL
                LogHelper.WriteLine($"🌐 HTTP error: {ex.Message}");

                foreach (var row in rows)
                    results.Add(new TechInfoResult()
                    {
                        row_id = row.row_id,
                        sf_tech_id = null,
                        error = ex.Message
                    });
            }

            catch (Exception ex)
            {
                // 🔥 GENERELL FEIL
                LogHelper.WriteLine($"💥 Unexpected error: {ex.Message}");

                foreach (var row in rows)
                    results.Add(new TechInfoResult()
                    {
                        row_id = row.row_id,
                        sf_tech_id = null,
                        error = ex.Message
                    });

            }

            return results;

        }
        public static List<TechInfoResult> UpsertAssetAttributesBulk2(List<TechInfoRow> rows, string sf_token, string apiurl, string ocpkey, string apiVersion = "v62.0")
        {

            string baseUrl = $"{apiurl}/salesforce/v1";

            var requests = new List<object>();
            var refMap = new Dictionary<string, string>();

            int i = 1;

            // -----------------------------
            // Build composite
            // -----------------------------
            foreach (var row in rows)
            {

                string refId = $"r{i}";
                refMap[refId] = row.row_id;

                requests.Add(new
                {
                    @method = "POST",
                    referenceId = refId,
                    url = "/services/data/v62.0/sobjects/AssetAttribute",
                    body = new
                    {
                        AttributeName = row.name,
                        AttributeValue = row.desc,
                        row.AttributeDefinitionId,
                        AssetId = row.sf_parent_assetid
                    }
                });

                i += 1;
            }

            if (requests.Count == 0)
            {
                return new List<TechInfoResult>();
            }

            string payload = JsonConvert.SerializeObject(new
            {
                allOrNone = false,
                compositeRequest = requests
            });

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Add("Authorization", sf_token);
                // client.DefaultRequestHeaders.Add("Content-Type", "application/json")

                var response = client.PostAsync($"{baseUrl}/composite", new StringContent(payload, Encoding.UTF8, "application/json")).GetAwaiter().GetResult();

                string responseText = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                var parsed = sfAssets.ParseCompositeResponse(responseText);

                // -----------------------------
                // Normalize response
                // -----------------------------
                var results = new List<TechInfoResult>();

                foreach (var resp in parsed)
                {

                    string rowId = null;

                    if (refMap.ContainsKey(resp.referenceId))
                    {
                        rowId = refMap[resp.referenceId];
                    }

                    if (resp.httpStatusCode >= 200 && resp.httpStatusCode < 300)
                    {

                        results.Add(new TechInfoResult()
                        {
                            row_id = rowId,
                            sf_tech_id = GetBodyId((JObject)resp.body),
                            error = null
                        });
                    }

                    else
                    {

                        results.Add(new TechInfoResult()
                        {
                            row_id = rowId,
                            sf_tech_id = null,
                            error = GetBodyError(resp.body)
                        });

                    }

                }

                return results;

            }

        }
        private static sfAssets.CompositeSubResponse GetCompositeResponseByRef(sfAssets.PostAssetResult result, string referenceId)
        {
            if (result is null || result.Name is null)
                return null;
            return result.Name.FirstOrDefault(x => string.Equals(x.referenceId, referenceId, StringComparison.OrdinalIgnoreCase));
        }

        private static string GetBodyId(JObject body)
        {
            if (body is null)
                return null;
            return body["id"]?.ToString();
        }

        private static string GetBodyError(JToken body)
        {

            if (body is null)
                return null;

            // -----------------------------
            // CASE 1: Array (vanlig SF error)
            // -----------------------------
            if (body.Type == JTokenType.Array)
            {

                JArray arr = (JArray)body;

                if (arr.Count > 0)
                {
                    var firstErr = arr[0];

                    string code = firstErr["errorCode"]?.ToString();
                    string msg = firstErr["message"]?.ToString();

                    return $"{code} - {msg}";
                }

                return "Unknown array error";

            }

            // -----------------------------
            // CASE 2: Object
            // -----------------------------
            if (body.Type == JTokenType.Object)
            {

                string code = body["errorCode"]?.ToString();
                string msg = body["message"]?.ToString();

                if (!string.IsNullOrWhiteSpace(code) || !string.IsNullOrWhiteSpace(msg))
                {
                    return $"{code} - {msg}";
                }

                return body.ToString(Formatting.None);

            }

            // -----------------------------
            // FALLBACK
            // -----------------------------
            return body.ToString(Formatting.None);

        }
        public static void SaveTechInfoAsset(SqlConnection conn, TechInfoRow row, string sfTechId, string sfParentAssetId, string errorMsg)
        {
            string sql = @"
                            MERGE tbl_Sf_Techinfo AS tgt
                            USING (
                                SELECT
                                    @row_id AS row_id,
                                    @parent_id AS parent_id,
                                    @typen AS typen,
                                    @type_cd AS type_cd,
                                    @qty AS qty,
                                    @part_num_ AS part_num_,
                                    @desc AS [desc],
                                    @name AS name,
                                    @prodid AS prodid,
                                    @sf_tech_id AS sf_tech_id,
                                    @sf_parent_assetid AS sf_parent_assetid,
                                    @errormsg AS errormsg,
                                    @updatedt AS updatedt,
                                    @antal_lika AS antal_lika,
                                    @row_ids AS row_ids

                            ) AS src

                            ON  tgt.row_id = src.row_id
                            AND tgt.sf_tech_id = src.sf_tech_id

                            WHEN MATCHED THEN
                                UPDATE SET
                                    parent_id = src.parent_id,
                                    typen = src.typen,
                                    type_cd = src.type_cd,
                                    qty = src.qty,
                                    part_num_ = src.part_num_,
                                    [desc] = src.[desc],
                                    name = src.name,
                                    prodid = src.prodid,
                                    sf_parent_assetid = src.sf_parent_assetid,
                                    errormsg = src.errormsg,
                                    updatedt = src.updatedt,
                                    antal_lika = src.antal_lika,
                                    row_ids = src.row_ids

                            WHEN NOT MATCHED THEN
                                INSERT (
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
                                    sf_parent_assetid,
                                    errormsg,
                                    updatedt,
                                    antal_lika,
                                    row_ids
                                )
                                VALUES (
                                    src.row_id,
                                    src.parent_id,
                                    src.typen,
                                    src.type_cd,
                                    src.qty,
                                    src.part_num_,
                                    src.[desc],
                                    src.name,
                                    src.prodid,
                                    src.sf_tech_id,
                                    src.sf_parent_assetid,
                                    src.errormsg,
                                    src.updatedt,
                                    src.antal_lika,
                                    src.row_ids
                                );";

            MaintPlanType.InvokeDbNonQuery(
                                            conn,
                                            sql,
                                            new Dictionary<string, object>()
                                            {
                                                { "row_id", row.row_id },
                                                { "parent_id", row.parent_id },
                                                { "typen", row.typen },
                                                { "type_cd", row.type_cd },
                                                { "qty", row.qty },
                                                { "part_num_", row.part_num_ },
                                                { "desc", row.desc },
                                                { "name", row.name },
                                                { "prodid", row.prodid },
                                                { "sf_tech_id", sfTechId },
                                                { "sf_parent_assetid", sfParentAssetId },
                                                { "errormsg", errorMsg },
                                                { "updatedt", DateTime.Now },
                                                { "antal_lika", row.antal_lika },
                                                { "row_ids", row.row_ids }
                                            }
            );


            //            string sql = @"MERGE tbl_Sf_Techinfo AS tgt
            //USING (SELECT @row_id AS row_id, @parent_id AS parent_id, @typen AS typen, @type_cd AS type_cd, @qty AS qty, @part_num_ AS part_num_, @desc AS [desc], @name AS name, @prodid AS prodid,
            // @sf_tech_id AS sf_tech_id, @sf_parent_assetid AS sf_parent_assetid, @errormsg AS errormsg, @updatedt AS updatedt) AS src
            //ON tgt.row_id = src.row_id
            //WHEN MATCHED THEN UPDATE SET
            // parent_id = src.parent_id, typen = src.typen, type_cd = src.type_cd, qty = src.qty, part_num_ = src.part_num_, [desc] = src.[desc], name = src.name, prodid = src.prodid,
            // sf_tech_id = src.sf_tech_id, sf_parent_assetid = src.sf_parent_assetid, errormsg = src.errormsg, updatedt = src.updatedt
            //WHEN NOT MATCHED THEN INSERT
            //(row_id, parent_id, typen, type_cd, qty, part_num_, [desc], name, prodid,
            // sf_tech_id, sf_parent_assetid, errormsg, updatedt)
            //VALUES
            //(src.row_id, src.parent_id, src.typen, src.type_cd, src.qty, src.part_num_, src.[desc], src.name, src.prodid,
            // src.sf_tech_id, src.sf_parent_assetid, src.errormsg, src.updatedt);";

            //            MaintPlanType.InvokeDbNonQuery(conn, sql, new Dictionary<string, object>() { { "row_id", row.row_id }, { "parent_id", row.parent_id }, { "typen", row.typen }, { "type_cd", row.type_cd }, { "qty", row.qty }, { "part_num_", row.part_num_ }, { "desc", row.desc }, { "name", row.name }, { "prodid", row.prodid }, { "sf_tech_id", sfTechId }, { "sf_parent_assetid", sfParentAssetId }, { "errormsg", errorMsg }, { "updatedt", DateTime.Now } });

        }
        public static void  ProcessSfComponentsTechInfo(SqlConnection conn, OracleConnection oracleConn, string sf_token, string ocpkey, string apiurl, string dep, string speciellAvtale)
        {

            var startTime = DateTime.Now;

            //var components = GetSfComponents(conn, dep, speciellAvtale);

            sf_token = MigrateAccount.GetSalesforceTokenProd();

            var tokenStart = DateTime.UtcNow;

            // -----------------------------
            // Cache eksisterende techinfo
            // -----------------------------
            var existing = new Dictionary<string, string>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT distinct row_id, sf_tech_id FROM tbl_sf_techinfo WHERE errormsg is not null and errormsg != ''";
                //cmd.CommandText = "SELECT row_id, sf_tech_id FROM tbl_sf_techinfo where sf_parent_assetid='02iba000004jUpFAAU'";   //

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        existing[r["row_id"].ToString()] = string.IsNullOrEmpty(r["sf_tech_id"]?.ToString()) ? "" : r["sf_tech_id"].ToString();
                    }
                }
            }

            //Hämta alla bygg för Koststeded
            var byggList = GetBygg(conn, dep, speciellAvtale);
            int byggCounter = 0;

            foreach (var bygg in byggList)
            {
                byggCounter++;
                LogHelper.WriteLine($"{byggCounter} / {byggList.Count}. Bygg: {bygg.byggId} | Avtal: {bygg.avtaleId}");

                //Hämta alla system för bygget
                var systemIBygg = GetSfSystems(conn, bygg.byggId);
                var systemCounter = 0;

                foreach (var system in systemIBygg)
                {
                    systemCounter++;
                    LogHelper.WriteLine($"    {systemCounter} / {systemIBygg.Count}. System: {system.name}. Bygg: {byggCounter} / {byggList.Count}");

                    //Hämta alla komponenter för systemet
                    var components = GetSfComponentsNy(conn, system.asset_sf_id);

                    int totalComponents = components.Count;
                    int componentIndex = 0;

                    foreach (var component in components)
                    {
                        componentIndex += 1;

                        LogHelper.WriteLine($"           Processing Component {componentIndex}/{totalComponents}. Component: {component.name}");

                        // -----------------------------
                        // Oracle: hent TechInfo
                        // -----------------------------
                        var techRows = GetTechInfoFromOracle(oracleConn, component.asset_id);

                        if (techRows is null || techRows.Count == 0)
                        {
                            continue;
                        }

                        // -----------------------------
                        // Filtrering
                        // -----------------------------
                        var toProcess = new List<TechInfoRow>();

                        foreach (var row in techRows)
                        {
                            if (existing.ContainsKey(row.row_id) && !string.IsNullOrEmpty(existing[row.row_id]))
                            {
                                var existingSfId = existing[row.row_id];
                                continue;
                            }

                            // sett parent asset
                            row.sf_parent_assetid = component.asset_sf_id;

                            // AttributeDefinition
                            row.AttributeDefinitionId = EnsureAttributeDefinition(row, sf_token, conn);

                            if(row.AttributeDefinitionId == null && row.name.ToLower().Contains("kuldemed"))
                            {
                                //Skapa två rader:
                                //1. Kuldemedium_type med ID='0tjSh00000003adIAA'
                                //2. Kuldemedie, mengde med ID='0tjSh00000002xwIAA'
                                toProcess.Add(new TechInfoRow()
                                {
                                    row_id = row.row_id,
                                    asset_num = row.asset_num,
                                    desc = row.name,
                                    owner_accnt_id = row.owner_accnt_id,
                                    parent_id = row.parent_id,
                                    pr_postn_id = row.pr_postn_id,
                                    uom_cd = row.uom_cd,
                                    typen = row.typen,
                                    type_cd = row.type_cd,
                                    root_asset_id = row.root_asset_id,
                                    qty = row.qty,
                                    part_num_ = row.part_num_,
                                    name = "Kuldemedium_type",
                                    prodid = row.prodid,
                                    status_cd = row.status_cd,
                                    sf_parent_assetid = component.asset_sf_id,
                                    AttributeDefinitionId = "0tjSh00000003adIAA",
                                    antal_lika = 1,
                                    row_ids = row.row_id
                                });

                                row.AttributeDefinitionId = "0tjSh00000002xwIAA";
                                row.name = "Kuldemedie_mengde";
                            }
                            else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("total tilluftsmengde"))
                            {
                                row.AttributeDefinitionId = "0tjSh00000004wTIAQ";
                                row.name = "Total tilluftsmengde tekst";
                            }
                            else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("total avtrekksmengde"))
                            {
                                row.AttributeDefinitionId = "0tjSh00000004urIAA";
                                row.name = "Total avtrekksmengde tekst";
                            }
                            else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("avtrekk innregulert"))
                            {
                                row.AttributeDefinitionId = "0tjSh00000004tFIAQ";
                                row.name = "Avtrekk innregulert tekst";
                            }

                            if (!string.IsNullOrWhiteSpace(component.asset_sf_id))
                            {
                                toProcess.Add(row);
                            }

                        }

                        // -----------------------------
                        // Token refresh
                        // -----------------------------
                        if ((DateTime.UtcNow - tokenStart).TotalSeconds >= 600)
                        {
                            sf_token = MigrateAccount.GetSalesforceTokenProd();
                            tokenStart = DateTime.UtcNow;
                        }

                        if (toProcess.Count == 0)
                        {
                            continue;
                        }

                        // -----------------------------
                        // BULK UPSERT
                        // -----------------------------
                        var bulkStart = DateTime.Now;

                        var results = UpsertAssetAttributesBulk(toProcess, sf_token, apiurl, ocpkey);

                        var bulkElapsed = DateTime.Now - bulkStart;

                        // -----------------------------
                        // Lagre resultat
                        // -----------------------------
                        foreach (var res in results)
                        {

                            var row = toProcess.FirstOrDefault(x => (x.row_id ?? "") == (res.row_id ?? "") && x.refId == res.refId);

                            if (row is null)
                                continue;

                            SaveTechInfoAsset(conn, row, res.sf_tech_id, row.sf_parent_assetid, res.error);

                        }

                        //LogHelper.WriteLine($" → Component {component.asset_id}: {toProcess.Count} TechInfo processed in {Math.Round(bulkElapsed.TotalSeconds, 1)}s");
                        // LogHelper.WriteLine(
                        // $"  → Component {component.asset_id}: {toProcess.Count} TechInfo processed in {Math.Round(bulkElapsed.TotalSeconds, 1)}s"
                        // )

                    }

                }
            }
            // -----------------------------
            // Ferdig
            // -----------------------------
            var totalElapsed = DateTime.Now - startTime;

            LogHelper.WriteLine($"");
            LogHelper.WriteLine($"✅ ProcessSfComponentsTechInfo completed");
            //LogHelper.WriteLine($"   Components processed : {totalComponents}");
            //LogHelper.WriteLine($"   Total elapsed time   : {totalElapsed:hh\\:mm\\:ss}");

        }

        public static void ProcessSfComponentsTechInfoMedSqlUrval(SqlConnection conn, OracleConnection oracleConn, string sf_token, string ocpkey, string apiurl)
        {

            var startTime = DateTime.Now;

            //var components = GetSfComponents(conn, dep, speciellAvtale);

            sf_token = MigrateAccount.GetSalesforceTokenProd();

            var tokenStart = DateTime.UtcNow;

            // -----------------------------
            // Cache eksisterende techinfo
            // -----------------------------
            var existing = new Dictionary<string, string>();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT distinct row_id, sf_tech_id FROM tbl_sf_techinfo";
                //cmd.CommandText = "SELECT row_id, sf_tech_id FROM tbl_sf_techinfo where sf_parent_assetid='02iba000004jUpFAAU'";   //

                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        existing[r["row_id"].ToString()] = string.IsNullOrEmpty(r["sf_tech_id"]?.ToString()) ? "" : r["sf_tech_id"].ToString();
                    }
                }
            }

            string sql = @"
select t.*
from tbl_sf_techinfo t
join tbl_sf_asset a2 on t.parent_id=a2.asset_id
join tbl_sf_asset a1 on a2.ParentID=a1.asset_sf_id
join tbl_sf_bygg b on a1.LocationId = b.bygg_sf_id
join tbl_sf_avtale a on b.bygg_row_id = a.byggId
where t.errormsg is not null and t.errormsg != ''
and t.errormsg like 'INVALID_API_INPUT%'
and a.CostCenterId__c in ('20105','20106','20107','20109','20110','20111','20099','20102','20086','20090','20096')
and (
    t.name like 'Regulator'
    or t.name like 'Trykkfald væske'
    or t.name like 'Total statisk tryk'
    or t.name like 'Frekvensomformer udsugning'
    or t.name like 'Frekvensomformer indblæsning'
)
order by t.name";

            var techrowids = Utilities.GetDataFromSqlServer(conn, sql);
            //var rowIds = techrowids.Select(x => x["row_id"]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            //string rowIdString = string.Join(",", rowIds.Select(x => $"'{x}'"));

            int counter = 0;
            var toProcess = new List<TechInfoRow>();

            foreach (JObject techrow in techrowids)
            {
                counter++;
                var techRows = GetTechInfoFromOracle2(oracleConn, $"'{techrow["row_id"]?.ToString()}'");

                if (techRows is null || techRows.Count == 0)
                {
                    continue;
                }

                foreach (var row in techRows)
                {
                    if (existing.ContainsKey(row.row_id) && !string.IsNullOrEmpty(existing[row.row_id]))
                    {
                        var existingSfId = existing[row.row_id];
                        continue;
                    }

                    row.name = CleanName(row.name);

                    // sett parent asset
                    row.sf_parent_assetid = techrow["sf_parent_assetid"]?.ToString();

                    // AttributeDefinition
                    row.AttributeDefinitionId = EnsureAttributeDefinition(row, sf_token, conn);

                    if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("kuldemed"))
                    {
                        //Skapa två rader:
                        //1. Kuldemedium_type med ID='0tjSh00000003adIAA'
                        //2. Kuldemedie, mengde med ID='0tjSh00000002xwIAA'
                        toProcess.Add(new TechInfoRow()
                        {
                            row_id = row.row_id,
                            asset_num = row.asset_num,
                            desc = row.name,
                            owner_accnt_id = row.owner_accnt_id,
                            parent_id = row.parent_id,
                            pr_postn_id = row.pr_postn_id,
                            uom_cd = row.uom_cd,
                            typen = row.typen,
                            type_cd = row.type_cd,
                            root_asset_id = row.root_asset_id,
                            qty = row.qty,
                            part_num_ = row.part_num_,
                            name = "Kuldemedium_type",
                            prodid = row.prodid,
                            status_cd = row.status_cd,
                            sf_parent_assetid = row.sf_parent_assetid,
                            AttributeDefinitionId = "0tjSh00000003adIAA"
                        });

                        row.AttributeDefinitionId = "0tjSh00000002xwIAA";
                        row.name = "Kuldemedie_mengde";
                    }
                    else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("total tilluftsmengde"))
                    {
                        row.AttributeDefinitionId = "0tjSh00000004wTIAQ";
                        row.name = "Total tilluftsmengde tekst";
                    }
                    else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("total avtrekksmengde"))
                    {
                        row.AttributeDefinitionId = "0tjSh00000004urIAA";
                        row.name = "Total avtrekksmengde tekst";
                    }
                    else if (row.AttributeDefinitionId == null && row.name.ToLower().Contains("avtrekk innregulert"))
                    {
                        row.AttributeDefinitionId = "0tjSh00000004tFIAQ";
                        row.name = "Avtrekk innregulert tekst";
                    }


                    if (!string.IsNullOrWhiteSpace(row.sf_parent_assetid))
                    {
                        toProcess.Add(row);
                    }

                }

                // -----------------------------
                // Token refresh
                // -----------------------------
                if ((DateTime.UtcNow - tokenStart).TotalSeconds >= 600)
                {
                    sf_token = MigrateAccount.GetSalesforceTokenProd();
                    tokenStart = DateTime.UtcNow;
                }
            
                if (toProcess.Count > 0 && (toProcess.Count == 20 || counter == techrowids.Count))
                {
                    var results = UpsertAssetAttributesBulk(toProcess, sf_token, apiurl, ocpkey);
                    foreach (var res in results)
                    {
                        var row = toProcess.FirstOrDefault(x => (x.row_id ?? "") == (res.row_id ?? "") && x.refId == res.refId);
                        if (row is null)
                            continue;
                        SaveTechInfoAsset(conn, row, res.sf_tech_id, row.sf_parent_assetid, res.error);
                    }
                    toProcess.Clear();
                }

                if (counter % 10 == 0)
                    LogHelper.WriteLine($"{counter} / {techrowids.Count} processat.");
            }


            // -----------------------------
            // Ferdig
            // -----------------------------
            var totalElapsed = DateTime.Now - startTime;

            LogHelper.WriteLine($"{counter} / {techrowids.Count} processat.");
            LogHelper.WriteLine($"");
            LogHelper.WriteLine($"✅ ProcessSfComponentsTechInfo2 completed");
            //LogHelper.WriteLine($"   Components processed : {totalComponents}");
            //LogHelper.WriteLine($"   Total elapsed time   : {totalElapsed:hh\\:mm\\:ss}");

        }

        private static string CleanName(string name)
        {
            if(name == "Væskemængde l/s")
                return "Væskemengde l/s";
            if(name == "Trykfald rent")
                return "Trykkfall rent";
            if (name == "Motor påstemplet 1")
                return "Motor stemplet 1";
            if (name == "Luftmængde")
                return "Luftmengde";
            if (name == "Totalt statisk tryk")
                return "Totalt statisk trykk";
            if (name == "Kondensator, luftkølet; fabrikat/type")
                return "Kondensator, luftkjølt; fabrikat/type";
            if (name == "Frekvensomformer udsugning")
                return "Frekvensomformer";
            if (name == "Frekvensomformer indblæsning")
                return "Frekvensomformer";
            if (name == "Regulator")
                return "Regulator_";
            if (name == "Trykkfald væske")
                return "Trykkfall væske";
            if (name == "")
                return "";
            if (name == "")
                return "";
            if (name == "")
                return "";
            if (name == "")
                return "";
            if (name == "")
                return "";

            return name;
        }
    }
}