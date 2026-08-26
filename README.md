# MigrateFokusToSF

> 🇳🇴 Norsk versjon: [README.no.md](README.no.md) · 📖 Migration flow (descriptive): [readme_flow.en.md](readme_flow.en.md) · 🔧 Detailed (technical): [readme_details.en.md](readme_details.en.md)

Migration tool that moves customer, contract, building and asset data from GK's legacy
**Fokus/Siebel** system (Oracle) into **Salesforce (ServiceNext)**. It is a .NET 8 console
application written in **VB.NET**.

Data is read from three sources, staged locally in a SQLite database, and written to
Salesforce via the REST/Composite API. GK's internal **Data Platform (dP)** acts as the
master for customers, projects, buildings and work orders.

---

## Architecture

![Architecture](docs/architecture.png)

<sub>Diagram source: [docs/architecture.mmd](docs/architecture.mmd) — regenerate the PNG with
`npx @mermaid-js/mermaid-cli -i docs/architecture.mmd -o docs/architecture.png -b white -w 1600`.</sub>

* **Oracle/Siebel** – source for customers, contracts, contacts, assets (systems/components),
  technical info and maintenance plans. Accessed via large SQL joins (Siebel schema).
* **Data Platform (dP)** – GK's internal data layer, exposed through Azure API Management.
  Master for customers, projects, buildings, work orders and employees. Read and written back
  (external system IDs are set on dP objects).
* **Salesforce** – the target system. Accounts, Contacts, Locations, Assets, ServiceContracts,
  ContractLineItems, MaintenancePlans, etc. are created/updated via the Composite REST API.
* **SQLite** – local stage/cache (`tbl_dP_*`, `tbl_sf_*`). Used for lookups, deduplication
  (row-hash change detection) and idempotency between runs.

All authentication goes through **Microsoft Entra ID (OAuth2 client credentials)** against
Azure API Management, plus a dedicated token for Salesforce.

---

## Requirements

* .NET 8 SDK
* Oracle access (`gkoracle05.gk.no`, Siebel schema)
* A local SQLite database (`E:\App\gk\ServiceNext\repos_sf*.db3`)
* Access to the Data Platform and Salesforce APIs, with valid keys in the repos DB

NuGet packages (see [MigrateFokusToSF.vbproj](MigrateFokusToSF.vbproj)):

| Package | Use |
|---------|-----|
| `Newtonsoft.Json` | JSON serialization for all APIs + reading `appsettings.json` |
| `Oracle.ManagedDataAccess.Core` | Oracle connectivity |
| `System.Data.SQLite.Core` | Local staging store |
| `Serilog` (+ Console/File sinks) | Structured job logging |

---

## Configuration

### `appsettings.json`

Environment-specific settings live in [appsettings.json](appsettings.json) and are read at
startup by the [AppConfig](AppConfig.vb) module. The file is copied to the output directory on
build. Sections:

| Section | Contents | Accessor |
|---------|----------|----------|
| `Oracle` | Host, port, service name, credentials, timeout | `AppConfig.Oracle` → `OracleSettings` |
| `Sqlite` | `TestDbPath` / `ProdDbPath` | `AppConfig.SqliteDbPath(env)`, `AppConfig.SqliteProdDbPath` |
| `Azure` | `TenantId` (Entra ID) | `AppConfig.TenantId`, `AppConfig.AzureTokenUrl` |
| `Salesforce` | `AssetOwnerTest` / `AssetOwnerProd` | `AppConfig.AssetOwner(env)` |
| `OAuthScopes` | `WorkOrder` / `Building` scopes | `AppConfig.OAuthScope(name)` |
| `ServiceTerritories` | Service territory id per department, with `Test`/`Prod` | `AppConfig.ServiceTerritoryId(dep, env)` |

```json
{
  "Oracle": {
    "Host": "gkoracle05.gk.no",
    "Port": 1521,
    "ServiceName": "SIEB9P20",
    "Username": "system",
    "Password": "********",
    "ConnectionTimeout": 60,
    "Pooling": false,
    "ValidateConnection": true
  },
  "Sqlite": {
    "TestDbPath": "E:\\App\\gk\\ServiceNext\\repos_sf.db3",
    "ProdDbPath": "E:\\App\\gk\\ServiceNext\\repos_sf_prod.db3"
  },
  "Azure": { "TenantId": "2ee9dc6c-..." },
  "Salesforce": {
    "AssetOwnerTest": "001UB00000XSQ7rYAH",
    "AssetOwnerProd": "001Sh00000giK6HIAU"
  },
  "OAuthScopes": {
    "WorkOrder": "api://3080c7ca-.../.default",
    "Building": "api://979e9c1f-.../.default"
  },
  "ServiceTerritories": {
    "20116": { "Test": "0Hhba0000003xQ9CAI", "Prod": "0HhSh0000000fSzKAI" }
  }
}
```

`AppConfig.Oracle` returns an `OracleSettings` object; `OracleSettings.DataSource` builds the
TNS string, and `ConnectOracle(settings)` opens the connection. `ServiceTerritoryId` returns
the environment-specific id (falling back to the other environment, or `Nothing` if the
department is unknown).

> 🔒 The Oracle password is still stored in plaintext in `appsettings.json`. For production,
> prefer a secret store / environment variables and keep `appsettings.json` out of source control.

### Job and environment (in code)

The remaining configuration is set at the top of `Main` in [Program.vb](Program.vb):

```vb
Dim Job As String = "Avtale"   ' Which job to run (Select Case)
Dim Env As String = "PROD"     ' "TEST" or "PROD" – controls DB path, URL and keys
```

* `Env` selects the SQLite file, API URL (`gk-api-test` vs `gk-api`) and the Salesforce owner ID.
* Keys/secrets are read from the repos database via `Main2("test"/"prod")` → list of `RepoKey`.
* OAuth config is built into `OAuthConfig` objects (customer/employee/project/work/building).

### Build and run

```powershell
dotnet build
dotnet run --project MigrateFokusToSF
```

> ⚠️ The tool writes to the **production** API when `Env = "PROD"`.

### Logging

Each sub-run gets its own Serilog job logger (`LoggerFactory.CreateJobLogger(jobId)`) that
writes to `report/job-<name>-<timestamp>.log` and the console. `LogHelper.WriteLine` is used
throughout. Remember `Serilog.Log.CloseAndFlush()` between jobs.

---

## Jobs (`Select Case Job`)

The three **primary** jobs are `Avtale`, `Kunde` and `Prosjekt` — these drive the actual
migration. The remaining `Fix*` / `Delete*` / `Prod2Test` jobs are maintenance and one-off
utilities.

### Primary jobs

| Job | Description |
|-----|-------------|
| **Avtale** ⭐ | The main flow: creates contracts (ServiceContracts) and everything around them – contacts, accounts, buildings, assets, line items, tech info, maintenance plans. See sequence below. |
| **Kunde** ⭐ | Stages dP projects/work orders locally and migrates/updates customer Accounts (`MigrateAccountData`). |
| **Prosjekt** ⭐ | Syncs cost centers/service territories and updates projects + work order line items. |

### Maintenance / utility jobs

| Job | Description |
|-----|-------------|
| **FixContact / FixContactPhone** | Looks up contacts and fixes phone numbers/relations. |
| **FixBuilding / FixUAT** | Fixes building locations / cleans up test buildings. |
| **FixAssets** | Syncs system/asset locations. |
| **DeleteWO** | Deletes work orders + line items for a cost center. |
| **FixPrivKunde** | Converts a customer from business to private (cleans relations, moves contract). |
| **Prod2Test** | Copies buildings/assets/users from the prod DB into a test environment. |

### The `Avtale` flow (main sequence)

1. Stage dP projects locally (`GetDpProjectsToLocalAsync`)
2. Contacts → Accounts → Buildings → Contact↔Building → Building↔Account (`ProcessAvtaler`)
3. ServiceContracts (avtaler)
4. Assets (`UpdateSFAssets`)
5. ContractLineItems (`UpdateSfLineItems`)
6. Attribute definitions + technical info (`SyncAllAttributeDefinitions`, `ProcessSfComponentsTechInfo`)
7. Validation/cleanup of tech info and line items (`Run`, `CheckUpdateSFLineitems`)
8. Maintenance plans (`CreateAllMainPlans`, with service territory per department)
9. Sync buildings back (`SyncBygg`)

---

## Data usage per primary job

What each of the three primary jobs reads/writes, across SQLite (local stage), Salesforce
(target) and the Data Platform (dP). `(R)` = read, `(W)` = write, `(R/W)` = both.

### Kunde

| Layer | Objects / tables / endpoints |
|-------|------------------------------|
| **SQLite** | `tbl_dP_projects` (R/W), `tbl_dP_Workorders` (R/W), `tbl_dP_customers` (R/W), `tbl_dP_Users` (R/W), `tbl_dP_org` (R/W), `tbl_sf_accounts` (R/W), `tbl_sf_user` (R/W) |
| **Salesforce** | `Account` (query/create/update), `User` (query/create) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET /workorderdataplatform/v1/Workorders`, `GET /customerdataplatform/v1/Customers`, `GET /organizationstructuredataplatform/v1/OrganizationStructures`, `GET /employeedataplatform/v1/Employee`, `PUT /customerdataplatform/v1/customers/Upsert` |
| **Oracle** | `GetCustomersFromOracleById` (KAM/cost center/customer status, Siebel `S_ORG_*`/`S_CONTACT`) |

### Avtale

| Layer | Objects / tables / endpoints |
|-------|------------------------------|
| **SQLite** | dP cache: `tbl_dp_projects`, `tbl_dP_Workorders`, `tbl_dP_customers`, `tbl_dP_Bygg`, `tbl_dP_org`, `tbl_dP_Users` · SF stage: `tbl_sf_contact`, `tbl_sf_contact_roles`, `tbl_sf_contact_accounts`, `tbl_sf_accounts`, `tbl_sf_Bygg`, `tbl_sf_asset`, `tbl_sf_Product2`, `tbl_sf_avtale`, `tbl_sf_ContractLineItems`, `tbl_Sf_AttributeDefinition`, `tbl_sf_techinfo`, `tbl_sf_maintplan`, `tbl_sf_MaintenanceWorkRule`, `tbl_sf_MaintenanceAsset` · audit: `tbl_sf_cleanup_run`, `tbl_sf_cleanup_avvik`, `tbl_sf_contract_diff` |
| **Salesforce** | `ServiceContract`, `Contact`, `AccountContactRelation`, `Account`, `Location`, `ContactLocation`, `Asset`, `AssetAttribute`, `AttributeDefinition`, `Product2`, `ContractLineItem`, `MaintenancePlan`, `MaintenanceWorkRule`, `MaintenanceAsset` (mix of query/create/update via Composite REST) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET/PUT /buildingdataplatform/v1/Buildings(/Upsert)`, `GET/PUT /customerdataplatform/v1/Customers(/Upsert)` |
| **Oracle** | `GetAvtalerNOfromOracle` (contracts + contacts + billing + buildings), asset hierarchy (`GetAssetLevel1/2FromOracle`), tech info, maintenance plans (Siebel schema) |

### Prosjekt

| Layer | Objects / tables / endpoints |
|-------|------------------------------|
| **SQLite** | `tbl_dp_projects` (R/W), `tbl_dP_Workorders` (R/W), `tbl_sf_projects` (R/W), `tbl_sf_workorders` (R/W), `tbl_sf_costcenters` (R/W), `tbl_sf_territory` (R/W), `tbl_sf_Bygg` (R), `tbl_sf_accounts` (R) |
| **Salesforce** | `CostCenter__c` (query), `ServiceTerritory` (query/create), `WorkOrder` (query/update), `WorkOrderLineItem` (query/create/update), `User` (query) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET /workorderdataplatform/v1/Workorders`, `PUT /projectdataplatform/v1/Projects/Upsert` |

> All dP calls use base `https://gk-api.azure-api.net` (PROD) / `gk-api-test` (TEST), with
> `Authorization: Bearer` + `Ocp-Apim-Subscription-Key` headers. Salesforce calls go through
> the gateway's `/salesforce/v1/{query|composite|sobjects}` paths.

---

## Folder structure

### `DP/` – Data Platform integration
| File | Contents |
|------|----------|
| `dpUtil.vb` | Helpers: key lookup, token (`Main2`, `RepoKey`), email validation, logging. |
| `GetToken.vb` | `OAuthTokenService` – fetches bearer token from Entra ID. |
| `Accounts/GetAccounts.vb`, `PutAccount.vb` | Read/update dP customers; class `SfAccount`. |
| `Locations/UpdateBuilld.vb` | Building sync (`SyncBygg`, upsert, system ID back to dP); class `SfBygg`. |
| `Org/GetOrgData.vb` | Org structure (`DpOrg`). |
| `Project/Projects.vb` | Stage projects/work orders from dP to SQLite (paging + row-hash). |
| `Prosjekt/GetProject.vb`, `workorders.vb` | Project/work order sync against Salesforce and dP. |
| `Users/GetUsers.vb` | Employee lookup (`DpUser`). |

### `Fokus-Oracle/` – Oracle/Siebel source
| File | Contents |
|------|----------|
| `Oracle.vb` | `ConnectOracle` – connection (now driven by `OracleSettings`). |
| `Accounts/oraAccounts.vb` | Customer data from Oracle (big joins); class `OracleCustomer`. |
| `Contact/GetOracleContactData.vb` | Contracts+contacts from Oracle, **`ProcessAvtaler`** (engine of the Avtale flow). |
| `Contact/Domain.vb`, `fkcontacts.vb` | Contract domain/category and contact handling. |

### `Salesforce/` – the target system
| Subfolder | Contents |
|-----------|----------|
| `Accounts/` | Create/update Accounts, parent-child, private-customer fix (`MigrateAccountData`, `ProcessSingleCustomer`). |
| `Assets/` | Assets (systems/components) from Oracle → Salesforce Assets (`UpdateSFAssets`), cleanup/validation. |
| `Attributes/` | AttributeDefinitions + technical info as AssetAttributes (`ProcessSfComponentsTechInfo`). |
| `Avtale/` | ServiceContracts + contract contact relations. |
| `Contact/` | Contact relations, phone, email helper (UAT masking). |
| `FixContact/` | Composite lookup of contact profiles. |
| `LineItems/` | ContractLineItems – create/validate/patch (`UpdateSfLineItems`). |
| `Locations/` | Buildings as Salesforce Locations, duplicate cleanup, ContactLocation. |
| `MaintPlan/` | Maintenance plans, work rules and maintenance assets (`CreateAllMainPlans`). |
| `Project/` | Cost centers, service territories, work order deletion. |
| `Token.vb` | OAuth tokens for the customer/employee/Salesforce APIs. |

### `Sqlite/` – local stage
| File | Contents |
|------|----------|
| `Accounts/localAccount.vb` | Lookups in `tbl_sf_accounts`. |
| `Project/LocalProjects.vb` | Project lookups per cost center. |

### Config & logging
| File | Contents |
|------|----------|
| `AppConfig.vb` | Reads `appsettings.json`; `OracleSettings` class. |
| `Logger.vb` | `LoggerFactory.CreateJobLogger` (Serilog, rolling file + console). |
| `log.vb` | `LogHelper` – buffered `Write`/`WriteLine`. |

---

## Key data structures

* `RepoKey` / `OAuthConfig` – keys and OAuth setup per API.
* `OracleSettings` – Oracle connection settings from `appsettings.json`.
* `OracleCustomer`, `DpUser`, `DpOrg` – source models from Oracle/dP.
* `SfAccount`, `SfBygg`, `ProjectWithWorkOrders`, `WorkOrderData` – stage/Salesforce models.
* SQLite tables: `tbl_dP_customers`, `tbl_dP_Bygg`, `tbl_dp_projects`, `tbl_sf_accounts`,
  `tbl_sf_Bygg`, `tbl_sf_projects`, etc.

---

## Notes / improvement potential

* **Oracle, SQLite paths, tenant id, OAuth scopes, asset owners and service territories have
  been moved to `appsettings.json`** ✅. The Oracle password is still plaintext – move to a
  secret store/env vars for production and keep the file out of source control.
* The tool is driven by editing the `Job`/`Env` variables and recompiling – no command-line
  arguments are parsed yet.
* Much of the logic is idempotent via the SQLite cache, but PROD runs should be done with care.
