using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using Microsoft.Data.SqlClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{
    public class SyncResultCheck
    {
        public string Action { get; set; }
        public string ContractLineItemId { get; set; }
        public string CurrentServiceContractId { get; set; }
        public string DesiredServiceContractId { get; set; }
        public string PreviousAssetId { get; set; }
        public string PreviousLocationId { get; set; }
        public string NewLocationID { get; set; }
        public string NewAssetId { get; set; }
        public int HttpStatus { get; set; }
        public string Warning { get; set; }
        public string Note { get; set; }
    }

    static class CheckAndValidate
    {



        public static SyncResultCheck SyncSfContractLineItemAssetIfDifferentComposite(string AccessToken, string ContractLineItemId, string ServiceContractId, string LocationId, string AssetId, string apiUrl, string ocpKey, string ApiVersion = "65.0")
        {

            string baseUrl = $"{apiUrl}/salesforce/v1/composite";

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpKey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AccessToken);

                // 🔍 Lookup
                string soql = $"SELECT Id, LocationId, ServiceContractId, AssetId FROM ContractLineItem WHERE id = '{ContractLineItemId}'";
                string q = Uri.EscapeDataString(soql);

                var payload = new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                new
                        {
                    @method = "GET",
                    referenceId = "al",
                    url = $"/services/data/v{ApiVersion}/query/?q={q}"
                }
            }
                };

                var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");
                var resp = client.PostAsync(baseUrl, content).Result;
                string json = resp.Content.ReadAsStringAsync().Result;
                // Dim parsed = JsonConvert.DeserializeObject(Of Dynamic)(json)
                var parsed = JObject.Parse(json);
                var records = parsed["compositeResponse"][0]["body"]["records"];
                if (records.Count() == 0)
                {
                    return new SyncResultCheck()
                    {
                        Action = "noRecords",
                        ContractLineItemId = ContractLineItemId,
                        NewAssetId = null
                    };
                }
                var rec = records[0];

                string currentAssetId = rec["AssetId"]?.ToString();
                string currentLocationId = rec["LocationId"]?.ToString();
                string currentServiceContractId = rec["ServiceContractId"]?.ToString();

                // Dim rec = parsed.compositeResponse(0).body.records(0)

                // Dim currentAssetId = rec.AssetId?.ToString()
                // Dim currentLocationId = rec.LocationId?.ToString()
                // Dim currentServiceContractId = rec.ServiceContractId?.ToString()

                bool assetMissing = string.IsNullOrWhiteSpace(currentAssetId);
                bool assetDifferent = !assetMissing && (currentAssetId ?? "") != (AssetId ?? "");

                if (assetMissing || assetDifferent)
                {

                    var patchPayload = new
                    {
                        allOrNone = true,
                        compositeRequest = new[] {
                    new
                            {
                        @method = "PATCH",
                        referenceId = "patchCLI",
                        url = $"/services/data/v{ApiVersion}/sobjects/ContractLineItem/{ContractLineItemId}",
                        body = new
                                {
                            AssetId,
                            LocationId
                        }
                    }
                }
                    };

                    var patchContent = new StringContent(JsonConvert.SerializeObject(patchPayload), Encoding.UTF8, "application/json");
                    var patchResp = client.PostAsync(baseUrl, patchContent).Result;

                    return new SyncResultCheck()
                    {
                        Action = "PATCH",
                        ContractLineItemId = ContractLineItemId,
                        NewAssetId = AssetId,
                        NewLocationID = LocationId,
                        HttpStatus = (int)patchResp.StatusCode
                    };
                }

                return new SyncResultCheck()
                {
                    Action = "NOOP",
                    ContractLineItemId = ContractLineItemId,
                    NewAssetId = currentAssetId
                };

            }

        }
        public class SFContractLineItemV2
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
        public static List<SFContractLineItemV2> GetChkSFContractLineItems(SqlConnection conn, string LN_ROW_ID = null)
        {

            var results = new List<SFContractLineItemV2>();

            using (var cmd = conn.CreateCommand())
            {

                if (string.IsNullOrWhiteSpace(LN_ROW_ID))
                {
                    cmd.CommandText = "SELECT * FROM tbl_sf_ContractLineItems";
                }
                else
                {
                    cmd.CommandText = "SELECT * FROM tbl_sf_ContractLineItems WHERE LN_ROW_ID = @LN_ROW_ID";
                    cmd.Parameters.AddWithValue("@LN_ROW_ID", LN_ROW_ID);
                }

                using (var reader = cmd.ExecuteReader())
                {

                    while (reader.Read())
                    {

                        SFContractLineItemV2 @init = new SFContractLineItemV2();
                        var item = (@init.LN_ROW_ID = reader["LN_ROW_ID"]?.ToString(), @init.PROD_INT_ID = reader["PROD_INT_ID"]?.ToString(), @init.OWNER_ASSET_NUM = reader["OWNER_ASSET_NUM"]?.ToString(), @init.PART_NUM = reader["PART_NUM"]?.ToString(), @init.T13NAME = reader["T13NAME"]?.ToString(), @init.MAPPED_TO = reader["MAPPED_TO"]?.ToString(), @init.ERRORMSG = reader["ERRORMSG"]?.ToString(), @init.DOC_AGREE_ID = reader["DOC_AGREE_ID"]?.ToString(), @init.PROD_CATG_CD = reader["PROD_CATG_CD"]?.ToString(), @init.PER_ADDR_ID = reader["PER_ADDR_ID"]?.ToString(), @init.LineItemID = reader["LineItemID"]?.ToString(), @init.pricebookentryId = reader["pricebookentryId"]?.ToString(), @init.prodid = reader["prodid"]?.ToString(), @init.locationid = reader["locationid"]?.ToString(), @init.contractid = reader["contractid"]?.ToString(), @init.assetid = reader["assetid"]?.ToString(), @init).@init;

                        // Nullable types (må håndteres eksplisitt)
                        if (!(reader["COST"] is DBNull))
                        {
                            item.COST = Convert.ToDecimal(reader["COST"]);
                        }

                        if (!(reader["QTY"] is DBNull))
                        {
                            item.QTY = Convert.ToInt32(reader["QTY"]);
                        }

                        results.Add(item);

                    }

                }
            }

            return results;

        }
        public static void CheckUpdateSFLineitems(SqlConnection conn, OracleConnection connection, string sf_token, string dep, string apiurl, string ocpkey, string speciellAvtale = null)
        {

            sf_token = MigrateAccount.GetSalesforceTokenProd();

            var sf_contracts = ContractLineItems.GetAllSfAvtaleRecords(conn, dep, speciellAvtale: speciellAvtale);

            var start = DateTime.UtcNow;
            var counter = 0;

            foreach (var b in sf_contracts)
            {
                counter++;

                // 🔄 refresh token hver ~60 min
                if ((DateTime.UtcNow - start).TotalSeconds >= 3590d)
                {
                    sf_token = MigrateAccount.GetSalesforceTokenProd();
                    start = DateTime.UtcNow;
                }

                LogHelper.WriteLine($"{counter}/{sf_contracts.Count()}. Contract..................: {b.name} ({b.avtaleid})");

                var lineitems = ContractLineItems.GetSiebelAgreementItems(b.avtaleid, connection);

                foreach (var lin in lineitems)
                {

                    var lineitemsCost = ContractLineItems.GetSiebelAgreementItemsCost(connection, new[] { lin.LN_ROW_ID });

                    foreach (var cost in lineitemsCost)
                    {

                        var item = GetChkSFContractLineItems(conn, cost.LN_ROW_ID);

                        if (item is not null && item.Count > 0)
                        {

                            if (!string.IsNullOrEmpty(lin.ASSET_ID))
                            {

                                var assetData = ContractLineItems.GetSfAssetRecord(conn, lin.ASSET_ID);

                                if (assetData is null)
                                {
                                    LogHelper.WriteLine($"Asset {lin.ASSET_ID} mangler ({lin.OWNER_ASSET_NUM})? ");
                                    continue;
                                }

                                string ContractLineItemId = item[0].LineItemID;
                                string LocationId = assetData.LocationId;
                                string Assetid = assetData.asset_sf_id;
                                string ServiceContractId = b.ContractID;

                                var svar2 = SyncSfContractLineItemAssetIfDifferentComposite(sf_token, ContractLineItemId, ServiceContractId, LocationId, Assetid, ocpkey, apiurl);

                                if (svar2.Action == "noRecords")
                                {
                                    var record2 = ContractLineItems.GetSfContractLineItems(conn, cost.LN_ROW_ID);
                                    record2[0].locationid = svar2.NewLocationID;
                                    record2[0].assetid = svar2.NewAssetId;
                                    record2[0].ERRORMSG = "no SFRecords";

                                    LogHelper.WriteLine($"no UPDATED SF Record missing: {cost.LN_ROW_ID}");

                                    //ContractLineItems.SaveSfContractLineItem(conn, record2[0]);
                                }
                                else if (svar2.Action != "NOOP")
                                {


                                    var record2 = ContractLineItems.GetSfContractLineItems(conn, cost.LN_ROW_ID);
                                    record2[0].locationid = svar2.NewLocationID;
                                    record2[0].assetid = svar2.NewAssetId;

                                    //LogHelper.WriteLine($"UPDATED: {cost.LN_ROW_ID}");

                                    ContractLineItems.SaveSfContractLineItem(conn, record2[0]);
                                }

                                else
                                {

                                    var record3 = ContractLineItems.GetSfContractLineItems(conn, cost.LN_ROW_ID);

                                    //LogHelper.WriteLine($"NO CHANGE: {cost.LN_ROW_ID}");

                                    //ContractLineItems.SaveSfContractLineItem(conn, record3[0]);

                                }
                            }
                        }


                        else if (cost.BILLABLE_FLG == "Y")
                        {
                            LogHelper.WriteLine($"Lineitem not created? : {cost.LN_ROW_ID}");

                        }

                    }
                }
            }

        }
    }
}