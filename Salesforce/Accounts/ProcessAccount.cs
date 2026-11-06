using System;
using System.Diagnostics;
using System.Linq;
// === ServiceNext build 2026-08-20-A — nyeste kode; verifiser mot siste git-commit ===
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic.CompilerServices;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;

namespace MigrateFokusToSF
{

    static class ProcessAccount
    {
        public static MigrateAccount.SfAccount ProcessSingleCustomer(MigrateAccount.DpCustomer dpCust, SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string p_url, string env, OAuthConfig custkey, string sourceUrl, string sourceOcpKey, string sourceToken)
        {
            var result = new MigrateAccount.SfAccount();
            result.Name = dpCust.Name;
            var t = new MigrateAccount.StepTimer();

            // --- DEBUG: spor denne kunden gjennom stegene (Kunde:DebugReskontro) ---
            bool dbg = AppConfig.IsCustomerDebug(dpCust.CustomerId);
            if (dbg)
                LogHelper.WriteLine($"DEBUG[{dpCust.CustomerId}] ProcessSingleCustomer START navn='{dpCust.Name}' company='{dpCust.CompanyId}' grp='{dpCust.CustomerGroupId}'");

            // DK (companyId 410) er solgt -> skal ikke i SF. Skipp uten SF-bruker/kunde.
            if (dpCust.CompanyId == "410")
            {
                if (dbg)
                    LogHelper.WriteLine($"DEBUG[{dpCust.CustomerId}] STOPP: DK (companyId 410, solgt) -> ingen SF/PASS2");
                LogHelper.WriteLine(" - Not Created.: - DK (solgt, utelatt)");
                MigrateAccount.LastCustomerCategory = "DK-utelatt";
                MigrateAccount.RunStats.DkExcluded += 1;
                result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                result.CustomerID__c = dpCust.CustomerId;
                result.dpid = dpCust.Id;
                result.dp_row_id = dpCust.NnNumber;
                result.Name = dpCust.Name;
                result.errormsg = "DK excluded";
                return result;
            }

            // -----------------------------
            // 2. Avtaler FØRST (SQLite, billig) – trengs for privat-gaten, så vi unngår
            // Oracle-oppslaget for kunder som uansett skal skippes.
            // -----------------------------
            var avtaler = GetProject.GetDpProject(conn, "", CustomerInfoId: dpCust.CustomerId, companyId: "210");
            t.Lap("PSC-2-Avtaler");

            int countAvtaler = avtaler.Where(a => (a.@type == "SA" || a.@type == "EN") && a.status == "N").Count();
            int countAvtalerAny = avtaler.Where(a => a.@type == "SA" || a.@type == "EN").Count();
            bool isPrivateOrEmployee = dpCust.CustomerGroupId == "11" || dpCust.CustomerGroupId == "40";

            // Rask skip UTEN Oracle: privat/employee (11/40) uten avtale, opprettet før 2026-02-01
            // skal ikke opprettes. Sparer den dyre live-Oracle-turen for disse (~40% av køen).
            DateTime createdDate;
            if (isPrivateOrEmployee && countAvtaler == 0 && DateTime.TryParse(dpCust.CreatedAtUtc, out createdDate) && createdDate < new DateTime(2026, 2, 1))
            {
                if (dbg)
                    LogHelper.WriteLine($"DEBUG[{dpCust.CustomerId}] STOPP: Privat/Employee (grp={dpCust.CustomerGroupId}) uten avtale, opprettet {dpCust.CreatedAtUtc} < 2026-02-01 -> ingen SF/PASS2");
                LogHelper.WriteLine(" - Not Created.: - Privat og Employee");
                MigrateAccount.LastCustomerCategory = "Privat/Employee";
                result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                result.CustomerID__c = dpCust.CustomerId;
                result.dpid = dpCust.Id;
                result.dp_row_id = dpCust.NnNumber;
                result.Name = dpCust.Name;
                result.errormsg = "Private or Employee";
                return result;
            }

            // -----------------------------
            // 1. Oracle-oppslag (kun for kunder som faktisk går videre)
            // -----------------------------
            string ownerid = null;
            // Lokal-først fra tbl_ora_customers (pre-staget); live-fallback hvis ikke funnet
            // tbl_ora_customers er hele det aktive settet (prestaget). Måling viste at live-fallback
            // aldri fant noe ekstra (traff=0), så vi dropper den – lokalt bom = ingen aktiv Oracle-kunde.
            var r = MigrateAccount.GetOraCustomerLocal(conn, dpCust.CompanyRegistrationNumber, dpCust.CustomerId);
            if (r is null || r.Count == 0)
            {
                MigrateAccount.RunStats.OraLocalMiss += 1;
            }
            else
            {
                MigrateAccount.RunStats.OraLocalHit += 1;
            }
            t.Lap("PSC-1-Oracle");

            string kam = null;
            string cost = null;
            string K_id = null;

            if (r is not null && r.Count > 0)
            {

                if (r.Count > 1)
                {
                    var match = r.FirstOrDefault(x => (x.NN_NR ?? "") == (dpCust.NnNumber ?? ""));

                    if (match is not null)
                    {
                        kam = match.KAM;
                        cost = match.KAM_SENT_KOSTNO;
                        K_id = r[0].K_ID;
                    }
                }

                else
                {
                    K_id = r[0].K_ID;
                    kam = r[0].KAM;
                    cost = r[0].KAM_SENT_KOSTNO;
                }

            }

            // -----------------------------
            // 3. Gate: må ha KAM eller avtale
            // -----------------------------
            if (string.IsNullOrWhiteSpace(kam) && countAvtaler == 0)
            {
                // result.StatusFK = "noEier"
                // LogHelper.WriteLine(" - blankeier")
                result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                result.CustomerID__c = dpCust.CustomerId;
                result.dpid = dpCust.Id;
                result.dp_row_id = dpCust.NnNumber;
                result.fk_row_id = K_id;
                result.Name = dpCust.Name;

                if (r.Count > 0)
                {
                    result.errormsg = "";
                    // Console.Write(" - noEier ")
                    LogHelper.Write(" - noEier ");
                    ownerid = "005Sh000005LzSDIA0";
                }
                // Return result
                else if (isPrivateOrEmployee && DateTime.TryParse(dpCust.CreatedAtUtc, out createdDate) && createdDate < new DateTime(2026, 2, 1))
                {
                    // LogHelper.WriteLine(" - Not Created: Privat og Employee")
                    LogHelper.WriteLine(" - Not Created.: - Privat og Employee");
                    result.errormsg = "Private or Employee";
                    return result;
                }
                else
                {
                    ownerid = "005Sh000005LzSDIA0";
                    result.errormsg = "";
                    // LogHelper.Write(" - NoOracle noEier (GK Koordinator) ")
                    kam = "dummy@gk.no";
                }

            }
            if (kam == "SADMIN" && countAvtaler == 0)
            {
                // result.StatusFK = "noEier"
                // LogHelper.WriteLine(" - SADMIN")
                result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                result.CustomerID__c = dpCust.CustomerId;
                result.dpid = dpCust.Id;
                result.dp_row_id = dpCust.NnNumber;
                result.fk_row_id = K_id;
                result.Name = dpCust.Name;
                result.errormsg = "SADMIN";
                ownerid = "005Sh000005LzSDIA0";
                // Return result
            }

            // -----------------------------
            // 4. BusinessType-sjekk (Privat / Employee)
            // -----------------------------


            if (isPrivateOrEmployee && countAvtaler == 0 && DateTime.TryParse(dpCust.CreatedAtUtc, out createdDate) && createdDate < new DateTime(2026, 2, 1))
            {
                // LogHelper.WriteLine(" - Not Created: Privat og Employee")
                LogHelper.WriteLine(" - Not Created.: - Privat og Employee");
                // result.StatusDP = "Not Created: Privat og Employee"
                result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                result.CustomerID__c = dpCust.CustomerId;
                result.dpid = dpCust.Id;
                result.dp_row_id = dpCust.NnNumber;
                result.fk_row_id = K_id;
                result.Name = dpCust.Name;
                // result.errormsg = "noEier"
                result.errormsg = "Private or Employee";
                return result;
                // Else

            }

            if (isPrivateOrEmployee && DateTime.TryParse(dpCust.CreatedAtUtc, out createdDate) && createdDate > new DateTime(2026, 2, 1))
            {
                // Console.Write(" - Privat kunde: " & dpCust.Name)
                // LogHelper.Write(" - Privat kunde: " & dpCust.Name)
            }
            // -----------------------------
            // 5. Finn DP-bruker (KAM)
            // -----------------------------
            GetUsers.DpUser dprecord = null;

            if (!string.IsNullOrWhiteSpace(kam))
            {
                string upnnr = new string(kam.Where(char.IsDigit).ToArray());
                dprecord = GetUsers.GetDpUser(upnnr, conn);
            }

            // fallback til org / workorder – 1–1 beholdt
            // If dprecord Is Nothing AndAlso Not String.IsNullOrWhiteSpace(cost) Then
            // Dim dep = GetDpOrg(cost, conn)
            // If dep IsNot Nothing AndAlso dep.Manager IsNot Nothing Then
            // dprecord = GetDpUser(dep.Manager.Id, conn)
            // End If
            // End If
            if (dprecord is null && !string.IsNullOrWhiteSpace(cost))
            {
                var dep = GetOrgData.GetDpOrg(cost, conn);
                if (dep is not null && dep.Manager is not null)
                {

                    string mgrId = null;

                    if (dep.Manager is JObject)
                    {
                        mgrId = ((JObject)dep.Manager).Value<string>("id");
                    }
                    else if (dep.Manager is JToken)
                    {
                        mgrId = ((JToken)dep.Manager).Value<string>("id");
                    }

                    if (!string.IsNullOrWhiteSpace(mgrId))
                    {
                        dprecord = GetUsers.GetDpUser(mgrId, conn);
                    }
                }
            }


            // -----------------------------
            // 6. Salesforce owner
            // Dim ownerId As String = Nothing
            string upn = "";
            if (kam == "dummy@gk.no")
            {
                upn = kam;
            }
            if (dprecord is not null && !string.IsNullOrWhiteSpace(dprecord.UserPrincipalName))
            {
                upn = dprecord.UserPrincipalName;
                ownerid = MigrateAccount.GetSFOwnerID(dprecord.UserPrincipalName, sfToken, conn, dprecord.UserPrincipalName.Split('@')[0].ToUpper(), dprecord, p_url);
            }

            if (string.IsNullOrWhiteSpace(ownerid))
            {
                if (countAvtalerAny > 0)
                {
                    foreach (var avtale in avtaler)
                    {
                        string upnnr = avtale.projectManagerEmployeeNr;
                        int argresult = default;
                        if (!string.IsNullOrWhiteSpace(upnnr) && int.TryParse(upnnr, out argresult))
                        {
                            dprecord = GetUsers.GetDpUser(upnnr, conn);
                            if (dprecord is null)
                            {
                                ownerid = "005Sh000005LzSDIA0"; // GK Koordinator
                            }
                            else if (!string.IsNullOrWhiteSpace(dprecord.UserPrincipalName))
                            {
                                ownerid = MigrateAccount.GetSFOwnerID(dprecord.UserPrincipalName, sfToken, conn, dprecord.UserPrincipalName, dprecord, p_url);
                            }
                            else
                            {
                                ownerid = "005Sh000005LzSDIA0";
                            }
                        }

                        else
                        {
                            // upnnr er tom eller inneholder annet enn tall → ikke slå opp
                            ownerid = "005Sh000005LzSDIA0"; // GK Koordinator
                            break;
                        }
                        // If String.IsNullOrWhiteSpace(ownerId) = False Then
                        // Exit For
                        // End If
                    }
                    if (string.IsNullOrWhiteSpace(ownerid) == false)
                    {
                        result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                        result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                        result.CustomerID__c = dpCust.CustomerId;
                        result.dpid = dpCust.Id;
                        result.dp_row_id = dpCust.NnNumber;
                        result.fk_row_id = K_id;
                        result.Name = dpCust.Name;
                        result.errormsg = "";
                    }
                }
                else
                {
                    // LogHelper.WriteLine(" - blankeier")
                    result.CompanyRegistrationNumber__c = dpCust.CompanyRegistrationNumber;
                    result.createdt = Conversions.ToDate(dpCust.CreatedAtUtc);
                    result.CustomerID__c = dpCust.CustomerId;
                    result.dpid = dpCust.Id;
                    result.dp_row_id = dpCust.NnNumber;
                    result.fk_row_id = K_id;
                    result.Name = dpCust.Name;
                    ownerid = "005Sh000005LzSDIA0";
                    result.errormsg = "";
                    // Return result
                }

            }

            t.Lap("PSC-5-DpUser+Owner");
            // -----------------------------
            // 7. Salesforce Account
            // -----------------------------
            var existing = MigrateAccount.GetSFAccountByCustomerIDv3(dpCust.Id, conn);
            t.Lap("PSC-6-GetSFAccByCust");

            MigrateAccount.SfAccount account;

            if (existing is null || existing.Id == "n/a")
            {
                account = MigrateAccount.PostCustomer(sfToken, dpCust, ownerid, dpCust.NnNumber, ocpkey, p_url, env);
                t.Lap("PSC-7-PostCustomer(SF)");
                // result.errormsg = If(account.Id = "n/a",
                // "Error during creation in SF",
                // "")
                // If account.errormsg Then
                // LogHelper.WriteLine(" - Created")
                account.Ownerid = ownerid;
                MigrateAccount.Save_SFAccount2(account, conn);
                t.Lap("PSC-8-Save_SFAccount2");
                if (account.Id is not null)
                {
                    if (upn is null)
                    {
                        Debug.Print("sjekk");
                    }
                    LogHelper.Write(" - Created");
                    MigrateAccount.RunStats.Created += 1;
                    MigrateAccount.SyncLocalSfAccountsFromSalesforceOneV2(conn, oracleConn, sfToken, p_url, ocpkey, "", custkey, account.CustomerID__c, sourceOcpKey, sourceToken, sourceUrl, r);
                    t.Lap("PSC-9-SyncV2");
                    MigrateAccount.LastCustomerCategory = "Created";   // overstyrer V2 sin Exists-kategori
                    MigrateAccount.SaveCreatedCustomer(conn, account.CustomerID__c, account.dpid, account.Id, dpCust.Name, ownerid);
                }
                // UpdateDP_OwnerID(account.dpid, upn, conn, ocpkey, sfToken, p_url)
                else
                {
                    // account.Id = Nothing → PostCustomer returnerte ingen Id → opprettelsen FEILET
                    string feil = string.IsNullOrWhiteSpace(account.errormsg) ? "ingen Id returnert fra Salesforce" : account.errormsg;
                    // Duplikat på CustomerID__c = reskontronr finnes alt i SF (samme reskontro på flere dP-kunder).
                    // Slå opp hvilken SF-konto som har reskontronr-et, så avstemmingslista viser dP-Id vs SF-Id.
                    bool erDuplikat = feil.IndexOf("DUPLICATE_VALUE", StringComparison.OrdinalIgnoreCase) >= 0;
                    string sfIdFinnes = null;
                    if (erDuplikat)
                    {
                        // SF-feilen oppgir eksakt hvilken konto det krasjer med: "...record with id: 001Sh00000..."
                        var m = System.Text.RegularExpressions.Regex.Match(feil, @"id:\s*([a-zA-Z0-9]{15,18})");
                        if (m.Success)
                            sfIdFinnes = m.Groups[1].Value;
                        // Fallback: slå opp på CustomerID__c lokalt hvis feilen ikke hadde Id
                        if (string.IsNullOrWhiteSpace(sfIdFinnes))
                            sfIdFinnes = MigrateAccount.GetSfIdByCustomerIdLocal(conn, dpCust.CustomerId);
                    }

                    // Samme kunde? Reskontro (CustomerID__c) er allerede lik (det er duplikat-nøkkelen).
                    // Ekstra sikkerhet: orgnr-match (selskaper) ELLER navn-match (private uten orgnr).
                    var sfBasic = MigrateAccount.GetSfCustomerBasicLocal(conn, sfIdFinnes);
                    string dpOrg = (dpCust.CompanyRegistrationNumber ?? "").Trim();
                    bool dpOrgBlank = string.IsNullOrEmpty(dpOrg) || dpOrg == ".";
                    bool orgMatch = !dpOrgBlank && string.Equals(dpOrg, (sfBasic.OrgNo ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                    // Navn-match gjelder kun private (blankt/"." orgnr) – ikke selskaper med reelt, ulikt orgnr.
                    bool navnMatch = dpOrgBlank && !string.IsNullOrWhiteSpace(dpCust.Name) && string.Equals(dpCust.Name.Trim(), (sfBasic.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                    bool sammeKunde = erDuplikat && !string.IsNullOrWhiteSpace(sfIdFinnes) && (orgMatch || navnMatch);

                    if (sammeKunde)
                    {
                        // Samme kunde finnes alt i SF, men mangler lokalt -> koble lokal rad til eksisterende SF-konto + synk.
                        account.Id = sfIdFinnes;
                        account.Ownerid = ownerid;
                        MigrateAccount.Save_SFAccount2(account, conn);
                        MigrateAccount.SyncLocalSfAccountsFromSalesforceOneV2(conn, oracleConn, sfToken, p_url, ocpkey, "", custkey, account.CustomerID__c, sourceOcpKey, sourceToken, sourceUrl, r);
                        MigrateAccount.RunStats.LinkedLocal += 1;
                        MigrateAccount.LastCustomerCategory = "Created-KOBLET";
                        LogHelper.WriteLine($" - Koblet lokalt til eksisterende SF-konto {sfIdFinnes} (samme kunde)");
                    }
                    else if (erDuplikat)
                    {
                        // Duplikat med ulik/blank orgnr -> ekte kollisjon, manuell vurdering.
                        LogHelper.WriteLine($" - IKKE opprettet (duplikat reskontro, ulik orgnr): finnes i SF som {sfIdFinnes ?? "?"}");
                        MigrateAccount.RunStats.DuplicateInSf += 1;
                        MigrateAccount.LastCustomerCategory = "Created-DUPLIKAT";
                        result.errormsg = feil;
                        MigrateAccount.SaveFailedCreate(conn, dpCust.CustomerId, dpCust.Id, dpCust.CompanyRegistrationNumber, dpCust.Name, feil, sfIdFinnes);
                    }
                    else
                    {
                        LogHelper.WriteLine($" - IKKE opprettet (feilet): {feil}");
                        MigrateAccount.RunStats.CreateFailed += 1;
                        MigrateAccount.LastCustomerCategory = "Created-FEILET";
                        result.errormsg = feil;
                        MigrateAccount.SaveFailedCreate(conn, dpCust.CustomerId, dpCust.Id, dpCust.CompanyRegistrationNumber, dpCust.Name, feil, sfIdFinnes);
                    }
                }
            }

            else
            {
                // LogHelper.WriteLine(" - Exists")
                if (dbg)
                    LogHelper.WriteLine($"DEBUG[{dpCust.CustomerId}] GREN: Exists (fantes i SF, Id={existing.Id}) -> kaller V2/PASS2");
                MigrateAccount.RunStats.Existing += 1;
                LogHelper.Write(" - Exists......:");
                if (isPrivateOrEmployee)
                {
                    MigrateAccount.FixPrivateAccount(existing.Id, "012Sh000003G0dRIAS", existing.Name, sfToken, p_url, ocpkey);
                }
                string id = "'" + existing.Id + "'";
                JArray Rader;
                account = existing;
                // Before-verdier for å avgjøre om noe faktisk endres (skip unødvendig Save på NOOP).
                string beforeOwner = existing.Ownerid;
                string beforeExtId = existing.ExternalID__c;
                string beforeIndustry = existing.Industry;
                string beforeDpid = existing.dpid;
                if (dbg)
                {
                    bool inProdNow = MigrateAccount.DpIdExistsInProdSource(conn, beforeDpid);
                    bool inTargetCache = MigrateAccount.DpIdExistsInTargetSource(conn, beforeDpid);
                    LogHelper.WriteLine($"DEBUG[{dpCust.CustomerId}] tbl_sf_accounts.dpid (lagret fra før)='{beforeDpid}' - finnes i PROD (tbl_dP_customers)? {inProdNow} - finnes i TEST-cache (tbl_dp_customers_target)? {inTargetCache} - dagens PROD-uttrekk sin dpid for denne reskontroen='{dpCust.Id}' (samme som lagret? {string.Equals(beforeDpid, dpCust.Id, StringComparison.OrdinalIgnoreCase)})");
                }
                // Fersk dpid fra dagens PROD-uttrekk - dP sin egen id for reskontroen kan endre seg over
                // tid, og skal alltid gjenspeile det ferskeste (raden er nøkkelsatt på reskontro, ikke dpid).
                account.dpid = dpCust.Id;
                if (string.IsNullOrEmpty(existing.ExternalID__c))
                {
                    Rader = MigrateAccount.GetAccountIDs(id, ocpkey, p_url);
                    if (Rader is null)
                    {
                        LogHelper.Write(" finner ikke ExternalID__c");
                    }
                    else
                    {
                        string extId = Rader[0].Value<string>("ExternalID__c");
                        account.ExternalID__c = extId;
                    }

                }
                // account.Industry = ""
                account.Ownerid = ownerid;
                account.costcenterno = cost;
                account.updatedt = DateTime.Now;
                // account
                // result.StatusSF = "Found in SF"
                // Kun lagre når owner/ExternalID/Industry/dpid faktisk endret seg (updatedt endres da òg).
                // costcenterno inngår ikke – den er en lokal skygge fra Oracle som ikke brukes videre.
                bool accEndret = !string.Equals((beforeOwner ?? "").Trim(), (account.Ownerid ?? "").Trim(), StringComparison.Ordinal) || !string.Equals((beforeExtId ?? "").Trim(), (account.ExternalID__c ?? "").Trim(), StringComparison.Ordinal) || !string.Equals((beforeIndustry ?? "").Trim(), (account.Industry ?? "").Trim(), StringComparison.Ordinal) || !string.Equals((beforeDpid ?? "").Trim(), (account.dpid ?? "").Trim(), StringComparison.Ordinal);
                try
                {
                    //if (accEndret)
                        MigrateAccount.Save_SFAccount2(account, conn);
                    t.Lap("PSC-8-Save_SFAccount2");
                    // GetSFAccountByCustomerIDv3()
                    if (upn is null)
                    {
                        Debug.Print("sjekk");
                    }
                    MigrateAccount.SyncLocalSfAccountsFromSalesforceOneV2(conn, oracleConn, sfToken, p_url, ocpkey, "", custkey, account.CustomerID__c, sourceOcpKey, sourceToken, sourceUrl, r);
                    t.Lap("PSC-9-SyncV2");
                }
                // UpdateDP_OwnerID(account.dpid, upn, conn, ocpkey, sfToken, p_url)
                catch (Exception ex)
                {
                    // WriteLog(ex)
                    LogHelper.WriteLine(ex.Message);
                }
            }




            // result.AntallAvtaler = countAvtaler
            // result.StatusFK = "Ok"

            return null;
        }


    }
}