using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using System;
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Linq;
using static MigrateFokusToSF.sfAssetsOracle;

namespace MigrateFokusToSF
{
    public static class QualityCheck
    {

        public static void UppdateraTempbyggtabeller(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {
            //Uppdatera OracleBygg
            CreateTables(conn, "oracle");
            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, null, allDepartments: true).OrderBy(a => a.AvtaleNavn).ToList();

            List<TempBygg> oracleBygg = avtaler.Select(a => new TempBygg
            {
                ByggRowId = a.BYGGID,
                StreetName = a.BYGG_ADRESSE,
                PostalCode = a.BYGG_POSTNR,
                City = a.BYGG_POSTSTED
            }).Distinct(new TempByggComparer()).ToList();

            LogHelper.WriteLine($"Uppdaterar tbl_temp_oraclebygg med {oracleBygg.Count} bygg från Oracle.");
            foreach (var bygg in oracleBygg)
            {
                Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_oraclebygg (byggId, byggAdress, postalCode, city) VALUES ('{bygg.ByggRowId}', '{bygg.StreetName.Replace("'", "''")}', '{bygg.PostalCode}', '{bygg.City.Replace("'", "''")}')");
            }

            //Updatera SalesforceBygg
            CreateTables(conn, "salesforce");
            LogHelper.WriteLine($"Hæmtar Locations from Salesforce.");
            string soql = GetSpecialSalesforceSoql();
            var sf_bygg = Utilities.GetDataFromSalesforce(soql, sfToken, ocpkey, apiurl);
            LogHelper.WriteLine($"Uppdaterar tbl_temp_salesforcebygg med {sf_bygg.Count} bygg från Salesforce.");
            foreach (var bygg in sf_bygg)
            {
                string accountId = bygg["AccountId"]?.ToString() ?? "";
                string accountName = (bygg["Account"] as JObject)?["Name"]?.ToString() ?? "";
                string parentLocationId = bygg["ParentLocationId"]?.ToString() ?? "";
                string rootLocationId = bygg["RootLocationId"]?.ToString() ?? "";

                //string sql = $@"
                //        INSERT INTO tbl_temp_salesforcebygg
                //        (
                //            id,
                //            byggName,
                //            byggAdress,
                //            postalCode,
                //            city,
                //            locationType,
                //            ExternalId,
                //            CreatedDate,
                //            IsActive,
                //            AccountId,
                //            AccountName,
                //            ParentLocationId,
                //            RootLocationId,
                //            CountAssets,
                //            CountAssociatedLocations,
                //            CountContactLocationRelations,
                //            CountContractLineItems,
                //            CountServiceContractsByLocation,
                //            CountServiceContractLocationRelations,
                //            CountServiceContracts,
                //            CountMaintenancePlans,
                //            CountWorkOrders,
                //            CountProductItems,
                //            CountDestinationProductTransfers,
                //            CountServiceResources,
                //            CountServiceTerritories,
                //            CountContentDocumentLinks
                //        )
                //        VALUES
                //        (
                //            '{SqlStr(bygg["Id"])}',
                //            '{SqlStr(bygg["Name"])}',
                //            '{SqlStr(bygg["Address__Street__s"])}',
                //            '{SqlStr(bygg["Address__PostalCode__s"])}',
                //            '{SqlStr(bygg["Address__City__s"])}',
                //            '{SqlStr(bygg["LocationType"])}',
                //            '{SqlStr(bygg["ExternalID__c"])}',
                //            '{SqlStr(bygg["CreatedDate"])}',
                //            '{SqlStr(bygg["IsActive__c"])}',
                //            '{SqlStr(accountId)}',
                //            '{SqlStr(accountName)}',
                //            '{SqlStr(parentLocationId)}',
                //            '{SqlStr(rootLocationId)}',
                //            {GetChildCount(bygg, "Assets")},
                //            {GetChildCount(bygg, "AssociatedLocations")},
                //            {GetChildCount(bygg, "ContactLocationRelations__r")},
                //            {GetChildCount(bygg, "ContractLineItems")},
                //            {GetChildCount(bygg, "ServiceContractsByLocation__r")},
                //            {GetChildCount(bygg, "ServiceContractLocationRelations__r")},
                //            {GetChildCount(bygg, "ServiceContracts__r")},
                //            {GetChildCount(bygg, "MaintenancePlans")},
                //            {GetChildCount(bygg, "WorkOrders")},
                //            {GetChildCount(bygg, "ProductItems")},
                //            {GetChildCount(bygg, "DestinationProductTransfers")},
                //            {GetChildCount(bygg, "ServiceResources")},
                //            {GetChildCount(bygg, "ServiceTerritories")},
                //            {GetChildCount(bygg, "ContentDocumentLinks")}
                //        );";
                string sql = $@"
                        INSERT INTO tbl_temp_salesforcebygg
                        (
                            id,
                            byggName,
                            byggAdress,
                            postalCode,
                            city,
                            locationType,
                            ExternalId,
                            CreatedDate,
                            IsActive,
                            AccountId,
                            AccountName,
                            ParentLocationId,
                            RootLocationId
                        )
                        VALUES
                        (
                            '{SqlStr(bygg["Id"])}',
                            '{SqlStr(bygg["Name"])}',
                            '{SqlStr(bygg["Address__Street__s"])}',
                            '{SqlStr(bygg["Address__PostalCode__s"])}',
                            '{SqlStr(bygg["Address__City__s"])}',
                            '{SqlStr(bygg["LocationType"])}',
                            '{SqlStr(bygg["ExternalID__c"])}',
                            '{SqlStr(bygg["CreatedDate"])}',
                            '{SqlStr(bygg["IsActive__c"])}',
                            '{SqlStr(accountId)}',
                            '{SqlStr(accountName)}',
                            '{SqlStr(parentLocationId)}',
                            '{SqlStr(rootLocationId)}'
                        );";
                Utilities.PostDataToSqlServer(conn, sql);
            }
        }
        public static void UppdateraTempAvtaltabeller(SqlConnection conn, OracleConnection oracleConn, string costCenter, string sfToken, string ocpkey, string apiurl)
        {
            //Uppdatera OracleBygg
            CreateTables(conn, "oracleAvtale");
            var avtaler = GetOracleContactData.GetAvtalerNOfromOracle(oracleConn, costCenter, allDepartments: true).OrderBy(a => a.AvtaleNavn).ToList();

            LogHelper.WriteLine($"Uppdaterar tbl_temp_oracleavtale med {avtaler.Count} avtaler från Oracle.");
            foreach (var avtale in avtaler)
            {
                Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_oracleavtale (Id, Name, CostCenterId, OrderNumber, ByggId) VALUES ('{avtale.AVTALEID}', '{avtale.AvtaleNavn.Replace("'", "''")}', '{avtale.DEPNO}', '{avtale.PO_NUM.Replace("2-", "").Replace("1-", "")}', '{avtale.BYGGID}')");
            }

            //Updatera SalesforceAvtale
            CreateTables(conn, "salesforceAvtale");
            LogHelper.WriteLine($"Hæmtar Avtaler / ServiceContracts from Salesforce.");
            string soql = "select Id, Name, OrderNumber__c, CostCenterId__c, Location__c from ServiceContract";
            var sf_avtale = Utilities.GetDataFromSalesforce(soql, sfToken, ocpkey, apiurl);
            LogHelper.WriteLine($"Uppdaterar tbl_temp_salesforceavtale med {sf_avtale.Count} avtaler från Salesforce.");
            foreach (var avtale in sf_avtale)
            {
                string sql = $@"
                        INSERT INTO tbl_temp_salesforceavtale
                        (
                            Id,
                            Name,
                            OrderNumber__c,
                            CostCenterId__c,
                            Location__c
                        )
                        VALUES
                        (
                            '{SqlStr(avtale["Id"])}',
                            '{SqlStr(avtale["Name"])}',
                            '{SqlStr(avtale["OrderNumber__c"])}',
                            '{SqlStr(avtale["CostCenterId__c"])}',
                            '{SqlStr(avtale["Location__c"])}'
                        );";
                Utilities.PostDataToSqlServer(conn, sql);
            }
        }

        public static void UppdateraTempAccounttabeller(SqlConnection conn, OracleConnection oracleConn, string costCenter, string sfToken, string ocpkey, string apiurl)
        {
            //Uppdatera SalesforceAccount
            CreateTables(conn, "salesforceAccount");
            LogHelper.WriteLine($"Hæmtar Accounts from Salesforce.");
            string soql = "SELECT Id, Name, Type, Industry, IsPersonAccount, CustomerID__c FROM Account";
            var sf_account = Utilities.GetDataFromSalesforce(soql, sfToken, ocpkey, apiurl);
            LogHelper.WriteLine($"Uppdaterar tbl_temp_salesforceaccount med {sf_account.Count} accounts från Salesforce.");
            int counter = 0;
            foreach (var account in sf_account)
            {
                counter++;
                string sql = $@"
                        INSERT INTO tbl_temp_salesforceaccount
                        (
                            Id,
                            Name,
                            Type,
                            Industry,
                            IsPersonAccount,
                            CustomerID__c
                        )
                        VALUES
                        (
                            '{SqlStr(account["Id"])}',
                            '{SqlStr(account["Name"])}',
                            '{SqlStr(account["Type"])}',
                            '{SqlStr(account["Industry"])}',
                            '{SqlStr(account["IsPersonAccount"])}',
                            '{SqlStr(account["CustomerID__c"])}'
                        );";
                Utilities.PostDataToSqlServer(conn, sql);

                LogHelper.WriteProgress($"In progress {counter} av {sf_account.Count} accounts från Salesforce.");
            }
        }

        public static void UppdateraTempAssettabeller(SqlConnection conn, OracleConnection oracleConn, string costCenter, string sfToken, string ocpkey, string apiurl)
        {
            int counter = 0;

            ////Uppdatera OracleBygg
            //CreateTables(conn, "oracleAsset");
            //List<OracleAsset> systems = sfAssetsOracle.GetAssetsFromOracle(oracleConn, 0, costCenter);
            //LogHelper.WriteLine($"Uppdatera Assets Level 1 (System): {systems.Count} assets från Oracle.");
            //foreach (var asset in systems)
            //{
            //    counter++;
            //    Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_oracleasset (Id, Name, Systemnr, Parent_Row_id, Root_Row_id, ByggId, Level, Type__c, Produkt) VALUES ('{asset.RowId}', '{(string.IsNullOrEmpty(asset.Name) ? "" : asset.Name.Replace("'", "''"))}', '{asset.Systemnr}', '{asset.Parent_Row_id}', '{asset.Root_Row_id}', '{asset.ByggRowId}', {asset.Level}, '{asset.Type__c}', '{asset.Produkt}')");
            //    LogHelper.WriteProgress($"Uppdaterar Assets Level 1: {counter} av {systems.Count} assets från Oracle.");
            //}

            //LogHelper.WriteLine($"");

            //List<OracleAsset> systems2 = sfAssetsOracle.GetAssetsFromOracle(oracleConn, 1, costCenter);
            //LogHelper.WriteLine($"Uppdatera Assets Level 2 (Component): {systems2.Count} assets från Oracle.");
            //counter = 0;
            //foreach (var asset in systems2)
            //{
            //    counter++;
            //    Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_oracleasset (Id, Name, Systemnr, Parent_Row_id, Root_Row_id, ByggId, Level, Type__c, Produkt) VALUES ('{asset.RowId}', '{(string.IsNullOrEmpty(asset.Name) ? "" : asset.Name.Replace("'", "''"))}', '{asset.Systemnr}', '{asset.Parent_Row_id}', '{asset.Root_Row_id}', '{asset.ByggRowId}', {asset.Level}, '{asset.Type__c}', '{asset.Produkt}')");
            //    LogHelper.WriteProgress($"Uppdaterar Assets Level 2 (Component): {counter} av {systems2.Count} assets från Oracle.");
            //}
            //LogHelper.WriteLine($"");

            ////Stæda upp efter hæmtning. Andra hæmtningen hæmtar æven Level 3 så vi rættar till det efteråt.
            //string sql = "update a set Level=3, Type__c='Tekniske data' from tbl_temp_oracleasset a where a.Level=2 and a.Type__c='Component' and a.Parent_Row_id in (select distinct Id from tbl_temp_oracleasset where Parent_Row_id is not null and Level=2 and Type__c='Component')";
            //Utilities.PostDataToSqlServer(conn, sql);

            ////Ta bort Components som har System som ær Liquidated.
            //sql = "delete a from tbl_temp_oracleasset a where a.Level=2 and Type__c='Component'  and a.Parent_Row_id not in (select distinct Id from tbl_temp_oracleasset where Type__c='System' and Level=1 )";
            //Utilities.PostDataToSqlServer(conn, sql);

            ////Ta bort Level3 som har fått sin Component-førælder bortplockad
            //sql = "delete a from tbl_temp_oracleasset a where a.Level=3 and Type__c='Tekniske data' and a.Parent_Row_id not in (select distinct Id from tbl_temp_oracleasset where Type__c='Component' and Level=2)";
            //Utilities.PostDataToSqlServer(conn, sql);

            //LogHelper.WriteLine($"");
            /* ************************   SLUT ORACLE  ******************************** */


            //Updatera SalesforceAsset
            CreateTables(conn, "salesforceAsset");
            LogHelper.WriteLine($"Hæmtar Assets from Salesforce.");
            string soql = "select Id,ParentId,RootAssetId,Name,AssetLevel,LocationId,Type__c from Asset";
            var sf_assets = Utilities.GetDataFromSalesforce(soql, sfToken, ocpkey, apiurl);
            LogHelper.WriteLine($"Uppdaterar tbl_temp_salesforceasset med {sf_assets.Count} assets från Salesforce.");
            counter = 0;
            foreach (var asset in sf_assets)
            {
                counter++;
                string sql = $@"
                        INSERT INTO tbl_temp_salesforceasset
                        (
                            Id,
                            ParentId,
                            RootAssetId,
                            Name,
                            Level,
                            LocationId,
                            Type__c
                        )
                        VALUES
                        (
                            '{SqlStr(asset["Id"])}',
                            '{SqlStr(asset["ParentId"])}',
                            '{SqlStr(asset["RootAssetId"])}',
                            '{SqlStr(asset["Name"])}',
                            '{SqlStr(asset["AssetLevel"])}',
                            '{SqlStr(asset["LocationId"])}',
                            '{SqlStr(asset["Type__c"])}'
                        );";
                Utilities.PostDataToSqlServer(conn, sql);
                LogHelper.WriteProgress($"Uppdaterar Assets: {counter} av {sf_assets.Count} assets från Salesforce.");
            }
        }

        public static void UppdateraSpecialTemporaraAssettabeller(SqlConnection conn, OracleConnection oracleConn, string sfToken, string ocpkey, string apiurl)
        {
            int counter = 0;

            string sql = @"select a.asset_id
                                from 
                                (select * from tbl_sf_asset where LocationId in (
                                select distinct b.bygg_sf_id 
                                from tbl_temp_oracleasset o
                                join tbl_sf_bygg b on o.ByggId=b.bygg_row_id
                                )
                                and asset_id not in (
                                select distinct o.Id 
                                from tbl_temp_oracleasset o
                                )) a
                                join tbl_sF_bygg bygg on a.LocationId=bygg.bygg_sf_id
                                left join tbl_temp_salesforceasset b on a.asset_sf_id=b.Id";
            List<JObject> list = Utilities.GetDataFromSqlServer(conn, sql);

            List<string> assets = list.Select(s => s["asset_id"].ToString()).ToList();

            //Uppdatera OracleBygg
            CreateTables(conn, "oracleSpecialAsset");
            List<OracleAsset> systems = sfAssetsOracle.GetSpecialAssetsFromOracle(oracleConn, 0, assets);
            LogHelper.WriteLine($"Uppdatera Assets Level 1 (System): {systems.Count} assets från Oracle.");
            foreach (var asset in systems)
            {
                counter++;
                Utilities.PostDataToSqlServer(conn, $"INSERT INTO tbl_temp_oraclespecialasset (Id, Name, Systemnr, Parent_Row_id, Root_Row_id, ByggId, Level, Type__c, Produkt, Status_cd) VALUES ('{asset.RowId}', '{(string.IsNullOrEmpty(asset.Name) ? "" : asset.Name.Replace("'", "''"))}', '{asset.Systemnr}', '{asset.Parent_Row_id}', '{asset.Root_Row_id}', '{asset.ByggRowId}', {asset.Level}, '{asset.Type__c}', '{asset.Produkt}', '{asset.Status_cd}')");
                LogHelper.WriteProgress($"Uppdaterar Assets Level 1: {counter} av {systems.Count} assets från Oracle.");
            }

            LogHelper.WriteLine($"");

            //Stæda upp efter hæmtning. Andra hæmtningen hæmtar æven Level 3 så vi rættar till det efteråt.
            sql = "update a set Level=3, Type__c='Tekniske data' from tbl_temp_oraclespecialasset a where a.Level=2 and a.Type__c='Component' and a.Parent_Row_id in (select distinct Id from tbl_temp_oracleasset where Parent_Row_id is not null and Level=2 and Type__c='Component')";
            Utilities.PostDataToSqlServer(conn, sql);

            //Ta bort Components som har System som ær Liquidated.
            sql = "delete a from tbl_temp_oraclespecialasset a where a.Level=2 and Type__c='Component'  and a.Parent_Row_id not in (select distinct Id from tbl_temp_oracleasset where Type__c='System' and Level=1 )";
            Utilities.PostDataToSqlServer(conn, sql);

            //Ta bort Level3 som har fått sin Component-førælder bortplockad
            sql = "delete a from tbl_temp_oraclespecialasset a where a.Level=3 and Type__c='Tekniske data' and a.Parent_Row_id not in (select distinct Id from tbl_temp_oracleasset where Type__c='Component' and Level=2)";
            Utilities.PostDataToSqlServer(conn, sql);

        }


        private static void CreateTables(SqlConnection conn, string source)
        {
            string sql = "";
            if (source == "oracle")
            {
                sql = @"IF OBJECT_ID('tbl_temp_oraclebygg','U') IS NOT NULL 
                            DROP TABLE tbl_temp_oraclebygg;

                              CREATE TABLE tbl_temp_oraclebygg (
                              byggId VARCHAR(12) PRIMARY KEY,
                              byggAdress VARCHAR(100),
                              postalCode VARCHAR(10),
                              city VARCHAR(50)
                            );";
            }
            else if (source == "oracleAvtale")
            {
                sql = @"IF OBJECT_ID('tbl_temp_oracleavtale','U') IS NOT NULL 
                            DROP TABLE tbl_temp_oracleavtale;

                              CREATE TABLE tbl_temp_oracleavtale (
                              Id VARCHAR(12) PRIMARY KEY,
                              Name VARCHAR(200),
                              CostCenterId VARCHAR(10),
                              OrderNumber VARCHAR(20),
                              ByggId VARCHAR(12)
                            );";
            }
            else if (source == "salesforceAvtale")
            {
                sql = @"IF OBJECT_ID('tbl_temp_salesforceavtale','U') IS NOT NULL 
                            DROP TABLE tbl_temp_salesforceavtale;

                              CREATE TABLE tbl_temp_salesforceavtale (
                              Id VARCHAR(22) PRIMARY KEY,
                              Name VARCHAR(200),
                              CostCenterId__c VARCHAR(10),
                              OrderNumber__c VARCHAR(20),
                              Location__c VARCHAR(22)
                            );";
            }
            else if (source == "salesforceAccount")
            {
                sql = @"IF OBJECT_ID('tbl_temp_salesforceaccount','U') IS NOT NULL 
                            DROP TABLE tbl_temp_salesforceaccount;
                              CREATE TABLE tbl_temp_salesforceaccount (
                              Id VARCHAR(22) PRIMARY KEY,
                              Name VARCHAR(200),
                              Type VARCHAR(50),
                              Industry VARCHAR(50),
                              IsPersonAccount VARCHAR(5),
                              CustomerID__c VARCHAR(20)
                            );";
            }
            else if (source == "oracleAsset")
            {
                sql = @"IF OBJECT_ID('tbl_temp_oracleasset','U') IS NOT NULL 
                            DROP TABLE tbl_temp_oracleasset;
                              CREATE TABLE tbl_temp_oracleasset (
                              Id VARCHAR(22) PRIMARY KEY,
                              Name VARCHAR(200),
                              ByggId VARCHAR(12),
                              Systemnr VARCHAR(50),
                              Parent_Row_id VARCHAR(22),
                              Root_Row_id VARCHAR(22),
                              Level INT,
                              Type__c VARCHAR(20),
                              Produkt VARCHAR(200)
                            );";
            }
            else if (source == "oracleSpecialAsset")
            {
                sql = @"IF OBJECT_ID('tbl_temp_oraclespecialasset','U') IS NOT NULL 
                            DROP TABLE tbl_temp_oraclespecialasset;
                              CREATE TABLE tbl_temp_oraclespecialasset (
                              Id VARCHAR(22) PRIMARY KEY,
                              Name VARCHAR(200),
                              ByggId VARCHAR(12),
                              Systemnr VARCHAR(50),
                              Parent_Row_id VARCHAR(22),
                              Root_Row_id VARCHAR(22),
                              Level INT,
                              Type__c VARCHAR(20),
                              Produkt VARCHAR(200),
                              Status_cd VARCHAR(20)
                            );";
            }
            else if (source == "salesforceAsset")
            {
                sql = @"IF OBJECT_ID('tbl_temp_salesforceasset','U') IS NOT NULL 
                            DROP TABLE tbl_temp_salesforceasset;
                              CREATE TABLE tbl_temp_salesforceasset (
                              Id VARCHAR(22) PRIMARY KEY,
                              ParentId VARCHAR(22),
                              RootAssetId VARCHAR(22),
                              Name VARCHAR(150),
                              Level INT,
                              LocationId VARCHAR(22) NULL,
                              Type__c VARCHAR(20)
                            );";
            }
            else if (source == "salesforce")
            {
                sql = @"IF OBJECT_ID('tbl_temp_salesforcebygg','U') IS NOT NULL 
                            DROP TABLE tbl_temp_salesforcebygg;
                             
                            CREATE TABLE tbl_temp_salesforcebygg (
                              id VARCHAR(22) PRIMARY KEY,
                              byggName VARCHAR(500),
                              byggAdress VARCHAR(300),
                              postalCode VARCHAR(10),
                              city VARCHAR(50),
                              locationType VARCHAR(50),
                              ExternalId VARCHAR(12),
                              CreatedDate VARCHAR(50),
                                IsActive VARCHAR(20) NULL,
                                AccountId VARCHAR(20) NULL,
                                AccountName VARCHAR(255) NULL,
                                ParentLocationId VARCHAR(20) NULL,
                                RootLocationId VARCHAR(20) NULL,
    CountAssets                          INT NOT NULL DEFAULT (0),
    CountAssociatedLocations             INT NOT NULL DEFAULT (0),
    CountContactLocationRelations        INT NOT NULL DEFAULT (0),
    CountContractLineItems               INT NOT NULL DEFAULT (0),
    CountServiceContractsByLocation      INT NOT NULL DEFAULT (0),
    CountServiceContractLocationRelations INT NOT NULL DEFAULT (0),
    CountServiceContracts                INT NOT NULL DEFAULT (0),
    CountMaintenancePlans                INT NOT NULL DEFAULT (0),
    CountWorkOrders                      INT NOT NULL DEFAULT (0),
    CountWorkOrderLineItemsByBuilding    INT NOT NULL DEFAULT (0),
    CountProductItems                    INT NOT NULL DEFAULT (0),
    CountDestinationProductTransfers     INT NOT NULL DEFAULT (0),
    CountServiceResources                INT NOT NULL DEFAULT (0),
    CountServiceTerritories              INT NOT NULL DEFAULT (0),
    CountContentDocumentLinks            INT NOT NULL DEFAULT (0),
                            );";
            }

            using (var cmd = new SqlCommand(sql, conn))
            {
                cmd.ExecuteNonQuery();
            }

        }

        private static string GetSpecialSalesforceSoql()
        {
            //string sql = @"SELECT Id, Name, Address__Street__s, Address__City__s, Address__PostalCode__s, 
            //                LocationType, ExternalID__c, CreatedDate, IsActive__c,
            //                AccountId,
            //                Account.Name,
            //                ParentLocationId,
            //                RootLocationId,
            //                (SELECT Id FROM Assets),
            //                (SELECT Id FROM AssociatedLocations),
            //                (SELECT Id FROM ContactLocationRelations__r),
            //                (SELECT Id FROM ContractLineItems),
            //                (SELECT Id FROM ServiceContractsByLocation__r),
            //                (SELECT Id FROM ServiceContractLocationRelations__r),
            //                (SELECT Id FROM ServiceContracts__r),
            //                (SELECT Id FROM MaintenancePlans),
            //                (SELECT Id FROM WorkOrders),
            //                (SELECT Id FROM ProductItems),
            //                (SELECT Id FROM DestinationProductTransfers),
            //                (SELECT Id FROM ServiceResources),
            //                (SELECT Id FROM ServiceTerritories),
            //                (SELECT Id FROM ContentDocumentLinks)

            //            FROM Location 
            //            WHERE LocationType != 'ConsignmentStock'";
            string sql = @"SELECT Id, Name, Address__Street__s, Address__City__s, Address__PostalCode__s, 
                            LocationType, ExternalID__c, CreatedDate, IsActive__c,
                            AccountId,
                            Account.Name,
                            ParentLocationId,
                            RootLocationId
                        FROM Location 
                        ";
            return sql;
        }

        private static int GetChildCount(JObject row, string relationship)
        {
            return (row[relationship] as JObject)?["totalSize"]?.Value<int>() ?? 0;
        }

        private static string SqlStr(JToken? value)
        {
            return value?.ToString().Replace("'", "''") ?? "";
        }


       


    }
    internal class TempBygg
    {
        public string ByggRowId { get; set; }
        public string StreetName { get; set; }
        public string PostalCode { get; set; }
        public string City { get; set; }
    }
}