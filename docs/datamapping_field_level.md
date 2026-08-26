# Fält-för-fält-mappning: Fokus/Oracle (Siebel) → Salesforce

> Detaljprecisering per entitet: **exakt källfält (Oracle/dP) → mellanmodell (C#) → bearbetning → exakt Salesforce-målfält**.
> Kompletterar översikten i [datamapping_fokus_salesforce.md](datamapping_fokus_salesforce.md).
>
> Kolumnen **Bearbetning** anger `direkt` (oförändrat), eller den tvätt/matchning/mappning som sker.
> Tomt målfält = fältet läses/berikas men skrivs inte direkt till Salesforce (används för uppslag/matchning).

---

## 1. Kunde → `Account`

**Källor:** dP-kund (`tbl_dP_customers`, master) + Oracle-berikning `OracleCustomer`.
**Kod:** `PostCustomer` ([MigrateAccount.cs:1560+](../Salesforce/Accounts/MigrateAccount.cs)),
`GetCustomersFromOracleById` ([oraAccounts.cs](../Fokus-Oracle/Accounts/oraAccounts.cs)).

### 1a. dP-kund → Account (fält som faktiskt skrivs)

| dP-källfält | C#-mellanled | Bearbetning | Salesforce-målfält |
|-------------|--------------|-------------|--------------------|
| `name` | `record.Name` | direkt (företag) / split `firstname`+`lastname` (privat) | `Name` / (`FirstName`,`LastName`) |
| `customerGroupId` | `record.CustomerGroupid` | `Get_BusinessCategory()` (10→DomesticBusiness, 11→Private, 12→PublicSector, 20→ForeignBusiness, 30→Group, 40→Employee, 50→InternalBusiness) | `Type` |
| `customerGroupId` | — | härleder RecordType-id | `RecordTypeId` |
| `customerId` | `record.customerId` | direkt | `CustomerID__c` |
| `companyRegistrationNumber` | `record.companyRegistrationNumber` | direkt | `CompanyRegistrationNumber__c` |
| `address.streetAddress` (invoice→visit fallback) | `street` | fallback-logik | `BillingStreet` |
| `address.place` | `place` | fallback-logik | `BillingCity` |
| `address.postCode` | `pcode` | fallback-logik | `BillingPostalCode` |
| `address.countryCode` | `countryCode` | fallback-logik | `BillingCountryCode` |
| `currency` | `record.currency` | direkt | `CurrencyIsoCode` |
| `creditRating` | `record.creditRating` | direkt | `CreditRating__c` |
| `creditRatingDate` | `sfDate` | datumnormalisering (`yyyy-MM-ddTHH:mm:ss`) | `CreditRatingDate__c` |
| *(kreditkontroll)* | `creditCheck` | `Get_BooleanText()` | `CreditCheck__c` |
| `paymentStatus` | `record.paymentStatus` | `Get_StatusCategory()` (N→Active, P→Parked, C→Cancelled, Closed→Closed) | `PaymentStatus__c` |
| `paymentTermsId` | `record.paymentTermsId` | direkt | `PaymentCondition__c` |
| `glnNumber` | `record.glnNumber` | direkt | `glnNumber__c` |
| *(konstant)* | — | `"OfficeAndCommercialBuildings"` | `Industry` |
| *(konstant)* | — | `"#EPOST#"` (platshållare) | `Email__c` |
| *(konstant)* | — | `"Migraded from Fokus and DP"` | `IntegrationMessage__c` |
| KAM-uppslag (se 1b) | `ownerid` | KAM→SF User (annars *GK Koordinator*) | `OwnerId` |
| *(SF-svar)* | `ExternalID__c` | genereras av SF, **skrivs tillbaka till dP** | `ExternalID__c` |

### 1b. Oracle `OracleCustomer` → berikning/matchning (skrivs oftast inte direkt)

| Oracle-fält (Siebel-tabell) | C#-property | Bearbetning | Används till |
|-----------------------------|-------------|-------------|--------------|
| `S_ORG_EXT.OU_NUM` (T34) | `OrgNo` | trim mellanslag | **matchningsnyckel** (orgnr) |
| `S_ORG_EXT.OU_NUM_1` (T34) | `Reskontro` | trim mellanslag | **matchningsnyckel** (reskontro) |
| `S_ORG_EXT.CUST_STAT_CD` | `CUST_STAT_CD` | filter `IN ('Aktiv')` | urvalsfilter |
| `S_USER.LOGIN` (T23) | `KAM` | `ExtractDigits` → `GetDpUser` → UPN → `Get_SFUser` | `OwnerId` (via uppslag) |
| `S_ORG_EXT.DEPT_NUM`/`NAME` (T8) | `KAM_SENT_KOSTNO`/`KAM_SENT_KOSTNAVN` | — | kostnadsställe (gating) |
| `S_ORG_EXT_X.ATTRIB_35` (T3) | `KredittRating` | — | (kreditinfo, dP prioriteras) |
| `S_ORG_EXT.NAME` (T2) | `Hovedkunde` | — | parent/huvudkund |
| `S_ORG_EXT.ROW_ID` (T2) | `HovedRowID` | — | parent-relation |
| `X_PART_LARGE_ACCNT` / `X_LARGE_ACCNT` | `PartOfParent` / `TilknyttetHovedkunde` | — | koncerntillhörighet |
| `S_ADDR_PER.ADDR/ZIPCODE/CITY/COUNTRY` (T32) | `ADDR`/`ZIPCODE`/`CITY`/`COUNTRY` | — | adress (privatkund-fix) |

**Gating (skapas EJ i SF):** ingen KAM & 0 aktiva avtal → ägare *GK Koordinator*; `kam="SADMIN"` & 0 avtal → flaggas; privat/anställd (`CustomerGroupId` 11/40) utan avtal skapad <2026-02-01 → hoppas över ([ProcessAccount.cs](../Salesforce/Accounts/ProcessAccount.cs)).

---

## 2. Kontaktperson → `Contact` (+ `AccountContactRelation`)

**Källa:** `AvtaleRow` (`S_CONTACT` T31/T35 via `S_DOC_AGREE`).
**Kod:** `MapOracleToContact` ([GetOracleContactData.cs:2206](../Fokus-Oracle/Contact/GetOracleContactData.cs)),
POST-payload ([fkcontacts.cs:188](../Fokus-Oracle/Contact/fkcontacts.cs)).

> Per avtal skapas **två** Contact-poster: byggkontakt (`contact_*`) och fakturakontakt (`billing_*`).

### 2a. Byggkontakt (`isBilling=false`)

| Oracle-fält (Siebel) | `SfContactRow`-property | Bearbetning | Salesforce-målfält |
|----------------------|-------------------------|-------------|--------------------|
| `S_CONTACT.ROW_ID` (T31) | `FkRowId` / `RowId` | — (nyckel) | *(matchning `fk_rowid`)* |
| `S_CONTACT.FST_NAME` | `FirstName` | direkt | `FirstName` |
| `S_CONTACT.LAST_NAME` | `LastName` | direkt | `LastName` |
| `S_CONTACT.EMAIL_ADDR` | `Email` | PROD: `MakeSafeEmail`; TEST: `ConvertToInvalidEmail` (maskning) | `Email` |
| `S_CONTACT.WORK_PH_NUM` | `Phone` | direkt | `Phone` |
| `S_CONTACT.CELL_PH_NUM` | `CellPhone` | direkt | `MobilePhone` |
| `S_CONTACT.JOB_TITLE` | `Title` | läses in, **skrivs ej i POST** | *(—)* |
| *(från Account)* | `AccountId` | sätts från skapad Account | `AccountId` |
| *(KAM-uppslag)* | `OwnerId` | KAM→SF User | `OwnerId` |
| *(kontext)* | `CurrencyIsoCode` | direkt | `CurrencyIsoCode` |
| *(tom)* | `Description` | `""` | `Description` |
| *(konstant)* | — | `"External"` | `Type__c` |
| *(flagga)* | `Contact=1` | — | *(lokal roll)* |

### 2b. Fakturakontakt (`isBilling=true`)

| Oracle-fält (Siebel) | `SfContactRow`-property | Salesforce-målfält |
|----------------------|-------------------------|--------------------|
| `S_CONTACT.ROW_ID` (T35) | `FkRowId`/`RowId` | *(matchning)* |
| `S_CONTACT.FST_NAME` (T35) | `FirstName` | `FirstName` |
| `S_CONTACT.LAST_NAME` (T35) | `LastName` | `LastName` |
| `S_CONTACT.EMAIL_ADDR` (T35) | `Email` | `Email` (samma tvätt som ovan) |
| `S_CONTACT.WORK_PH_NUM` (T35) | `Phone` | `Phone` |
| `S_CONTACT.CELL_PH_NUM` (T35) | `CellPhone` | `MobilePhone` |
| `S_CONTACT.JOB_TITLE` (T35) | `Title` | *(skrivs ej)* |
| *(flagga)* | `Billing=1` | *(lokal roll)* |

**Uppdatering av befintlig:** diff jämför `FirstName`/`LastName`/`Email`/`Description` → PATCH endast ändrade fält.
**Relation → `AccountContactRelation`:** `AccountId`=konto, `ContactId`=ny Contact, `Roles` sätts (byggkontakt/fakturakontakt).

---

## 3. Bygg → `Location`

**Källa:** `ByggDto` (`S_ADDR_PER` T15 + ~15 tabeller, `PREMISE_FLG='Y'`).
**Kod:** `PostBuildingAsync` ([Locations1.cs:1000](../Salesforce/Locations/Locations1.cs)).

| Oracle-fält (Siebel) | `ByggDto`-property | Bearbetning | Salesforce-målfält |
|----------------------|--------------------|-------------|--------------------|
| `S_ADDR_PER.ROW_ID` | `ByggRowId` | — (nyckel) | *(matchning `bygg_row_id`)* |
| `ADDR` + `ZIPCODE` + `CITY` | `ByggAddr`,`ByggZipcode`,`ByggCity` | sammanslås: `"{ADDR}, {ZIP} {CITY}"` | `Name` |
| *(byggkategori)* | `ByggKategori` | `GetByggCategoryName()`: `0 - Bolig→Residential`, `1 - Kontorbygg→Office`, `2 - Forretningsbygg→Commercial`, `3 - Undervisning→Education`, `4 - Helse→Health`, `5 - Hotell/Restaurant→HotelRestaurant`, `6 - Industri→Industry`, `7 - Idrettsanlegg→SportsFacility`, `8 - Fjellanlegg→MountainFacility`, `9 - Annet→Other` | `LocationType` |
| `ADDR` | `ByggAddr` | direkt | `Address__Street__s` |
| `ZIPCODE` | `ByggZipcode` | direkt | `Address__PostalCode__s` |
| `CITY` | `ByggCity` | direkt | `Address__City__s` |
| `COUNTRY`/landskod | `ByggCountryCode` | direkt | `Address__CountryCode__s` |
| *(konstant)* | — | `true` | `IsActive__c` |
| *(konstant)* | — | `"012Sh000003G1PpIAK"` | `RecordTypeID` |
| *(uppslag)* | — | composite GET owner | `OwnerId` |
| `latitude`/`longitude` | `Latitude`/`Longitude` | lagras lokalt | *(tbl_sf_Bygg)* |
| `FP`/`FP_Reskontro` | `FP`/`FP_Reskontro` | kontomatchning | `accountid` (lokalt) |

**Relaterade objekt:** `ContactLocation` (roller `"Invoice"`/`"Building"`), `AssociatedLocation` (konto↔bygg), `ServiceContractLocationRelation` (avtal↔bygg).

---

## 4. Avtale → `ServiceContract`

**Källa:** `AvtaleRow` (`S_DOC_AGREE` T44 + ~30 tabeller).
**Kod:** `UpdateSFAvtaleAsync` + `fields1/2/3` ([GetOracleContactData.cs:1031+](../Fokus-Oracle/Contact/GetOracleContactData.cs)).

### 4a. POST (skapa)

| Oracle-fält | `AvtaleRow`-property | Bearbetning | Salesforce-målfält |
|-------------|---------------------|-------------|--------------------|
| `S_DOC_AGREE.ROW_ID` (T44) | `AVTALEID` | — (nyckel) | *(matchning `avtaleid`)* |
| `S_DOC_AGREE.NAME` | `AvtaleNavn` | direkt | `Name` |
| *(från Account)* | — | uppslaget konto | `AccountId` |
| *(från Contact)* | `ContactID` | byggkontaktens SF-id | `ContactId` |
| `S_ORG_EXT.DEPT_NUM` (T36) | `DEPNO` | kostnadsställe-id | `CostCenterId__c` |
| *(KAM-uppslag)* | — | KAM→SF User | `OwnerID` |
| kontraktdatum | `KONTRAKT_DT` | `SfDateOrNothing` (`yyyy-MM-dd`) | `StartDate` |

### 4b. PATCH-pass 1 (`fields1`)

| Oracle-fält | Bearbetning | Salesforce-målfält |
|-------------|-------------|--------------------|
| `ContactID` | byggkontaktens SF-id | `ContactId` |
| `S_PROD_INT.PROD_CATG_CD` (avtalets fag) | `FagMap`: Automatikk/Energi→BuildingAutomation, Ventilasjon/Rondering→Ventilation, Vann/Varme→Pipes, Elektro→Electro, Kjøling→Cooling (`ConvertAvtalefagToEnglishString`) | `BusinessSegment__c` |
| *(konstant)* | `360` | `Term` |
| `KONTRAKT_DT` | `SfDateOrNothing` | `StartDate` |
| *(konstant)* | `"Service Contract"` | `ContractType__c` |
| `ALL_CON_FLG` | `PriceType`: null/`N`→`Fixed Price`, annars `T&M` | `InvoicingMethod__c` |
| `PO_NUM` | ta bort prefix `"2-"` | `OrderNumber__c` |
| `ALL_PROD_FLG` | `Y`→`In Advance`, annars `After` | `PaymentMethod__c` |
| `AntFakturaer` | direkt (sträng) | `InvoiceFrequency__c` |
| `FPReferanse` | direkt | `CustomerReference__c` |
| `Notat` + `PDANOTAT` | sammanslås (dubbel radbrytning) | `Description` |
| `EFF_DATE` | `SfDateOrNothing` | `LastPriceAdjustmentDate__c` |

### 4c. PATCH-pass 2 (`fields2`)

| Oracle-fält | Bearbetning | Salesforce-målfält |
|-------------|-------------|--------------------|
| `levbet` | direkt | `DeliveryTerms__c` |
| *(från Location)* | byggets SF-id | `Location__c` |

### 4d. PATCH-pass 3 (`fields3`)

| Oracle-fält | Bearbetning | Salesforce-målfält |
|-------------|-------------|--------------------|
| `PrixIndex` + `PrixProc` + dagens datum | `indeksMap` (SSB3AA→BKIBustadblokkIAlt, SSB3C3→BKIBustadblokkRoerIAlt, 08655EL→BKIBustadblokkElektroIAlt, KPIN→Konsumprisindeksen, SSB04534_Kontor→BKIRoerKontorOgForretning, UKJENT→BKIBustaderIAlt) → textsträng `"Migrert Dato: … | Index: {serie} | Andel prisjustering: {%}"` | `SpecialTerms` |

**Relationer:** `ServiceContractLocationRelation` (avtal↔bygg), `AssociatedLocation` (konto↔bygg).

---

## 5. Asset (System → Komponent) → `Asset`

**Källa:** `S_ASSET` (T26 system / T21 komponent).
**Kod:** `PostAssetComposite` ([Assets.cs:1240+](../Salesforce/Assets/Assets.cs)).

### 5a. System (`OracleSystemAsset`, `PAR_ASSET_ID IS NULL`)

| Oracle-fält (Siebel) | `OracleSystemAsset`-property | Bearbetning | Salesforce-målfält |
|----------------------|------------------------------|-------------|--------------------|
| `S_ASSET.ROW_ID` (T26) | `AssetRowId` | — (nyckel) | *(matchning `asset_id`)* |
| `S_ASSET.NAME` | `Betjener` | direkt | `Name` + `ServedArea__c` |
| *(konstant)* | — | `"System"` | `Type__c` |
| *(top-nivå)* | — | `null` | `ParentId` |
| `S_ASSET.PER_ADDR_ID` | `ByggRowId` | uppslag byggets `bygg_sf_id` | `LocationId` |
| `S_ORG_EXT.OU_NUM`/`OU_NUM_1` (T10) | `AccountOrgNo`/`AccountReskontro` | `GetDpCustomerV2` → SF-konto (om `paymentStatus='N'`) annars default-ägare | `AccountId` |
| `S_PROD_INT.NAME` (T19) | `Produkt` | `GetSfProduct2(name,"System")` | `Product2Id` |
| `PROD_CATG_CD` | `PROD_CATG_CD` | direkt | `BusinessSegment__c` |
| `REGISTERED_DT` | `Opprettet` | direkt | `InstallDate` |
| *(konstant)* | — | `"TG0"` | `Condition__c` |
| `X_ASSET_STATE_GRD` | `TG` | (tilstandsgrad, lokalt) | *(tbl_sf_asset)* |

### 5b. Komponent (`OracleComponentAsset`, `PAR_ASSET_ID = system`)

| Oracle-fält (T21) | `OracleComponentAsset`-property | Bearbetning | Salesforce-målfält |
|-------------------|--------------------------------|-------------|--------------------|
| `S_ASSET.ROW_ID` | `AssetLevel2RowId` | — (nyckel) | *(matchning `asset_id`)* |
| *(produktnamn)* | `ProduktLevel2` | direkt | `Name` |
| *(konstant)* | — | `"Component"` | `Type__c` |
| `PAR_ASSET_ID` | `ParentAssetId` | systemets `asset_sf_id` | `ParentID` |
| *(från system)* | — | ärver systemets konto | `AccountId` |
| *(komponent)* | — | `null` (ärver via förälder) | `LocationId` |
| `PROD_ID`/`PartNum` | `ProdId`/`PartNum` | `GetSfProduct2(name,"Component")` | `Product2Id` |
| `Opprettet` | — | direkt | `InstallDate` |
| *(konstant)* | — | `"TG0"` | `Condition__c` |

---

## 6. Avtalslinje → `ContractLineItem`

**Källa:** `S_AGREE_ITEM` (T27, `SiebelAgreementItemRow`) + kostnadslinjer.
**Kod:** `PostServiceContractLineItem` ([CreateLineItems.cs:1456](../Salesforce/LineItems/CreateLineItems.cs)).

| Oracle-fält (Siebel) | `SiebelAgreementItemRow`-property | Bearbetning | Salesforce-målfält |
|----------------------|-----------------------------------|-------------|--------------------|
| `S_AGREE_ITEM.ROW_ID` | `LN_ROW_ID` | — (nyckel) | *(matchning `LN_ROW_ID`)* |
| `DOC_AGREE_ID` | `DOC_AGREE_ID` | uppslag avtalets `ContractID` | `ServiceContractId` |
| `T13Name`/`PART_NUM`/`PROD_INT_ID` | `T13Name`/`PART_NUM` | `GetSfProduct(name,category)` → `Product2Id` → `PricebookEntry` | `PricebookEntryId` |
| `QTY_REQ` | `QTY_REQ` | direkt | `Quantity` |
| `UNIT_PRI`/`ADJ_UNIT_PRI` | `UNIT_PRI`/`ADJ_UNIT_PRI` | enhetspris | `UnitPrice` |
| `EST_COST_AMT`/kostlinje | `Costprice` | listpris/kostpris | `CostPrice__c` |
| `DESC_TEXT` | `DESC_TEXT` | direkt | `Description` |
| `ASSET_ID` | `ASSET_ID` | `GetSfAssetRecord` → `asset_sf_id` | `AssetId` |
| `PER_ADDR_ID` | `PER_ADDR_ID` | asset-postens `LocationId` | `LocationId` |

**Diff-patch:** jämför `Quantity`/`UnitPrice`/`CostPrice__c`/`Product2Id` → PATCH endast vid ändring.
**Steg 6 (ValidateLineItems):** kompletterar i efterhand `AssetId`/`LocationId` som saknats.

---

## 7. Teknisk info → `AssetAttribute` (+ `AttributeDefinition`)

**Källa:** `S_PROD_INT` + `S_ASSET` (`TechInfoRow`, `SUB_TYPE IN ('Begge','Service')`).
**Kod:** `UpsertAssetAttributesBulk` ([Attribute.cs:293](../Salesforce/Attributes/Attribute.cs)).

| Oracle-fält | `TechInfoRow`-property | Bearbetning | Salesforce-målfält |
|-------------|-----------------------|-------------|--------------------|
| `ROW_ID` | `row_id` | — (nyckel) | *(matchning `row_id`)* |
| `NAME` | `name` | filtrera tomma; matcha `tbl_Sf_AttributeDefinition` på namn | `AttributeName` |
| `DESC_TEXT` | `desc` | direkt | `AttributeValue` |
| *(namnmatchning)* | `AttributeDefinitionId` | `EnsureAttributeDefinition` → `SELECT sf_id … WHERE name=@name` | `AttributeDefinitionId` |
| `PAR_ASSET_ID` | `parent_id` | komponentens `asset_sf_id` | `AssetId` |
| `UOM_CD` | `uom_cd` | (enhet, lokalt) | *(tbl_Sf_Techinfo)* |
| `QTY` | `qty` | (lokalt) | *(tbl_Sf_Techinfo)* |

---

## 8. Vedlikeholdsplan → `MaintenancePlan` + `MaintenanceWorkRule` + `MaintenanceAsset`

**Källa:** `S_PM_PLNITM` (`MaintPlanOracle`), `S_PM_PLNITM_TRG` (`MaintPlanVisit`).
**Kod:** `PostMaintPlan` ([MaintPlan.cs:1068](../Salesforce/MaintPlan/MaintPlan.cs)).

### 8a. `MaintenancePlan`

| Oracle-fält (Siebel) | `MaintPlanOracle`-property | Bearbetning | Salesforce-målfält |
|----------------------|----------------------------|-------------|--------------------|
| `S_PM_PLNITM.ROW_ID` | `ROW_ID` | — (nyckel, `X_DOC_AGREE_ID=avtaleid`) | *(matchning `fk_row_id`)* |
| `NAME` | `NAME` | direkt | `MaintenancePlanTitle` |
| `DESC_TEXT` | `DESC_TEXT` | direkt | `Description` |
| *(från avtal)* | — | avtalets SF-id | `ServiceContractId` |
| *(från bygg)* | — | byggets SF-id | `LocationId` |
| *(från kontakt)* | — | kontaktens SF-id | `ContactId` |
| *(KAM-uppslag)* | — | ägare | `Ownerid` |
| *(appsettings.json)* | — | `AppConfig.ServiceTerritoryId(dep,env)` | `ServiceTerritory__c` |
| *(konstant)* | — | `"1"` | `GenerationTimeframe` |
| *(konstant)* | — | `"Years"` | `GenerationTimeframeType` |

### 8b. `MaintenanceWorkRule`

| Oracle-fält | `MaintPlanVisit`-property | Bearbetning | Salesforce-målfält |
|-------------|--------------------------|-------------|--------------------|
| *(förälder)* | — | `"@{insertedMP.id}"` | `ParentMaintenancePlanId` |
| `NAME`/`DESC_TEXT` | — | direkt | `Description__c` |
| worktype/`SR_TITLE` | `worktypeid` | miljömappning | `WorkTypeId` |
| *(löpnr)* | — | index | `SortOrder` |
| `TRIG_DAY_NUM` + `TRIG_MONTH_NUM` | `TRIG_DAY_NUM`/`TRIG_MONTH_NUM` | bygger `"FREQ=YEARLY;BYMONTHDAY=…;BYMONTH=…;"` | `RecurrencePattern` |

### 8c. `MaintenanceAsset` (batchar om 25)

| Källa | Bearbetning | Salesforce-målfält |
|-------|-------------|--------------------|
| plan-id | `"@{insertedMP.id}"` | `MaintenancePlanId` |
| berättigade assets (`GetMaintPlanSfAssets`) | SF-id ur `tbl_sf_asset` | `AssetId` |

---

## 9. (dP, ej Oracle) Projekt/Arbetsorder → `WorkOrder` + `WorkOrderLineItem`

**Källa:** dP `Projects` + `Workorders` (`tbl_dp_projects`/`tbl_dP_Workorders`).
**Kod:** `NewWorkOrder` ([workorders.cs:1957](../DP/Prosjekt/workorders.cs)).

### 9a. `WorkOrder`

| dP-källfält | Bearbetning | Salesforce-målfält |
|-------------|-------------|--------------------|
| projektnamn | direkt | `Subject` |
| *(konstant)* | `"New"` | `Status` |
| *(konstant)* | `"012Sh0000040O6UIAU"` | `RecordTypeId` |
| kundkoppling | uppslaget konto | `AccountId` |
| projektets startdatum | direkt | `StartDate` |
| `costCentreId` | kostnadsställe | `CostCenter__c` |
| byggtyp | `MapBuildingType` (residential=0 … offshore=10) | `BuildingType__c` |
| kundreferens | direkt | `CustomerReference__c` |
| `projectId` | direkt | `Unit4MigratedID__c` |
| *(KAM/ägare)* | uppslag | `OwnerId` |
| *(konstant)* | `"Fixed Price"` | `InvoicingMethod__c` |
| fastpris | direkt | `FixedPrice__c` |
| produkttyp | `ImplementationModel__c`: 101→Total Enterprise, 103→Execution Enterprise, 104→Collaborative Enterprise | `ImplementationModel__c` |

### 9b. `WorkOrderLineItem`

| dP-källfält | Bearbetning | Salesforce-målfält |
|-------------|-------------|--------------------|
| *(förälder)* | `"@{NewWorkOrder.id}"` | `WorkOrderId` |
| WO-subject | direkt | `Subject` |
| kostnadsställe | direkt | `CostCenter__c` |
| `WorkorderId` | direkt | `externalid__c` |
| byggkoppling | uppslag | `Building__c` |
| datum | direkt | `StartDate`/`EndDate` |
| fastpris | direkt | `FixedPrice__c` |

**Tillbaka till dP:** `externalSystems` = `{Salesforce: WorkOrderNumber}`, `{Unit4: ProjectId}` → `Projects/Upsert`.

---

## Teckenförklaring

- **C#-mellanled/mellanmodell** = klassen som Oracle-/dP-data läses in i innan den skrivs till Salesforce (t.ex. `OracleCustomer`, `AvtaleRow`, `ByggDto`, `SiebelAgreementItemRow`).
- **`*(matchning …)`** = fältet skrivs inte som ett SF-fält utan används som nyckel för deduplicering/uppslag i SQLite (`tbl_sf_*`).
- **`direkt`** = värdet kopieras oförändrat.
- Siebel-tabellalias (T#) motsvarar `FROM`-listan i respektive SQL-fråga i källfilerna.
