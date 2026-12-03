using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    // =========================
    // DTO-klasser
    // =========================

    public class ByggRecord
    {
        public string ByggRowId { get; set; }
        public string ExternalId { get; set; }
        public string LocationType { get; set; }
        public string CountryCode { get; set; }
        public string PostalCode { get; set; }
        public string City { get; set; }
        public string StreetName { get; set; }
        public decimal? Latitude { get; set; }
        public decimal? Longitude { get; set; }
        public string ByggSfId { get; set; }
        public string ErrMsg { get; set; }
        public string ExternalID__c { get; set; }
        public string AccountId { get; set; }
        public string IsActive { get; set; }
        public string Category { get; set; }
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
    }

    public class SfAssetRecord
    {
        public string Asset_Id { get; set; }
        public string Asset_Sf_Id { get; set; }
        public string Name { get; set; }
        public string ErrMsg { get; set; }
    }

    public class SfAsset
    {
        public string Id { get; set; }
        public string AccountId { get; set; }
        public string LocationId { get; set; }
        public string Condition__c { get; set; }
    }

    public class SfAssetPatch
    {
        public string AssetId { get; set; }
        public string LocationId { get; set; }
        public string AccountId { get; set; }
        public string Condition__c { get; set; }
    }

    public class SfAccount2
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string CustomerID__c { get; set; }
        public string CompanyRegistrationNumber__c { get; set; }
        public string ErrorMsg { get; set; }
        public string Fk_Row_Id { get; set; }
        public string Dp_Row_Id { get; set; }
        public string ExternalID__c { get; set; }
        public string DpId { get; set; }
    }

    // =========================
    // Hovedservice
    // =========================

    public class SfSystemLocationSyncService
    {

        private readonly string _apiUrl;
        private readonly string _ocpKey;
        private readonly string _defaultAccountId;

        public SfSystemLocationSyncService(string apiUrl, string ocpKey, string defaultAccountId = "001Sh00000g69YPIA")
        {
            _apiUrl = apiUrl.TrimEnd('/');
            _ocpKey = ocpKey;
            _defaultAccountId = defaultAccountId;
        }

        public void Sync(SqlConnection sqlite, OracleConnection oracle, string sfToken)
        {

            var byggListe = GetByggWithAccountAndSfId(sqlite);
            bool Sync = false;
            foreach (var bygg in byggListe.OrderBy(x => x.StreetName))
            {

                if (Sync == false)
                {
                    LogHelper.WriteLine("");
                }
                else
                {
                    Sync = false;
                }
                LogHelper.Write($"{bygg.StreetName} - {bygg.PostalCode} {bygg.City} : ");

                var systems = GetAssetLevel1FromOracle(oracle, bygg.ByggRowId);
                if (systems is null || systems.Count == 0)
                {
                    LogHelper.WriteLine(" . No Systems");
                    Sync = true;
                    continue;
                }

                var oracleBySfAssetId = new Dictionary<string, OracleSystemAsset>(StringComparer.OrdinalIgnoreCase);
                var sfAssetIds = new List<string>();

                foreach (var sys in systems)
                {
                    var sfSystem = GetSFAssetRecord(sqlite, sys.AssetRowId);

                    if (sfSystem is null || string.IsNullOrWhiteSpace(sfSystem.Asset_Sf_Id))
                    {
                        // LogHelper.WriteLine(" . 3No Systems")
                        continue;
                    }

                    sfAssetIds.Add(sfSystem.Asset_Sf_Id);
                    oracleBySfAssetId[sfSystem.Asset_Sf_Id] = sys;
                }

                if (sfAssetIds.Count == 0)
                {
                    // LogHelper.WriteLine(" . 4No Systems")
                    continue;
                }

                var sfAssets = GetSalesforceAssetsBulk(sfToken, sfAssetIds);
                if (sfAssets is null || sfAssets.Count == 0)
                {
                    LogHelper.WriteLine(" . No SF Systems");
                    continue;
                }

                var patchList = new List<SfAssetPatch>();

                foreach (var sfAsset in sfAssets)
                {

                    if (!oracleBySfAssetId.ContainsKey(sfAsset.Id))
                    {
                        LogHelper.WriteLine(" . No Oracle Systems");
                        continue;
                    }

                    var oracleSystem = oracleBySfAssetId[sfAsset.Id];

                    var dpCustomer = GetDpCustomerV2(sqlite, oracleSystem.AccountOrgNo, oracleSystem.AccountReskontro);

                    string resolvedAccountId = ResolveAccountId(sqlite, dpCustomer);

                    bool locationNeedsUpdate = !string.Equals(NullSafe(sfAsset.LocationId), NullSafe(bygg.ByggSfId), StringComparison.OrdinalIgnoreCase);

                    bool accountNeedsUpdate = !string.Equals(NullSafe(sfAsset.AccountId), NullSafe(resolvedAccountId), StringComparison.OrdinalIgnoreCase);
                    string tgData = oracleSystem.TG is null ? "" : "TG" + oracleSystem.TG;
                    bool tgNeedsUpdate = !string.Equals(NullSafe(sfAsset.Condition__c), NullSafe(tgData), StringComparison.OrdinalIgnoreCase);

                    if (locationNeedsUpdate || accountNeedsUpdate || tgNeedsUpdate)
                    {
                        patchList.Add(new SfAssetPatch()
                        {
                            AssetId = sfAsset.Id,
                            LocationId = bygg.ByggSfId,
                            AccountId = resolvedAccountId,
                            Condition__c = tgData
                        });
                    }

                }
                Sync = true;
                if (patchList.Count > 0)
                {
                    LogHelper.WriteLine($"  Oppdaterer {patchList.Count} system-assets");
                    SendCompositePatch(sfToken, patchList);
                }
                else
                {
                    LogHelper.WriteLine("  Ingen oppdateringer nødvendig");
                }

            }

        }

        // =========================
        // SQLite: Bygg
        // =========================

        public List<ByggRecord> GetByggWithAccountAndSfId(SqlConnection conn)
        {

            var results = new List<ByggRecord>();

            string sql = @"SELECT bygg_row_id,
                externalid,
                locationType,
                CountryCode,
                PostalCode,
                City,
                StreetName,
                latitude,
                longitude,
                bygg_sf_id,
                errmsg,
                ExternalID__c,
                accountid
         FROM tbl_sf_Bygg
         WHERE accountid IS NOT NULL
           AND bygg_sf_id IS NOT NULL";

            using (var cmd = new SqlCommand(sql, conn))
            {
                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        var item = new ByggRecord()
                        {
                            ByggRowId = DbString(reader, "bygg_row_id"),
                            ExternalId = DbString(reader, "externalid"),
                            LocationType = DbString(reader, "locationType"),
                            CountryCode = DbString(reader, "CountryCode"),
                            PostalCode = DbString(reader, "PostalCode"),
                            City = DbString(reader, "City"),
                            StreetName = DbString(reader, "StreetName"),
                            ByggSfId = DbString(reader, "bygg_sf_id"),
                            ErrMsg = DbString(reader, "errmsg"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            AccountId = DbString(reader, "accountid")
                        };

                        item.Latitude = DbDecimal(reader, "latitude");
                        item.Longitude = DbDecimal(reader, "longitude");

                        results.Add(item);

                    }

                }
            }

            return results;

        }

        // =========================
        // Oracle: Level 1 systemer
        // Beholder spørringen uendret
        // =========================

        public List<OracleSystemAsset> GetAssetLevel1FromOracle(OracleConnection conn, string perAddrID)
        {

            var results = new List<OracleSystemAsset>();

            if (conn.State != ConnectionState.Open)
            {
                conn.Open();
            }

            string sql = @"
SELECT /*+ ALL_ROWS */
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
       T26.X_ASSET_STATE_GRD as TG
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
      AND (T26.PER_ADDR_ID = :perAddrID)
ORDER BY T22.OWNER_ASSET_NUM,
         T13.NAME,
         T26.PAR_ASSET_ID,
         T19.NAME";

            using (var cmd = conn.CreateCommand())
            {

                cmd.CommandText = sql;
                cmd.Parameters.Add("perAddrID", OracleDbType.Varchar2).Value = perAddrID;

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
                            TG = DbString(reader, "TG")
                        };

                        results.Add(item);

                    }

                }
            }

            return results;

        }

        // =========================
        // SQLite: SF asset mapping
        // =========================

        public SfAssetRecord GetSFAssetRecord(SqlConnection conn, string assetId)
        {

            string sql = "SELECT * FROM tbl_sf_asset WHERE asset_id = @asset_id";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@asset_id", assetId);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new SfAssetRecord()
                        {
                            Asset_Id = DbString(reader, "asset_id"),
                            Asset_Sf_Id = DbString(reader, "asset_sf_id"),
                            Name = DbString(reader, "name"),
                            ErrMsg = DbString(reader, "errmsg")
                        };
                    }
                }
            }

            return null;

        }

        // =========================
        // SQLite: DP customer
        // =========================

        public DataRow GetDpCustomerV2(SqlConnection conn, string orgno, string reskontro)
        {

            orgno = NullSafe(orgno).Trim();
            reskontro = NullSafe(reskontro).Trim();

            if (orgno.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                orgno = "";
            if (reskontro.Equals("n/a", StringComparison.OrdinalIgnoreCase))
                reskontro = "";

            if (string.IsNullOrWhiteSpace(orgno) && string.IsNullOrWhiteSpace(reskontro))
            {
                return null;
            }

            string whereClause;

            if (!string.IsNullOrEmpty(orgno) && !string.IsNullOrEmpty(reskontro))
            {
                whereClause = "(companyRegistrationNumber = @orgno AND customerId = @reskontro)";
            }
            else if (!string.IsNullOrEmpty(orgno))
            {
                whereClause = "(companyRegistrationNumber = @orgno)";
            }
            else
            {
                whereClause = "(customerId = @reskontro)";
            }

            string sql = $@"SELECT TOP (1) *
  FROM tbl_dP_customers
  WHERE {whereClause}";

            using (var cmd = new SqlCommand(sql, conn))
            {

                if (!string.IsNullOrEmpty(orgno))
                {
                    cmd.Parameters.AddWithValue("@orgno", orgno);
                }

                if (!string.IsNullOrEmpty(reskontro))
                {
                    cmd.Parameters.AddWithValue("@reskontro", reskontro);
                }

                using (var adapter = new SqlDataAdapter(cmd))
                {
                    var dt = new DataTable();
                    adapter.Fill(dt);

                    if (dt.Rows.Count == 0)
                    {
                        return null;
                    }

                    return dt.Rows[0];
                }

            }

        }

        // =========================
        // SQLite: SF account by DP id
        // =========================

        public SfAccount2 GetSFAccountByCustomerIDv3(string fkRowId, SqlConnection conn)
        {

            string sql = "SELECT * FROM tbl_sf_accounts WHERE dpid = @fk_row_id AND id <> 'n/a'";

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@fk_row_id", fkRowId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (reader.Read())
                    {
                        return new SfAccount2()
                        {
                            Id = DbString(reader, "Id"),
                            Name = DbString(reader, "Name"),
                            CustomerID__c = DbString(reader, "CustomerID__c"),
                            CompanyRegistrationNumber__c = DbString(reader, "CompanyRegistrationNumber__c"),
                            ErrorMsg = DbString(reader, "errormsg"),
                            Fk_Row_Id = DbString(reader, "fk_row_id"),
                            Dp_Row_Id = DbString(reader, "dp_row_id"),
                            ExternalID__c = DbString(reader, "ExternalID__c"),
                            DpId = DbString(reader, "dpid")
                        };
                    }

                }
            }

            return null;

        }

        // =========================
        // Resolve account
        // =========================

        private string ResolveAccountId(SqlConnection conn, DataRow customer)
        {

            if (customer is null)
            {
                return _defaultAccountId;
            }

            string customerId = NullSafe(customer["id"]?.ToString());
            if (string.IsNullOrWhiteSpace(customerId))
            {
                return _defaultAccountId;
            }

            var sfAcc = GetSFAccountByCustomerIDv3(customerId, conn);
            if (sfAcc is null || string.IsNullOrWhiteSpace(sfAcc.Id))
            {
                return _defaultAccountId;
            }

            return sfAcc.Id;

        }

        // =========================
        // Salesforce: batch SOQL
        // =========================

        private List<SfAsset> GetSalesforceAssetsBulk(string token, List<string> assetIds)
        {

            var results = new List<SfAsset>();

            foreach (var chunk in ChunkStrings(assetIds.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), 200))
            {

                var safeIds = chunk.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => $"'{x.Replace("'", @"\'")}'");

                string inClause = string.Join(",", safeIds);

                if (string.IsNullOrWhiteSpace(inClause))
                {
                    continue;
                }

                string soql = $"SELECT Id,AccountId,LocationId,Condition__c FROM Asset WHERE Id IN ({inClause})";

                string url = $"{_apiUrl}/salesforce/v1/query/?q={Uri.EscapeDataString(soql)}";

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.Add("Authorization", token);
                    client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", _ocpKey);

                    string json = client.GetStringAsync(url).Result;
                    var doc = JObject.Parse(json);
                    JArray records = doc["records"] as JArray;

                    if (records is null)
                    {
                        continue;
                    }

                    foreach (JObject r in records)
                    {
                        SfAsset @init = new SfAsset();
                        results.Add((@init.Id = r["Id"]?.ToString(), @init.AccountId = r["AccountId"]?.ToString(), @init.LocationId = r["LocationId"]?.ToString(), @init.Condition__c = r["Condition__c"].ToString(), @init).@init);
                    }

                }

            }

            return results;

        }

        // =========================
        // Salesforce: composite patch
        // =========================

        private void SendCompositePatch(string token, List<SfAssetPatch> patches)
        {

            if (patches is null || patches.Count == 0)
            {
                return;
            }

            foreach (var chunk in ChunkObjects(patches, 25))
            {

                var requests = new List<object>();

                foreach (var p in chunk)
                {

                    var body = new Dictionary<string, object>();

                    if (!string.IsNullOrWhiteSpace(p.LocationId))
                    {
                        body["LocationId"] = p.LocationId;
                    }

                    if (!string.IsNullOrWhiteSpace(p.AccountId))
                    {
                        body["AccountId"] = p.AccountId;
                    }
                    if (p.Condition__c is not null)
                    {
                        body["Condition__c"] = p.Condition__c;
                        if (p.Condition__c == "TG2" || p.Condition__c == "TG3")
                        {
                            body["ConditionNote__c"] = ",";
                        }
                        else
                        {
                            body["ConditionNote__c"] = " ";
                        }

                    }

                    if (body.Count == 0)
                    {
                        continue;
                    }

                    requests.Add(new
                    {
                        @method = "PATCH",
                        url = $"/services/data/v62.0/sobjects/Asset/{p.AssetId}",
                        referenceId = $"asset_{p.AssetId}",
                        body
                    });

                }

                if (requests.Count == 0)
                {
                    continue;
                }

                var payload = new
                {
                    allOrNone = true,
                    compositeRequest = requests
                };

                PostComposite(token, payload);

            }

        }

        private void PostComposite(string token, object payload)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", token);
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", _ocpKey);

                string json = JsonConvert.SerializeObject(payload);

                var resp = client.PostAsync($"{_apiUrl}/salesforce/v1/composite", new StringContent(json, Encoding.UTF8, "application/json")).Result;

                string respJson = resp.Content.ReadAsStringAsync().Result;

                if (!resp.IsSuccessStatusCode)
                {
                    throw new Exception($"Composite PATCH feilet: {resp.StatusCode} {respJson}");
                }

            }

        }

        // =========================
        // Helpers
        // =========================

        private string DbString(IDataRecord reader, string columnName)
        {
            int ord = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ord))
                return null;
            string s = Convert.ToString(reader.GetValue(ord));
            if (string.IsNullOrWhiteSpace(s))
                return null;
            return s.Trim();
        }

        private decimal? DbDecimal(IDataRecord reader, string columnName)
        {
            int ord = reader.GetOrdinal(columnName);
            if (reader.IsDBNull(ord))
                return default;
            return Convert.ToDecimal(reader.GetValue(ord));
        }

        private string NullSafe(string value)
        {
            return value ?? "";
        }

        private IEnumerable<List<string>> ChunkStrings(List<string> source, int size)
        {
            int i = 0;
            while (i < source.Count)
            {
                yield return source.Skip(i).Take(size).ToList();
                i += size;
            }
        }

        private IEnumerable<List<T>> ChunkObjects<T>(List<T> source, int size)
        {
            int i = 0;
            while (i < source.Count)
            {
                yield return source.Skip(i).Take(size).ToList();
                i += size;
            }
        }

    }
}