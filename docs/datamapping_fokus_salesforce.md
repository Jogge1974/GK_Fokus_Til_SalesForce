# Datamigrering Fokus/Oracle (Siebel) → Salesforce (ServiceNext)

> Kartläggning av vilka **entiteter** (med properties) som migreras från Fokus/Oracle,
> vad som **görs med dem** (tvätt, matchning, uppslag mot andra register) och till vilken
> **Salesforce‑entitet** datat till slut hamnar.
>
> Underlaget är extraherat direkt ur källkoden i `C-sharp-migration/` (verktyget
> `MigrateFokusToSF`, .NET 8). Filreferenser anges så att varje mappning kan spåras.
>
> 🖼️ Flödesskiss: [datamapping_flow.mmd](datamapping_flow.mmd) (Mermaid) / `datamapping_flow.png`.
> 🔎 Fält-för-fält (källfält → målfält per entitet): [datamapping_field_level.md](datamapping_field_level.md).

---

## 1. Översikt

Verktyget läser från **tre källor** och skriver till **Salesforce** via REST/Composite‑API:

| Källa | Roll | Innehåll |
|-------|------|----------|
| **Oracle / Siebel (Fokus)** | Historisk masterkälla (`SIEBEL.*`‑schemat) | Kunder (berikning), avtal, kontakter, bygg, assets (system/komponent), teknisk info, vedlikeholdsplaner, avtalslinjer |
| **Data Platform (dP)** | Master **efter** migrering (Azure API Mgmt) | Kunder (adress/master), projekt, bygg, arbetsordrar, anställda |
| **SQLite** (`repos_sf*.db3`) | Lokalt mellanlager (`tbl_dP_*`, `tbl_sf_*`) | Cache, deduplicering (row‑hash), idempotens, uppslag |

> ⚠️ **Viktig distinktion:** Kund‑**adress** och kundens grunddata kommer från **dP** (`tbl_dP_customers`).
> Oracle används där bara för **berikning** (KAM, kostnadsställe, kundstatus). Avtal, kontakter, bygg,
> assets, avtalslinjer, teknisk info och vedlikeholdsplaner kommer från **Oracle/Siebel**.
> Projekt & arbetsordrar (jobbet `Prosjekt`) kommer från **dP**, inte Oracle.

Migreringen är en **beroendekedja** – varje steg kräver det föregående:

```
Kunde  →  Avtale (Kontakt → Bygg → ServiceContract → relationer)  →  Asset  →
ContractLineItem  →  Techinfo  →  ValidateLineItems  →  MaintPlan  →  Bygg‑id tillbaka till dP
```

---

## 2. Entiteter som migreras – sammanfattning

| # | Källentitet (Fokus/Oracle) | Oracle‑tabeller (Siebel) | Bearbetning (tvätt/matchning) | Salesforce‑målentitet |
|---|----------------------------|--------------------------|-------------------------------|-----------------------|
| 1 | **Kunde** (`OracleCustomer`) *+ dP‑kund* | `S_ORG_EXT`, `S_ORG_BU`, `S_CONTACT`, `S_USER`, `S_ADDR_PER`, `S_POSTN` m.fl. | Filtrera aktiva, berika m. KAM/kostnadsställe, gating‑regler, kategori‑/statusmappning | **Account** (+ ägare `User`) |
| 2 | **Kontaktperson** (`AvtaleRow.contact_*` / `billing_*`) | `S_CONTACT`, `S_DOC_AGREE` | Delas i bygg‑ + fakturakontakt, ägaruppslag via KAM, diff‑uppdatering | **Contact** + **AccountContactRelation** |
| 3 | **Bygg** (`ByggDto`) | `S_ADDR_PER` + ~15 tabeller | Kategori‑mappning (norsk→SF‑kod), dedup mot lokal cache | **Location** (+ **ContactLocation**, **AssociatedLocation**) |
| 4 | **Avtale** (`AvtaleRow`) | `S_DOC_AGREE` (T44) + ~30 tabeller | Fag→BusinessSegment, SSB‑indexmappning, betalnings-/pristyp, 3 PATCH‑pass | **ServiceContract** (+ relationer) |
| 5 | **Asset – System** (`OracleSystemAsset`) | `S_ASSET` (T26, nivå 0/1) | Produktmatchning, kontouppslag, `Condition__c="TG0"` | **Asset** (`Type__c="System"`) |
| 6 | **Asset – Komponent** (`OracleComponentAsset`) | `S_ASSET` (T21, nivå 2) | Produktmatchning, ärver konto, kopplas till system | **Asset** (`Type__c="Component"`) |
| 7 | **Avtalslinje** (`SiebelAgreementItemRow` + kost) | `S_AGREE_ITEM` (T27) + 27 tabeller | Produkt‑/prisboksmatchning, koppla asset+location | **ContractLineItem** |
| 8 | **Teknisk info** (`TechInfoRow`) | `S_PROD_INT` + `S_ASSET` | Matcha mot `AttributeDefinition`, filtrera tomma | **AssetAttribute** (+ **AttributeDefinition**) |
| 9 | **Vedlikeholdsplan** (`MaintPlanOracle`, `MaintPlanVisit`) | `S_PM_PLNITM`, `S_PM_PLNITM_TRG` | Bygg RecurrencePattern, WorkType‑ + ServiceTerritory‑mappning | **MaintenancePlan** + **MaintenanceWorkRule** + **MaintenanceAsset** |
| 10 | *(dP, ej Oracle)* **Projekt/Arbetsorder** | dP `Projects`, `Workorders` | Para ihop projekt+WO, ImplementationModel/BuildingType‑mappning | **WorkOrder** + **WorkOrderLineItem** |

---

## 3. Detaljerade mappningstabeller (properties)

### 3.1 Kunde → Salesforce `Account`

**Källa:** dP‑kund (`tbl_dP_customers`, master för grunddata/adress) **+** Oracle‑berikning
`OracleCustomer` ([oraAccounts.cs](../Fokus-Oracle/Accounts/oraAccounts.cs)).
**Motor:** `MigrateAccountData` → `ProcessSingleCustomer` → `PostCustomer`
([MigrateAccount.cs](../Salesforce/Accounts/MigrateAccount.cs)).

**Oracle‑properties (`OracleCustomer`, används för berikning/matchning):**

| Property | Oracle‑fält (Siebel) | Betydelse |
|----------|----------------------|-----------|
| `Kundenavn` | `S_ORG_EXT.NAME` (T34) | Kundnamn |
| `OrgNo` | `S_ORG_EXT.OU_NUM` | Organisationsnummer (matchningsnyckel) |
| `Reskontro` | `S_ORG_EXT.OU_NUM_1` | Reskontro/kundnr (matchningsnyckel) |
| `CUST_STAT_CD` | `S_ORG_EXT.CUST_STAT_CD` | Kundstatus – filtreras på `'Aktiv'` |
| `KAM` | `S_USER.LOGIN` (T23) | Key Account Manager → ägaruppslag |
| `KAM_SENT_KOSTNO` / `KAM_SENT_KOSTNAVN` | `S_ORG_EXT.DEPT_NUM` / `NAME` (T8) | Kostnadsställe |
| `KredittRating` | `S_ORG_EXT_X.ATTRIB_35` | Kreditvärdighet |
| `Hovedkunde` / `HovedRowID` / `HovedReskontro` / `HovedOrgNo` | `S_ORG_EXT` (T2) | Huvudkund (parent‑relation) |
| `PartOfParent` / `TilknyttetHovedkunde` | `X_PART_LARGE_ACCNT` / `X_LARGE_ACCNT` | Koncern-/parenttillhörighet |
| `ADDR`,`ZIPCODE`,`CITY`,`COUNTRY`,`COAddr` | `S_ADDR_PER` (T32) | Adress (Oracle – används mest vid privatkund‑fix) |
| `MAIN_PH_NUM`, `MAIN_EMAIL_ADDR`, `Hjemmeside` | `S_ORG_EXT` | Telefon/e‑post/hemsida |
| `FPType`, `FPGruppe`, `Foretak`, `NN_NR`, `CLIENT_FLG`, `FACILITY_FLG` | diverse | Företagstyp/-grupp/flaggor |

**Bearbetning (tvätt/matchning):**

| Steg | Logik | Ref |
|------|-------|-----|
| Inkrementellt filter | Endast `paymentStatus = 'N'` (aktiva) migreras | `GetDPCustomersWithPaymentStatusN` |
| Oracle‑matchning | Slå upp på `OU_NUM` (orgnr) + `OU_NUM_1` (reskontro), `CUST_STAT_CD IN ('Aktiv')` | `GetCustomersFromOracleById` |
| Gating (skapas **inte**) | Ingen KAM & 0 aktiva avtal → ägare *"GK Koordinator"*; `kam="SADMIN"` & 0 avtal → flaggas; privat/anställd (`CustomerGroupId` `11`/`40`) utan avtal skapad < 2026‑02‑01 → **hoppas över** | `ProcessAccount.cs` |
| Existens‑kontroll | `SELECT * FROM tbl_sf_accounts WHERE dpid=@fk_row_id AND id<>'n/a'` (dedup) | `MigrateAccount.cs` |
| Kategori‑mappning | `Get_BusinessCategory(CustomerGroupId)`: `10→DomesticBusiness`, `11→Private`, `12→PublicSector`, `20→ForeignBusiness`, `30→Group`, `40→Employee`, `50→InternalBusiness` | `MigrateAccount.cs:1095` |
| Status‑mappning | `Get_StatusCategory(paymentStatus)`: `N→Active`, `P→Parked`, `C→Cancelled`, `Closed→Closed` | `MigrateAccount.cs:1136` |
| Privat vs företag | `DomesticBusiness` → `Name`; annars split i `firstname`/`lastname` (Person Account) | `MigrateAccount.cs:1569` |

**Målmappning → `Account` (POST body):**

| Salesforce‑fält | Källa/värde |
|-----------------|-------------|
| `Name` / (`firstname`,`lastname`) | dP `name` (företag) / uppdelat namn (privat) |
| `Type` | `Get_BusinessCategory(CustomerGroupId)` |
| `RecordTypeId` | härledd av kundtyp |
| `CustomerID__c` | dP `customerId` (reskontro) |
| `CompanyRegistrationNumber__c` | dP `companyRegistrationNumber` |
| `BillingStreet` / `BillingCity` / `BillingPostalCode` / `BillingCountryCode` | dP‑adress (invoice → fallback visit) |
| `OwnerId` | Uppslag av KAM → SF‑användare (annars *GK Koordinator*) |
| `CurrencyIsoCode` | dP `currency` |
| `CreditRating__c` / `CreditRatingDate__c` / `CreditCheck__c` | dP kreditdata |
| `PaymentStatus__c` | `Get_StatusCategory(paymentStatus)` |
| `PaymentCondition__c` | dP `paymentTermsId` |
| `Industry` | konstant `"OfficeAndCommercialBuildings"` |
| `glnNumber__c` | dP `glnNumber` |
| `IntegrationMessage__c` | konstant `"Migraded from Fokus and DP"` |
| `ExternalID__c` | SF‑nyckel som **skrivs tillbaka till dP** (`externalSystemIds.Salesforce`) |

> **Efterbearbetning:** SF `ExternalID__c` + `ownerId` skrivs tillbaka till dP via
> `PUT …/customerdataplatform/v1/customers/Upsert` – därefter tar dP över synken.

---

### 3.2 Kontaktperson → Salesforce `Contact` (+ `AccountContactRelation`)

**Källa:** `AvtaleRow` (fält `contact_*` och `billing_*`) från Oracle `S_CONTACT`/`S_DOC_AGREE`.
**Motor:** `MapOracleToContact` → `ProcessContacts`
([GetOracleContactData.cs:2206](../Fokus-Oracle/Contact/GetOracleContactData.cs), [fkcontacts.cs](../Fokus-Oracle/Contact/fkcontacts.cs)).

**Properties (per avtal skapas TVÅ kontakter – byggkontakt + fakturakontakt):**

| SF Contact‑fält | Byggkontakt (Oracle) | Fakturakontakt (Oracle) |
|-----------------|----------------------|-------------------------|
| `FirstName` | `contact_first_name` (`S_CONTACT.FST_NAME` T31) | `billingfirstname` (`FST_NAME` T35) |
| `LastName` | `contact_last_name` (`LAST_NAME`) | `billinglastname` |
| `Email` | `contact_email_addr` (`EMAIL_ADDR`) | `billing_email_addr` |
| `Phone` | `contact_work_ph_num` (`WORK_PH_NUM`) | `billing_work_ph_num` |
| `MobilePhone` | `contact_cell_phone` (`CELL_PH_NUM`) | `billing_cell_phone` |
| `Title__c` | `contact_job_title` (`JOB_TITLE`) | `billing_job_title` |
| *nyckel* `FkRowId`/`RowId` | `contact_id` (`ROW_ID` T31) | `billing_id` (`ROW_ID` T35) |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Split | `MapOracleToContact(rad, isBilling:=false/true)` – bygger separata payloads; `null` om id saknas |
| Flaggning | Byggkontakt `Contact=1`, fakturakontakt `Billing=1` |
| Ägaruppslag | KAM (`KAM1`→fallback `KAM2` om `_EXP`) → `GetDpUser` → UPN → `Get_SFUser` → `OwnerId` |
| Kontomatchning | `AccountId` sätts från redan skapad Account |
| Diff‑uppdatering | Ny → `POST Contact`; befintlig → `GET` + `PATCH` endast ändrade fält |
| Konstanter | `Type__c="External"`, `CurrencyIsoCode`, `Description` |
| Relation | `AccountContactRelation` (SOQL‑uppslag på Account+Contact, POST/PATCH med `Roles`) |
| Lokal koppling | `tbl_sf_contact`, `tbl_sf_avtale_contact_details` (`role="contact"/"billing"`) |

**Mål:** `Contact` (`AccountId, FirstName, LastName, Phone, MobilePhone, Email, OwnerId, CurrencyIsoCode, Type__c`) + `AccountContactRelation` (`Roles`).

---

### 3.3 Bygg → Salesforce `Location`

**Källa:** `ByggDto` från Oracle `S_ADDR_PER` (T15) + ~15 tabeller (`PREMISE_FLG='Y'`, `X_GK_INACTIVE_FLG!='Y'`).
**Motor:** `GetByggNOfromOracleByDep` → `PostBuildingAsync`
([Locations1.cs](../Salesforce/Locations/Locations1.cs)).

**Properties (`ByggDto`):**

| Property | Oracle‑fält | Betydelse |
|----------|-------------|-----------|
| `ByggRowId` | `S_ADDR_PER.ROW_ID` | Byggets nyckel (matchning) |
| `ByggAddr` | `ADDR` | Gatuadress |
| `ByggZipcode` / `ByggCity` | `ZIPCODE` / `CITY` | Postnr / ort |
| `ByggCountry` / `ByggCountryCode` | `COUNTRY` | Land / landskod |
| `ByggKategori` | byggkategori | Norsk byggkategori (mappas) |
| `ByggAreal` | areal | Yta |
| `ByggGNR` / `ByggBNR` | matrikkel | Gårds-/bruksnr |
| `Latitude` / `Longitude` | geo | Koordinater |
| `FP` / `FP_RowId` / `FP_Reskontro` | forretningspartner | Kundkoppling |
| `ByggKontakt` / `ByggKontaktDepName` / `-No` | kontakt/avd | Byggkontakt |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Dedup | `SELECT bygg_sf_id FROM tbl_sf_Bygg WHERE bygg_row_id=@rowid` |
| Kategori‑mappning | `GetByggCategoryName`: `0 - Bolig→Residential`, `1 - Kontorbygg→Office`, `2 - Forretningsbygg→Commercial`, `3 - Undervisning→Education`, `4 - Helse→Health`, `5 - Hotell/Restaurant→HotelRestaurant`, `6 - Industri→Industry`, `7 - Idrettsanlegg→SportsFacility`, `8 - Fjellanlegg→MountainFacility`, `9 - Annet→Other` |
| Ägaruppslag | Composite: `GET owner` innan POST |
| Lokal lagring | `INSERT/UPDATE tbl_sf_Bygg` |

**Målmappning → `Location` (POST body):**

| Salesforce‑fält | Källa/värde |
|-----------------|-------------|
| `Name` | `ByggAddr + ", " + ByggZipcode + " " + ByggCity` |
| `LocationType` | `GetByggCategoryName(ByggKategori)` |
| `Address__Street__s` | `ByggAddr` |
| `Address__PostalCode__s` | `ByggZipcode` |
| `Address__City__s` | `ByggCity` |
| `Address__CountryCode__s` | `ByggCountryCode` |
| `IsActive__c` | `true` |
| `RecordTypeID` | `"012Sh000003G1PpIAK"` |
| `OwnerId` | uppslagen ägare |

**Relaterade objekt som skapas:** `ContactLocation` (roller `"Invoice"`/`"Building"`),
`AssociatedLocation` (konto↔bygg), `ServiceContractLocationRelation` (avtal↔bygg).

---

### 3.4 Avtale → Salesforce `ServiceContract`

**Källa:** `AvtaleRow` från Oracle `S_DOC_AGREE` (T44) + ~30 tabeller
(`STAT_CD='Active'`, `TEST_AGREE_FLG='N'`, `DEPT_NUM in (dep)`).
**Motor:** `UpdateSFAvtaleAsync` + tre PATCH‑pass ([Avtale.cs](../Salesforce/Avtale/Avtale.cs), [GetOracleContactData.cs](../Fokus-Oracle/Contact/GetOracleContactData.cs)).

**Properties (`AvtaleRow`, urval):**

| Property | Oracle‑fält | Betydelse |
|----------|-------------|-----------|
| `AVTALEID` | `S_DOC_AGREE.ROW_ID` (T44) | Avtalsnyckel (matchning) |
| `AvtaleNavn` | `NAME` | Avtalsnamn |
| `PO_NUM` / `AGREE_NUM` | `PO_NUM` / `AGREE_NUM` | Ordernr / avtalsnr |
| `KONTRAKT_DT` | kontraktdatum | StartDate |
| `EFF_DATE` / `EFF_START_DT` / `EFF_END_DT` | eff.datum | Prisjusterings-/giltighetsdatum |
| `AntFakturaer` | antal fakturor | Faktureringsfrekvens |
| `levbet` | leveransbetingelse | DeliveryTerms |
| `FPReferanse` | kundreferens | CustomerReference |
| `Notat` / `PDANOTAT` | noteringar | Description (sammanslås) |
| `PrixIndex` / `PrixProc` | prisindex/% | SSB‑indexmappning |
| `AvtaleType` / `PriceType` (`ALL_CON_FLG`) | avtals-/pristyp | Fixed Price / T&M |
| `ALL_PROD_FLG` | förskott | PaymentMethod |
| `BYGGID` | bygg‑ref | Location‑koppling |
| `DEPNO` / `DEPNAME` | `DEPT_NUM`/`NAME` (T36) | Kostnadsställe |
| `KAM1..KAM5` | `S_USER.LOGIN` | Ägaruppslag |

**Bearbetning (tvätt/matchning):**

| Mappning | Logik | Ref |
|----------|-------|-----|
| Fag → `BusinessSegment__c` | `FagMap`: `Automatikk`/`Energi→BuildingAutomation`, `Ventilasjon`/`Rondering→Ventilation`, `Vann`/`Varme→Pipes`, `Elektro→Electro`, `Kjøling→Cooling` (via `GetAvtaleFagFromOracle` + `ConvertAvtalefagToEnglishString`) | `GetOracleContactData.cs:993+` |
| Fag‑källa | `S_PROD_INT.PROD_CATG_CD` (produktkategori på avtalets assets) | `GetAvtaleFagFromOracle` |
| `PrixIndex` → `Index` | `indeksMap`: `SSB3AA→BKIBustadblokkIAlt`, `SSB3C3→BKIBustadblokkRoerIAlt`, `08655EL→BKIBustadblokkElektroIAlt`, `KPIN→Konsumprisindeksen`, `SSB04534_Kontor→BKIRoerKontorOgForretning`, `UKJENT→BKIBustaderIAlt` (default `Konsumprisindeksen`) | `GetOracleContactData.cs:1123` |
| Pristyp | `PriceType` null/`N`→`Fixed Price`, annars `T&M` | `GetOracleContactData.cs` |
| Betalningssätt | `ALL_PROD_FLG='Y'`→`In Advance`, annars `After` | `GetOracleContactData.cs` |
| Description | slår ihop `Notat` + `PDANOTAT` (radbrytning) | `GetOracleContactData.cs` |

**Målmappning → `ServiceContract` (POST + 3 PATCH‑pass):**

| Pass | Salesforce‑fält |
|------|-----------------|
| **POST** | `Name`, `AccountId`, `ContactId`, `CostCenterId__c`, `OwnerID`, `StartDate` |
| **fields1** | `ContactId`, `BusinessSegment__c`, `Term=360`, `StartDate`, `ContractType__c="Service Contract"`, `InvoicingMethod__c`(=PriceType), `OrderNumber__c` (PO_NUM utan `"2-"`), `PaymentMethod__c`, `InvoiceFrequency__c`, `CustomerReference__c`, `Description`, `LastPriceAdjustmentDate__c` |
| **fields2** | `DeliveryTerms__c`, `Location__c` |
| **fields3** | `SpecialTerms` = `"Migrert Dato: … | Index: {SSB-serie} | Andel prisjustering: {%}"` |

**Relationer:** `ServiceContractLocationRelation` (avtal↔bygg), `AssociatedLocation` (konto↔bygg).

---

### 3.5 Asset – System & Komponent → Salesforce `Asset`

**Källa:** Oracle `S_ASSET` i två/tre nivåer.
**Motor:** `UpdateSFAssets` → `PostAssetComposite`
([Assets.cs](../Salesforce/Assets/Assets.cs), [NyAssets.cs](../Salesforce/Assets/NyAssets.cs)).

**System (`OracleSystemAsset`, `GetAssetLevel1FromOracle`, `PAR_ASSET_ID IS NULL`):**

| Property | Oracle‑fält (T26 = `S_ASSET`) | Betydelse |
|----------|-------------------------------|-----------|
| `AssetRowId` / `Asset_Row_ID` | `ROW_ID` | Assetnyckel (matchning) |
| `Betjener` | `NAME` | Systemnamn / betjänar‑område |
| `Systemnr` | `OWNER_ASSET_NUM` | Systemnr |
| `OwnerAccntId` | `OWNER_ACCNT_ID` | Ägarkonto |
| `ByggRowId` | `PER_ADDR_ID` | Byggkoppling |
| `ByggAddr`/`ByggPoststed`/`ByggPostnr` | `S_ADDR_PER` (T23) | Byggadress |
| `Produkt` / `ProdId` | `S_PROD_INT.NAME` / `PROD_ID` (T19) | Produkt (matchas mot Product2) |
| `PROD_CATG_CD` | `PROD_CATG_CD` | Produktkategori → BusinessSegment |
| `AccountOrgNo`/`AccountReskontro`/`AccountName` | `S_ORG_EXT` (T10) | Kunduppslag |
| `TG` | `X_ASSET_STATE_GRD` | Tilstandsgrad |
| `Opprettet` | `REGISTERED_DT` | InstallDate |

**Komponent (`OracleComponentAsset`, `GetAssetLevel2FromOracle`, `PAR_ASSET_ID = system`):**

| Property | Oracle‑fält (T21) | Betydelse |
|----------|-------------------|-----------|
| `AssetLevel2RowId` | `ROW_ID` | Komponentnyckel |
| `ParentAssetId` | `PAR_ASSET_ID` | Föräldersystem |
| `ParentAssetNum` | `OWNER_ASSET_NUM` | Systemnr |
| `ProduktLevel2` / `PartNum` / `ProdId` | produkt/artikel | Produkt (matchas mot Product2) |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Produkt‑cache | `SyncSfProduct2`: SOQL `Product2 WHERE Family in ('System','Component')` → `tbl_sf_Product2` |
| Produktmatchning | `GetSfProduct2(name, "System"/"Component")` → `Product2Id` |
| Kontouppslag | `GetDpCustomerV2` (orgnr+reskontro) → om `paymentStatus='N'` SF‑konto ur `tbl_sf_accounts`, annars default‑ägare |
| Konstant | `Condition__c = "TG0"` |
| Lagring | `INSERT tbl_sf_asset … ON CONFLICT(asset_id)` (`level`=0 system / 1 komponent) |

**Målmappning → `Asset`:**

| Salesforce‑fält | System | Komponent |
|-----------------|--------|-----------|
| `Type__c` | `"System"` | `"Component"` |
| `Name` | systemnamn | komponentnamn |
| `ParentId` | `null` | system‑SF‑id |
| `LocationId` | byggets `bygg_sf_id` | `null` (ärvs) |
| `AccountId` | uppslaget konto | ärver systemets konto |
| `Product2Id` | matchad produkt | matchad produkt |
| `Condition__c` | `"TG0"` | `"TG0"` |
| `InstallDate` | `Opprettet` | `Opprettet` |
| `ServedArea__c` | `Betjener` | `Betjener` |

---

### 3.6 Avtalslinje → Salesforce `ContractLineItem`

**Källa:** Oracle `S_AGREE_ITEM` (T27, `SiebelAgreementItemRow`) + kostnadslinjer (`SiebelAgreementItemCostRow`).
**Motor:** `UpdateSfLineItems` → `PostServiceContractLineItem`
([CreateLineItems.cs](../Salesforce/LineItems/CreateLineItems.cs)).

**Properties (`SiebelAgreementItemRow`, urval):**

| Property | Betydelse |
|----------|-----------|
| `LN_ROW_ID` | Radnyckel (matchning) |
| `DOC_AGREE_ID` / `PO_NUM` | Avtalskoppling |
| `PROD_INT_ID` / `PART_NUM` / `T13Name` | Produkt/artikel (matchas mot Product2) |
| `Prod_Catg_CD` | Produktkategori |
| `ASSET_ID` / `PER_ADDR_ID` | Asset‑ / byggkoppling |
| `QTY_REQ` | Antal |
| `UNIT_PRI` / `ADJ_UNIT_PRI` | Enhetspris |
| `EST_COST_AMT` / `Costprice` | Kostpris |
| `DISCNT_AMT` / `DISCNT_PERCENT` | Rabatt |
| `BILLABLE_FLG` | Fakturerbar |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Produktmatchning | `GetSfProduct(name, category)` (stor dictionary `{name}|{category}`) → `GetSFProduct2Id` (SOQL `Product2 WHERE Name=@name`) |
| Prisbok | `SELECT Id FROM PricebookEntry WHERE Product2Id=…` |
| Asset/location | `GetSfAssetRecord` → `asset_sf_id`, `LocationId` ur `tbl_sf_asset` |
| Diff‑patch | Jämför `Quantity/UnitPrice/CostPrice__c/Product2Id`, PATCH endast vid ändring |
| Lagring | `INSERT tbl_sf_ContractLineItems … ON CONFLICT(LN_ROW_ID)` |

**Målmappning → `ContractLineItem` (POST body):**

| Salesforce‑fält | Källa |
|-----------------|-------|
| `ServiceContractId` | avtalets `ContractID` |
| `PricebookEntryId` | matchad prisbokspost |
| `Quantity` | `QTY_REQ` |
| `UnitPrice` | enhetspris |
| `CostPrice__c` | listpris/kostpris |
| `Description` | `DESC_TEXT` |
| `AssetId` | matchat asset |
| `LocationId` | byggets location |

> Steg **6 (ValidateLineItems)** kompletterar i efterhand `AssetId`/`LocationId` som saknades vid skapandet.

---

### 3.7 Teknisk info → Salesforce `AssetAttribute` (+ `AttributeDefinition`)

**Källa:** Oracle `S_PROD_INT` + `S_ASSET` (`TechInfoRow`, `SUB_TYPE IN ('Begge','Service')`).
**Motor:** `ProcessSfComponentsTechInfo` → `UpsertAssetAttributesBulk`
([Attribute.cs](../Salesforce/Attributes/Attribute.cs)).

**Properties (`TechInfoRow`, urval):**

| Property | Oracle‑fält | Betydelse |
|----------|-------------|-----------|
| `row_id` | `ROW_ID` | Nyckel (matchning) |
| `name` | `NAME` | Attributnamn |
| `desc` | `DESC_TEXT` | Attributvärde |
| `uom_cd` | `UOM_CD` | Enhet |
| `qty` | `QTY` | Antal/värde |
| `parent_id` / `root_asset_id` | `PAR_ASSET_ID` | Koppling till komponent |
| `part_num_` / `prodid` | artikel/produkt | Produktkoppling |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Urval | Komponenter: `tbl_sf_asset WHERE Type__c='Component' AND asset_sf_id IS NOT NULL` |
| Definitionscache | `SyncAllAttributeDefinitions`: SOQL `AttributeDefinition` → `tbl_Sf_AttributeDefinition` |
| Matchning | `EnsureAttributeDefinition` → `SELECT sf_id FROM tbl_Sf_AttributeDefinition WHERE name=@name` |
| Filtrering | Tomma / redan bearbetade tas bort; `sf_parent_assetid = komponentens asset_sf_id` |
| Lagring | `INSERT OR REPLACE tbl_Sf_Techinfo` |

**Målmappning → `AssetAttribute`:** `AttributeName`=`name`, `AttributeValue`=`desc`,
`AttributeDefinitionId`=matchad definition, `AssetId`=`sf_parent_assetid`.

---

### 3.8 Vedlikeholdsplan → `MaintenancePlan` + `MaintenanceWorkRule` + `MaintenanceAsset`

**Källa:** Oracle `S_PM_PLNITM` (`MaintPlanOracle`), `S_PM_PLNITM_TRG` (`MaintPlanVisit`, `TRIG_TYPE_CD='Date'`),
worktype/mall (`GetMaintPlantTypeFromOracle`), berättigade assets (`GetMaintPlanSfAssets`).
**Motor:** `CreateAllMainPlans` → `PostMaintPlan` ([MaintPlan.cs](../Salesforce/MaintPlan/MaintPlan.cs)).

**Properties:**

| Property | Oracle‑fält | Betydelse |
|----------|-------------|-----------|
| `MaintPlanOracle.ROW_ID` | `S_PM_PLNITM.ROW_ID` | Plannyckel (`X_DOC_AGREE_ID=avtaleid`) |
| `NAME` / `DESC_TEXT` | namn/beskrivning | Titel / beskrivning |
| `ACTIVE_FLG` | aktiv | Aktiv‑flagga |
| `MaintPlanVisit.TRIG_DAY_NUM` / `TRIG_MONTH_NUM` | trigger dag/månad | Bygger RecurrencePattern |
| *SfAssets* | berättigade assets → SF‑id ur `tbl_sf_asset` | MaintenanceAsset |

**Bearbetning:**

| Steg | Logik |
|------|-------|
| Dedup | `SELECT * FROM tbl_sf_maintplan WHERE fk_row_id=@fk_row_id` |
| Recurrence | Bygger `RecurrencePattern="FREQ=YEARLY;BYMONTHDAY=…;BYMONTH=…;"` från besökstriggers |
| WorkType | `WorkTypeId` mappas per miljö/`SR_TITLE` |
| ServiceTerritory | Från `appsettings.json` per avdelning (`AppConfig.ServiceTerritoryId`) |
| Asset‑batch | `MaintenanceAsset` skapas i batchar om 25 |

**Målmappning:**

| Objekt | Salesforce‑fält |
|--------|-----------------|
| `MaintenancePlan` | `MaintenancePlanTitle`, `ServiceContractId`, `LocationId`, `ContactId`, `Ownerid`, `ServiceTerritory__c`, `Description`, `GenerationTimeframe="1"`, `GenerationTimeframeType="Years"` |
| `MaintenanceWorkRule` | `ParentMaintenancePlanId`, `Description__c`, `WorkTypeId`, `SortOrder`, `RecurrencePattern` |
| `MaintenanceAsset` | `MaintenancePlanId`, `AssetId` |

---

### 3.9 (dP, ej Oracle) Projekt/Arbetsorder → `WorkOrder` + `WorkOrderLineItem`

> Kompletterande jobb `Prosjekt`. **Källan är dP** (`Projects`, `Workorders`), inte Oracle –
> tas med för helhetsbilden.

| Steg | Logik |
|------|-------|
| Para ihop | `tbl_dp_projects LEFT JOIN tbl_dP_Workorders` (`type='EN'`, `status='N'`, kostnadsställe, ej `projectId LIKE '5000%'`) |
| Mappning | `ImplementationModel__c`: `101→Total Enterprise`, `103→Execution Enterprise`, `104→Collaborative Enterprise`; `BuildingType`: `residential=0 … offshore=10` |
| Konstant | WorkOrder `RecordTypeId="012Sh0000040O6UIAU"` |
| Tillbaka till dP | `externalSystems`: `{Salesforce: WorkOrderNumber}`, `{Unit4: ProjectId}` → `Projects/Upsert` |

**Mål:** `WorkOrder` (`Subject, Status, AccountId, StartDate, CostCenter__c, BuildingType__c, CustomerReference__c, Unit4MigratedID__c, OwnerId, InvoicingMethod__c, FixedPrice__c`) + `WorkOrderLineItem`.

---

## 4. Register/uppslag som datat matchas mot

| Register / uppslag | Används för | Typ |
|--------------------|-------------|-----|
| **dP Customers** | Kundens master (adress, orgnr, kredit) + skriv tillbaka SF‑nyckel | REST GET/PUT |
| **Oracle `S_ORG_EXT`/`S_USER`** | Berikning: KAM, kostnadsställe, kundstatus | SQL |
| **dP Employee** (`tbl_dP_Users`) | KAM/UPN → Salesforce‑ägare (`OwnerId`) | REST GET |
| **Salesforce `Product2`** (`tbl_sf_Product2`) | Produktmatchning för Asset & ContractLineItem | SOQL |
| **Salesforce `PricebookEntry`** | Prisboks‑id för avtalslinjer | SOQL |
| **Salesforce `AttributeDefinition`** (`tbl_Sf_AttributeDefinition`) | Matcha teknisk info | SOQL |
| **Salesforce `CostCenter__c` / `ServiceTerritory`** | Kostnadsställe / serviceterritorium | SOQL |
| **`appsettings.json` `ServiceTerritories`** | ServiceTerritory per avdelning | Config |
| **SQLite `tbl_sf_*`** | Deduplicering & idempotens (row‑hash) mellan körningar | Lokalt |

---

## 5. Flödesskiss

Se [datamapping_flow.mmd](datamapping_flow.mmd) (renderas till `datamapping_flow.png` med
`npx @mermaid-js/mermaid-cli -i datamapping_flow.mmd -o datamapping_flow.png -b white -w 1800`).

Diagrammet visar källa → bearbetning/matchning → Salesforce‑mål för varje entitet samt
beroendekedjan mellan stegen.
