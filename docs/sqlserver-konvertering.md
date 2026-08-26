# SQLite → SQL Server-konvertering — oversikt

Branch: `feature/migrate-to-sql`. Mål: hele datalaget over på SQL Server (Microsoft.Data.SqlClient),
tilkobling styrt av `Env` (PROD/TEST) via `AppConfig.SqlServerConnectionString(Env)`.

## Omfang (hele repoet)
- **41 filer** med `Imports System.Data.SQLite`
- **282** `SQLiteConnection`, 91 `SQLiteCommand`, 21 `SQLiteDataReader`, 14 `SQLiteParameter`, 8 `SQLiteTransaction`, 5 `SQLiteDataAdapter`
- Dialekt: 16 `INSERT OR REPLACE`, 26 `ON CONFLICT`, 61 `LIMIT`, 47 `IFNULL`, 31 `IF NOT EXISTS`, 14 `datetime('now')`, 11 `PRAGMA`, 2 `sqlite_master`, 1 `instr(`

## Bevares (IKKE konvertert)
| Fil | Grunn |
|---|---|
| `MigrateToSql.vb` | Leser SQLite som **kilde** for migreringen — må beholde begge providere |
| `Salesforce/Locations/SyncLocationsTest.vb` | Bruker `ATTACH DATABASE` (SQLite-spesifikt, Prod2Test) — ingen direkte T-SQL-ekvivalent, avgjøres manuelt |

## Ny infrastruktur
- `Database.vb` — `Database.Init(connString)` + `Database.NewConnection()` (factory)
- `Program.vb` — hovedtilkobling → `SqlConnection(AppConfig.SqlServerConnectionString(Env))`

---

## Filer som konverteres (gruppert per jobb/modul)

### Kunde (prioritert – testes først)
Detaljert funksjonsliste under. Filer: `Program.vb`, `Salesforce/Accounts/MigrateAccount.vb`,
`Salesforce/Accounts/ProcessAccount.vb`, `DP/Accounts/GetAccounts.vb`, `DP/Accounts/PutAccount.vb`,
`DP/Project/Projects.vb`, `DP/Prosjekt/GetProject.vb`, `DP/Prosjekt/workorders.vb`,
`DP/Users/GetUsers.vb`, `DP/Org/GetOrgData.vb`, `Fokus-Oracle/Contact/GetOracleContactData.vb`.

### Avtale
`Salesforce/Avtale/Avtale.vb`, `Salesforce/Avtale/AvtaleContact.vb`, `Salesforce/Avtale/AvtaleReport.vb`,
`Salesforce/Contact/ContactRela.vb`, `Salesforce/Contact/LocalContact.vb`, `Salesforce/FixContact/Lookup.vb`,
`Fokus-Oracle/Contact/fkcontacts.vb`.

### Prosjekt / Avtale-linjer
`Salesforce/LineItems/CreateLineItems.vb`, `Salesforce/LineItems/Validate.vb`,
`Salesforce/Project/CostCenters.vb`, `Salesforce/Project/deleteWO.vb`, `Salesforce/MaintPlan/MaintPlan.vb`.

### Assets / Techvask
`Salesforce/Assets/Assets.vb`, `Salesforce/Assets/CleanUpAssets.vb`, `Salesforce/Assets/NyAssets.vb`,
`Salesforce/Attributes/AttSync.vb`, `Salesforce/Attributes/Attribute.vb`, `Salesforce/Attributes/CleanUp.vb`.

### Bygg / Locations
`DP/Locations/UpdateBuilld.vb`, `Salesforce/Locations/FixTest.vb`, `Salesforce/Locations/Locations1.vb`,
`Salesforce/Locations/UpdateBygg.vb`.

### Fix-jobber / diverse
`Salesforce/Accounts/FixPrivAccount.vb`, `Salesforce/Accounts/FixTestAccounts.vb`,
`Salesforce/Accounts/ParentChild.vb`, `DP/dpUtil.vb`, `Sqlite/Accounts/localAccount.vb`,
`Sqlite/Project/LocalProjects.vb`.

---

## Kunde-funksjoner (detaljert) — DELT vs KUN-KUNDE

**DELT** (brukes også av andre jobber — konvertering påvirker dem):
| Funksjon | Fil | Brukt av |
|---|---|---|
| `Get_SFUser` | MigrateAccount.vb | Avtale, Oracle-contacts, workorders |
| `GetDpUser` | DP/Users/GetUsers.vb | contacts, workorders |
| `Save_SFAccount2` | MigrateAccount.vb | FixPrivAccount (fixjob) |
| `GetDPCustomersWithPaymentStatusN` | MigrateAccount.vb | FixTestAccounts (fixjob) |
| `GetDpProjectsToLocalAsync` | DP/Project/Projects.vb | Prosjekt, ProsjektReport, Avtale |
| `GetAllDPWorkOrders` | DP/Project/Projects.vb | Prosjekt, ProsjektReport |
| `SaveDpProject` | DP/Project/Projects.vb | Prosjekt |

**KUN-KUNDE** (trygge å endre uten sideeffekt på andre jobber):
`MigrateAccountData`, `UpdateDPAccounts`, `ProcessSingleCustomer`, `SyncLocalSfAccountsFromSalesforceOneV2`,
`ResolveOwnerFallback`, `PrestageOracleCustomers`, `PrestageOracleAvtaler`, `PrestageSfCustomers`,
`PrestageSfUsers`, `ReconcileSfAccountsFromCustomers`, `SaveDPCustomers`, `GetOraCustomerLocal`,
`GetAvtaleansvarligLocal`, `GetDpProjectEmployeeNrLocal`, `GetDpProjectManagerLocal`,
`Get_SFUserByEmployeeNr`, `Get_SFUserByOwnerid`, `GetSfAccountByIdLocal`, `GetSfCustomerBasicLocal`,
`GetSfIdByCustomerIdLocal`, `GetSfOrgNoByIdLocal`, `GetLocalAccountsWithSfId`, `GetSFOwnerID`,
`GetSFAccountByCustomerIDv3`, `Get_dPCustomer`, `Get_dPCustomerByReskontro`, `Get_SFAccountByCustomerSFID`,
`Get_SFUserFromOwnerid`, `EnsureSfUserByUpn`, `EnsureSfUserTable`, `SaveSfUser`,
`UpdateLocalSfAccountFromSf`, `UpdateAccountError`, `UpdateDP_OwnerID`,
`SaveExpiredKam`/`EnsureExpiredKamTable`, `SaveCreatedCustomer`/`EnsureCreatedCustomersTable`,
`SaveFailedCreate`/`EnsureFailedCreateTable`, `SaveFailedSync`/`EnsureFailedSyncTable`,
`WriteExpiredKamCsv`, `WriteCreatedCustomersCsv`, `WriteFailedCreateCsv`, `WriteFailedSyncCsv`,
`GetDpProject`, `GetDpOrg`, `GetDPWorkordersWithJsonFieldsByCustomerId`.

## Tabeller (Kunde bruker)
`tbl_dP_customers`, `tbl_dp_projects`, `tbl_dP_Workorders`, `tbl_dP_Users`, `tbl_dP_org`,
`tbl_sf_accounts`, `tbl_sf_customers`, `tbl_sf_user`, `tbl_ora_customers`, `tbl_ora_avtaler`,
`tbl_expired_kam`, `tbl_created_customers`, `tbl_failed_create`, `tbl_failed_sync`.

---

## Test-sjekkliste (mot test-basen, Env=TEST)
- [ ] Bygger rent (0 errors)
- [ ] MigrateToSql: seed test-basen fra SQLite
- [ ] **Kunde** — full kjøring + ReportDpOwnerCase
- [ ] Avtale
- [ ] Prosjekt / ProsjektReport
- [ ] Assets / Techvask
- [ ] Bygg / Locations
- [ ] Fix-jobber (FixContact, FixBuilding, FixPrivKunde, …)
- [ ] Prod2Test / SyncLocationsTest (ATTACH — egen avgjørelse)
