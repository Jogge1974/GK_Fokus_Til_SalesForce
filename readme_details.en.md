# MigrateFokusToSF – detailed migration flow

> Deep technical walkthrough of each step: which **fetches** (SQL/SOQL/HTTP), **inserts/updates**
> and **API calls** actually run, with file:line references. Overview and setup: [README.md](README.md).
> 🇳🇴 Norsk versjon: [readme_details.md](readme_details.md).
>
> Notation: `(R)` read, `(W)` write. Salesforce calls go through the gateway
> `…/salesforce/v1/{query|composite|sobjects}` which forwards to `/services/data/v62.0/…`.
> dP calls use base `https://gk-api.azure-api.net` (PROD) with `Authorization: Bearer` +
> `Ocp-Apim-Subscription-Key`.

## Glossary

| Term | Meaning |
|------|---------|
| **dP** | Data Platform (Azure API Management). Master after migration. |
| **Cost center / DEPNO** | `DEPT_NUM` in Fokus (e.g. `20116`). Contracts/projects run per cost center. |
| **Asset** | Asset in Salesforce. Two levels: **System** (level 0/1) → **Component** (level 2). |
| **Bygg** | Salesforce **Location**. |
| **Avtale** | Salesforce **ServiceContract**. |
| **Local repo** | SQLite (`repos_sf*.db3`) with `tbl_dP_*` (dP cache) and `tbl_sf_*` (SF stage). |
| **Composite** | Salesforce Composite REST – several subrequests (POST/PATCH/GET) in one call. |
| **continuationToken** | Pagination on dP endpoints (response header). |
| **row_hash** | SHA256 of all fields – used to skip unchanged rows. |

The whole migration is a **dependency chain**. Each step requires the previous one.

---

## 1. Kunde / Customer (daily, incremental)

**Requirement:** Customers must exist in Salesforce before contracts can be imported. This job
runs **daily**, creates **only missing** customers, and writes the Salesforce key **back to dP**,
which then takes over further sync.

### 1.1 Load dP data into the local repo

| Operation | Detail |
|-----------|--------|
| Projects | `GET …/projectdataplatform/v1/Projects` (paged) → upsert `tbl_dp_projects` (ON CONFLICT(projectId, companyId)). `GetDpProjectsToLocalAsync` [Projects.vb:36](DP/Project/Projects.vb), [:443](DP/Project/Projects.vb) |
| Work orders | `GET …/workorderdataplatform/v1/Workorders?maxPageSize=3000&CompanyId=210` (paged, **row_hash** dedup) → `INSERT OR REPLACE tbl_dP_Workorders`. `GetAllDPWorkOrders` [Projects.vb:146](DP/Project/Projects.vb) |
| Org structure | `GET …/organizationstructuredataplatform/v1/OrganizationStructures` (paged) → `INSERT OR REPLACE tbl_dP_org`. `SyncDpOrgStructure` [MigrateAccount.vb:193](Salesforce/Accounts/MigrateAccount.vb) |
| Employees | `GET …/employeedataplatform/v1/Employee/all` → `INSERT OR REPLACE tbl_dP_Users`. `SyncDpUsers` [MigrateAccount.vb:327](Salesforce/Accounts/MigrateAccount.vb) |
| Customers | `GET …/customerdataplatform/v1/Customers?maxPageSize=3000&companyId=210` (paged) → `INSERT OR REPLACE tbl_dP_customers` (`SaveDPCustomers`) [MigrateAccount.vb:69](Salesforce/Accounts/MigrateAccount.vb) |

### 1.2 Process each customer (`UpdateDPAccounts` → `ProcessSingleCustomer`)

**Incremental filter** – active customers only:
```sql
-- GetDPCustomersWithPaymentStatusN, MigrateAccount.vb:743
SELECT * FROM tbl_dP_customers WHERE paymentStatus = 'N' ORDER BY Name;
```

**Oracle lookup** for KAM/cost center/customer status (`GetCustomersFromOracleById`,
[oraAccounts.vb:49](Fokus-Oracle/Accounts/oraAccounts.vb)) – large join over `S_ORG_EXT`,
`S_CONTACT`, `S_USER` etc., filtered on `CUST_STAT_CD IN ('Aktiv')`, `OU_NUM` (org no),
`OU_NUM_1` (reskontro).

**Gating (NOT created in Salesforce if), [ProcessAccount.vb:60](Salesforce/Accounts/ProcessAccount.vb):**
* No KAM **and** 0 active contracts (`type IN ('SA','EN') AND status='N'`) → owner set to "GK Koordinator".
* `kam = "SADMIN"` and 0 contracts → flagged "SADMIN".
* Private/employee (`CustomerGroupId` `11`/`40`) without contracts, created before 2026-02-01 → skipped.

**Create vs. keep:**
```sql
-- does the Account already exist?
SELECT * FROM tbl_sf_accounts WHERE dpid = @fk_row_id AND id <> 'n/a';
```
If not → `PostCustomer` does `POST …/sobjects/Account` with `Name`, `CustomerID__c`,
`CompanyRegistrationNumber__c`, `OwnerId`, `Billing*` address fields
([MigrateAccount.vb:1355](Salesforce/Accounts/MigrateAccount.vb)). Then saved locally:
```sql
-- Save_SFAccount2, MigrateAccount.vb:972
INSERT INTO tbl_sf_accounts (Id, Name, CustomerID__c, CompanyRegistrationNumber__c,
  errormsg, dp_row_id, fk_row_id, ExternalID__c, costcenterno, dpid)
VALUES (...) ON CONFLICT(dpid) DO UPDATE SET ...;
```

### 1.3 Write the Salesforce key back to dP (`UpdateDP_OwnerID`, [PutAccount.vb:49](DP/Accounts/PutAccount.vb))

1. `GET …/customerdataplatform/v1/Customers?CustomerId={reskontro}&companyId=210`
2. Update `ownerId` + put the SF `ExternalID__c` into `externalSystemIds.Salesforce`, set
   `updatedBy="FokusMigration"`, `updatedAtUtc`.
3. `PUT …/customerdataplatform/v1/customers/Upsert` with the full customer object (`Put_CustomerAsync` [PutAccount.vb:245](DP/Accounts/PutAccount.vb)).

> **Data:** SQLite `tbl_dP_customers/projects/Workorders/org/Users`, `tbl_sf_accounts` (R/W) ·
> SF `Account` (query/create), `User` (query) · dP Customers/Projects/Workorders/Org/Employee (GET) + customers/Upsert (PUT) · Oracle customer data.

---

## 2. Avtale / Contract (per cost center)

**Requirement:** Contracts are created per cost center, with contact persons (building + billing),
the building and the contract itself, relations between them, and extra values on the contract.

**Init (once per batch):** Oracle fetch `GetAvtalerNOfromOracle` ([GetOracleContactData.vb:23](Fokus-Oracle/Contact/GetOracleContactData.vb))
– join over `S_DOC_AGREE` (T44) + ~30 tables, filtered `T36.DEPT_NUM in (dep)`,
`T44.STAT_CD='Active'`, `T44.TEST_AGREE_FLG='N'`. Local lookups: `tbl_sf_contact`, `tbl_sf_accounts`.

**Sequence per contract (per DEPNO):**

### 2.1 Contact persons (billing + building)
* Look up existing: `SELECT * FROM tbl_sf_contact WHERE fk_rowid = @fk` ([fkcontacts.vb:445](Fokus-Oracle/Contact/fkcontacts.vb)).
* `MapOracleToContact(rad, isBilling:=False/True)` → two payloads (building/delivery vs billing),
  enriched with `AccountId` and `OwnerId`; flags `.Contact=1` / `.Billing=1` ([:839](Fokus-Oracle/Contact/GetOracleContactData.vb)).
* `ProcessContacts`: new → `POST …/sobjects/Contact` (`AccountId, FirstName, LastName, Phone,
  MobilePhone, Email, OwnerId, CurrencyIsoCode, Description, Type__c="External"`); existing →
  `GET` + diff `PATCH` (changed fields only). Saved to `tbl_sf_contact` ([fkcontacts.vb:490](Fokus-Oracle/Contact/fkcontacts.vb)).
* `AccountContactRelation`: SOQL lookup `SELECT Id, Roles FROM AccountContactRelation
  WHERE AccountId=@acc AND ContactId=@con`, then POST/PATCH with `Roles` ([ContactRela.vb:181](Salesforce/Contact/ContactRela.vb)).
* Save link: `INSERT tbl_sf_avtale_contact_details` (`role` = `"contact"`/`"billing"`) ([AvtaleContact.vb:27](Salesforce/Avtale/AvtaleContact.vb)).

### 2.2 Building (Location)
* Oracle: `GetByggNOfromOracleByDep` – `S_ADDR_PER` (T15) + ~15 tables, `PREMISE_FLG='Y'`,
  `X_GK_INACTIVE_FLG!='Y'`, `ROW_ID=rad.BYGGID` ([Locations1.vb:238](Salesforce/Locations/Locations1.vb)).
* Check if created: `SELECT bygg_sf_id FROM tbl_sf_Bygg WHERE bygg_row_id=@rowid` ([Locations1.vb:1092](Salesforce/Locations/Locations1.vb)).
* Create: `PostBuildingAsync` – composite (GET owner + `POST …/sobjects/Location` with
  `Name, LocationType, Address__*__s, IsActive__c, RecordTypeID, OwnerId`) ([Locations1.vb:906](Salesforce/Locations/Locations1.vb)).
* Save: `INSERT/UPDATE tbl_sf_Bygg` ([Locations1.vb:154](Salesforce/Locations/Locations1.vb)).
* Link contact↔building: `ContactLocation__c` (roles `"Invoice"` / `"Building"`) via SOQL lookup + POST/PATCH ([Locations1.vb:1234](Salesforce/Locations/Locations1.vb)).

### 2.3 ServiceContract – create + three PATCH passes (`UpdateSFAvtaleAsync`, [Avtale.vb:120](Salesforce/Avtale/Avtale.vb))
* Exists? `SELECT * FROM tbl_sf_avtale WHERE avtaleid=@id`. New → fetch start date from
  `tbl_dp_projects`, then `POST …/sobjects/ServiceContract` (`Name, AccountId, ContactId,
  CostCenterId__c, OwnerID, StartDate`). Save `tbl_sf_avtale` ([Avtale.vb:254](Salesforce/Avtale/Avtale.vb)).
* **fields1** ([:1031](Fokus-Oracle/Contact/GetOracleContactData.vb)): `ContactId,
  BusinessSegment__c, Term(360), StartDate, ContractType__c, InvoicingMethod__c,
  OrderNumber__c, PaymentMethod__c, InvoiceFrequency__c, CustomerReference__c, Description,
  LastPriceAdjustmentDate__c`.
* **fields2** ([:1058](Fokus-Oracle/Contact/GetOracleContactData.vb)): `DeliveryTerms__c, Location__c`.
* **fields3** ([:1108](Fokus-Oracle/Contact/GetOracleContactData.vb)): `SpecialTerms` =
  "Migrert Dato … | Index: {SSB series} | Andel prisjustering: {%}".
* All three via whitelist-filtered composite `PATCH …/sobjects/ServiceContract/{id}`.

**Mappings:** Avtalefag → `BusinessSegment__c` (Automatikk/Energi→`BuildingAutomation`,
Ventilasjon/Rondering→`Ventilation`, Vann/Varme→`Pipes`, Elektro→`Electro`, Kjøling→`Cooling`).
SSB series → index name (`SSB3AA→BKIBustadblokkIAlt`, `KPIN→Konsumprisindeksen`, …).

### 2.4 Relations
* `ServiceContractLocationRelation__c` (contract↔building) – SOQL lookup + POST if new ([:1551](Fokus-Oracle/Contact/GetOracleContactData.vb)).
* `AssociatedLocation` (account↔building) – SOQL lookup + POST if new ([:1791](Fokus-Oracle/Contact/GetOracleContactData.vb)).

> **Data:** SF `ServiceContract, Contact, AccountContactRelation, Location, ContactLocation__c,
> ServiceContractLocationRelation__c, AssociatedLocation` · SQLite `tbl_sf_contact,
> tbl_sf_avtale, tbl_sf_avtale_contact_details, tbl_sf_Bygg, tbl_sf_accounts` · Oracle contracts+contacts+buildings.
> The flow is **non-transactional**: one failed contact does not stop building/contract.

---

## 3. Asset (system → component, per building)

**Requirement:** After the contract, Assets are created/checked for every building in the local repo.

* **Cache products** (`SyncSfProduct2`, [Assets.vb:165](Salesforce/Assets/Assets.vb)):
  SOQL `SELECT Id,Name,ProductCode,Description,IsActive,BusinessSegment__c,Country__c,Family,…
  FROM Product2 WHERE Family in ('System','Component')` → `INSERT tbl_sf_Product2`.
* **Buildings with account:** `SELECT … FROM tbl_sf_Bygg WHERE accountid IS NOT NULL AND
  bygg_sf_id IS NOT NULL` ([Assets.vb:457](Salesforce/Assets/Assets.vb)).
* **Three-level loop** (`UpdateSFAssets`, [Assets.vb:713](Salesforce/Assets/Assets.vb)):
  ```
  for each building:
     GetAssetLevel1FromOracle(byggRowId)          -- S_ASSET T26, PAR_ASSET_ID IS NULL, not 'Liquidated'
     for each system (level 1):
        GetAssetLevel2FromOracle(systemRowId)      -- S_ASSET T21, PAR_ASSET_ID = system
        for each component (level 2): create
  ```
  (Oracle queries in [NyAssets.vb:236](Salesforce/Assets/NyAssets.vb) and [:99](Salesforce/Assets/NyAssets.vb)).
* **Account lookup:** `GetDpCustomerV2` (org no+reskontro in `tbl_dP_customers`) → if
  `paymentStatus='N'` the SF account is looked up in `tbl_sf_accounts`, else a default owner.
* **Product mapping:** `GetSfProduct2(name, "System"/"Component")` against `tbl_sf_Product2` → `Product2Id`.
* **Create Asset** (`PostAssetComposite`, [Assets.vb:1303](Salesforce/Assets/Assets.vb)) –
  `POST …/sobjects/Asset` with:
  * System: `Type__c="System"`, `ParentId=null`, `LocationId=bygg_sf_id`, `AccountId`, `Product2Id`, `Condition__c="TG0"`.
  * Component: `Type__c="Component"`, `ParentId=system_sf_id`, `LocationId=null`, inherits `AccountId`.
* **Save:** `INSERT tbl_sf_asset (… asset_id, asset_sf_id, ParentID, level, errmsg) ON CONFLICT(asset_id) DO UPDATE` ([Assets.vb:1854](Salesforce/Assets/Assets.vb)). `level` = 0 system / 1 component.

> **Data:** SF `Asset` (create), `Product2` (query) · SQLite `tbl_sf_asset, tbl_sf_Product2,
> tbl_sf_Bygg, tbl_dP_customers, tbl_sf_accounts` · Oracle asset hierarchy.

---

## 4. Contract Line Items (linked to asset + building)

**Requirement:** Line items are created per contract, linked to asset and building.

* **Contracts:** `SELECT * FROM tbl_sf_avtale WHERE ContractID IS NOT NULL AND
  CostCenterId__c=@dep` ([CreateLineItems.vb:459](Salesforce/LineItems/CreateLineItems.vb)).
* **Two-level loop** (`UpdateSfLineItems`/`ProcessAgreementLine`):
  * Level 1 `GetSiebelAgreementItems(ponum)` – `S_AGREE_ITEM` T27 + 27 tables, `DOC_AGREE_ID=:ponum`,
    `PAR_AGREE_ITEM_ID IS NULL`, active/released products only ([:299](Salesforce/LineItems/CreateLineItems.vb)).
  * Level 2 `GetSiebelAgreementItemsCost(parIds)` – cost lines per agreement line ([:163](Salesforce/LineItems/CreateLineItems.vb)).
* **Product mapping:** `GetSfProduct(name,category)` (large dictionary, `{name}|{category}`) →
  `GetSFProduct2Id` SOQL `SELECT Id FROM Product2 WHERE Name=@name`.
* **Asset/location:** `GetSfAssetRecord` → `SELECT asset_sf_id, LocationId FROM tbl_sf_asset
  WHERE asset_id=@assetId`. PricebookEntry: `SELECT Id FROM PricebookEntry WHERE Product2Id=…`.
* **Create** (`PostServiceContractLineItem`, [CreateLineItems.vb:1598](Salesforce/LineItems/CreateLineItems.vb)):
  `POST …/sobjects/ContractLineItem` with `ServiceContractId, PricebookEntryId, Quantity,
  UnitPrice, CostPrice__c, Description, AssetId, LocationId`.
* **Patch on diff** (`CheckAndPatchContractLineItem`): compare `Quantity/UnitPrice/CostPrice__c/Product2Id`, PATCH only on change.
* **Save:** `INSERT tbl_sf_ContractLineItems (… LN_ROW_ID, LineItemID, assetid, locationid,
  contractid, prodid, errormsg) ON CONFLICT(LN_ROW_ID) DO UPDATE` ([:488](Salesforce/LineItems/CreateLineItems.vb)).

> **Note:** A line item can be created without asset/location if those are missing – corrected in step 6.

---

## 5. Attributes / Techinfo (on components)

**Requirement:** Attributes (techinfo) are created on the components.

* **Attribute definitions** (`SyncAllAttributeDefinitions`, [AttSync.vb:10](Salesforce/Attributes/AttSync.vb)):
  SOQL `SELECT Id, DeveloperName, Name, DataType, IsActive, IsRequired FROM AttributeDefinition`
  (paged via `nextRecordsUrl`) → `INSERT OR REPLACE tbl_Sf_AttributeDefinition`.
* **Components:** `SELECT … FROM tbl_sf_asset WHERE Type__c='Component' AND asset_sf_id IS NOT NULL` ([Attribute.vb:60](Salesforce/Attributes/Attribute.vb)).
* **Loop per component** (`ProcessSfComponentsTechInfo`, [Attribute.vb:587](Salesforce/Attributes/Attribute.vb)):
  * Oracle `GetTechInfoFromOracle(asset_id)` – `S_PROD_INT`+`S_ASSET`, `PAR_ASSET_ID=:assetid`,
    `SUB_TYPE IN ('Begge','Service')` ([:138](Salesforce/Attributes/Attribute.vb)).
  * Filter out empty/already-processed; set `sf_parent_assetid=component.asset_sf_id`;
    `EnsureAttributeDefinition` → `SELECT sf_id FROM tbl_Sf_AttributeDefinition WHERE name=@name`.
  * **Bulk create** (`UpsertAssetAttributesBulk`): composite `POST …/sobjects/AssetAttribute`
    per row with `AttributeName, AttributeValue, AttributeDefinitionId, AssetId`.
  * Save `INSERT OR REPLACE tbl_Sf_Techinfo (… row_id, sf_tech_id, sf_parent_assetid, errormsg)`.
  * Token refreshed about every 60 min.

> **Data:** SF `AssetAttribute` (create), `AttributeDefinition` (query) · SQLite
> `tbl_Sf_AttributeDefinition, tbl_Sf_Techinfo, tbl_sf_asset` · Oracle techinfo.

---

## 6. ValidateLineItems (asset/location consistency)

**Requirement:** Verify that account/assets match the line items (line items may have been created without asset/location).

* **Loop** (`CheckUpdateSFLineitems`, [CheckAndValidate.vb:202](Salesforce/LineItems/CheckAndValidate.vb)):
  per contract → Oracle agreement lines (`GetSiebelAgreementItems`) → cost lines → cached line
  (`GetChkSFContractLineItems` against `tbl_sf_ContractLineItems`) → asset (`GetSfAssetRecord`).
* **Check + patch** (`SyncSfContractLineItemAssetIfDifferentComposite`, [:24](Salesforce/LineItems/CheckAndValidate.vb)):
  ```soql
  SELECT Id, LocationId, ServiceContractId, AssetId FROM ContractLineItem WHERE id = '{id}'
  ```
  ```vb
  assetMissing   = String.IsNullOrWhiteSpace(currentAssetId)
  assetDifferent = (Not assetMissing) AndAlso currentAssetId <> AssetId
  ```
  Missing/different → composite `PATCH …/sobjects/ContractLineItem/{id}` with `{AssetId, LocationId}`.
  Outcome: `"PATCH"` / `"NOOP"` / `"noRecords"`. Cache updated via `SaveSfContractLineItem`.

> **Data:** SF `ContractLineItem` (query/patch) · SQLite `tbl_sf_ContractLineItems, tbl_sf_asset` · Oracle agreement lines.

---

## 7. MaintPlan – maintenance plan (per building/system)

**Requirement:** Maintenance plans are created per building/system, with a ServiceTerritory.

* **Outer loop** (`CreateAllMainPlans`, [MaintPlan.vb:704](Salesforce/MaintPlan/MaintPlan.vb)):
  per contract → Oracle details (`GetAvtalerNOfromOracleByAvtaleId`) → building (`GetByggRecord(BYGGID)`)
  → ContactId → `CreateOrUpdateMaintPlan`.
* **Oracle sources:** `GetMaintPlanFromOracle` (`S_PM_PLNITM`, `X_DOC_AGREE_ID=:avtaleid`),
  `GetMaintPlanVisitsFromOracle` (`S_PM_PLNITM_TRG`, `TRIG_TYPE_CD='Date'`), `GetMaintPlantTypeFromOracle`
  (worktype/template), `GetMaintPlanSfAssets` (entitled assets → SF id from `tbl_sf_asset`).
* **Skip if exists:** `SELECT * FROM tbl_sf_maintplan WHERE fk_row_id=@fk_row_id`.
* **Composite create** (`PostMaintPlan`, [MaintPlan.vb:1068](Salesforce/MaintPlan/MaintPlan.vb)):
  * Stage 1 – `POST …/sobjects/MaintenancePlan` (`insertedMP`) with `MaintenancePlanTitle,
    ServiceContractId, LocationId, ContactId, Ownerid, ServiceTerritory__c, Description,
    GenerationTimeframe="1", GenerationTimeframeType="Years"`, + `MaintenanceWorkRule`
    (`insertedMWR{n}`: `ParentMaintenancePlanId="@{insertedMP.id}", Description__c, WorkTypeId,
    SortOrder, RecurrencePattern="FREQ=YEARLY;BYMONTHDAY=…;BYMONTH=…;"`).
  * Stage 2 – `POST …/sobjects/MaintenanceAsset` in **batches of 25** (`ma{n}`:
    `MaintenancePlanId, AssetId`).
* **Save:** `tbl_sf_maintplan`, `tbl_sf_MaintenanceWorkRule`, `tbl_sf_MaintenanceAsset` (all ON CONFLICT(fk_row_id) DO UPDATE).
* WorkTypeId mapped per env/SR_TITLE; ServiceTerritory comes from `appsettings.json` per department.

> **Data:** SF `MaintenancePlan, MaintenanceWorkRule, MaintenanceAsset` (create) ·
> SQLite `tbl_sf_maintplan, tbl_sf_MaintenanceWorkRule, tbl_sf_MaintenanceAsset, tbl_sf_asset, tbl_sf_Bygg` · Oracle plans/triggers/templates.

---

## 8. Bygg id ++ – sync back to the Data Platform

**Requirement:** Building id and keys are synchronized back to dP.

* **SF buildings:** `SELECT * FROM tbl_sf_Bygg WHERE bygg_sf_id IS NOT NULL ORDER BY streetName` ([UpdateBuilld.vb:18](DP/Locations/UpdateBuilld.vb)).
* **dP cache:** `GET …/buildingdataplatform/v1/Buildings?maxPageSize=3000` (paged) →
  `INSERT … tbl_dP_Bygg … ON CONFLICT(id) DO UPDATE` with per-field change detection ([:95](DP/Locations/UpdateBuilld.vb)).
* **Update** (`UpdateDP_ByggSystemID`, [:454](DP/Locations/UpdateBuilld.vb)): per SF building
  the dP building is looked up (`tbl_dP_Bygg`), the `systemIdReferences` JSON is parsed, and the
  Salesforce entry (`system:"Salesforce", id: ExternalID__c`) is created/updated (duplicates pruned).
  countryCode/isActive updated on change.
* **Write back:** fetch fresh via `GET …/Buildings/{id}`, merge changes, set
  `updatedBy/UpsertedBy="FokusMigration…"`, then `PUT …/buildingdataplatform/v1/Buildings/Upsert`
  (`Put_ByggAsync`, [:792](DP/Locations/UpdateBuilld.vb)).

> **Data:** SQLite `tbl_dP_Bygg, tbl_sf_Bygg` (R/W) · dP Buildings (GET) + Buildings/Upsert (PUT).

---

## 9. Prosjekt / Project (per cost center) – WorkOrder + WOLI

**Requirement:** Projects are created per cost center with WorkOrder and WorkOrderLineItem (WOLI), and data is sent back to dP.

* **Fetch phase:** `GetDpProjectsToLocalAsync`→`tbl_dp_projects`, `GetAllDPWorkOrders`→`tbl_dP_Workorders`,
  `SyncServiceTerritories` (SOQL `SELECT id,Name FROM ServiceTerritory`)→`tbl_sf_territory`,
  `SyncCostCentersFromSalesforce` (SOQL `SELECT Id,CostCenterID__c,Department__c FROM CostCenter__c`)→`tbl_sf_costcenters`.
* **Pair project+WO:** `GetProjectsWithWorkOrders` – `tbl_dp_projects p LEFT JOIN tbl_dP_Workorders w
  ON w.projectId=p.projectId WHERE p.type='EN' AND p.status='N' AND p.costCentreId=@dep AND
  p.projectId NOT LIKE '5000%'` ([workorders.vb:1019](DP/Prosjekt/workorders.vb)).
* **Create (composite):** `POST …/sobjects/WorkOrder` (`NewWorkOrder`: `Subject, Status="New",
  RecordTypeId, AccountId, StartDate, CostCenter__c, BuildingType__c, CustomerReference__c,
  Unit4MigratedID__c=ProjectId, OwnerId, InvoicingMethod__c="Fixed Price", FixedPrice__c`) +
  `POST …/sobjects/WorkOrderLineItem` (`WorkOrderId="@{NewWorkOrder.id}", Subject, CostCenter__c,
  externalid__c=WorkorderId`) ([workorders.vb:1957](DP/Prosjekt/workorders.vb)).
* **Patch existing:** `EnsureWorkOrderValues` sets `ServiceTerritoryId, LocationId,
  ImplementationModel__c, StartDate` (SOQL check → composite PATCH). `UpdateWorkOrderLineItems`/
  `EnsureWorkOrderLineItemValues` set `Building__c, ServiceTerritoryId, StartDate, EndDate, FixedPrice__c`.
* **Missing WOLI:** `GetExistingLineItems` (SOQL per WorkOrder) → `CreateMissingLineItems`.
* **Save locally:** `INSERT OR REPLACE tbl_sf_projects` / `tbl_sf_workorders`.
* **Back to dP** (`UpdateProjectsToDp`, [GetProject.vb:136](DP/Prosjekt/GetProject.vb)):
  fetch fresh project (`GET …/Projects?ProjectId=…`), ensure `building` + `externalSystems`,
  insert/update `{system:"Salesforce", id: WorkOrderNumber}` and `{system:"Unit4", id: ProjectId}`,
  update `buildingId/buildingType` (LocationType→code via `MapBuildingType`), then
  `PUT …/projectdataplatform/v1/Projects/Upsert` (`Put_ProjectAsync`, [:327](DP/Prosjekt/GetProject.vb)).

**Constants/mappings:** WorkOrder `RecordTypeId="012Sh0000040O6UIAU"`. ServiceTerritory per
department and `ImplementationModel__c` per product type (`101→Total Enterprise, 103→Execution
Enterprise, 104→Collaborative Enterprise`). BuildingType: `residential=0 … offshore=10`.

> **Data:** SF `WorkOrder, WorkOrderLineItem` (create/patch), `ServiceTerritory, CostCenter__c`
> (query) · SQLite `tbl_dp_projects, tbl_dP_Workorders, tbl_sf_projects, tbl_sf_workorders,
> tbl_sf_costcenters, tbl_sf_territory` · dP Projects/Workorders (GET) + Projects/Upsert (PUT).

---

## Dependency chain

```
Kunde (daily) ─ create missing Accounts ─► write SF key back to dP (dP takes over sync)
   │ Account must exist
   ▼
Avtale (per cost center) ─ Contacts(billing+building) → Location → ServiceContract(+fields1/2/3) → relations
   │ contract + building must exist
   ▼
Asset (System→Component, per building in local repo)
   │ asset must exist
   ▼
Contract Line Items (AssetId + LocationId)
   ▼
Techinfo (AssetAttribute on components)
   ▼
ValidateLineItems (fixes missing/divergent AssetId/LocationId)
   ▼
MaintPlan (MaintenancePlan + WorkRule + Asset, ServiceTerritory)
   ▼
Bygg id sync ─► back to dP

Prosjekt (per cost center) ─ WorkOrder + WOLI ─► back to dP (Salesforce + Unit4 externalSystems)
```
