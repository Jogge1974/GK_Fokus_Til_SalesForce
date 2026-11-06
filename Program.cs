// === ServiceNext build 2026-08-13-AE — nyeste kode; verifiser mot siste git-commit ===
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;

namespace MigrateFokusToSF
{

    static class Program
    {
        public static void Main(string[] args)
        {

            // Hovedjobb – én av: Avtale, Assets, Warehouse, Techvask, Kunde, NyaProsjekt, AvtaleReport, ProsjektReport, fixjobs
            string Job = "UpdateAvtalelinjer"; // "Avtale" / "Kunde" / "Assets" / "Techvask" / NyaProsjekt / ...
                                        // Under-jobb – brukes kun når Job = "fixjobs" (ReportDpOwnerCase, MigrateToSql, FixContact,
                                        // FixBuilding, FixUAT, FixContactPhone, FixAssets, DeleteWO, FixPrivKunde, Prod2Test,
                                        // GetByggContactIdAndAvtaleID, SyncContractStartDates, SyncSalesforceLocationsToBygg)
            string subjob = "UpdateDataplattformenWithLocationIdFromSalesforce";    //InsertAccounts UpdateAccounts   //SyncServiceContractStartDates   SyncWorkOrderStartDates

            string Env = "PROD"; // PROD  / TEST     SalesForce-environment
            string dep = AppConfig.DefaultDepartmentId;

            string sql_environment = "PROD";
            string dp_environment = "PROD";

            // === Keys ===
            var keys = dpUtil.Main2("test");   
            var prodKeys = dpUtil.Main2(dp_environment);

            // === URLs ===
            #region Settings
            // Oracle-innstillinger leses fra appsettings.json / Oracle settings are read from appsettings.json
            var oracleSettings = AppConfig.Oracle;
            string ocpkey_sf = "";
            string ocpkey_dp = "";
            string ocpkey = "";
            
            string AssetOwner = "";
            // -- Prod
            string ocpKeyProd2 = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;

            // SQLite-sti, ocp-nøkkel, URL og Asset-eier styres av miljøet (konfig i appsettings.json)
            AssetOwner = AppConfig.AssetOwner(Env);
            
            // Initier SQL Server connection-factory for valgt miljø.
            Database.Init(AppConfig.SqlServerConnectionString(sql_environment));
            string url_sf = AppConfig.ApiUrl(Env);
            string url_dp = AppConfig.ApiUrl(dp_environment);
            string url = AppConfig.ApiUrl(Env);


            if (Env == "TEST")
            {
                ocpkey = keys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
                ocpkey_sf = keys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
            }
            else
            {
                ocpkey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
                ocpkey_sf = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
            }
            if (dp_environment == "TEST")
            {
                ocpkey_dp = keys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
            }
            else
            {
                ocpkey_dp = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue;
            }


            // Oracle connection (konfig fra appsettings.json / config from appsettings.json)
            var connection = Oracle.ConnectOracle(oracleSettings);

            // === Lookup helper ===

            string empClientId = prodKeys.First(k => k.KeyName == "empl_clientid").KeyValue;
            string empClientSecret = prodKeys.First(k => k.KeyName == "empl_clientSecret").KeyValue;

            var customerConfig = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "customer_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "customer_clientSecret").KeyValue,
                Scope = prodKeys.First(k => k.KeyName == "customer_api_scope_url").KeyValue,
                TokenUrl = prodKeys.First(k => k.KeyName == "customer_token_url").KeyValue,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue,
                Url = prodKeys.First(k => k.KeyName == "customer_put").KeyValue,
            };
            var EmpsConfig = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "empl_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "empl_clientSecret").KeyValue,
                Scope = prodKeys.First(k => k.KeyName == "empl_api_scope_url").KeyValue,
                TokenUrl = AppConfig.AzureTokenUrl,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue
            };
            var ProKeys = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "project_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "project_clientSecret").KeyValue,
                Scope = prodKeys.First(k => k.KeyName == "project_api_scope_url").KeyValue,
                TokenUrl = AppConfig.AzureTokenUrl,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue
            };

            var WorkOrderConfig = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "workorder_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "workorder_clientSecret").KeyValue,
                Scope = prodKeys.First(k => k.KeyName == "workorder_api_scope_url").KeyValue,
                TokenUrl = AppConfig.AzureTokenUrl,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue
            };

            var BuildingConfig = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "customer_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "customer_clientSecret").KeyValue,
                Scope = AppConfig.OAuthScope("Building"),
                TokenUrl = prodKeys.First(k => k.KeyName == "customer_token_url").KeyValue,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue,
                Url = prodKeys.First(k => k.KeyName == "building_put").KeyValue,
            };

            var customerConfigTest = new OAuthConfig()
            {
                ClientId = prodKeys.First(k => k.KeyName == "customer_clientid").KeyValue,
                ClientSecret = prodKeys.First(k => k.KeyName == "customer_clientSecret").KeyValue,
                Scope = prodKeys.First(k => k.KeyName == "customer_api_scope_url").KeyValue,
                TokenUrl = prodKeys.First(k => k.KeyName == "customer_token_url").KeyValue,
                TenantId = AppConfig.TenantId,
                OcpSubscriptionKey = prodKeys.First(k => k.KeyName == "OcpApimSubscriptionKey").KeyValue
            };
            #endregion
            string dp_tokenProjProd = dpUtil.GetTokenProject(ProKeys);
            string dp_tokenWorkOrderProd = dpUtil.GetTokenProject(WorkOrderConfig);
            string tokenWorkProd = Conversions.ToString(dpUtil.GetTokenWorkOrder(WorkOrderConfig));
            string tokenBuildingProd = SFToken.GetTokenCustomer(BuildingConfig);

            using (var conn = new SqlConnection(AppConfig.SqlServerConnectionString(Env)))
            {
                conn.Open();
                string token = MigrateAccount.GetSalesforceTokenProd();
                switch (Job ?? "")
                {

                    // ============================ HOVEDJOBBER ============================

                    case "Avtale": // -- Oppretter avtaler ++
                        {
                            string jobId = "";

                            // 0. Henter alle prosjekter fra dP til LocaldP
                            //int Antall = Projects.GetDpProjectsToLocalAsync(conn, dp_tokenProjProd, AppConfig.ApiUrl(Env)).GetAwaiter().GetResult();
                            //int Antall = Projects.GetDpProjectsToLocalAsyncParallel(conn, dp_tokenProjProd, ocpkey_dp, AppConfig.ApiUrl(dp_environment), costCentreId: dep).GetAwaiter().GetResult();
                            // 1. Contacts
                            // 2. Contacts <->  Accounts
                            // 3. Bygg
                            // 4. Contact <-> Bygg
                            // 5. Bygg <-> Accounts
                            // 6. AvtaleUpdate
                            // 7. Assets
                            // 8. Attributes
                            // 9. ContractLineItems
                            // 10. Maintplant

                            string speciellAvtale = "";
                            //string speciellAvtale = "'1-7JL4DP','1-A71BG8','1-GI4UK6'";

                            //jobId = $"Avtaler-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");
                            //GetOracleContactData.ProcessAvtaler(conn, connection, dep, customerConfig, ocpkey, url, 0, speciellAvtale: speciellAvtale);
                            //LogHelper.WriteLine("Ferdig jobb");

                            //// Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();
                            //jobId = $"Asset-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");
                            //sfAssets.UpdateSFAssets(conn, connection, token, ocpkey, url, dep, Env, speciellAvtale: speciellAvtale);
                            //LogHelper.WriteLine("Ferdig jobb");

                            //// Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();
                            //jobId = $"LineItems-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");
                            //ContractLineItems.UpdateSfLineItems(conn, connection, ocpkey, url, dep, speciellAvtale: speciellAvtale);
                            //LogHelper.WriteLine("Ferdig jobb");

                            //// Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();
                            //AttSync.SyncAllAttributeDefinitions(token, conn, url, ocpkey);

                            //jobId = $"Techinfo-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");

                            ////OBS!! BÖR JU BEGRÄNSAS SÅ VI INTE KÖR 100% ALLA GÅNGER. GÅR ATT FILTRERA PÅ BYGG
                            //Attribute.ProcessSfComponentsTechInfo(conn, connection, token, ocpkey, url, dep, speciellAvtale);
                            //LogHelper.WriteLine("Ferdig jobb");

                            //// Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();
                            //jobId = $"ValidateLineItems-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");
                            //CheckAndValidate.CheckUpdateSFLineitems(conn, connection, token, dep, ocpkey, url, speciellAvtale: speciellAvtale);
                            //LogHelper.WriteLine("Ferdig jobb");

                            //// Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();

                            //jobId = $"MaintPlan-{DateTime.Now:yyyyMMdd-HHmmss}";
                            //LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            //LogHelper.WriteLine("Starter jobb");
                            //// Service-territorie pr. avdeling/miljø leses fra appsettings.json
                            //string ServiceTerritoryId = AppConfig.ServiceTerritoryId(dep, Env);
                            //MaintPlanType.CreateAllMainPlans(connection, dep, conn, token, url, ocpkey, Env, ServiceTerritoryId);
                            //LogHelper.WriteLine("Ferdig jobb");

                            // Viktig for å flushe logger
                            //Serilog.Log.CloseAndFlush();
                            // CreateOrUpdateMaintPlan(connection,)
                            // CheckContractDiffAsync(conn, token, url, "20022")

                            if (Env == "PROD")
                            {
                                UpdateBuilding.SyncBygg(conn, ocpkey, tokenBuildingProd, url, Env);
                                LogHelper.WriteLine("Ferdig jobb SyncBygg");
                            }
                            else
                            {
                                UpdateBuilding.SyncBygg(conn, ocpkey, tokenBuildingProd, url, Env);
                                LogHelper.WriteLine("Ferdig jobb SyncBygg");
                            }

                            break;
                        }

                    // SalesforceLocationService.fixMissingBuildings(conn, url, ocpkey)
                    // ProcessAvtaler(conn, connection, "20024", customerConfig, url, ocpkey, 0)

                    case "Assets":                  //Jörgens
                        {
                            string speciellAvtale = "'1-DYLWIR'";
                            //string speciellAvtale = "'1-76ZX8C','1-CJVMA6','1-DJ4WW1','1-GVJYFW','1-HIHFLE'";

                            string jobId = $"Asset-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            //sfAssets.UpdateSFAssets(conn, connection, token, ocpkey, url, dep, Env);
                            sfAssets.UpdateSFAssetsSomInteFinnsPaBygget(conn, connection, token, ocpkey, url, dep, Env, speciellAvtale: speciellAvtale);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "Techvask":
                        {
                            string jobId = $"Techinfo-Vask{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            // Dim runid As String = $"job{DateTime.Now:yyyyMMdd-HHmmss}"
                            CleanUp.Run(conn, connection, token, ocpkey, url);

                            string csvPath = CleanUp.GenerateLatestReport(conn, AppConfig.ReportPath);

                            LogHelper.WriteLine("Report CSV: " + csvPath);
                            LogHelper.WriteLine("Ferdig jobb");

                            // Viktig for å flushe logger
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "Kunde":
                        {
                            string jobId = $"Kunde-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            // Prosjekter + arbeidsordrer prestages for eier-fallback (steg 2/3: prosjektleder-ansattnr).
                            //int Antall = Projects.GetDpProjectsToLocalAsync(conn, tokenProjProd, AppConfig.ApiUrl("PROD")).GetAwaiter().GetResult();
                            //string Antall2 = Projects.GetAllDPWorkOrders(ocpKeyProd2, tokenWorkProd, AppConfig.ApiUrl("PROD"), conn);
                            // Kunde-info leses alltid fra dP PROD (kilde); skrives til Env sitt dP (mål).
                            if (Env == "TEST")
                            {
                                var updatedAccounts = FixTestAccounts.FindAndUpdateSfAccountIdByCustomerId(conn, customerConfigTest, url, ocpkey);
                                MigrateAccount.MigrateAccountData(conn, customerConfigTest, EmpsConfig, url, connection, ocpkey, Env, AppConfig.ApiUrl("PROD"), ocpKeyProd2, customerConfig);
                            }
                            else
                            {
                                MigrateAccount.MigrateAccountData(conn, customerConfig, EmpsConfig, url, connection, ocpkey, Env, AppConfig.ApiUrl("PROD"), ocpKeyProd2, customerConfig);
                            }

                            LogHelper.WriteLine("Ferdig jobb");

                            // Viktig for å flushe logger
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "UppdateraKunderFraDP":
                        {
                            string jobId = $"UppdateraKunderFraDP-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            MigrateAccount.UpdateKunderFraDP(conn, customerConfig, url_dp);

                            LogHelper.WriteLine("Ferdig jobb");

                            // Viktig for å flushe logger
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    //case "Prosjekt":
                    //    {

                    //        string specielleProsjekt = "";
                    //        //string specielleProsjekt = "'21009975'"; // "'21009275','21009295','21009357','21009435', '21009749'" "21009018"


                    //        string specielltProsjekt = "";
                    //        //string specielltProsjekt = "21009975";


                    //        string jobId = $"Prosjekt-{DateTime.Now:yyyyMMdd-HHmmss}";
                    //        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                    //        LogHelper.WriteLine("Starter jobb");

                    //        //int Antal1 = Projects.GetDpProjectsToLocalAsync_CostCenter(conn, dp_tokenProjProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, specielltProsjekt, "").GetAwaiter().GetResult();
                    //        //string Antall2 = Projects.GetDPWorkOrdersForCostCenter(ocpKeyProd2, dp_tokenWorkOrderProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, conn, "", specielltProsjekt);

                    //        int Antal3 = Projects.GetDpProjectsToLocalAsync_CostCenter(conn, dp_tokenProjProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, specielltProsjekt, dep).GetAwaiter().GetResult();
                    //        string Antall4 = Projects.GetDPWorkOrdersForCostCenter(ocpKeyProd2, dp_tokenWorkOrderProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, conn, dep, specielltProsjekt);

                    //        CostCenters.SyncCostCentersFromSalesforce(url, token, ocpkey, conn).GetAwaiter().GetResult();
                    //        CostCenters.SyncServiceTerritories(url, token, ocpkey, conn).GetAwaiter().GetResult();

                    //        workorders.UpdateProjects(conn, customerConfig, ocpkey, url, AppConfig.DefaultDepartmentId, Env, specielleProsjekt);
                    //        workorders.UpdateProjectData(conn, token, url, ocpkey, AppConfig.DefaultDepartmentId, Env, connection, specielleProsjekt);
                    //        workorders.UpdateWorkOrderLineItems(conn, token, url, ocpkey, AppConfig.DefaultDepartmentId, Env, connection, specielleProsjekt);
                    //        if (Env == "PROD")
                    //        {
                    //            //ProjectdataToDataplattform.Update(conn, dep, token, url_sf, ocpkey_sf, dp_tokenProjProd, AppConfig.ApiUrl(Env), ocpkey_dp, specielleProsjekt);
                    //            //GetProject.UpdateWorkOrdersToDp(conn, dp_tokenWorkOrderProd, ocpkey_dp, url, AppConfig.DefaultDepartmentId, specielleProsjekt);
                    //        }
                    //        else if (Env == "TEST")
                    //        {
                    //            //ProjectdataToDataplattform.Update(conn, dep, token, url_sf, ocpkey_sf, dp_tokenProjProd, AppConfig.ApiUrl(Env), ocpkey_dp, specielleProsjekt);
                    //            //GetProject.UpdateWorkOrdersToDp(conn, dp_tokenWorkOrderProd, ocpkey_dp, url, AppConfig.DefaultDepartmentId, specielleProsjekt);
                    //        }
                    //        LogHelper.WriteLine("Ferdig jobb");

                    //        // Viktig for å flushe logger
                    //        Serilog.Log.CloseAndFlush();
                    //        break;
                    //    }

                    case "NyaProsjekt":
                        {

                            string specielleProsjekt = "";
                            //string specielleProsjekt = "'21008112'"; // "'21007728',   '21008112'


                            string specielltProsjekt = "";
                            //string specielltProsjekt = "21008112";


                            string jobId = $"Prosjekt-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");

                            //int Antal1 = Projects.GetDpProjectsToLocalAsync_CostCenter(conn, dp_tokenProjProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, specielltProsjekt, "").GetAwaiter().GetResult();
                            //string Antall2 = Projects.GetDPWorkOrdersForCostCenter(ocpKeyProd2, dp_tokenWorkOrderProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, conn, "", specielltProsjekt);

                            int Antal3 = Projects.GetDpProjectsToLocalAsync_CostCenter(conn, dp_tokenProjProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, specielltProsjekt, dep).GetAwaiter().GetResult();
                            //string Antall4 = Projects.GetDPWorkOrdersForCostCenter(ocpKeyProd2, dp_tokenWorkOrderProd, AppConfig.ApiUrl(dp_environment), ocpkey_dp, conn, dep, specielltProsjekt);

                            CostCenters.SyncCostCentersFromSalesforce(url, token, ocpkey, conn).GetAwaiter().GetResult();
                            CostCenters.SyncServiceTerritories(url, token, ocpkey, conn).GetAwaiter().GetResult();

                            workorders.UpdateProjects2(conn, connection, customerConfig, ocpkey, url, token, AppConfig.DefaultDepartmentId, Env, specielleProsjekt);

                            //OM VI BEHØVER UPPDATERA DATA I NÅGOT PROJEKT, kør dessa två - førsta är för att uppdatera projektdata, andra för att uppdatera arbetsordrar och linjeartiklar
                            //OBS! Verkar bara uppdatera vissa fält i projektet, inte alla. Om vi behöver uppdatera ALLA fält i projektet, måste vi köra hela UpdateProjects2 igen.
                            //workorders.UpdateProjectData(conn, token, url, ocpkey, AppConfig.DefaultDepartmentId, Env, connection, specielleProsjekt);
                            //workorders.UpdateWorkOrderLineItems(conn, token, url, ocpkey, AppConfig.DefaultDepartmentId, Env, connection, specielleProsjekt);
                            if (Env == "PROD")
                            {
                                ProjectdataToDataplattform.Update(conn, dep, token, url_sf, ocpkey_sf, dp_tokenProjProd, AppConfig.ApiUrl(Env), ocpkey_dp, specielleProsjekt);
                                GetProject.UpdateWorkOrdersToDp(conn, dp_tokenWorkOrderProd, ocpkey_dp, url, AppConfig.DefaultDepartmentId, specielleProsjekt);
                            }
                            else if (Env == "TEST")
                            {
                                //ProjectdataToDataplattform.Update(conn, dep, token, url_sf, ocpkey_sf, dp_tokenProjProd, AppConfig.ApiUrl(Env), ocpkey_dp, specielleProsjekt);
                                //GetProject.UpdateWorkOrdersToDp(conn, dp_tokenWorkOrderProd, ocpkey_dp, url, AppConfig.DefaultDepartmentId, specielleProsjekt);
                            }
                            LogHelper.WriteLine("Ferdig jobb");

                            // Viktig for å flushe logger
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "AvtaleReport": // -- Kun rapport: teller kildedata for Avtale-løpet, oppretter ingenting
                        {
                            string jobId = $"AvtaleReport-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            AvtaleReport.RunAvtaleReport(connection, dep);
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "ProsjektReport": // -- Kun rapport: teller prosjekter/arbeidsordrer pr. type, oppretter ingenting
                        {
                            string jobId = $"ProsjektReport-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            // Oppdater lokalt mellomlager først for ferske tall (skriver kun til lokal SQLite, ikke Salesforce)
                            Projects.GetDpProjectsToLocalAsync(conn, dp_tokenProjProd, AppConfig.ApiUrl("PROD")).GetAwaiter().GetResult();
                            Projects.GetAllDPWorkOrders(ocpKeyProd2, tokenWorkProd, AppConfig.ApiUrl("PROD"), conn);
                            AvtaleReport.RunProsjektReport(conn, dep);
                            Serilog.Log.CloseAndFlush();
                            break;
                        }


//Jörgens nya                    
                    case "UpdateAvtalelinjer": // -- Oppdaterer Avtalelinjer med manglende data til Salesforce                   //Jörgens
                        {
                            string jobId = $"UpdateAvtalelinjer-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            ContractLineItems.PatchSfLineItems(conn, connection, ocpkey, url, dep, () => MigrateAccount.GetSalesforceTokenProd());
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "UppdateraAllaOrcalekunder":
                        {
                            string jobId = $"UppdateraAllaOrcalekunder-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");
                            MigrateAccount.PrestageOracleCustomers(conn, connection);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }
                    //case "NyaByggTillSalesforce":        //Leta upp NYA byggnader från Aktiva avtal i Fokus. Finns inte bygget i SalesForce - skapa upp det!                          //Jörgens
                    //    {
                    //        // OBS!! LÄGG TILL KONTROLL PÅ LISTA MED GILTIGA POSTNUMMER - Finns i excel (har nog fått av Christina på mail)

                    //        string jobId = $"UppdateraSalesforceByggTillTbl_Sf_Bygg-{DateTime.Now:yyyyMMdd-HHmmss}";
                    //        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                    //        LogHelper.WriteLine("Starter jobb");

                    //        //Hämtar Byggnader från Salesforce, läser in dessa till tbl_sf_bygg
                    //        GetOracleByggData.SyncByggFraOracleToSalesForce(conn, connection, token, ocpkey, url);
                    //        //UpdateBuilding.SyncBygg(conn, ocpkey, tokenBuildingProd, url, Env);

                    //        LogHelper.WriteLine("Ferdig jobb");
                    //        Serilog.Log.CloseAndFlush();
                    //        break;
                    //    }   // Bygg

                    case "NyeByggPaAktiveAvtalerTilSalesforce":        //Leta upp NYA byggnader från Aktiva avtal i Fokus. Finns inte bygget i SalesForce - skapa upp det!                          //Jörgens
                        {
                            string jobId = $"NyeByggPaAktiveAvtalerTilSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");

                            //Hämtar Byggnader från Salesforce, läser in dessa till tbl_sf_bygg
                            GetOracleByggData.GetLocationsFromSalesForce(conn, ocpkey, url);
                            GetOracleByggData.SyncByggFraOracleToSalesForce(conn, connection, token, ocpkey, url);

                            MsgBoxResult result = Interaction.MsgBox("Gløm inte uppdatera Dataplattformen med SalesforceId - UpdateDataplattformenWithLocationIdFromSalesforce", MsgBoxStyle.OkOnly, "Info");
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }   // Bygg

                    case "UpdateAllPhonenumber":
                        {
                            IEnumerable<string> deps = new[] { AppConfig.DefaultDepartmentId };
                            ContactRela.UppdateraAllaTelefonnummer(token, url, ocpkey, conn);
                            break;
                        }

                    case "UpdatePhonenumber":
                        {
                            IEnumerable<string> deps = new[] { AppConfig.DefaultDepartmentId };
                            ContactRela.UppdateraTelefonnummerForKoststed(dep, token, url, ocpkey, conn);
                            break;
                        }

                    case "ClearContactPhone":    //Jørgen funktion før att rensa 0:or från telefonnummer
                        {
                            ContactRela.RensaNollorItelefonnummer(token, url, ocpkey, conn);
                            break;
                        }

                    case "UpdateAccounts":
                        {
                            var jobId = $"UppdateAccounts-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            // Sätt befintliga Bedrifts-kunder som egentligen är privata till X{customerId}
                            Account.UpdateAccountCustomerId(token, url, ocpkey, conn);

                            break;
                        }

                    case "InsertAccounts":
                        {
                            var jobId = $"InsertAccounts-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            string token_dp = dpUtil.RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey);
                            // Skapa upp nya kunder i Salesforce enligt lista. Kunder som redan är skapade som privata kunder utviken
                            Account.InsertAccountCustomer(token, token_dp, url_sf, url_dp, ocpkey_sf, ocpkey_dp, conn);
                            break;
                        }

                    case "UpdateTempTableWithIdFromSalesforce":   //PRIVATKUNDER
                        {
                            var jobId = $"UpdateTempTableWithIdFromSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            string token_dp = dpUtil.RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey);
                            // Skapa upp nya kunder i Salesforce enligt lista. Kunder som redan är skapade som privata kunder utviken
                            Account.UpdateTempTableWithSalesforceId(token, url_sf, ocpkey_sf, conn);
                            break;
                        }

                    case "UpdateDataplattformenWithIdFromSalesforce":  //PROVATKUNDER
                        {
                            var jobId = $"UpdateDataplattformenWithIdFromSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            string token_dp = dpUtil.RequestToken(customerConfig.TokenUrl, customerConfig.ClientId, customerConfig.ClientSecret, customerConfig.Scope, customerConfig.OcpSubscriptionKey);
                            // Skapa upp nya kunder i Salesforce enligt lista. Kunder som redan är skapade som privata kunder utviken
                            Account.UpdateDpWithSalesforceId(token_dp, customerConfig.Url, customerConfig.OcpSubscriptionKey, conn);
                            break;
                        }

                    case "UpdateTblSfByggWithLocationIdFromSalesforce":     //Bygg - uppdatera tbl_sf_Bygg med korrekt ExternalId från Salesforce
                        {
                            var jobId = $"UpdateTblSfByggWithLocationIdFromSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            //OM ALLA BYGG SKA UPPDATERAS: dep="".
                            dep = "20090";

                            Bygg.UpdateTblSfByggWithSalesforceId(dep, token, url_sf, ocpkey_sf, conn);
                            break;
                        }

                    case "UpdateDataplattformenWithLocationIdFromSalesforce":     //Bygg - uppdatera Dataplattformens Bygg med korrekt ExternalId från Salesforce
                        {
                            var jobId = $"UpdateDataplattformenWithLocationIdFromSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            string token_dp = dpUtil.RequestToken(customerConfig.TokenUrl, BuildingConfig.ClientId, BuildingConfig.ClientSecret, BuildingConfig.Scope, BuildingConfig.OcpSubscriptionKey);
                            Bygg.GetAndUpdateDpWithSalesforceId(dep, token_dp, url, BuildingConfig.Url, BuildingConfig.OcpSubscriptionKey, conn);
                            break;
                        }

                    case "UppdateraDataplattformenMedProjektdata":
                        {
                            string specielleProsjekt = "";
                            //string specielleProsjekt = "'21008465'"; // "'21009275','21009295','21009357','21009435', '21009749'" "21009018"

                            var jobId = $"UppdateraDataplattformenMedProjektdata-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            ProjectdataToDataplattform.Update(conn, dep, token, url_sf, ocpkey_sf,dp_tokenProjProd, AppConfig.ApiUrl(Env), ocpkey_dp, specielleProsjekt);
                            break;
                        }

                    case "HamtaAllaContracLineItemsFromSalesforceTillTbl_Salesforce_ContractLineItems":
                        {
                            var jobId = $"ContractLineItems-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);

                            ServiceContractLineItems.GetAllContractLineItemsFromSalesForceByCostCenter(dep, token, url_sf, ocpkey_sf, conn);
                            break;
                        }

                    case "SyncServiceContractStartDates":
                        {
                            int companyId = 210;
                            string jobId = $"FixJobs-ContractStartDates-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb - sammenligner avtalenes StartDate i Salesforce og dP");

                            //Borde ju vara synkat
                            Projects.GetDpProjectsToLocalAsync(conn, dp_tokenProjProd, AppConfig.ApiUrl("PROD")).GetAwaiter().GetResult();

                            ContractStartDateSync.Run(conn, token, url, ocpkey, companyId);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "SyncWorkOrderStartDates":    //Entrepriser
                        {
                            int companyId = 210;
                            string jobId = $"FixJobs-WorkOrderStartDates-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb - sammenligner avtalenes StartDate i Salesforce og dP");

                            //Borde ju vara synkat
                            //Projects.GetDpProjectsToLocalAsync(conn, tokenProjProd, AppConfig.ApiUrl("PROD")).GetAwaiter().GetResult();

                            ContractStartDateSync.RunWorkOrders(conn, token, url, ocpkey, companyId);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "SyncSalesforceLocationsToBygg":
                        {
                            string jobId = $"FixJobs-SalesforceLocationsToBygg-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine($"Starter jobb - synkroniserer Salesforce Location til tbl_sf_Bygg (Env={Env})");
                            SalesforceLocationToByggSync.Run(conn, token, url, ocpkey);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "UppdateraKontaktpersonerPaAvtalISalesForce":
                        {
                            //string specielleAvtaler = "";
                            //string specielleAvtaler = "'1-61CV3I'";
                            string specielleAvtaler = "'1-1TIHEU','1-35RE-178','1-EGVYQG'";

                            string jobId = $"UppdateraKontaktpersonerPaAvtalISalesForce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine($"Starter jobb - oppdaterer kontaktpersoner (Env={Env})");
                            ContactRela.UppdateraKontakterPaAvtal(dep, token, url, ocpkey, conn, connection, specielleAvtaler: specielleAvtaler);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }

                    case "DeleteAccountsInSalesforce":
                        {
                            string jobId = $"DeleteAccountsInSalesforce-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine($"Starter jobb - sletter kontoer (Env={Env})");
                            ContactRela.DeleteAccountsInSalesforce(token, url, ocpkey);
                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }


                    case "Warehouse":
                        {
                            sfAssets.SyncSfProduct2Warehouse(token, conn, url, ocpkey);

                            //OBS!! Vi kör endast PROD för Warehouse. Vi kör bara GET och då kan det vara bra ett testa produktionsdata
                            
                            string warehouseId = "1114";
                            string jobId = $"Warehouse-{DateTime.Now:yyyyMMdd-HHmmss}";
                            LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                            LogHelper.WriteLine("Starter jobb");

                            var services = new ServiceCollection();
                            services.AddHttpClient<IUnit4Service, Unit4Service>(client =>
                            {
                                client.BaseAddress = new Uri(AppConfig.Unit4BaseUrl("PROD").TrimEnd('/') + "/");
                                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                                string credentials = Convert.ToBase64String(
                                    Encoding.ASCII.GetBytes(
                                        $"{AppConfig.Unit4Username("PROD")}:{AppConfig.Unit4Password("PROD")}"));
                                client.DefaultRequestHeaders.Authorization =
                                    new AuthenticationHeaderValue("Basic", credentials);
                            });

                            using var serviceProvider = services.BuildServiceProvider();
                            Warehouse.Run(warehouseId, serviceProvider.GetRequiredService<IUnit4Service>(), conn, token, url, ocpkey);

                            LogHelper.WriteLine("Ferdig jobb");
                            Serilog.Log.CloseAndFlush();
                            break;
                        }










                    // ===================== FIX-/HJELPEJOBBER =====================
                    // Sett Job = "fixjobs" og velg konkret jobb med subjob-variabelen øverst.
                    case "fixjobs":
                        {
                            switch (subjob ?? "")
                            {

                                case "MigrateToSql":
                                    {
                                        // Migrerer HELE SQLite-basen til SQL Server. Mål følger Env:
                                        // TEST → SqlServer:ConnectionStringTest, PROD → SqlServer:ConnectionString.
                                        // Test-jobb – endrer ikke SQLite.
                                        string jobId = $"MigrateToSql-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine($"Starter jobb (Env={Env})");
                                        // MigrateToSql LESER SQLite-kilden (urørt fil) og skriver til SQL Server.
                                        LogHelper.WriteLine("SQLite-migreringsjobbet är borttaget; applikationen använder SQL Server direkt.");
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "compare_test_vs_prod":
                                    {
                                        // Sammenligner skjema PROD vs TEST (begge SQL Server) og legger manglende
                                        // kolonner inn i TEST (ALTER ADD). Endrer ikke data.
                                        string jobId = $"CompareTestVsProd-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb");
                                        SqlSchemaTools.CompareTestVsProd(AppConfig.SqlServerConnectionString("PROD"), AppConfig.SqlServerConnectionString("TEST"));
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "ReportDpOwnerCase":
                                    {
                                        // READ-ONLY rapport: lister kunder der dP-eier avviker fra forventet (case/innhold).
                                        // Endrer INGENTING i dP/SF – men frisker opp lokal speiling først så tallene stemmer.
                                        string jobId = $"ReportDpOwnerCase-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb");

                                        // 1) Hent dP-kunder live -> tbl_dp_customers (ellers stale local gir feil CASE-tall)
                                        LogHelper.WriteLine("Henter dP-kunder (live)...");
                                        string dpTok = SFToken.GetTokenCustomer(customerConfig);
                                        var dpCustomersProd = MigrateAccount.GetAllDPCustomers(ocpkey, dpTok, url, "210");
                                        MigrateAccount.SaveDPCustomers(conn, dpCustomersProd);
                                        LogHelper.WriteLine($"dP-kunder hentet: {dpCustomersProd.Count}");

                                        // 2) Prestage SF-konti -> tbl_sf_customers
                                        try
                                        {
                                            MigrateAccount.PrestageSfCustomers(conn, url, ocpkey, MigrateAccount.GetSalesforceTokenProd());
                                        }
                                        catch (Exception ex)
                                        {
                                            LogHelper.WriteLine("PrestageSfCustomers feilet: " + ex.Message);
                                        }

                                        // 2b) Prestage SF-brukere -> tbl_sf_user (SF sin faktiske case)
                                        try
                                        {
                                            MigrateAccount.PrestageSfUsers(conn, url, ocpkey, MigrateAccount.GetSalesforceTokenProd());
                                        }
                                        catch (Exception ex)
                                        {
                                            LogHelper.WriteLine("PrestageSfUsers feilet: " + ex.Message);
                                        }

                                        // 3) Selve rapporten (read-only)
                                        MigrateAccount.ReportDpOwnerCase(conn);
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "FixDpOwnerCase":
                                    {
                                        // Setter dP-eier til SF sin eksakte case for KUN case-avvik (skriver til dP).
                                        string jobId = $"FixDpOwnerCase-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb");
                                        string dpTok = SFToken.GetTokenCustomer(customerConfig);
                                        var dpCust = MigrateAccount.GetAllDPCustomers(ocpkey, dpTok, url, "210");
                                        MigrateAccount.SaveDPCustomers(conn, dpCust);
                                        try
                                        {
                                            MigrateAccount.PrestageSfCustomers(conn, url, ocpkey, MigrateAccount.GetSalesforceTokenProd());
                                        }
                                        catch (Exception ex)
                                        {
                                            LogHelper.WriteLine("PrestageSfCustomers feilet: " + ex.Message);
                                        }
                                        try
                                        {
                                            MigrateAccount.PrestageSfUsers(conn, url, ocpkey, MigrateAccount.GetSalesforceTokenProd());
                                        }
                                        catch (Exception ex)
                                        {
                                            LogHelper.WriteLine("PrestageSfUsers feilet: " + ex.Message);
                                        }
                                        MigrateAccount.FixDpOwnerCase(conn, ocpkey, dpTok, url);
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "FixContact":
                                    {
                                        IEnumerable<string> deps = new[] { AppConfig.DefaultDepartmentId };
                                        SalesforceContactModule.LookUpContacts(token, url, ocpkey, deps, connection, conn);
                                        break;
                                    }

                                case "FixBuilding":
                                    {
                                        Locations1.fixBuilding(conn, connection, token, ocpkey, url);
                                        break;
                                    }

                                case "FixUAT":
                                    {
                                        FixTest.FixTestBuildings(token, url, conn, ocpkey);
                                        break;
                                    }

                                case "FixContactPhone":
                                    {
                                        IEnumerable<string> deps = new[] { AppConfig.DefaultDepartmentId };
                                        ContactRela.FixContactPhone(token, url, ocpkey, conn, connection, deps);
                                        break;
                                    }

                                case "FixAssets":
                                    {
                                        var svc = new SfSystemLocationSyncService(apiUrl: url, ocpKey: ocpkey, AssetOwner);
                                        svc.Sync(conn, connection, token);
                                        break;
                                    }

                                case "DeleteWO": // Check og delete av WorkOrders
                                    {
                                        deleteWO.DeleteWOs(url, token, ocpkey, conn, AppConfig.DefaultDepartmentId);
                                        break;
                                    }

                                case "FixPrivKunde": // Bytter fra Business til Privatkunde
                                    {
                                        //string Acc = "001UB00000XSdzWYAT";
                                        //string Avtale = "810UB00000DeWPtYAN";
                                        //string newAccountId = "001UB00000cnaquYAA";
                                        //string newcontactid = "003UB00000vsY8nYAE"; // -- PersonContactId hentes fra AccountObjektet
                                        //GetOracleContactData.DeleteAssociatedLocationsByAccountId(url, ocpkey, Acc);
                                        //SalesforceGatewayService.UpdateServiceContractAccount(url, ocpkey, token, Avtale, newAccountId, newcontactid);
                                        //string svaret = SalesforceGatewayService.DeleteAccountContactRelationsByAccountId(url, ocpkey, Acc);
                                        //bool ok = SalesforceGatewayService.DeleteAccountComposite(url, ocpkey, conn, Acc);
                                        var Svar = SalesforceGatewayService.FixPrivKunder(url, ocpkey, conn);
                                        break;
                                    }

                                case "Prod2Test":
                                    {
                                        string jobId = $"Prod2TestBygg-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb");
                                        // SQL Server-versjon (ikke SQLite ATTACH DATABASE)
                                        using (var sqlConn = new SqlConnection(AppConfig.SqlServerConnectionString(Env)))
                                        {
                                            sqlConn.Open();
                                            SyncLocationsTestSqlServer.SyncSfLocationsToBygg(sqlConn, token, url, ocpkey);
                                            int count = SyncLocationsTestSqlServer.SyncSfAssetFromAttachedDb(sqlConn);
                                            int count2 = SyncLocationsTestSqlServer.SyncSfUsersFromAttachedDb(sqlConn);
                                        }
                                        LogHelper.WriteLine("Ferdig jobb");

                                        // Viktig for å flushe logger
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "SyncMissingProjectsAndWorkOrdersLineItems":
                                    {
                                        string specielleProsjekt = "";

                                        string jobId = $"FixJobs-SyncMissing-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb - synkroniserer manglende Projects, WorkOrders og LineItems fra Salesforce");
                                        FixJobs.FixMissingSalesforceLineItems(conn, ocpkey, url, token, specielleProsjekt, AppConfig.DefaultDepartmentId);
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }

                                case "GetByggContactIdAndAvtaleID":
                                    {
                                        string jobId = $"FixJobs-AvtaleDetails-{DateTime.Now:yyyyMMdd-HHmmss}";
                                        LogHelper.Logger = LoggerFactory.CreateJobLogger(jobId);
                                        LogHelper.WriteLine("Starter jobb - henter avtale detaljer (bygg, contact, ID) fra Salesforce");
                                        FixJobs.GetByggContactIdAndAvtaleID(conn, ocpkey, url, token);
                                        LogHelper.WriteLine("Ferdig jobb");
                                        Serilog.Log.CloseAndFlush();
                                        break;
                                    }
                            }

                            break;
                        }
                }

            }

        }
    }
}
