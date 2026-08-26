# MigrateFokusToSF

> 🇬🇧 English version: [README.md](README.md) · 📖 Migreringsflyt (beskrivende): [readme_flow.md](readme_flow.md) · 🔧 Detaljert (teknisk): [readme_details.md](readme_details.md)

Migreringsverktøy som flytter kunde-, avtale-, bygg- og anleggsdata fra GKs gamle
**Fokus/Siebel**-system (Oracle) over til **Salesforce (ServiceNext)**. Verktøyet er en
.NET 8 konsollapplikasjon skrevet i **VB.NET**.

Data hentes fra tre kilder, mellomlagres lokalt i en SQLite-database, og skrives til
Salesforce via REST/Composite-API. GKs interne **Data Platform (dP)** brukes som master
for kunder, prosjekter, bygg og arbeidsordrer.

---

## Arkitektur

![Arkitektur](docs/architecture.png)

<sub>Diagramkilde: [docs/architecture.mmd](docs/architecture.mmd) — regenerer PNG-en med
`npx @mermaid-js/mermaid-cli -i docs/architecture.mmd -o docs/architecture.png -b white -w 1600`.</sub>

* **Oracle/Siebel** – kilde for kunder, avtaler, kontakter, anlegg (systemer/komponenter),
  teknisk info og vedlikeholdsplaner. Aksesseres via store SQL-joins (Siebel-skjema).
* **Data Platform (dP)** – GKs interne datalag, eksponert via Azure API Management. Master for
  kunder, prosjekter, bygg, arbeidsordrer og ansatte. Leses og skrives tilbake (eksterne
  system-IDer settes på dP-objekter).
* **Salesforce** – målsystemet. Accounts, Contacts, Locations, Assets, ServiceContracts,
  ContractLineItems, MaintenancePlans m.m. opprettes/oppdateres via Composite REST API.
* **SQLite** – lokalt mellomlager/cache (`tbl_dP_*`, `tbl_sf_*`). Brukes til oppslag,
  deduplisering (row-hash for endringsdeteksjon) og idempotens mellom kjøringer.

All autentisering går via **Microsoft Entra ID (OAuth2 client credentials)** mot Azure API
Management, samt egen token mot Salesforce.

---

## Krav og avhengigheter

* .NET 8 SDK
* Oracle-tilgang (`gkoracle05.gk.no`, Siebel-skjema)
* SQLite-database lokalt (`E:\App\gk\ServiceNext\repos_sf*.db3`)
* Tilgang til Data Platform- og Salesforce-API med gyldige nøkler i repos-databasen

NuGet-pakker (se [MigrateFokusToSF.vbproj](MigrateFokusToSF.vbproj)):

| Pakke | Bruk |
|-------|------|
| `Newtonsoft.Json` | JSON-serialisering mot alle API + lesing av `appsettings.json` |
| `Oracle.ManagedDataAccess.Core` | Oracle-tilkobling |
| `System.Data.SQLite.Core` | Lokalt mellomlager |
| `Serilog` (+ Console/File sinks) | Strukturert jobblogging |

---

## Konfigurasjon

### `appsettings.json`

Miljøspesifikke innstillinger ligger i [appsettings.json](appsettings.json) og leses ved
oppstart av modulen [AppConfig](AppConfig.vb). Filen kopieres til kjøremappen ved bygging.
Seksjoner:

| Seksjon | Innhold | Aksessor |
|---------|---------|----------|
| `Oracle` | Host, port, service name, credentials, timeout | `AppConfig.Oracle` → `OracleSettings` |
| `Sqlite` | `TestDbPath` / `ProdDbPath` | `AppConfig.SqliteDbPath(env)`, `AppConfig.SqliteProdDbPath` |
| `Azure` | `TenantId` (Entra ID) | `AppConfig.TenantId`, `AppConfig.AzureTokenUrl` |
| `Salesforce` | `AssetOwnerTest` / `AssetOwnerProd` | `AppConfig.AssetOwner(env)` |
| `OAuthScopes` | `WorkOrder` / `Building`-scope | `AppConfig.OAuthScope(navn)` |
| `ServiceTerritories` | Service-territorie pr. avdeling, med `Test`/`Prod` | `AppConfig.ServiceTerritoryId(dep, env)` |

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

`AppConfig.Oracle` returnerer et `OracleSettings`-objekt; `OracleSettings.DataSource` bygger
TNS-strengen, og `ConnectOracle(settings)` åpner tilkoblingen. `ServiceTerritoryId` returnerer
den miljøspesifikke ID-en (faller tilbake til det andre miljøet, eller `Nothing` om avdelingen
er ukjent).

> 🔒 Oracle-passordet ligger fortsatt i klartekst i `appsettings.json`. I produksjon bør det
> flyttes til en secret store / miljøvariabler, og `appsettings.json` holdes utenfor kildekontroll.

### Jobb og miljø (i koden)

Resten av konfigurasjonen settes øverst i `Main` i [Program.vb](Program.vb):

```vb
Dim Job As String = "Avtale"   ' Hvilken jobb som kjøres (Select Case)
Dim Env As String = "PROD"     ' "TEST" eller "PROD" – styrer DB-sti, URL og nøkler
```

* `Env` velger SQLite-fil, API-URL (`gk-api-test` vs `gk-api`) og Salesforce-eier-ID.
* Nøkler/hemmeligheter hentes fra repos-databasen via `Main2("test"/"prod")` → `RepoKey`-liste.
* OAuth-konfig bygges opp i `OAuthConfig`-objekter (customer/employee/project/work/building).

### Bygg og kjør

```powershell
dotnet build
dotnet run --project MigrateFokusToSF
```

> ⚠️ Verktøyet skriver mot **produksjons**-API når `Env = "PROD"`.

### Logging

Hver delkjøring får en egen Serilog-jobblogger (`LoggerFactory.CreateJobLogger(jobId)`), som
skriver til `report/job-<navn>-<tidsstempel>.log` og konsoll. `LogHelper.WriteLine` brukes
gjennom koden. Husk `Serilog.Log.CloseAndFlush()` mellom jobber.

---

## Jobber (`Select Case Job`)

De tre **viktigste** jobbene er `Avtale`, `Kunde` og `Prosjekt` — det er disse som gjør selve
migreringen. De øvrige (`Fix*` / `Delete*` / `Prod2Test`) er bare rettelser/engangsverktøy og
er ikke sentrale.

### Hovedjobber

| Jobb | Beskrivelse |
|------|-------------|
| **Avtale** ⭐ | Hovedløpet: oppretter avtaler (ServiceContracts) og alt rundt – kontakter, accounts, bygg, assets, linjeposter, teknisk info og vedlikeholdsplaner. Se sekvens under. |
| **Kunde** ⭐ | Henter dP-prosjekter/arbeidsordrer lokalt og migrerer/oppdaterer kunde-Accounts (`MigrateAccountData`). |
| **Prosjekt** ⭐ | Synker kostsentre/service-territorier og oppdaterer prosjekter + arbeidsordre-linjer. |

### Rettelser / hjelpejobber (mindre viktige)

| Jobb | Beskrivelse |
|------|-------------|
| **FixContact / FixContactPhone** | Slår opp kontakter og retter telefon/relasjoner. |
| **FixBuilding / FixUAT** | Retter bygg-lokasjoner / rydder testbygg. |
| **FixAssets** | Synker system-/anleggslokasjoner. |
| **DeleteWO** | Sletter arbeidsordrer + linjer for et kostsenter. |
| **FixPrivKunde** | Konverterer en kunde fra bedrift til privatkunde (rydder relasjoner og flytter avtale). |
| **Prod2Test** | Kopierer bygg/anlegg/brukere fra prod-DB til testmiljø. |

### `Avtale`-løpet (hovedsekvens)

1. Hent dP-prosjekter lokalt (`GetDpProjectsToLocalAsync`)
2. Kontakter → Accounts → Bygg → Kontakt↔Bygg → Bygg↔Account (`ProcessAvtaler`)
3. ServiceContracts (avtaler)
4. Assets (`UpdateSFAssets`)
5. ContractLineItems (`UpdateSfLineItems`)
6. Attributt-definisjoner + teknisk info (`SyncAllAttributeDefinitions`, `ProcessSfComponentsTechInfo`)
7. Validering/vask av techinfo og linjeposter (`Run`, `CheckUpdateSFLineitems`)
8. Vedlikeholdsplaner (`CreateAllMainPlans`, med service-territorie pr. avdeling)
9. Synk av bygg tilbake (`SyncBygg`)

---

## Databruk pr. hovedjobb

Hva hver av de tre hovedjobbene leser/skriver, på tvers av SQLite (lokalt mellomlager),
Salesforce (mål) og Data Platform (dP). `(R)` = les, `(W)` = skriv, `(R/W)` = begge.

### Kunde

| Lag | Objekter / tabeller / endepunkter |
|-----|-----------------------------------|
| **SQLite** | `tbl_dP_projects` (R/W), `tbl_dP_Workorders` (R/W), `tbl_dP_customers` (R/W), `tbl_dP_Users` (R/W), `tbl_dP_org` (R/W), `tbl_sf_accounts` (R/W), `tbl_sf_user` (R/W) |
| **Salesforce** | `Account` (query/opprett/oppdater), `User` (query/opprett) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET /workorderdataplatform/v1/Workorders`, `GET /customerdataplatform/v1/Customers`, `GET /organizationstructuredataplatform/v1/OrganizationStructures`, `GET /employeedataplatform/v1/Employee`, `PUT /customerdataplatform/v1/customers/Upsert` |
| **Oracle** | `GetCustomersFromOracleById` (KAM/kostsenter/kundestatus, Siebel `S_ORG_*`/`S_CONTACT`) |

### Avtale

| Lag | Objekter / tabeller / endepunkter |
|-----|-----------------------------------|
| **SQLite** | dP-cache: `tbl_dp_projects`, `tbl_dP_Workorders`, `tbl_dP_customers`, `tbl_dP_Bygg`, `tbl_dP_org`, `tbl_dP_Users` · SF-stage: `tbl_sf_contact`, `tbl_sf_contact_roles`, `tbl_sf_contact_accounts`, `tbl_sf_accounts`, `tbl_sf_Bygg`, `tbl_sf_asset`, `tbl_sf_Product2`, `tbl_sf_avtale`, `tbl_sf_ContractLineItems`, `tbl_Sf_AttributeDefinition`, `tbl_sf_techinfo`, `tbl_sf_maintplan`, `tbl_sf_MaintenanceWorkRule`, `tbl_sf_MaintenanceAsset` · revisjon: `tbl_sf_cleanup_run`, `tbl_sf_cleanup_avvik`, `tbl_sf_contract_diff` |
| **Salesforce** | `ServiceContract`, `Contact`, `AccountContactRelation`, `Account`, `Location`, `ContactLocation`, `Asset`, `AssetAttribute`, `AttributeDefinition`, `Product2`, `ContractLineItem`, `MaintenancePlan`, `MaintenanceWorkRule`, `MaintenanceAsset` (query/opprett/oppdater via Composite REST) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET/PUT /buildingdataplatform/v1/Buildings(/Upsert)`, `GET/PUT /customerdataplatform/v1/Customers(/Upsert)` |
| **Oracle** | `GetAvtalerNOfromOracle` (avtaler + kontakter + fakturering + bygg), anleggshierarki (`GetAssetLevel1/2FromOracle`), teknisk info, vedlikeholdsplaner (Siebel-skjema) |

### Prosjekt

| Lag | Objekter / tabeller / endepunkter |
|-----|-----------------------------------|
| **SQLite** | `tbl_dp_projects` (R/W), `tbl_dP_Workorders` (R/W), `tbl_sf_projects` (R/W), `tbl_sf_workorders` (R/W), `tbl_sf_costcenters` (R/W), `tbl_sf_territory` (R/W), `tbl_sf_Bygg` (R), `tbl_sf_accounts` (R) |
| **Salesforce** | `CostCenter__c` (query), `ServiceTerritory` (query/opprett), `WorkOrder` (query/oppdater), `WorkOrderLineItem` (query/opprett/oppdater), `User` (query) |
| **Data Platform** | `GET /projectdataplatform/v1/Projects`, `GET /workorderdataplatform/v1/Workorders`, `PUT /projectdataplatform/v1/Projects/Upsert` |

> Alle dP-kall bruker base `https://gk-api.azure-api.net` (PROD) / `gk-api-test` (TEST), med
> `Authorization: Bearer` + `Ocp-Apim-Subscription-Key`-headere. Salesforce-kall går via
> gateway-stiene `/salesforce/v1/{query|composite|sobjects}`.

---

## Mappestruktur

### `DP/` – Data Platform-integrasjon
| Fil | Innhold |
|-----|---------|
| `dpUtil.vb` | Hjelpefunksjoner: nøkkeloppslag, token (`Main2`, `RepoKey`), e-postvalidering, logging. |
| `GetToken.vb` | `OAuthTokenService` – henter bearer-token fra Entra ID. |
| `Accounts/GetAccounts.vb`, `PutAccount.vb` | Les/oppdater dP-kunder; klasse `SfAccount`. |
| `Locations/UpdateBuilld.vb` | Bygg-synk (`SyncBygg`, upsert, system-ID tilbake til dP); klasse `SfBygg`. |
| `Org/GetOrgData.vb` | Organisasjonsstruktur (`DpOrg`). |
| `Project/Projects.vb` | Hent prosjekter/arbeidsordrer fra dP til SQLite (paginering + row-hash). |
| `Prosjekt/GetProject.vb`, `workorders.vb` | Prosjekt-/arbeidsordre-synk mot Salesforce og dP. |
| `Users/GetUsers.vb` | Ansatt-oppslag (`DpUser`). |

### `Fokus-Oracle/` – Oracle/Siebel-kilde
| Fil | Innhold |
|-----|---------|
| `Oracle.vb` | `ConnectOracle` – tilkobling (drives nå av `OracleSettings`). |
| `Accounts/oraAccounts.vb` | Kundedata fra Oracle (store joins); klasse `OracleCustomer`. |
| `Contact/GetOracleContactData.vb` | Avtaler+kontakter fra Oracle, **`ProcessAvtaler`** (hovedmotor for avtaleløpet). |
| `Contact/Domain.vb`, `fkcontacts.vb` | Avtalefag/domene og kontakthåndtering. |

### `Salesforce/` – målsystemet
| Undermappe | Innhold |
|------------|---------|
| `Accounts/` | Opprett/oppdater Accounts, parent-child, privatkunde-fix (`MigrateAccountData`, `ProcessSingleCustomer`). |
| `Assets/` | Anlegg (systemer/komponenter) fra Oracle → Salesforce Assets (`UpdateSFAssets`), opprydding/validering. |
| `Attributes/` | AttributeDefinitions + teknisk info som AssetAttributes (`ProcessSfComponentsTechInfo`). |
| `Avtale/` | ServiceContracts + kontaktrelasjoner på avtale. |
| `Contact/` | Kontaktrelasjoner, telefon, e-post-hjelp (UAT-maskering). |
| `FixContact/` | Composite-oppslag av kontaktprofiler. |
| `LineItems/` | ContractLineItems – opprett/valider/patch (`UpdateSfLineItems`). |
| `Locations/` | Bygg som Salesforce Locations, dublettrydding, ContactLocation. |
| `MaintPlan/` | Vedlikeholdsplaner, work rules og maintenance assets (`CreateAllMainPlans`). |
| `Project/` | Kostsentre, service-territorier, sletting av arbeidsordrer. |
| `Token.vb` | OAuth-token mot customer/employee/Salesforce-API. |

### `Sqlite/` – lokalt mellomlager
| Fil | Innhold |
|-----|---------|
| `Accounts/localAccount.vb` | Oppslag i `tbl_sf_accounts`. |
| `Project/LocalProjects.vb` | Prosjekt-oppslag pr. kostsenter. |

### Konfig og logging
| Fil | Innhold |
|-----|---------|
| `AppConfig.vb` | Leser `appsettings.json`; klasse `OracleSettings`. |
| `Logger.vb` | `LoggerFactory.CreateJobLogger` (Serilog, rullerende fil + konsoll). |
| `log.vb` | `LogHelper` – buffret `Write`/`WriteLine`. |

---

## Sentrale datastrukturer

* `RepoKey` / `OAuthConfig` – nøkler og OAuth-oppsett pr. API.
* `OracleSettings` – Oracle-tilkoblingsinnstillinger fra `appsettings.json`.
* `OracleCustomer`, `DpUser`, `DpOrg` – kildemodeller fra Oracle/dP.
* `SfAccount`, `SfBygg`, `ProjectWithWorkOrders`, `WorkOrderData` – stage-/Salesforce-modeller.
* SQLite-tabeller: `tbl_dP_customers`, `tbl_dP_Bygg`, `tbl_dp_projects`, `tbl_sf_accounts`,
  `tbl_sf_Bygg`, `tbl_sf_projects` m.fl.

---

## Merknader / forbedringspotensial

* **Oracle, SQLite-stier, tenant-ID, OAuth-scopes, asset-eiere og service-territorier er flyttet
  til `appsettings.json`** ✅. Oracle-passordet ligger fortsatt i klartekst – flytt til secret
  store / miljøvariabler for produksjon, og hold fila utenfor kildekontroll.
* Verktøyet styres ved å endre `Job`/`Env`-variablene og rekompilere – ingen kommandolinje-
  argumenter parses ennå.
* Mye logikk er idempotent via SQLite-cache, men kjøring mot PROD bør gjøres med varsomhet.
