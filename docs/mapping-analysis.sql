-- ============================================================================
-- Analyse av asset-mappingen i lokal repos (tbl_sf_asset)
-- Kjør i SQLite mot repos_sf(_prod).db3.
-- MERK: Oracle og SF ligger IKKE i denne basen. Disse spørringene beskriver
-- selve LOCAL-broen (Oracle asset_id <-> SF asset_sf_id, med Oracle-navn).
-- For faktisk Oracle<->SF-sammenligning: bruk AssetDump-CSV-en fra Techvask.
-- Type__c = 'System' | 'Component'.  level: 0=system, 1=component.
-- ============================================================================


-- 1) OVERSIKT: antall pr. type + hvor mange mangler SF-id (aldri koblet)
SELECT
    Type__c,
    COUNT(*)                                                            AS antall,
    SUM(CASE WHEN asset_sf_id IS NULL OR TRIM(asset_sf_id) = '' THEN 1 ELSE 0 END) AS uten_sf_id,
    SUM(CASE WHEN errmsg IS NOT NULL AND TRIM(errmsg) <> ''      THEN 1 ELSE 0 END) AS med_feilmelding
FROM tbl_sf_asset
GROUP BY Type__c;


-- 2) SYSTEMER: er navnet unikt innenfor bygget? (validerer systemnøkkelen (LocationId, Name))
--    Rader her = systemnavn som kolliderer i samme bygg (der nøkkelen svikter).
SELECT LocationId, Name, COUNT(*) AS antall_systemer
FROM tbl_sf_asset
WHERE Type__c = 'System'
GROUP BY LocationId, Name
HAVING COUNT(*) > 1
ORDER BY antall_systemer DESC;


-- 3) KOMMA vs PUNKTUM i systemnavn (kildedata-støy) — samme bygg, «36.01» og «36,01»
SELECT LocationId,
       REPLACE(Name, ',', '.')      AS normalisert_navn,
       GROUP_CONCAT(DISTINCT Name)  AS varianter,
       COUNT(DISTINCT Name)         AS antall_varianter
FROM tbl_sf_asset
WHERE Type__c = 'System'
GROUP BY LocationId, REPLACE(Name, ',', '.')
HAVING COUNT(DISTINCT Name) > 1
ORDER BY antall_varianter DESC;


-- 4) KOMPONENTER: er navnet unikt innenfor systemet? (KJERNEN i mapping-vurderingen)
--    Rader her = (system, komponentnavn) som forekommer flere ganger → tvetydig ved navnematch.
SELECT ParentID, Name, COUNT(*) AS antall
FROM tbl_sf_asset
WHERE Type__c = 'Component'
GROUP BY ParentID, Name
HAVING COUNT(*) > 1
ORDER BY antall DESC
LIMIT 200;


-- 5) KOMPONENTER: hvor stor andel er entydig nambar vs. dublett? (én tallrad)
WITH grp AS (
    SELECT ParentID, Name, COUNT(*) AS n
    FROM tbl_sf_asset
    WHERE Type__c = 'Component'
    GROUP BY ParentID, Name
)
SELECT
    SUM(CASE WHEN n = 1 THEN 1 ELSE 0 END)  AS unike_grupper,        -- kan mappes trygt på navn
    SUM(CASE WHEN n > 1 THEN 1 ELSE 0 END)  AS dublett_grupper,      -- må posisjonsmatches/flagges
    SUM(CASE WHEN n = 1 THEN 1 ELSE 0 END)  AS komponenter_unike,
    SUM(CASE WHEN n > 1 THEN n ELSE 0 END)  AS komponenter_i_dubletter
FROM grp;


-- 6) FORELDRELØSE KOMPONENTER: ParentID peker ikke på noe system i local
--    (systemet mangler i tbl_sf_asset, eller ParentID er stale)
SELECT COUNT(*) AS komponenter_uten_gyldig_system
FROM tbl_sf_asset c
WHERE c.Type__c = 'Component'
  AND c.ParentID IS NOT NULL AND TRIM(c.ParentID) <> ''
  AND NOT EXISTS (
        SELECT 1 FROM tbl_sf_asset s
        WHERE s.Type__c = 'System' AND s.asset_sf_id = c.ParentID
  );


-- 7) KONFLIKT: samme SF-asset (asset_sf_id) hevdet av flere Oracle-rader (asset_id)
--    Skal normalt være 0. Rader her = mapping-konflikt.
SELECT asset_sf_id, COUNT(*) AS antall_oracle_rader, GROUP_CONCAT(asset_id) AS asset_ids
FROM tbl_sf_asset
WHERE asset_sf_id IS NOT NULL AND TRIM(asset_sf_id) <> ''
GROUP BY asset_sf_id
HAVING COUNT(*) > 1
ORDER BY antall_oracle_rader DESC
LIMIT 200;


-- 8) NAVNEKATALOG komponenter: ser navnene Oracle-aktige ut («AGGREGAT (36)») eller
--    produkt-aktige ut («MFZ - Filter avtrekk»)? Avslører hva local faktisk lagret.
SELECT Name, COUNT(*) AS antall
FROM tbl_sf_asset
WHERE Type__c = 'Component'
GROUP BY Name
ORDER BY antall DESC
LIMIT 100;


-- 9) DEKNING pr. bygg: systemer/komponenter i local, og hvor mange uten SF-id
SELECT
    b.bygg_row_id,
    b.externalid                                                        AS bygg_navn,
    SUM(CASE WHEN a.Type__c = 'System'    THEN 1 ELSE 0 END)            AS systemer,
    SUM(CASE WHEN a.Type__c = 'Component' THEN 1 ELSE 0 END)            AS komponenter,
    SUM(CASE WHEN (a.asset_sf_id IS NULL OR TRIM(a.asset_sf_id)='') THEN 1 ELSE 0 END) AS uten_sf_id
FROM tbl_sf_Bygg b
JOIN tbl_sf_asset a ON a.LocationId = b.bygg_sf_id
GROUP BY b.bygg_row_id, b.externalid
ORDER BY komponenter DESC
LIMIT 200;


-- 10) AVHENGIGHETER: avtalelinjer som peker på en asset_sf_id som ikke finnes i local
--     (indikerer at line item henger på en asset local ikke kjenner / evt. slettet)
SELECT COUNT(*) AS lineitems_uten_local_asset
FROM tbl_sf_ContractLineItems li
WHERE li.assetid IS NOT NULL AND TRIM(li.assetid) <> ''
  AND NOT EXISTS (SELECT 1 FROM tbl_sf_asset a WHERE a.asset_sf_id = li.assetid);


-- 11) AVHENGIGHETER: techinfo (attributter) knyttet til en asset local ikke kjenner
SELECT COUNT(*) AS techinfo_uten_local_asset
FROM tbl_Sf_Techinfo t
WHERE t.sf_parent_assetid IS NOT NULL AND TRIM(t.sf_parent_assetid) <> ''
  AND NOT EXISTS (SELECT 1 FROM tbl_sf_asset a WHERE a.asset_sf_id = t.sf_parent_assetid);
