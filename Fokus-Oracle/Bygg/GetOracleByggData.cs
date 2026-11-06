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
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static MigrateFokusToSF.SfContactModule;
using static MigrateFokusToSF.Validate;

namespace MigrateFokusToSF
{


    public static class GetOracleByggData
    {

        public static void SyncByggFraOracleToSalesForce(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {

            //Uppdatera SalesForce med alla locations som finns i Salesforce
            //GetLocationsFromSalesForce(conn, ocpkey, apiurl);

            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, null, allDepartments: true).OrderBy(a => a.AvtaleNavn).ToList();

            List<string> tbl_salesforce_names = new List<string>();
            var tbl_salesforcees = Utilities.GetDataFromSqlServer(conn, "select Id, Name from tbl_temp_salesforcelocations where Name like '%, %' and Type not in ('ConsignmentStock')");
            
            var postnummer = Utilities.GetDataFromSqlServer(conn, "select * from tbl_postnummer");

            LogHelper.WriteLine($"Granskar först adresser som redan ligger i Salesforce.");
            int totalcounter = 0;
            int counter = 0;
            string id, address;
            foreach (JObject row in tbl_salesforcees)
            {
                totalcounter++;
                address = row["Name"].ToString();
                id = row["Id"].ToString();
                tbl_salesforce_names.Add(address);

                //Kontrollera om dessa bygg har giltiga postnummer

                var match = Regex.Match(address, @",\s*(\d{4,5})\s+(.+)$");

                if (match.Success)
                {
                    string pNr = match.Groups[1].Value;
                    string pOrt = match.Groups[2].Value.Trim();

                    var poststed = postnummer.FirstOrDefault(p => p["postnr"].ToString() == pNr);
                    if (poststed == null)
                    {
                        counter++;
                        LogHelper.WriteLine($"I Salesforce finns Location med felaktigt postnummer {address} ({id}).");
                    }
                    else if (pOrt.ToLower() != poststed?["poststed"].ToString().ToLower())
                    {
                        counter++;
                        LogHelper.WriteLine($"I Salesforce finns Location med felaktig poststed: {pOrt} ({id}). Enligt lista ska det vara {poststed?["poststed"].ToString()}");
                    }
                }

                if (totalcounter % 1000 == 0)
                {
                    LogHelper.WriteLine($"Granskat {totalcounter} av {tbl_salesforcees.Count} bygg i Salesforce.");
                }
            }

            LogHelper.WriteLine($"{counter} bygg i Salesforce har felaktigt postnummer/postort.");

            List<OracleAdress> saknasIsalesforce = new List<OracleAdress>();

            counter = 0;
            totalcounter = 0;
            List<string> byggIdnToSync = new List<string>();

            LogHelper.WriteLine($"{avtaler.Count} avtaler loopas nu igenom.");

            foreach (var avtale in avtaler)
            {
                totalcounter++;
                
                if (counter > 0 && counter % 100 == 0)  //Uppdaterar Token vart 100:e bygg
                {
                    sfToken = MigrateAccount.GetSalesforceTokenProd();
                }

                if (string.IsNullOrEmpty(avtale.BYGG_ADRESSE.Trim()) || string.IsNullOrEmpty(avtale.BYGG_POSTNR.Trim()) || string.IsNullOrEmpty(avtale.BYGG_POSTSTED.Trim()))
                {
                    //Vi hoppar över dessa eftersom de saknar nödvändig information för att skapa en plats i Salesforce
                    continue;
                }
                
                string byggname = $"{avtale.BYGG_ADRESSE.Replace("  ", " ").Trim()}, {avtale.BYGG_POSTNR.Replace("  ", " ").Trim()} {avtale.BYGG_POSTSTED.Replace("  ", " ").Trim()}";

                if (byggname != null && !tbl_salesforce_names.Contains(byggname))
                {
                    //Byggnaden saknas i SalesForce och ska därför skapas upp
                    var poststed = postnummer.FirstOrDefault(p => p["postnr"].ToString() == avtale.BYGG_POSTNR.Trim());
                    if (poststed == null || avtale.BYGG_POSTSTED.Trim().ToLower() != poststed?["poststed"].ToString().ToLower())
                    {
                        LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - Bygget {byggname} har ogiltigt postnr eller poststed. Uppdateras ej.");
                        continue;
                    }

                    List<SfResult> updatebygg = Locations1.RunByggSync_Oppdater_Savnede_Bygg(conn, oracleConn, sfToken, ocpkey, apiurl, avtale);

                    if(updatebygg == null)
                    {
                        LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - ByggId var null eller saknades på annats sätt");
                        continue;
                    }

                    foreach (var result in updatebygg)
                    {
                        if (string.IsNullOrEmpty(result.ErrorMsg))
                        {
                            counter++;
                            //LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - Bygget {byggname} uppdaterades i Salesforce.");
                            byggIdnToSync.Add(result.SfId);
                            tbl_salesforce_names.Add(byggname);
                            //finished = true;
                        }
                        else
                        {
                            LogHelper.WriteLine($"Avtalen {avtale.PO_NUM} ({avtale.AVTALEID}) - Bygget {avtale.BYGG_ADRESSE.Trim()}, {avtale.BYGG_POSTNR.Trim()} {avtale.BYGG_POSTSTED.Trim()} kunde inte uppdateras i Salesforce. Felmeddelande: {result.ErrorMsg}");

                        }
                    }

                    if(counter > 0 && counter % 20 == 0)
                    {
                        Locations1.SyncBatchAsync(conn, byggIdnToSync, sfToken, ocpkey, apiurl);
                        byggIdnToSync.Clear();
                    }
                }

                if (totalcounter % 1000 == 0)  //Uppdaterar status vart 1000:e avtal
                {
                    LogHelper.WriteLine($"{totalcounter} av {avtaler.Count} avtaler klart.");
                }


            }

            if (byggIdnToSync.Count > 0)
                Locations1.SyncBatchAsync(conn, byggIdnToSync, sfToken, ocpkey, apiurl);
         
            LogHelper.WriteLine($"{totalcounter} av {avtaler.Count} avtaler klart.");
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
                //LogHelper.WriteLine($"Uppdaterat {counter} / {locations.Count} locations från Salesforce");

            }

            LogHelper.WriteLine($"Har uppdaterat {locations.Count} locations från Salesforce");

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
