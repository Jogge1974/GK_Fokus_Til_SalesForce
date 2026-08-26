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
    public class Rad
    {
        public string fk_Avtale { get; set; }
        public string fk_AvtaleNo { get; set; }
        public string fk_Bygg { get; set; }
        public string fk_Fakturakontakt { get; set; }
        public string fk_ByggKontakt { get; set; }
        public bool sf_contact_billing { get; set; }
        public bool sf_contact_bygg { get; set; }
        public List<rapp_sfContact> sf_contact { get; set; }

    }

    public class rapp_sfContact
    {
        public string ContactName { get; set; }
        public string ContactEpost { get; set; }
        public string ContactRole { get; set; }
        public List<rapp_Bygg> Bygg { get; set; }
        public List<rapp_Accounts> accounts { get; set; }
    }

    public class rapp_Bygg
    {
        public string bygg { get; set; }
        public string role { get; set; }
    }

    public class rapp_Accounts
    {
        public string AccountName { get; set; }
        public string Role { get; set; }
    }

    public static class SalesforceContactModule
    {
        public static void LookUpContacts(string sftoken, string apiurl, string ocpkey, IEnumerable<string> dep, OracleConnection connection, SqlConnection conn)
        {
            try
            {
                // Dim deps = ${dep}
                var oracleAvtaler = GetOracleContactData.GetAvtalerNOfromOracle(connection, dep);
                var allContacts = GetOracleContactData.LoadAllSfContacts(conn);
                var allBygg = Locations1.GetByggRecords(conn);
                string avtalen = "Brochs gate 3"; // "Ytre Enebakk bhg A" '"Gunnar Nilsensgt. 25"
                var rp = new List<Rad>();
                // For Each avtale In oracleAvtaler.Where(Function(c) c.AvtaleNavn = avtalen)
                foreach (var avtale in oracleAvtaler)
                {
                    LogHelper.WriteLine($" - {avtale.AvtaleNavn}");
                    var BillRp = new List<rapp_sfContact>();
                    var accRp = new List<rapp_Accounts>();
                    var byggRp = new List<rapp_Bygg>();




                    var found = allContacts.Where(c => (c.FkRowId ?? "") == (avtale.billing_id ?? ""));
                    if (found.Count() > 0)
                    {
                        var svar = GetContactFullComposite(apiurl, sftoken, ocpkey, found.ElementAtOrDefault(0).SfContactId);
                        foreach (var sv in svar)
                        {
                            foreach (var ac in sv.AccountRelations)
                            {
                                var acc = new rapp_Accounts()
                                {
                                    AccountName = localAccount.GetAccountsByIdPrefix(conn, ac.AccountId)[0].Name,
                                    Role = ac.Role
                                };
                                accRp.Add(acc);
                            }
                            foreach (var by in sv.Locations)
                            {
                                string Bygget = allBygg.Where(c => (c.ByggSfId ?? "") == (by.LocationId ?? "")).ElementAtOrDefault(0).ByggAddr;
                                var byg = new rapp_Bygg()
                                {
                                    bygg = Bygget,
                                    role = by.Role
                                };
                                byggRp.Add(byg);
                            }
                            var Contacten = new rapp_sfContact()
                            {
                                ContactName = sv.Name,
                                ContactEpost = sv.Email,
                                ContactRole = "Billing",
                                accounts = accRp,
                                Bygg = byggRp
                            };
                            BillRp.Add(Contacten);
                        }
                    }

                    var found2 = allContacts.Where(c => (c.FkRowId ?? "") == (avtale.contact_id ?? ""));
                    if (found2.Count() > 0)
                    {
                        var svar2 = GetContactFullComposite(apiurl, sftoken, ocpkey, found2.ElementAtOrDefault(0).SfContactId);
                        accRp = new List<rapp_Accounts>();
                        byggRp = new List<rapp_Bygg>();
                        foreach (var sv in svar2)
                        {
                            if (sv.AccountRelations is null)
                            {

                            }
                            foreach (var ac in sv.AccountRelations)
                            {
                                var acc = new rapp_Accounts()
                                {
                                    AccountName = localAccount.GetAccountsByIdPrefix(conn, ac.AccountId)[0].Name,
                                    Role = ac.Role
                                };
                                accRp.Add(acc);
                            }
                            bool funnet = false;
                            if (sv.Locations.Count == 0)
                            {
                                string Bygget = allBygg.Where(c => (c.ByggRowId ?? "") == (avtale.BYGGID ?? "")).ElementAtOrDefault(0).ByggSfId;
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sftoken, contactId: found2.ElementAtOrDefault(0).SfContactId, locationId: Bygget, ocpkey: ocpkey, apiurl: apiurl, role: "Building", businessSegment: "Ventilation", contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                                funnet = true;
                            }
                            foreach (var by in sv.Locations)
                            {
                                string currBygg = allBygg.Where(c => (c.ByggRowId ?? "") == (avtale.BYGGID ?? "")).ElementAtOrDefault(0).ByggSfId;
                                if ((by.LocationId ?? "") == (currBygg ?? ""))
                                {
                                    funnet = true;
                                }
                                string Bygget = allBygg.Where(c => (c.ByggSfId ?? "") == (by.LocationId ?? "")).ElementAtOrDefault(0).ByggAddr;
                                var byg = new rapp_Bygg()
                                {
                                    bygg = Bygget,
                                    role = by.Role
                                };
                                byggRp.Add(byg);
                            }
                            if (funnet == false)
                            {
                                string Bygget = allBygg.Where(c => (c.ByggRowId ?? "") == (avtale.BYGGID ?? "")).ElementAtOrDefault(0).ByggSfId;
                                var result = SalesforceContactLocationService.UpsertSfContactLocationCompositeAsync(accessToken: sftoken, contactId: found2.ElementAtOrDefault(0).SfContactId, locationId: Bygget, ocpkey: ocpkey, apiurl: apiurl, role: "Building", businessSegment: null, contactType: "External", failIfMultiple: true).GetAwaiter().GetResult();
                            }
                            var Contacten = new rapp_sfContact()
                            {
                                ContactName = sv.Name,
                                ContactEpost = sv.Email,
                                ContactRole = "Bygg",
                                accounts = accRp,
                                Bygg = byggRp
                            };
                            BillRp.Add(Contacten);
                        }
                    }
                    string byggAddr = "";
                    var byggdata = Locations1.GetByggRecord(conn, avtale.BYGGID);
                    if (byggdata is not null)
                    {
                        byggAddr = byggdata.ByggAddr;
                    }

                    var ln = new Rad()
                    {
                        fk_Avtale = avtale.AvtaleNavn,
                        fk_AvtaleNo = avtale.PO_NUM,
                        fk_Bygg = byggAddr,
                        fk_ByggKontakt = avtale.contact_first_name + " " + avtale.contact_last_name + " (" + avtale.contact_email_addr + ")",
                        fk_Fakturakontakt = avtale.billingfirstname + " " + avtale.billinglastname + " (" + avtale.billing_email_addr + ")",
                        sf_contact_billing = !string.IsNullOrEmpty(avtale.billing_id),
                        sf_contact_bygg = !string.IsNullOrEmpty(avtale.contact_id),
                        sf_contact = BillRp
                    };
                    rp.Add(ln);
                }
                string json = JsonConvert.SerializeObject(rp, Formatting.Indented);
                System.IO.File.WriteAllText(System.IO.Path.Combine(LoggerFactory.ReportDirectory, "contact3.json"), json);
            }
            // If contacts.Count > 0 Then
            // Dim c = contacts(0)

            // LogHelper.WriteLine(c.Name)

            // For Each acr In c.AccountRelations
            // LogHelper.WriteLine("Account: " & acr.AccountId)
            // Next

            // For Each Loc In c.Locations
            // LogHelper.WriteLine("Location: " & Loc.LocationId)
            // Next
            // End If

            catch (Exception ex)
            {
                LogHelper.WriteLine(ex.Message);
            }
        }
        public static List<SfContactFull> GetContactFullComposite(string apiUrl, string sfToken, string ocpKey, string contactId)
        {

            using (var client = new HttpClient())
            {

                client.DefaultRequestHeaders.Add("Authorization", sfToken);
                client.DefaultRequestHeaders.Add("Ocp-Apim-Subscription-Key", ocpKey);

                // --------------------------------------
                // COMPOSITE REQUEST (3 queries)
                // --------------------------------------
                var compositeBody = new JObject(new JProperty("allOrNone", true), new JProperty("compositeRequest", new JArray(new JObject(new JProperty("method", "GET"), new JProperty("referenceId", "contact"), new JProperty("url", $"/services/data/v62.0/query?q=" + Uri.EscapeDataString($"SELECT Id, Name, Email FROM Contact WHERE Id = '{contactId}' LIMIT 1"))), new JObject(new JProperty("method", "GET"), new JProperty("referenceId", "acr"), new JProperty("url", $"/services/data/v62.0/query?q=" + Uri.EscapeDataString($"SELECT Id, AccountId, Roles FROM AccountContactRelation WHERE ContactId = '{contactId}'"))), new JObject(new JProperty("method", "GET"), new JProperty("referenceId", "loc"), new JProperty("url", $"/services/data/v62.0/query?q=" + Uri.EscapeDataString($"SELECT Id, Location__c,Role__c FROM ContactLocation__c WHERE Contact__c = '{contactId}'"))))));

                var content = new StringContent(compositeBody.ToString(), Encoding.UTF8, "application/json");

                string url = $"{apiUrl}/salesforce/v1/composite";

                var resp = client.PostAsync(url, content).GetAwaiter().GetResult();

                if (!resp.IsSuccessStatusCode)
                {
                    string err = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    throw new Exception("Composite query failed: " + err);
                }

                string json = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var obj = JObject.Parse(json);

                // --------------------------------------
                // PARSE RESULT
                // --------------------------------------
                JArray responses = (JArray)obj["compositeResponse"];

                var contactResp = responses.FirstOrDefault(x => x["referenceId"]?.ToString() == "contact");
                var acrResp = responses.FirstOrDefault(x => x["referenceId"]?.ToString() == "acr");
                var locResp = responses.FirstOrDefault(x => x["referenceId"]?.ToString() == "loc");

                var result = new List<SfContactFull>();

                var contactRecords = contactResp["body"]["records"];

                if (contactRecords.Count() == 0)
                {
                    return result;
                }

                var contactRec = contactRecords[0];

                SfContactFull @init = new SfContactFull();
                var contact = (@init.Id = contactRec["Id"].ToString(), @init.Name = contactRec["Name"]?.ToString(), @init.Email = contactRec["Email"]?.ToString(), @init.AccountRelations = new List<SfAccountContactRelation>(), @init.Locations = new List<SfContactLocation>(), @init).@init;

                // --------------------------------------
                // ACR
                // --------------------------------------
                foreach (var rec in acrResp["body"]["records"])
                {
                    SfAccountContactRelation @init1 = new SfAccountContactRelation();
                    contact.AccountRelations.Add((@init1.Id = rec["Id"].ToString(), @init1.AccountId = rec["AccountId"]?.ToString(), @init1.Role = rec["Roles"]?.ToString(), @init1).@init1);
                }

                // --------------------------------------
                // LOCATIONS
                // --------------------------------------
                foreach (var rec in locResp["body"]["records"])
                {
                    SfContactLocation @init2 = new SfContactLocation();
                    contact.Locations.Add((@init2.Id = rec["Id"].ToString(), @init2.LocationId = rec["Location__c"]?.ToString(), @init2.Role = rec["Role__c"]?.ToString(), @init2).@init2);
                }

                result.Add(contact);

                return result;

            }

        }

    }
}