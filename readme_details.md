# MigrateFokusToSF – detaljert migreringsflyt

> 🇬🇧 English version: [readme_details.en.md](readme_details.en.md)
>
> Dyp teknisk gjennomgang av hvert steg: hvilke **fetcher** (SQL/SOQL/HTTP), **inserts/updates**
> og **API-kall** som faktisk kjøres, med fil:linje-referanser. Oversikt og oppsett: [README.no.md](README.no.md).
>
> Notasjon: `(R)` les, `(W)` skriv. Salesforce-kall går via gateway `…/salesforce/v1/{query|composite|sobjects}`
> som videresender til `/services/data/v62.0/…`. dP-kall bruker base `https://gk-api.azure-api.net`
> (PROD) med `Authorization: Bearer` + `Ocp-Apim-Subscription-Key`.

## Begreper

| Begrep | Betydning |
|--------|-----------|
| **dP** | Data Platform (Azure API Management). Master etter migrering. |
| **Koststed / DEPNO** | `DEPT_NUM` i Fokus (f.eks. `20116`). Avtaler/prosjekter kjøres pr. koststed. |
| **Asset** | Anlegg i Salesforce. To nivåer: **System** (nivå 0/1) → **Component** (nivå 2). |
| **Bygg** | Salesforce **Location**. | 
| **Avtale** | Salesforce **ServiceContract**. |
| **Lokalrepos** | SQLite (`repos_sf*.db3`) med `tbl_dP_*` (dP-cache) og `tbl_sf_*` (SF-stage). |
| **Composite** | Salesforce Composite REST – flere subrequests (POST/PATCH/GET) i én forespørsel. |
| **continuationToken** | Paginering på dP-endepunkter (respons-header). |
| **row_hash** | SHA256 av alle felt – brukes for å hoppe over uendrede rader. |

Hele migreringen er en **avhengighetskjede**. Hvert steg forutsetter forrige.

---

## 1. Kunde (daglig, inkrementell)

**Krav:** Kunder må finnes i Salesforce før avtaler kan importeres. Jobben kjøres **daglig**,
oppretter **kun manglende** kunder, og skriver Salesforce-nøkkelen **tilbake til dP** som så
overtar videre synk.

### 1.1 Last dP-data til lokalrepos

| Operasjon | Detalj |
|-----------|--------|
| Prosjekter | `GET …/projectdataplatform/v1/Projects` (paginert) → upsert `tbl_dp_projects` (ON CONFLICT(projectId, companyId)). `GetDpProjectsToLocalAsync` [Projects.vb:36](DP/Project/Projects.vb), [:443](DP/Project/Projects.vb) |
| Arbeidsordrer | `GET …/workorderdataplatform/v1/Workorders?maxPageSize=3000&CompanyId=210` (paginert, **row_hash**-deduplisering) → `INSERT OR REPLACE tbl_dP_Workorders`. `GetAllDPWorkOrders` [Projects.vb:146](DP/Project/Projects.vb) |
| Org-struktur | `GET …/organizationstructuredataplatform/v1/OrganizationStructures` (paginert) → `INSERT OR REPLACE tbl_dP_org`. `SyncDpOrgStructure` [MigrateAccount.vb:193](Salesforce/Accounts/MigrateAccount.vb) |
| Ansatte | `GET …/employeedataplatform/v1/Employee/all` → `INSERT OR REPLACE tbl_dP_Users`. `SyncDpUsers` [MigrateAccount.vb:327](Salesforce/Accounts/MigrateAccount.vb) |
| Kunder | `GET …/customerdataplatform/v1/Customers?maxPageSize=3000&companyId=210` (paginert) → `INSERT OR REPLACE tbl_dP_customers` (`SaveDPCustomers`) [MigrateAccount.vb:69](Salesforce/Accounts/MigrateAccount.vb) |

### 1.2 Behandle hver kunde (`UpdateDPAccounts` → `ProcessSingleCustomer`)

**Inkrementelt filter** – kun aktive kunder:
```sql
-- GetDPCustomersWithPaymentStatusN, MigrateAccount.vb:743
SELECT * FROM tbl_dP_customers WHERE paymentStatus = 'N' ORDER BY Name;
```

**Oracle-oppslag** for KAM/kostsenter/kundestatus (`GetCustomersFromOracleById`,
[oraAccounts.vb:49](Fokus-Oracle/Accounts/oraAccounts.vb)) – stor join over `S_ORG_EXT`,
`S_CONTACT`, `S_USER` m.fl., filtrert på `CUST_STAT_CD IN ('Aktiv')`, `OU_NUM` (orgnr),
`OU_NUM_1` (reskontro).

**Gating (opprettes IKKE i Salesforce hvis), [ProcessAccount.vb:60](Salesforce/Accounts/ProcessAccount.vb):**
* Ingen KAM **og** 0 aktive kontrakter (`type IN ('SA','EN') AND status='N'`) → eier settes til «GK Koordinator».
* `kam = "SADMIN"` og 0 kontrakter → feilmerkes «SADMIN».
* Privat/ansatt (`CustomerGroupId` `11`/`40`) uten kontrakter, opprettet før 2026-02-01 → hoppes over.

**Opprett vs. behold:**
```sql
-- finnes Account allerede?
SELECT * FROM tbl_sf_accounts WHERE dpid = @fk_row_id AND id <> 'n/a';
```
Finnes ikke → `PostCustomer` gjør `POST …/sobjects/Account` med bl.a. `Name`,
`CustomerID__c`, `CompanyRegistrationNumber__c`, `OwnerId`, `Billing*`-adressefelt
([MigrateAccount.vb:1355](Salesforce/Accounts/MigrateAccount.vb)). Deretter lagres lokalt:
```sql
-- Save_SFAccount2, MigrateAccount.vb:972
INSERT INTO tbl_sf_accounts (Id, Name, CustomerID__c, CompanyRegistrationNumber__c,
  errormsg, dp_row_id, fk_row_id, ExternalID__c, costcenterno, dpid)
VALUES (...) ON CONFLICT(dpid) DO UPDATE SET ...;
```

### 1.3 Skriv Salesforce-nøkkel tilbake til dP (`UpdateDP_OwnerID`, [PutAccount.vb:49](DP/Accounts/PutAccount.vb))

1. `GET …/customerdataplatform/v1/Customers?CustomerId={reskontro}&companyId=210`
2. Oppdater `ownerId` + legg SF-`ExternalID__c` inn i `externalSystemIds.Salesforce`, sett
   `updatedBy="FokusMigration"`, `updatedAtUtc`.
3. `PUT …/customerdataplatform/v1/customers/Upsert` med hele kundeobjektet (`Put_CustomerAsync` [PutAccount.vb:245](DP/Accounts/PutAccount.vb)).

> **Data:** SQLite `tbl_dP_customers/projects/Workorders/org/Users`, `tbl_sf_accounts` (R/W) ·
> SF `Account` (query/opprett), `User` (query) · dP Customers/Projects/Workorders/Org/Employee (GET) + customers/Upsert (PUT) · Oracle kundedata.

---

## 2. Avtale (pr. koststed)

**Krav:** Avtaler opprettes pr. koststed med kontaktpersoner (bygg + faktura), bygg og selve
avtalen, relasjoner mellom disse, og ekstra verdier på avtalen.

**Init (én gang pr. batch):** Oracle-henting `GetAvtalerNOfromOracle` ([GetOracleContactData.vb:23](Fokus-Oracle/Contact/GetOracleContactData.vb))
– join over `S_DOC_AGREE` (T44) + ~30 tabeller, filtrert `T36.DEPT_NUM in (dep)`,
`T44.STAT_CD='Active'`, `T44.TEST_AGREE_FLG='N'`. Lokale oppslag: `tbl_sf_contact`, `tbl_sf_accounts`.

**Sekvens pr. kontrakt (per DEPNO):**

### 2.1 Kontaktpersoner (faktura + bygg)
* Slå opp eksisterende: `SELECT * FROM tbl_sf_contact WHERE fk_rowid = @fk` ([fkcontacts.vb:445](Fokus-Oracle/Contact/fkcontacts.vb)).
* `MapOracleToContact(rad, isBilling:=False/True)` → to payloads (bygg/leveranse vs faktura),
  beriket med `AccountId` og `OwnerId`; flagg `.Contact=1` / `.Billing=1` ([:839](Fokus-Oracle/Contact/GetOracleContactData.vb)).
* `ProcessContacts`: ny → `POST …/sobjects/Contact` (`AccountId, FirstName, LastName, Phone,
  MobilePhone, Email, OwnerId, CurrencyIsoCode, Description, Type__c="External"`); finnes →
  `GET` + diff-`PATCH` (kun endrede felt). Lagres i `tbl_sf_contact` ([fkcontacts.vb:490](Fokus-Oracle/Contact/fkcontacts.vb)).
* `AccountContactRelation`: SOQL-oppslag `SELECT Id, Roles FROM AccountContactRelation
  WHERE AccountId=@acc AND ContactId=@con`, deretter POST/PATCH med `Roles` ([ContactRela.vb:181](Salesforce/Contact/ContactRela.vb)).
* Lagre kobling: `INSERT tbl_sf_avtale_contact_details` (`role` = `"contact"`/`"billing"`) ([AvtaleContact.vb:27](Salesforce/Avtale/AvtaleContact.vb)).

### 2.2 Bygg (Location)
* Oracle: `GetByggNOfromOracleByDep` – `S_ADDR_PER` (T15) + ~15 tabeller, `PREMISE_FLG='Y'`,
  `X_GK_INACTIVE_FLG!='Y'`, `ROW_ID=rad.BYGGID` ([Locations1.vb:238](Salesforce/Locations/Locations1.vb)).
* Sjekk om opprettet: `SELECT bygg_sf_id FROM tbl_sf_Bygg WHERE bygg_row_id=@rowid` ([Locations1.vb:1092](Salesforce/Locations/Locations1.vb)).
* Opprett: `PostBuildingAsync` – composite (GET eier + `POST …/sobjects/Location` med
  `Name, LocationType, Address__*__s, IsActive__c, RecordTypeID, OwnerId`) ([Locations1.vb:906](Salesforce/Locations/Locations1.vb)).
* Lagre: `INSERT/UPDATE tbl_sf_Bygg` ([Locations1.vb:154](Salesforce/Locations/Locations1.vb)).
* Koble kontakt↔bygg: `ContactLocation__c` (roller `"Invoice"` / `"Building"`) via SOQL-oppslag + POST/PATCH ([Locations1.vb:1234](Salesforce/Locations/Locations1.vb)).

### 2.3 ServiceContract – opprett + tre PATCH-runder (`UpdateSFAvtaleAsync`, [Avtale.vb:120](Salesforce/Avtale/Avtale.vb))
* Finnes? `SELECT * FROM tbl_sf_avtale WHERE avtaleid=@id`. Ny → hent startdato fra
  `tbl_dp_projects`, så `POST …/sobjects/ServiceContract` (`Name, AccountId, ContactId,
  CostCenterId__c, OwnerID, StartDate`). Lagre `tbl_sf_avtale` ([Avtale.vb:254](Salesforce/Avtale/Avtale.vb)).
* **fields1** ([:1031](Fokus-Oracle/Contact/GetOracleContactData.vb)): `ContactId,
  BusinessSegment__c, Term(360), StartDate, ContractType__c, InvoicingMethod__c,
  OrderNumber__c, PaymentMethod__c, InvoiceFrequency__c, CustomerReference__c, Description,
  LastPriceAdjustmentDate__c`.
* **fields2** ([:1058](Fokus-Oracle/Contact/GetOracleContactData.vb)): `DeliveryTerms__c, Location__c`.
* **fields3** ([:1108](Fokus-Oracle/Contact/GetOracleContactData.vb)): `SpecialTerms` =
  «Migrert Dato … | Index: {SSB-serie} | Andel prisjustering: {%}».
* Alle tre via whitelist-filtrert composite-`PATCH …/sobjects/ServiceContract/{id}`.

**Mappinger:** Avtalefag → `BusinessSegment__c` (Automatikk/Energi→`BuildingAutomation`,
Ventilasjon/Rondering→`Ventilation`, Vann/Varme→`Pipes`, Elektro→`Electro`, Kjøling→`Cooling`).
SSB-serie → indeksnavn (`SSB3AA→BKIBustadblokkIAlt`, `KPIN→Konsumprisindeksen`, …).

### 2.4 Relasjoner
* `ServiceContractLocationRelation__c` (avtale↔bygg) – SOQL-oppslag + POST om ny ([:1551](Fokus-Oracle/Contact/GetOracleContactData.vb)).
* `AssociatedLocation` (account↔bygg) – SOQL-oppslag + POST om ny ([:1791](Fokus-Oracle/Contact/GetOracleContactData.vb)).

> **Data:** SF `ServiceContract, Contact, AccountContactRelation, Location, ContactLocation__c,
> ServiceContractLocationRelation__c, AssociatedLocation` · SQLite `tbl_sf_contact,
> tbl_sf_avtale, tbl_sf_avtale_contact_details, tbl_sf_Bygg, tbl_sf_accounts` · Oracle avtaler+kontakter+bygg.
> Flyten er **ikke-transaksjonell**: én feilet kontakt stopper ikke bygg/avtale.

---

## 3. Asset (system → component, pr. bygg)

**Krav:** Etter avtale opprettes/kontrolleres Assets på alle bygg i lokalrepos.

* **Cache produkter** (`SyncSfProduct2`, [Assets.vb:165](Salesforce/Assets/Assets.vb)):
  SOQL `SELECT Id,Name,ProductCode,Description,IsActive,BusinessSegment__c,Country__c,Family,…
  FROM Product2 WHERE Family in ('System','Component')` → `INSERT tbl_sf_Product2`.
* **Bygg med account:** `SELECT … FROM tbl_sf_Bygg WHERE accountid IS NOT NULL AND
  bygg_sf_id IS NOT NULL` ([Assets.vb:457](Salesforce/Assets/Assets.vb)).
* **Tre-nivå loop** (`UpdateSFAssets`, [Assets.vb:713](Salesforce/Assets/Assets.vb)):
  ```
  for hvert bygg:
     GetAssetLevel1FromOracle(byggRowId)          -- S_ASSET T26, PAR_ASSET_ID IS NULL, ikke 'Liquidated'
     for hvert system (nivå 1):
        GetAssetLevel2FromOracle(systemRowId)      -- S_ASSET T21, PAR_ASSET_ID = system
        for hver component (nivå 2): opprett
  ```
  (Oracle-spørringer i [NyAssets.vb:236](Salesforce/Assets/NyAssets.vb) og [:99](Salesforce/Assets/NyAssets.vb)).
* **Account-oppslag:** `GetDpCustomerV2` (orgnr+reskontro i `tbl_dP_customers`) → ved
  `paymentStatus='N'` slås SF-account opp i `tbl_sf_accounts`, ellers default-eier.
* **Produktmapping:** `GetSfProduct2(navn, "System"/"Component")` mot `tbl_sf_Product2` → `Product2Id`.
* **Opprett Asset** (`PostAssetComposite`, [Assets.vb:1303](Salesforce/Assets/Assets.vb)) –
  `POST …/sobjects/Asset` med:
  * System: `Type__c="System"`, `ParentId=null`, `LocationId=bygg_sf_id`, `AccountId`, `Product2Id`, `Condition__c="TG0"`.
  * Component: `Type__c="Component"`, `ParentId=system_sf_id`, `LocationId=null`, arver `AccountId`.
* **Lagre:** `INSERT tbl_sf_asset (… asset_id, asset_sf_id, ParentID, level, errmsg) ON CONFLICT(asset_id) DO UPDATE` ([Assets.vb:1854](Salesforce/Assets/Assets.vb)). `level` = 0 system / 1 component.

> **Data:** SF `Asset` (opprett), `Product2` (query) · SQLite `tbl_sf_asset, tbl_sf_Product2,
> tbl_sf_Bygg, tbl_dP_customers, tbl_sf_accounts` · Oracle anleggshierarki.

---

## 4. Contract Line Items (knyttet til asset + bygg)

**Krav:** Line items lages pr. avtale, knyttet til asset og bygg.

* **Kontrakter:** `SELECT * FROM tbl_sf_avtale WHERE ContractID IS NOT NULL AND
  CostCenterId__c=@dep` ([CreateLineItems.vb:459](Salesforce/LineItems/CreateLineItems.vb)).
* **To-nivå loop** (`UpdateSfLineItems`/`ProcessAgreementLine`):
  * Nivå 1 `GetSiebelAgreementItems(ponum)` – `S_AGREE_ITEM` T27 + 27 tabeller, `DOC_AGREE_ID=:ponum`,
    `PAR_AGREE_ITEM_ID IS NULL`, kun aktive/released produkter ([:299](Salesforce/LineItems/CreateLineItems.vb)).
  * Nivå 2 `GetSiebelAgreementItemsCost(parIds)` – kostlinjer pr. avtalelinje ([:163](Salesforce/LineItems/CreateLineItems.vb)).
* **Produktmapping:** `GetSfProduct(navn,kategori)` (stor dictionary, `{navn}|{kategori}`) →
  `GetSFProduct2Id` SOQL `SELECT Id FROM Product2 WHERE Name=@name`.
* **Asset/lokasjon:** `GetSfAssetRecord` → `SELECT asset_sf_id, LocationId FROM tbl_sf_asset
  WHERE asset_id=@assetId`. PricebookEntry: `SELECT Id FROM PricebookEntry WHERE Product2Id=…`.
* **Opprett** (`PostServiceContractLineItem`, [CreateLineItems.vb:1598](Salesforce/LineItems/CreateLineItems.vb)):
  `POST …/sobjects/ContractLineItem` med `ServiceContractId, PricebookEntryId, Quantity,
  UnitPrice, CostPrice__c, Description, AssetId, LocationId`.
* **Patch ved diff** (`CheckAndPatchContractLineItem`): sammenlign `Quantity/UnitPrice/CostPrice__c/Product2Id`, PATCH kun ved endring.
* **Lagre:** `INSERT tbl_sf_ContractLineItems (… LN_ROW_ID, LineItemID, assetid, locationid,
  contractid, prodid, errormsg) ON CONFLICT(LN_ROW_ID) DO UPDATE` ([:488](Salesforce/LineItems/CreateLineItems.vb)).

> **Merk:** En linjepost kan opprettes uten asset/lokasjon hvis disse mangler – rettes i steg 6.

---

## 5. Attributter / Techinfo (på komponenter)

**Krav:** Attributter (techinfo) opprettes på komponentene.

* **Attributtdefinisjoner** (`SyncAllAttributeDefinitions`, [AttSync.vb:10](Salesforce/Attributes/AttSync.vb)):
  SOQL `SELECT Id, DeveloperName, Name, DataType, IsActive, IsRequired FROM AttributeDefinition`
  (paginert via `nextRecordsUrl`) → `INSERT OR REPLACE tbl_Sf_AttributeDefinition`.
* **Komponenter:** `SELECT … FROM tbl_sf_asset WHERE Type__c='Component' AND asset_sf_id IS NOT NULL` ([Attribute.vb:60](Salesforce/Attributes/Attribute.vb)).
* **Loop pr. komponent** (`ProcessSfComponentsTechInfo`, [Attribute.vb:587](Salesforce/Attributes/Attribute.vb)):
  * Oracle `GetTechInfoFromOracle(asset_id)` – `S_PROD_INT`+`S_ASSET`, `PAR_ASSET_ID=:assetid`,
    `SUB_TYPE IN ('Begge','Service')` ([:138](Salesforce/Attributes/Attribute.vb)).
  * Filtrer bort tomme/allerede-prosesserte; sett `sf_parent_assetid=component.asset_sf_id`;
    `EnsureAttributeDefinition` → `SELECT sf_id FROM tbl_Sf_AttributeDefinition WHERE name=@name`.
  * **Bulk-opprett** (`UpsertAssetAttributesBulk`): composite `POST …/sobjects/AssetAttribute`
    pr. rad med `AttributeName, AttributeValue, AttributeDefinitionId, AssetId`.
  * Lagre `INSERT OR REPLACE tbl_Sf_Techinfo (… row_id, sf_tech_id, sf_parent_assetid, errormsg)`.
  * Token fornyes ca. hvert 60. min.

> **Data:** SF `AssetAttribute` (opprett), `AttributeDefinition` (query) · SQLite
> `tbl_Sf_AttributeDefinition, tbl_Sf_Techinfo, tbl_sf_asset` · Oracle techinfo.

---

## 6. ValidateLineItems (asset/lokasjon stemmer)

**Krav:** Sjekk at account/assets stemmer med line items (line items kan ha blitt opprettet uten asset/lokasjon).

* **Loop** (`CheckUpdateSFLineitems`, [CheckAndValidate.vb:202](Salesforce/LineItems/CheckAndValidate.vb)):
  pr. kontrakt → Oracle-avtalelinjer (`GetSiebelAgreementItems`) → kostlinjer → cachet linje
  (`GetChkSFContractLineItems` mot `tbl_sf_ContractLineItems`) → asset (`GetSfAssetRecord`).
* **Sjekk + patch** (`SyncSfContractLineItemAssetIfDifferentComposite`, [:24](Salesforce/LineItems/CheckAndValidate.vb)):
  ```soql
  SELECT Id, LocationId, ServiceContractId, AssetId FROM ContractLineItem WHERE id = '{id}'
  ```
  ```vb
  assetMissing   = String.IsNullOrWhiteSpace(currentAssetId)
  assetDifferent = (Not assetMissing) AndAlso currentAssetId <> AssetId
  ```
  Mangler/avviker → composite `PATCH …/sobjects/ContractLineItem/{id}` med `{AssetId, LocationId}`.
  Utfall: `"PATCH"` / `"NOOP"` / `"noRecords"`. Cache oppdateres via `SaveSfContractLineItem`.

> **Data:** SF `ContractLineItem` (query/patch) · SQLite `tbl_sf_ContractLineItems, tbl_sf_asset` · Oracle avtalelinjer.

---

## 7. MaintPlan – vedlikeholdsplan (pr. bygg/system)

**Krav:** Vedlikeholdsplaner opprettes pr. bygg/system, med ServiceTerritory.

* **Ytre loop** (`CreateAllMainPlans`, [MaintPlan.vb:704](Salesforce/MaintPlan/MaintPlan.vb)):
  pr. avtale → Oracle-detaljer (`GetAvtalerNOfromOracleByAvtaleId`) → bygg (`GetByggRecord(BYGGID)`)
  → ContactId → `CreateOrUpdateMaintPlan`.
* **Oracle-kilder:** `GetMaintPlanFromOracle` (`S_PM_PLNITM`, `X_DOC_AGREE_ID=:avtaleid`),
  `GetMaintPlanVisitsFromOracle` (`S_PM_PLNITM_TRG`, `TRIG_TYPE_CD='Date'`), `GetMaintPlantTypeFromOracle`
  (worktype/mal), `GetMaintPlanSfAssets` (berettigede assets → SF-id fra `tbl_sf_asset`).
* **Hopp over hvis finnes:** `SELECT * FROM tbl_sf_maintplan WHERE fk_row_id=@fk_row_id`.
* **Composite opprett** (`PostMaintPlan`, [MaintPlan.vb:1068](Salesforce/MaintPlan/MaintPlan.vb)):
  * Stage 1 – `POST …/sobjects/MaintenancePlan` (`insertedMP`) med `MaintenancePlanTitle,
    ServiceContractId, LocationId, ContactId, Ownerid, ServiceTerritory__c, Description,
    GenerationTimeframe="1", GenerationTimeframeType="Years"`, + `MaintenanceWorkRule`
    (`insertedMWR{n}`: `ParentMaintenancePlanId="@{insertedMP.id}", Description__c, WorkTypeId,
    SortOrder, RecurrencePattern="FREQ=YEARLY;BYMONTHDAY=…;BYMONTH=…;"`).
  * Stage 2 – `POST …/sobjects/MaintenanceAsset` i **batcher à 25** (`ma{n}`:
    `MaintenancePlanId, AssetId`).
* **Lagre:** `tbl_sf_maintplan`, `tbl_sf_MaintenanceWorkRule`, `tbl_sf_MaintenanceAsset` (alle ON CONFLICT(fk_row_id) DO UPDATE).
* WorkTypeId mappes pr. miljø/SR_TITLE; ServiceTerritory kommer fra `appsettings.json` pr. avdeling.

> **Data:** SF `MaintenancePlan, MaintenanceWorkRule, MaintenanceAsset` (opprett) ·
> SQLite `tbl_sf_maintplan, tbl_sf_MaintenanceWorkRule, tbl_sf_MaintenanceAsset, tbl_sf_asset, tbl_sf_Bygg` · Oracle planer/triggere/maler.

---

## 8. Bygg-id ++ – sync tilbake til dataplattformen

**Krav:** Bygg-id og nøkler synkroniseres tilbake til dP.

* **SF-bygg:** `SELECT * FROM tbl_sf_Bygg WHERE bygg_sf_id IS NOT NULL ORDER BY streetName` ([UpdateBuilld.vb:18](DP/Locations/UpdateBuilld.vb)).
* **dP-cache:** `GET …/buildingdataplatform/v1/Buildings?maxPageSize=3000` (paginert) →
  `INSERT … tbl_dP_Bygg … ON CONFLICT(id) DO UPDATE` med endringsdeteksjon pr. felt ([:95](DP/Locations/UpdateBuilld.vb)).
* **Oppdater** (`UpdateDP_ByggSystemID`, [:454](DP/Locations/UpdateBuilld.vb)): pr. SF-bygg
  slås dP-bygget opp (`tbl_dP_Bygg`), `systemIdReferences`-JSON parses, og Salesforce-entry
  (`system:"Salesforce", id: ExternalID__c`) opprettes/oppdateres (dubletter ryddes). countryCode/isActive
  oppdateres ved endring.
* **Skriv tilbake:** hent ferskt via `GET …/Buildings/{id}`, flett inn endringer, sett
  `updatedBy/UpsertedBy="FokusMigration…"`, så `PUT …/buildingdataplatform/v1/Buildings/Upsert`
  (`Put_ByggAsync`, [:792](DP/Locations/UpdateBuilld.vb)).

> **Data:** SQLite `tbl_dP_Bygg, tbl_sf_Bygg` (R/W) · dP Buildings (GET) + Buildings/Upsert (PUT).

---

## 9. Prosjekt (pr. koststed) – WorkOrder + WOLI

**Krav:** Prosjekter opprettes pr. koststed med WorkOrder og WorkOrderLineItem (WOLI), og data sendes tilbake til dP.

* **Fetch-fase:** `GetDpProjectsToLocalAsync`→`tbl_dp_projects`, `GetAllDPWorkOrders`→`tbl_dP_Workorders`,
  `SyncServiceTerritories` (SOQL `SELECT id,Name FROM ServiceTerritory`)→`tbl_sf_territory`,
  `SyncCostCentersFromSalesforce` (SOQL `SELECT Id,CostCenterID__c,Department__c FROM CostCenter__c`)→`tbl_sf_costcenters`.
* **Par prosjekt+WO:** `GetProjectsWithWorkOrders` – `tbl_dp_projects p LEFT JOIN tbl_dP_Workorders w
  ON w.projectId=p.projectId WHERE p.type='EN' AND p.status='N' AND p.costCentreId=@dep AND
  p.projectId NOT LIKE '5000%'` ([workorders.vb:1019](DP/Prosjekt/workorders.vb)).
* **Opprett (composite):** `POST …/sobjects/WorkOrder` (`NewWorkOrder`: `Subject, Status="New",
  RecordTypeId, AccountId, StartDate, CostCenter__c, BuildingType__c, CustomerReference__c,
  Unit4MigratedID__c=ProjectId, OwnerId, InvoicingMethod__c="Fixed Price", FixedPrice__c`) +
  `POST …/sobjects/WorkOrderLineItem` (`WorkOrderId="@{NewWorkOrder.id}", Subject, CostCenter__c,
  externalid__c=WorkorderId`) ([workorders.vb:1957](DP/Prosjekt/workorders.vb)).
* **Patch eksisterende:** `EnsureWorkOrderValues` setter `ServiceTerritoryId, LocationId,
  ImplementationModel__c, StartDate` (SOQL-sjekk → composite PATCH). `UpdateWorkOrderLineItems`/
  `EnsureWorkOrderLineItemValues` setter `Building__c, ServiceTerritoryId, StartDate, EndDate, FixedPrice__c`.
* **Manglende WOLI:** `GetExistingLineItems` (SOQL pr. WorkOrder) → `CreateMissingLineItems`.
* **Lagre lokalt:** `INSERT OR REPLACE tbl_sf_projects` / `tbl_sf_workorders`.
* **Tilbake til dP** (`UpdateProjectsToDp`, [GetProject.vb:136](DP/Prosjekt/GetProject.vb)):
  hent ferskt prosjekt (`GET …/Projects?ProjectId=…`), sørg for `building` + `externalSystems`,
  legg inn/oppdater `{system:"Salesforce", id: WorkOrderNumber}` og `{system:"Unit4", id: ProjectId}`,
  oppdater `buildingId/buildingType` (LocationType→kode via `MapBuildingType`), så
  `PUT …/projectdataplatform/v1/Projects/Upsert` (`Put_ProjectAsync`, [:327](DP/Prosjekt/GetProject.vb)).

**Konstanter/mappinger:** WorkOrder `RecordTypeId="012Sh0000040O6UIAU"`. ServiceTerritory pr.
avdeling og `ImplementationModel__c` pr. produkttype (`101→Total Enterprise, 103→Execution
Enterprise, 104→Collaborative Enterprise`). BuildingType: `residential=0 … offshore=10`.

> **Data:** SF `WorkOrder, WorkOrderLineItem` (opprett/patch), `ServiceTerritory, CostCenter__c`
> (query) · SQLite `tbl_dp_projects, tbl_dP_Workorders, tbl_sf_projects, tbl_sf_workorders,
> tbl_sf_costcenters, tbl_sf_territory` · dP Projects/Workorders (GET) + Projects/Upsert (PUT).

---

## Avhengighetskjede

```
Kunde (daglig) ─ opprett manglende Accounts ─► skriv SF-nøkkel tilbake til dP (dP overtar sync)
   │ Account må finnes
   ▼
Avtale (pr. koststed) ─ Contacts(faktura+bygg) → Location → ServiceContract(+fields1/2/3) → relasjoner
   │ avtale + bygg må finnes
   ▼
Asset (System→Component, pr. bygg i lokalrepos)
   │ asset må finnes
   ▼
Contract Line Items (AssetId + LocationId)
   ▼
Techinfo (AssetAttribute på komponenter)
   ▼
ValidateLineItems (retter manglende/avvikende AssetId/LocationId)
   ▼
MaintPlan (MaintenancePlan + WorkRule + Asset, ServiceTerritory)
   ▼
Bygg-id sync ─► tilbake til dP

Prosjekt (pr. koststed) ─ WorkOrder + WOLI ─► tilbake til dP (Salesforce + Unit4 externalSystems)
```
