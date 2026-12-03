using Microsoft.Data.SqlClient;
using MigrateFokusToSF.Domain.Models;
using Oracle.ManagedDataAccess.Client;
using SalesForce;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using static MigrateFokusToSF.SfContactModule;

namespace MigrateFokusToSF
{

    static class Avtale
    {
        public class SfAvtaleRecord
        {
            public string AvtaleId { get; set; }
            public string Name { get; set; }
            public string AccountId { get; set; }
            public string ContactId { get; set; }
            public string CostCenterId__c { get; set; }
            public string OwnerId { get; set; }
            public string StartDate { get; set; }
            public string Term { get; set; }
            public string OrderNumber__c { get; set; }
            public string ContractID { get; set; }
            public string ErrMsg { get; set; }
            public string ByggId { get; set; }
            public string InvoicingMethod__c { get; set; }
            public string PaymentMethod__c { get; set; }
            public string ContractType__c { get; set; }
        }
        public class DpProject
        {

            public string ProjectId { get; set; }
            public string Name { get; set; }
            public string Type { get; set; }
            public string ParentProjectId { get; set; }
            public string CostCentreId { get; set; }
            public string Category1Id { get; set; }
            public string ProductType { get; set; }
            public string CompanyId { get; set; }
            public string ProjectManagerEmployeeNr { get; set; }
            public string SellerId { get; set; }
            public string ProjectDurationCreatedAt { get; set; }
            public string DateFrom { get; set; }
            public string DateTo { get; set; }
            public string CompletedDate { get; set; }
            public string CustomerInfoId { get; set; }
            public string CustomerReference { get; set; }
            public string Status { get; set; }
            public string BuildingId { get; set; }
            public string Contract { get; set; }

        }


        public class ServiceContractResult
        {
            public string RowId { get; set; }
            public string ErrorMsg { get; set; }
        }

        /// <summary>
        /// Hämtar ett ServiceContract från Salesforce med dess Salesforce-id.
        /// Returnerar null om posten inte finns.
        /// </summary>
        public static async Task<SalesForce.ServiceContract> GetServiceContractByIdAsync(string sfToken,string id,string ocpkey,string apiurl)
        {
            if (string.IsNullOrWhiteSpace(sfToken))
                return null;
            if (string.IsNullOrWhiteSpace(id))
                return null;
            if (string.IsNullOrWhiteSpace(ocpkey))
                return null;
            if (string.IsNullOrWhiteSpace(apiurl))
                return null;

            using (var client = new HttpClient())
            using (var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{apiurl.TrimEnd('/')}/salesforce/v1/sobjects/ServiceContract/{Uri.EscapeDataString(id)}"))
            {
                request.Headers.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);
                request.Headers.Add("Ocp-apim-subscription-key", ocpkey);

                using (var response = await client.SendAsync(request))
                {
                    if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                        return null;

                    string json = await response.Content.ReadAsStringAsync();

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"Kunde inte hämta ServiceContract '{id}'. " +
                            $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {json}");
                    }

                    var contract = JsonSerializer.Deserialize<SalesForce.ServiceContract>(
                        json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (contract is null)
                        throw new JsonException($"Salesforce returnerade ett tomt ServiceContract för id '{id}'.");

                    return contract;
                }
            }
        }

        private static DpProject GetDpProjectByProjectId(SqlConnection conn, string projectId, string companyId)
        {

            string sql = @"SELECT TOP (1) * FROM tbl_dp_projects
         WHERE projectId = @projectId
         AND companyId = @companyId";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@projectId", string.IsNullOrEmpty(projectId) ? global::System.DBNull.Value : projectId);
                cmd.Parameters.AddWithValue("@companyId", string.IsNullOrEmpty(companyId) ? global::System.DBNull.Value : companyId);

                using (var reader = cmd.ExecuteReader())
                {

                    if (!reader.Read())
                    {
                        return null;
                    }

                    var project = new DpProject()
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
                    };

                    return project;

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

        public static SfResult UpdateSFAvtaleAsyncOriginal(SqlConnection conn, OracleConnection connection, string AvtaleID, string prodUrl, string ocpKey, string tokenProj, MigrateAccount.SfAccount account, string sfToken, string contactid)
        {
            var UpdRes = new SfResult();
            var fkAvtaler = GetOracleContactData.GetAvtalerNOfromOracleByAvtaleId(connection, AvtaleID);
            foreach (var b in fkAvtaler)
            {

                var existing = GetSfAvtaleRecord(conn, b.AVTALEID);

                if (existing is null || string.IsNullOrEmpty(existing.ContractID))
                {

                    // Dim contacts = GetSFContactsByAccountID(conn, account.Id)

                    // If contacts.Count = 0 Then
                    // SaveSfAvtaleRecord(conn, New SfAvtaleRecord With {
                    // .AvtaleId = b.AVTALEID,
                    // .Name = b.AvtaleNavn,
                    // .ErrMsg = "Contact not available"
                    // }).GetAwaiter.GetResult()
                    // Continue For
                    // End If

                    var dp = GetDpProjectByProjectId(conn, b.PO_NUM.Replace("2-", ""), b.GK_SELSKAP);

                    var sfUser = MigrateAccount.Get_SFUser(b.KAM2, conn);
                    string ownerId = sfUser is not null ? sfUser.Sf_UserId : null;

                    var @record = new SfAvtaleRecord()
                    {
                        AvtaleId = b.AVTALEID,
                        Name = b.AvtaleNavn,
                        AccountId = account.Id,
                        ContactId = contactid,
                        CostCenterId__c = b.DEPNO,
                        OwnerId = ownerId,
                        OrderNumber__c = b.PO_NUM.Replace("2-", ""),
                    };

                    if (dp is not null)
                    {
                        @record.StartDate = DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd");
                    }
                    else
                    {
                        @record.ErrMsg = "No DP Project match";
                    }

                    if (b.PriceType == "Y")
                    {
                        @record.InvoicingMethod__c = "T&M";
                        @record.PaymentMethod__c = null;
                    }
                    else if (b.PriceType == "N")
                    {
                        @record.InvoicingMethod__c = "Fixed Price";
                        @record.PaymentMethod__c = b.PrePaid == "Y" ? "In Advance" : "After";
                    }

                    if (b.AGREE_CD != null && b.AGREE_CD == "Subscription")
                    {
                        @record.ContractType__c = "Subscription";
                    }

                    var result = PostServiceContractAsync(sfToken, @record, ocpKey, prodUrl).GetAwaiter().GetResult();

                    @record.ContractID = result.RowId;
                    @record.ErrMsg = result.ErrorMsg;
                    UpdRes.SfId = result.RowId;
                    LogHelper.WriteLine($" -- Avtalen opprettet.: {result.ErrorMsg}");

                    SaveSfAvtaleRecord(conn, @record).GetAwaiter().GetResult();
                }

                else
                {
                    var salesforceAvtale = GetServiceContractByIdAsync(sfToken, existing.ContractID, ocpKey, prodUrl).GetAwaiter().GetResult();

                    if (salesforceAvtale is not null)
                    {
                        bool changes = false;
                        if (b.PriceType == "Y" && salesforceAvtale.InvoicingMethod__c != "T&M")
                        {
                            salesforceAvtale.InvoicingMethod__c = "T&M";
                            salesforceAvtale.PaymentMethod__c = null;
                            changes = true;
                        }
                        else if (b.PriceType == "N" && salesforceAvtale.InvoicingMethod__c != "Fixed Price")
                        {
                            salesforceAvtale.InvoicingMethod__c = "Fixed Price";
                            salesforceAvtale.PaymentMethod__c = b.PrePaid == "Y" ? "In Advance" : "After";
                            changes = true;
                        }
                        else if (b.PriceType == "N" && salesforceAvtale.InvoicingMethod__c == "Fixed Price")
                        {
                            if (b.PrePaid == "Y" && salesforceAvtale.PaymentMethod__c != "In Advance")
                            {
                                salesforceAvtale.PaymentMethod__c = "In Advance";
                                changes = true;
                            }
                            else if (b.PrePaid == "N" && salesforceAvtale.PaymentMethod__c != "After")
                            {
                                salesforceAvtale.PaymentMethod__c = "After";
                                changes = true;
                            }
                        }
                        if (changes)
                        {
                            var svar = PatchServiceContractAsync2(sfToken, salesforceAvtale, ocpKey, prodUrl).GetAwaiter().GetResult();
                        }
                    }


                    if (existing.ContactId is null || string.IsNullOrEmpty(existing.ByggId))
                    {
                        var dp = GetDpProjectByProjectId(conn, b.PO_NUM.Replace("2-", ""), b.GK_SELSKAP);

                        var @record = new SfAvtaleRecord()
                        {
                            AvtaleId = b.AVTALEID,
                            ContactId = contactid,
                            AccountId = account.Id,
                            Name = b.AvtaleNavn,
                            CostCenterId__c = b.DEPNO,
                            OwnerId = MigrateAccount.Get_SFUser(b.KAM2, conn).Sf_UserId,
                            OrderNumber__c = b.PO_NUM.Replace("2-", ""),
                            ErrMsg = null,
                            ContractID = existing.ContractID,
                            StartDate = dp is not null && !string.IsNullOrEmpty(dp.DateFrom) ? DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd") : existing.StartDate,
                            Term = existing.Term,
                            ByggId = b.BYGGID
                        };
                        if (dp is not null)
                        {
                            @record.StartDate = DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd");
                        }
                        else
                        {
                            @record.ErrMsg = "No DP Project match";
                        }
                        if (contactid is null)
                        {
                            Debug.Print("ding");
                        }
                        LogHelper.WriteLine($"  -- Avtalen oppdater med mangelende contact.: {contactid}");
                        SaveSfAvtaleRecord(conn, @record).GetAwaiter().GetResult();
                    }
                    UpdRes.SfId = existing.ContractID;
                    LogHelper.WriteLine("  -- Avtalen finnes allerede fra før");
                }

            }
            return UpdRes;
        }


        public static SfResult UpdateSFAvtaleAsync(SqlConnection conn, OracleConnection connection, AvtaleRow avtale, string prodUrl, string ocpKey, string tokenProj, MigrateAccount.SfAccount account, string sfToken, string contactid)
        {
            var UpdRes = new SfResult();

            var existing = GetSfAvtaleRecord(conn, avtale.AVTALEID);

            if (existing is null || string.IsNullOrEmpty(existing.ContractID))
            {
                var dp = GetDpProjectByProjectId(conn, avtale.PO_NUM.Replace("2-", ""), avtale.GK_SELSKAP);

                var sfUser = MigrateAccount.Get_SFUser(avtale.KAM2, conn);
                string ownerId = sfUser is not null ? sfUser.Sf_UserId : null;

                var @record = new SfAvtaleRecord()
                {
                    AvtaleId = avtale.AVTALEID,
                    Name = avtale.AvtaleNavn,
                    AccountId = account.Id,
                    ContactId = contactid,
                    CostCenterId__c = avtale.DEPNO,
                    OwnerId = ownerId,
                    OrderNumber__c = avtale.PO_NUM.Replace("2-", ""),
                    ByggId = avtale.BYGGID
                };

                if (dp is not null)
                {
                    @record.StartDate = DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd");
                }
                else
                {
                    @record.ErrMsg = "No DP Project match";
                }

                if (avtale.PriceType == "Y")
                {
                    @record.InvoicingMethod__c = "T&M";
                    @record.PaymentMethod__c = null;
                }
                else if (avtale.PriceType == "N")
                {
                    @record.InvoicingMethod__c = "Fixed Price";
                    @record.PaymentMethod__c = avtale.PrePaid == "Y" ? "In Advance" : "After";
                }

                if (avtale.AGREE_CD != null && avtale.AGREE_CD == "Subscription")
                {
                    @record.ContractType__c = "Subscription";
                }

                var result = PostServiceContractAsync(sfToken, @record, ocpKey, prodUrl).GetAwaiter().GetResult();

                @record.ContractID = result.RowId;
                @record.ErrMsg = result.ErrorMsg;
                UpdRes.SfId = result.RowId;
                LogHelper.WriteLine($" -- Avtalen opprettet.: {result.ErrorMsg}");


                SaveSfAvtaleRecord(conn, @record).GetAwaiter().GetResult();
            }

            else
            {
                var salesforceAvtale = GetServiceContractByIdAsync(sfToken, existing.ContractID, ocpKey, prodUrl).GetAwaiter().GetResult();

                if (salesforceAvtale is not null)
                {
                    bool changes = false;
                    if (avtale.PriceType == "Y" && salesforceAvtale.InvoicingMethod__c != "T&M")
                    {
                        salesforceAvtale.InvoicingMethod__c = "T&M";
                        salesforceAvtale.PaymentMethod__c = null;
                        changes = true;
                    }
                    else if (avtale.PriceType == "N" && salesforceAvtale.InvoicingMethod__c != "Fixed Price")
                    {
                        salesforceAvtale.InvoicingMethod__c = "Fixed Price";
                        salesforceAvtale.PaymentMethod__c = avtale.PrePaid == "Y" ? "In Advance" : "After";
                        changes = true;
                    }
                    else if (avtale.PriceType == "N" && salesforceAvtale.InvoicingMethod__c == "Fixed Price")
                    {
                        if (avtale.PrePaid == "Y" && salesforceAvtale.PaymentMethod__c != "In Advance")
                        {
                            salesforceAvtale.PaymentMethod__c = "In Advance";
                            changes = true;
                        }
                        else if (avtale.PrePaid == "N" && salesforceAvtale.PaymentMethod__c != "After")
                        {
                            salesforceAvtale.PaymentMethod__c = "After";
                            changes = true;
                        }
                    }
                    if (changes)
                    {
                        var svar = PatchServiceContractAsync2(sfToken, salesforceAvtale, ocpKey, prodUrl).GetAwaiter().GetResult();
                    }
                }


                if (existing.ContactId is null || string.IsNullOrEmpty(existing.ByggId))
                {
                    var dp = GetDpProjectByProjectId(conn, avtale.PO_NUM.Replace("2-", ""), avtale.GK_SELSKAP);

                    var @record = new SfAvtaleRecord()
                    {
                        AvtaleId = avtale.AVTALEID,
                        ContactId = contactid,
                        AccountId = account.Id,
                        Name = avtale.AvtaleNavn,
                        CostCenterId__c = avtale.DEPNO,
                        OwnerId = MigrateAccount.Get_SFUser(avtale.KAM2, conn).Sf_UserId,
                        OrderNumber__c = avtale.PO_NUM.Replace("2-", ""),
                        ErrMsg = null,
                        ContractID = existing.ContractID,
                        StartDate = dp is not null && !string.IsNullOrEmpty(dp.DateFrom) ? DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd") : existing.StartDate,
                        Term = existing.Term,
                        ByggId = avtale.BYGGID
                    };
                    if (dp is not null)
                    {
                        @record.StartDate = DateTime.Parse(dp.DateFrom).ToString("yyyy-MM-dd");
                    }
                    else
                    {
                        @record.ErrMsg = "No DP Project match";
                    }
                    if (contactid is null)
                    {
                        Debug.Print("ding");
                    }
                    LogHelper.WriteLine($"  -- Avtalen oppdater med mangelende contact.: {contactid}");
                    SaveSfAvtaleRecord(conn, @record).GetAwaiter().GetResult();
                }
                UpdRes.SfId = existing.ContractID;
                LogHelper.WriteLine("  -- Avtalen finnes allerede fra før");
            }


            return UpdRes;
        }
        public static SfAvtaleRecord GetSfAvtaleRecord(SqlConnection conn, string avtaleId)
        {

            using (var cmd = new SqlCommand("SELECT * FROM tbl_sf_avtale WHERE avtaleid=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(avtaleId) ? global::System.DBNull.Value : avtaleId);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new SfAvtaleRecord()
                        {
                            AvtaleId = reader["avtaleid"].ToString(),
                            ContractID = reader["ContractID"] is DBNull ? null : reader["ContractID"].ToString(),
                            ContactId = reader["ContactId"] is DBNull ? null : reader["ContactId"].ToString(),
                            AccountId = reader["AccountId"] is DBNull ? null : reader["AccountId"].ToString(),
                            CostCenterId__c = reader["CostCenterId__c"] is DBNull ? null : reader["CostCenterId__c"].ToString(),
                            Name = reader["Name"] is DBNull ? null : reader["Name"].ToString(),
                            Term = reader["Term"] is DBNull ? null : reader["Term"].ToString()
                        };
                    }
                }
            }

            return null;
        }

        private static List<SfContactLookupResult> GetSFContactsByAccountID(SqlConnection conn, string accountId)
        {

            var list = new List<SfContactLookupResult>();

            using (var cmd = new SqlCommand("SELECT sf_contactid FROM tbl_sf_contact WHERE sf_accountid=@id", conn))
            {
                cmd.Parameters.AddWithValue("@id", string.IsNullOrEmpty(accountId) ? global::System.DBNull.Value : accountId);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        list.Add(new SfContactLookupResult() { SfContactId = reader["sf_contactid"].ToString() });
                }
            }

            return list;
        }

        public async static Task SaveSfAvtaleRecord(SqlConnection conn, SfAvtaleRecord @record)
        {

            string sql = @"MERGE tbl_sf_avtale AS tgt
USING (SELECT @avtaleid AS avtaleid, @name AS name, @AccountId AS AccountId, @ContactId AS ContactId, @CostCenterId__c AS CostCenterId__c, @OwnerID AS OwnerID, @StartDate AS StartDate,
@Term AS Term, @OrderNumber__c AS OrderNumber__c, @ContractID AS ContractID, @errmsg AS errmsg, @created AS created, @updated AS updated, @byggId AS byggId, @ContractType__c AS ContractType__c) AS src
ON tgt.avtaleid = src.avtaleid
WHEN MATCHED THEN UPDATE SET
name=src.name,
AccountId=src.AccountId,
ContactId=src.ContactId,
CostCenterId__c=src.CostCenterId__c,
OwnerID=src.OwnerID,
StartDate=src.StartDate,
Term=src.Term,
OrderNumber__c=src.OrderNumber__c,
ContractID=src.ContractID,
errmsg=src.errmsg,
updated=src.updated,
byggId=src.byggId,
ContractType__c=src.ContractType__c
WHEN NOT MATCHED THEN INSERT
(avtaleid,name,AccountId,ContactId,CostCenterId__c,OwnerID,StartDate,
Term,OrderNumber__c,ContractID,errmsg,created,updated, byggId, ContractType__c)
VALUES
(src.avtaleid,src.name,src.AccountId,src.ContactId,src.CostCenterId__c,src.OwnerID,src.StartDate,
src.Term,src.OrderNumber__c,src.ContractID,src.errmsg,src.created,src.updated,src.byggId, src.ContractType__c);";

            using (var cmd = new SqlCommand(sql, conn))
            {

                cmd.Parameters.AddWithValue("@avtaleid", string.IsNullOrEmpty(@record.AvtaleId) ? global::System.DBNull.Value : @record.AvtaleId);
                cmd.Parameters.AddWithValue("@name", string.IsNullOrEmpty(@record.Name) ? global::System.DBNull.Value : @record.Name);
                cmd.Parameters.AddWithValue("@AccountId", (object)@record.AccountId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ContactId", (object)@record.ContactId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@CostCenterId__c", (object)@record.CostCenterId__c ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@OwnerID", (object)@record.OwnerId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@StartDate", (object)@record.StartDate ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Term", DBNull.Value);
                cmd.Parameters.AddWithValue("@OrderNumber__c", string.IsNullOrEmpty(@record.OrderNumber__c) ? global::System.DBNull.Value : @record.OrderNumber__c);
                cmd.Parameters.AddWithValue("@ContractID", (object)@record.ContractID ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@errmsg", (object)@record.ErrMsg ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@created", DateTime.Now);
                cmd.Parameters.AddWithValue("@updated", DateTime.Now);
                cmd.Parameters.AddWithValue("@byggId", string.IsNullOrEmpty(@record.ByggId) ? global::System.DBNull.Value : @record.ByggId);
                cmd.Parameters.AddWithValue("@ContractType__c", string.IsNullOrEmpty(@record.ContractType__c) ? global::System.DBNull.Value : @record.ContractType__c);

                await cmd.ExecuteNonQueryAsync();
            }

        }
        private async static Task<ServiceContractResult> PostServiceContractAsync(string sfToken, SfAvtaleRecord record, string ocpkey, string apiurl)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);

                Dictionary<string, string> body = new Dictionary<string, string>
                {
                    ["Name"] = record.Name,
                    ["AccountId"] = record.AccountId,
                    ["ContactId"] = record.ContactId,
                    ["CostCenterId__c"] = record.CostCenterId__c,
                    ["OwnerId"] = record.OwnerId,
                    ["StartDate"] = record.StartDate,
                    ["InvoicingMethod__c"] = record.InvoicingMethod__c,
                    ["PaymentMethod__c"] = record.PaymentMethod__c
                };

                if (record.ContractType__c == "Subscription")
                {
                    body["ContractType__c"] = record.ContractType__c;
                }

                string payload = JsonSerializer.Serialize(new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                new
                        {
                    @method = "POST",
                    url = "/services/data/v62.0/sobjects/ServiceContract",
                    referenceId = "ContractRef",
                    body
                }
            }
                });


                var response = await client.PostAsync($"{apiurl}/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json"));

                string json = await response.Content.ReadAsStringAsync();

                // =========================
                // SAFE PARSE JSON
                // =========================
                JsonDocument doc;
                try
                {
                    doc = JsonDocument.Parse(json);
                }
                catch (Exception ex)
                {
                    return new ServiceContractResult()
                    {
                        RowId = null,
                        ErrorMsg = "Invalid JSON: " + ex.Message + " | " + json
                    };
                }

                var root = doc.RootElement;

                // =========================
                // CHECK STRUCTURE
                // =========================
                JsonElement argvalue = default;
                if (!root.TryGetProperty("compositeResponse", out argvalue))
                {
                    return new ServiceContractResult()
                    {
                        RowId = null,
                        ErrorMsg = "Missing compositeResponse: " + json
                    };
                }

                var comp = root.GetProperty("compositeResponse")[0];
                var resultbody = comp.GetProperty("body");
                int status = comp.GetProperty("httpStatusCode").GetInt32();

                // =========================
                // SUCCESS
                // =========================
                if (status == 200 || status == 201)
                {

                    JsonElement argvalue1 = default;
                    if (resultbody.ValueKind == JsonValueKind.Object && resultbody.TryGetProperty("id", out argvalue1))
                    {

                        string id = resultbody.GetProperty("id").GetString();

                        return new ServiceContractResult()
                        {
                            RowId = id,
                            ErrorMsg = null
                        };
                    }

                    else
                    {
                        return new ServiceContractResult()
                        {
                            RowId = null,
                            ErrorMsg = "Missing id in success response: " + body.ToString()
                        };
                    }

                }

                // =========================
                // ERROR (Salesforce format)
                // =========================
                if (resultbody.ValueKind == JsonValueKind.Array && resultbody.GetArrayLength() > 0)
                {

                    var err = resultbody[0];

                    string msg = null;
                    string code = null;

                    JsonElement argvalue2 = default;
                    if (err.TryGetProperty("message", out argvalue2))
                    {
                        msg = err.GetProperty("message").GetString();
                    }

                    JsonElement argvalue3 = default;
                    if (err.TryGetProperty("errorCode", out argvalue3))
                    {
                        code = err.GetProperty("errorCode").GetString();
                    }

                    return new ServiceContractResult()
                    {
                        RowId = null,
                        ErrorMsg = $"{code}: {msg}"
                    };

                }

                // =========================
                // FALLBACK
                // =========================
                return new ServiceContractResult()
                {
                    RowId = null,
                    ErrorMsg = "Unknown response format: " + body.ToString()
                };

            }

        }
        private async static Task<ServiceContractResult> PatchServiceContractAsync2(string sfToken, ServiceContract sfAvtale, string ocpkey, string apiurl)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Ocp-apim-subscription-key", ocpkey);
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", sfToken);

                string payload = JsonSerializer.Serialize(new
                {
                    allOrNone = true,
                    compositeRequest = new[] {
                new
                        {
                    @method = "PATCH",
                    url = $"/services/data/v62.0/sobjects/ServiceContract/{sfAvtale.Id}",
                    referenceId = "ServiceContractRef",
                    body = new
                            {
                        sfAvtale.InvoicingMethod__c,
                        sfAvtale.PaymentMethod__c
                    }
                }
            }
                });

                var response = await client.PostAsync($"{apiurl}/salesforce/v1/composite", new StringContent(payload, Encoding.UTF8, "application/json"));

                string json = await response.Content.ReadAsStringAsync();
                var doc = JsonDocument.Parse(json);

                int httpCode = doc.RootElement.GetProperty("compositeResponse")[0].GetProperty("httpStatusCode").GetInt32();

                return new ServiceContractResult()
                {
                    RowId = httpCode.ToString(),
                    ErrorMsg = null
                };

            }
        }



    }
}

namespace SalesForce
{
    /// <summary>
    /// Ett ServiceContract-objekt från Salesforce. Okända Salesforce-fält
    /// sparas i AdditionalFields så att inget i API-svaret går förlorat.
    /// </summary>
    public class ServiceContract
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string AccountId { get; set; }
        public string ContactId { get; set; }
        public string CostCenterId__c { get; set; }
        public string OwnerId { get; set; }
        public DateTime? StartDate { get; set; }
        public int? Term { get; set; }
        public string Status { get; set; }
        public string InvoicingMethod__c { get; set; }
        public string PaymentMethod__c { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> AdditionalFields { get; set; }
    }
}
