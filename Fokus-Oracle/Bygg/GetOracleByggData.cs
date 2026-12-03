using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using MigrateFokusToSF.Domain.Models;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
// === ServiceNext build 2026-08-13-V — nyeste kode; verifiser mot siste git-commit ===
using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static MigrateFokusToSF.Locations1;
using static MigrateFokusToSF.SfContactModule;
using static MigrateFokusToSF.Validate;
using static MigrateFokusToSF.workorders;

namespace MigrateFokusToSF
{


    public static class GetOracleByggData
    {

        public static void SyncByggFraOracleToSalesForce(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {
            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, null, allDepartments: true).OrderBy(a => a.AvtaleNavn).ToList();

            //var dp_bygg = Utilities.GetDataFromSqlServer(conn, "select buildingId, systemIdReferences from tbl_dP_Bygg where isActive='True'");
            List<JObject> dp_bygg = Utilities.GetDataFromSqlServer(conn, "select buildingId, systemIdReferences, isActive from tbl_dP_Bygg where isActive='True'");
            
            Dictionary<string, string> dpByggDict = new Dictionary<string, string>();
            foreach (var row in dp_bygg)
            {
                dpByggDict[row["buildingId"].ToString()] = $"{row["systemIdReferences"].ToString()} ({row["isActive"].ToString()})";
            }

            var postnummer = Utilities.GetDataFromSqlServer(conn, "select * from tbl_postnummer");

            int totalcounter = 0;
            int counter = 0;

            counter = 0;
            totalcounter = 0;
            List<string> byggIdnToSync = new List<string>();

            LogHelper.WriteLine($"{avtaler.Count} avtaler loopas nu igenom.");

            foreach (var avtale in avtaler)
            {
                totalcounter++;

                if (counter > 0 && counter % 100 == 0)  //uppdaterar token vart 100:e bygg
                {
                    sfToken = MigrateAccount.GetSalesforceTokenProd();
                }

                if (string.IsNullOrEmpty(avtale.BYGGID.Trim()))
                {
                    continue;
                }

                //Leta upp bygg i DP
                KeyValuePair<string, string> dpBygg = dpByggDict.FirstOrDefault(b => b.Key == avtale.BYGGID.Trim());

                if(dpBygg.Key == null)
                {
                    List<JObject> sf_bygg = Utilities.GetDataFromSqlServer(conn, $"select bygg_row_id, bygg_sf_id, StreetName, PostalCode, City from tbl_sf_bygg where bygg_row_id='{avtale.BYGGID}'");
                    if (sf_bygg.Count > 0)
                    {
                        LogHelper.WriteLine($"Bygg {avtale.BYGG_ADRESSE}, {avtale.BYGG_POSTNR} {avtale.BYGG_POSTSTED} saknas i DP, men finns i tbl_sf_bygg enligt føljande:");
                        foreach (var bygg in sf_bygg)
                        {
                            LogHelper.WriteLine($"         Bygg_row_id: {bygg["bygg_row_id"]}, Bygg_sf_id: {bygg["bygg_sf_id"]}, StreetName: {bygg["StreetName"]}, PostalCode: {bygg["PostalCode"]}, City: {bygg["City"]}");
                        }
                        //Skapa upp bygg i Dataplattformen
                        //string dp_buildingId = CreateByggInDataplattform(conn, oracleConn, avtale);
                        //if(!string.IsNullOrEmpty(dp_buildingId))
                        //{
                        //    LogHelper.WriteLine($"Bygg {avtale.BYGG_ADRESSE}, {avtale.BYGG_POSTNR} {avtale.BYGG_POSTSTED} skapad i Dataplattformen med buildingId: {dp_buildingId}");
                        //}
                    }
                    else
                    {
                        //Bygg saknas i Dataplattformen og Salesforce. Skapa upp.
                        LogHelper.WriteLine($"Skapa upp {avtale.BYGG_ADRESSE}, {avtale.BYGG_POSTNR} {avtale.BYGG_POSTSTED}.");
                        //string sf_id = CreateByggInSalesforce(conn, oracleConn, sfToken, ocpkey, apiurl, avtale, postnummer);
                        //counter++;
                        //if(!string.IsNullOrEmpty(sf_id))
                        //{
                        //    byggIdnToSync.Add(sf_id);
                        //}
                    }
                }
                else if (!dpBygg.Value.Contains("Salesforce"))
                {
                    LogHelper.WriteLine($"Bygg {avtale.BYGGID} {avtale.BYGG_ADRESSE}, {avtale.BYGG_POSTNR} {avtale.BYGG_POSTSTED}, IsActive='{dpBygg.Value.Split('(')[1].TrimEnd(')')}' finns i Dataplattformen, men saknar Salesforce_id. Føljande finns i tbl_sf_bygg:");
                    List<JObject> sf_bygg = Utilities.GetDataFromSqlServer(conn, $"select bygg_row_id, bygg_sf_id, StreetName, PostalCode, City from tbl_sf_bygg where bygg_row_id='{avtale.BYGGID}'");
                    if (sf_bygg.Count > 0)
                    {
                        foreach (var bygg in sf_bygg)
                        {
                            LogHelper.WriteLine($"         Bygg_row_id: {bygg["bygg_row_id"]}, Bygg_sf_id: {bygg["bygg_sf_id"]}, StreetName: {bygg["StreetName"]}, PostalCode: {bygg["PostalCode"]}, City: {bygg["City"]}");
                        }
                    }
                    else
                    {
                        LogHelper.WriteLine($"         Inget bygg med bygg_row_id: {avtale.BYGGID} finns i tbl_sf_bygg. Tyder på att vi bør skapa upp deet i Salesforce?");

                    }
                    //string sf_id = CreateByggInSalesforce(conn, oracleConn, sfToken, ocpkey, apiurl, avtale, postnummer);
                    //counter++;
                    //if(!string.IsNullOrEmpty(sf_id))
                    //{
                    //    byggIdnToSync.Add(sf_id);
                    //}
                }
                else
                {
                    //Bygg finns redan i Dataplattformen och Salesforce.
                }

                if (byggIdnToSync.Count > 0 && byggIdnToSync.Count % 20 == 0)
                {
                    Locations1.SyncBatchAsync(conn, byggIdnToSync, sfToken, ocpkey, apiurl);  //Syncar bara ExternalIdn till tbl_sf_bygg
                    byggIdnToSync.Clear();
                }


                if (totalcounter % 1000 == 0)  //uppdaterar status vart 1000:e avtal
                {
                    LogHelper.WriteLine($"{totalcounter} av {avtaler.Count} avtaler klart.");
                }


            }

            if (byggIdnToSync.Count > 0)
                Locations1.SyncBatchAsync(conn, byggIdnToSync, sfToken, ocpkey, apiurl);

            LogHelper.WriteLine($"{totalcounter} av {avtaler.Count} avtaler klart.");
        }

        public static void SyncByggFraOracleToSalesForceNy(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {
            string sql = @"select o.byggId
                            , case when b.bygg_row_id is null then 'NY' else 'FINNS' end tbl_sf_bygg
                            , case when s.Id is null then 'NY' else 'FINNS' end 'salesforce'
                            from tbl_temp_oraclebygg o
                            left join tbl_sf_Bygg b on o.byggId=b.bygg_row_id
                            left join tbl_temp_salesforcebygg s on b.bygg_sf_id=s.Id
                            where o.byggId!='' 
                            and len(dbo.RemoveSpecialChars(o.postalCode)) <= 4 
                            and (b.bygg_row_id is null or s.Id is null)
                            order by o.byggAdress";
            List<JObject> nyeByggFraFokus = Utilities.GetDataFromSqlServer(conn, sql);

            var postnummer = Utilities.GetDataFromSqlServer(conn, "select * from tbl_postnummer");

            int totalcounter = 0;
            int counter = 0;

            counter = 0;
            totalcounter = 0;
            List<string> byggIdnToSync = new List<string>();

            LogHelper.WriteLine($"{nyeByggFraFokus.Count} nya bygg.");

            foreach (JObject bygg in nyeByggFraFokus)
            {
                totalcounter++;

                if (counter > 0 && counter % 100 == 0)  //uppdaterar token vart 100:e bygg
                {
                    sfToken = MigrateAccount.GetSalesforceTokenProd();
                }

                if (string.IsNullOrEmpty(bygg["byggId"].ToString().Trim()))
                {
                    continue;
                }

                var byggOracle = Locations1.GetByggNOfromOracleByByggId(oracleConn, bygg["byggId"].ToString().Trim()).FirstOrDefault();

                byggOracle.ByggAddr = byggOracle.ByggAddr.Replace("  ", " ").Trim();
                byggOracle.ByggZipcode = byggOracle.ByggZipcode.Replace(" ", "").Trim();

                if(CheckPostnummer(byggOracle, postnummer))
                {
                    ResultBygg result = Locations1.SkapaNyttByggISalesforce(conn, sfToken, ocpkey, apiurl, byggOracle);

                    if (result == null)
                    {
                        LogHelper.WriteLine($"Bygg {bygg["byggId"]} gick inte att skapa. Resultatet returnerade NULL");
                        continue;
                    }

                    if (!string.IsNullOrEmpty(result.ErrMsg))
                    {
                        LogHelper.WriteLine($"Bygg {bygg["byggId"]} kunde inte uppdateras i Salesforce. Felmeddelande: {result.ErrMsg}");
                        continue;
                    }

                    //Dataplattformen uppdaterar vi i særskild ordning
                }

            }
        }


        public static void UppdateraByggItbl_sf_bygg_med_korrekt_byggId(SqlConnection conn, OracleConnection oracleConn)
        {
            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, null, allDepartments: true).OrderBy(a => a.AvtaleNavn).ToList();
            List<TempBygg> oracleBygg = avtaler.Select(a => new TempBygg
            {
                ByggRowId = a.BYGGID,
                StreetName = a.BYGG_ADRESSE,
                PostalCode = a.BYGG_POSTNR,
                City = a.BYGG_POSTSTED
            }).Distinct(new TempByggComparer()).ToList();

            List<JObject> sf_bygg = Utilities.GetDataFromSqlServer(conn, "select bygg_row_id, StreetName, PostalCode, City from tbl_sf_bygg where locationType != 'ConsignmentStock'");

            List<TempBygg> sfBygg = new List<TempBygg>();
            foreach (var row in sf_bygg)
            {
                sfBygg.Add(new TempBygg
                {
                    ByggRowId = row["bygg_row_id"].ToString(),
                    StreetName = row["StreetName"].ToString(),
                    PostalCode = row["PostalCode"].ToString(),
                    City = row["City"].ToString()
                });
            }

            int counter = 0;
            foreach (var avtale in oracleBygg)
            {
                counter++;
                
                List<TempBygg> bygg = sfBygg.Where(b => b.StreetName == avtale.StreetName && b.PostalCode == avtale.PostalCode && b.City == avtale.City).ToList();
                if(bygg != null && bygg.Count == 1)
                {
                    if (bygg[0].ByggRowId != avtale.ByggRowId)
                    {
                        LogHelper.WriteLine($"ByggId i tbl_sf_bygg ær fel. Bør uppdatera från: {bygg[0].ByggRowId} -> {avtale.ByggRowId}");
                        //Utilities.PostDataToSqlServer(conn, $"update tbl_sf_bygg set bygg_row_id='{avtale.ByggRowId}' where bygg_row_id='{bygg[0].ByggRowId}'");
                    }
                }
                else if (bygg != null && bygg.Count > 1)
                {
                    for(int i = 1; i <= bygg.Count; i++)
                    {
                        LogHelper.WriteLine($"    Flera bygg hittades i tbl_sf_bygg med samma adress. {i}: Bygg_row_id {bygg[i-1].ByggRowId}. Bør rensas!");
                        //Utilities.PostDataToSqlServer(conn, $"update tbl_sf_bygg set bygg_row_id='{avtale.ByggRowId}' where bygg_row_id='{bygg[i-1].ByggRowId}'");
                    }
                }
                else
                {
                    LogHelper.WriteLine($"Ingen bygg hittades i tbl_sf_bygg med adress: {avtale.StreetName}, {avtale.PostalCode} {avtale.City}. Ska detta skapas upp?");
                }   

                if(counter % 1000 == 0)
                {
                    LogHelper.WriteLine($"{counter} av {oracleBygg.Count} avtaler klart.");
                }
            }
        }

        public static string CreateByggInSalesforce(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl, AvtaleRow avtale, List<JObject> postnummer)
        {
            var poststed = postnummer.FirstOrDefault(p => p["postnr"].ToString() == avtale.BYGG_POSTNR.Trim());
            if (poststed == null || avtale.BYGG_POSTSTED.Trim().ToLower() != poststed?["poststed"].ToString().ToLower())
            {
                string byggname = $"{avtale.BYGG_ADRESSE.Replace("  ", " ").Trim()}, {avtale.BYGG_POSTNR.Replace("  ", " ").Trim()} {avtale.BYGG_POSTSTED.Replace("  ", " ").Trim()}";

                LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - bygget {byggname} har ogiltigt postnr eller poststed. uppdateras ej.");
                return null;
            }

            List<SfResult> updatebygg = Locations1.RunByggSync_Oppdater_Savnede_Bygg(conn, oracleConn, sfToken, ocpkey, apiurl, avtale);

            if (updatebygg == null)
            {
                string byggname = $"{avtale.BYGG_ADRESSE.Replace("  ", " ").Trim()}, {avtale.BYGG_POSTNR.Replace("  ", " ").Trim()} {avtale.BYGG_POSTSTED.Replace("  ", " ").Trim()}";
                LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - Bygg {byggname} gick inte att skapa");
                return null;
            }

            foreach (var result in updatebygg)
            {
                if (string.IsNullOrEmpty(result.ErrorMsg))
                {
                    return result.SfId;
                }
                else
                {
                    string byggname = $"{avtale.BYGG_ADRESSE.Replace("  ", " ").Trim()}, {avtale.BYGG_POSTNR.Replace("  ", " ").Trim()} {avtale.BYGG_POSTSTED.Replace("  ", " ").Trim()}";
                    LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - Bygg {byggname} kunde inte uppdateras i Salesforce. Felmeddelande: {result.ErrorMsg}");
                    return null;
                }
            }
            return null;
        }

        public static bool CheckPostnummer(ByggDto bygg, List<JObject> postnummer)
        {
            var poststed = postnummer.FirstOrDefault(p => p["postnr"].ToString() == bygg.ByggZipcode);
            if (poststed == null || bygg.ByggCity.Trim().ToLower() != poststed?["poststed"].ToString().ToLower())
            {
                string byggname = $"{bygg.ByggAddr.Replace("  ", " ").Trim()}, {bygg.ByggZipcode.Replace("  ", " ").Trim()} {bygg.ByggCity.Replace("  ", " ").Trim()}";
                LogHelper.WriteLine($"Bygget {byggname} har ogiltigt postnr eller poststed. uppdateras ej.");
                return false;
            }
            return true;
        }

        public static void SyncByggFraOracleToSalesForceBasedOnStreetAddress(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {
            List<JObject> adresser = Utilities.GetDataFromSqlServer(conn, "select * from tbl_temp_adresser");

            foreach (JObject adress in adresser)
            {
                var fokusBygg = Locations1.GetByggNOfromOracleByAddress(oracleConn, adress["adress"].ToString(), adress["postnr"].ToString(), adress["postort"].ToString()).OrderBy(a => a.ByggRowId).ToList(); 

                if(fokusBygg.Count == 0)
                {
                    LogHelper.WriteLine($"Ingen bygg hittades i Oracle för adressen {adress["adress"]}, {adress["postnr"]} {adress["postort"]}");
                    continue;
                }
                else if(fokusBygg.Count > 1)
                {
                    LogHelper.WriteLine($"Flera bygg hittades i Oracle för adressen {adress["adress"]}, {adress["postnr"]} {adress["postort"]}. ByggIdn: {string.Join(", ", fokusBygg.Select(b => b.ByggRowId))}");
                    continue;
                }

                foreach (var b in fokusBygg)
                {
                    // Sjekk om allerede finnes
                    var existing = GetByggRecord(conn, b.ByggRowId);

                    if (existing != null)
                    {
                        //LogHelper.WriteLine($"Bygget {b.ByggAddr}, {b.ByggZipcode} {b.ByggCity} finns redan i Salesforce med Bygg_sf_id: {existing.ByggSfId}. Ska inte uppdatera detta ByggId.");
                        continue;
                    }

                    b.ErrMsg = "Uppdaterad efter";
                    SaveByggRecord(conn, b);
                    LogHelper.WriteLine($"Bygget {b.ByggAddr}, {b.ByggZipcode} {b.ByggCity} uppdaterat i tbl_sf_bygg med byggRowId: {b.ByggRowId}.");

                }
            }
        }


        public static void GetLocationsFromSalesForce(SqlConnection conn, string ocpkey, string apiurl)
        {
            var startTime = DateTime.Now;
            var tokenStart = DateTime.UtcNow;
            string sfToken = MigrateAccount.GetSalesforceTokenProd(); 
            var locations = Utilities.GetDataFromSalesforce("select Id, Name, ExternalID__c, LocationType from Location", sfToken, ocpkey, apiurl);

            Utilities.PostDataToSqlServer(conn, $"DELETE FROM tbl_temp_salesforcelocations");

            int counter = 0;
            LogHelper.WriteLine($"Startar uppdatering av {locations.Count} locations från Salesforce till tbl_temp_salesforcelocations... Var god vänta...");

            foreach (var location in locations)
            {
                counter++;
                string locationId = location["Id"].ToString();
                string locationName = location["Name"].ToString().Replace("'", "''").Replace("  ", " ");
                string externalId = location["ExternalID__c"]?.ToString() ?? "";
                string type = location["LocationType"]?.ToString() ?? "";
                
                Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_salesforcelocations (Id, Name, External__c, Type) VALUES ('{locationId}', '{locationName}', '{externalId}', '{type}')");
                
                if(counter % 1000 == 0)
                {
                    LogHelper.WriteLine($"Uppdaterat {counter} / {locations.Count} locations från Salesforce");
                }
            }

            LogHelper.WriteLine($"Har uppdaterat {locations.Count} locations från Salesforce");

        }
    }

    internal class TempByggComparer : IEqualityComparer<TempBygg>
    {
        public bool Equals(TempBygg x, TempBygg y)
        {
            if (x == null || y == null) return false;
            return x.StreetName == y.StreetName && x.PostalCode == y.PostalCode && x.City == y.City;
        }

        public int GetHashCode(TempBygg obj)
        {
            if (obj == null) return 0;
            int hashStreetName = obj.StreetName == null ? 0 : obj.StreetName.GetHashCode();
            int hashPostalCode = obj.PostalCode == null ? 0 : obj.PostalCode.GetHashCode();
            int hashCity = obj.City == null ? 0 : obj.City.GetHashCode();
            return hashStreetName ^ hashPostalCode ^ hashCity;
        }
    }

    public class OracleAdress
    {
        public string avtaleId { get; set; }
        public string avtalenummer { get; set; }
        public string adresse { get; set; }
        public string postnr { get; set; }    
        public string poststed { get; set; }
    }
}
