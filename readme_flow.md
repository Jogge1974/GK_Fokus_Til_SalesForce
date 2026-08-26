# MigrateFokusToSF – slik fungerer migreringen

> 🇬🇧 English version: [readme_flow.en.md](readme_flow.en.md)
>
> En beskrivende gjennomgang av hva verktøyet faktisk gjør, uten alle de tekniske detaljene.
> Vil du ha SQL, API-kall og feltnavn, se [readme_details.md](readme_details.md). Oversikt og
> oppsett: [README.no.md](README.no.md).

## Kort fortalt

Verktøyet flytter data fra GKs gamle fagsystem **Fokus** (Oracle) over til **Salesforce
(ServiceNext)**. Underveis brukes GKs **Data Platform (dP)** som fasit, og en lokal database
(SQLite) som mellomlager slik at jobbene kan kjøres på nytt uten å lage dubletter.

Migreringen skjer i en fast rekkefølge fordi hvert steg bygger på det forrige: en avtale kan
ikke opprettes før kunden finnes, et anlegg ikke før bygget finnes, og så videre.

---

## 1. Kunder først (kjøres daglig)

Kundene må være på plass i Salesforce før noe annet kan importeres. Derfor kjøres denne jobben
**hver dag** og oppretter kun de kundene som mangler – eksisterende kunder røres ikke.

Verktøyet henter aktive kunder fra dataplattformen, sjekker mot Fokus om kunden har en
kundeansvarlig (KAM) eller aktive avtaler, og dropper de som verken har det (samt rene privat-/
ansattkunder uten avtaler). For de som skal opprettes, lages en kunde (Account) i Salesforce.

Til slutt skrives **Salesforce-nøkkelen tilbake til dataplattformen**. Etter det er det
dataplattformen som holder kunden oppdatert videre – verktøyet trenger ikke røre den igjen.

## 2. Avtaler (én og én, pr. koststed)

Avtaler hentes fra Fokus **pr. koststed**. For hver avtale gjør verktøyet følgende:

* **Kontaktpersoner:** Oppretter to kontakter – én for bygg/leveranse og én for faktura – og
  knytter dem til kunden med riktig rolle.
* **Bygg:** Oppretter bygget som en lokasjon i Salesforce (hvis det ikke finnes fra før).
* **Avtalen:** Oppretter selve avtalen (ServiceContract) og fyller på med detaljer i flere
  runder – kontaktperson, fagområde, betalings- og faktureringsvilkår, og til slutt ekstra
  verdier som migreringsdato og prisjusteringsindeks.
* **Relasjoner:** Kobler sammen bygg, avtale, kontaktpersoner og kunde slik at alt henger
  sammen i Salesforce.

Hvis én kontakt feiler, stopper ikke resten – bygg og avtale opprettes likevel.

## 3. Anlegg (Assets)

Når avtalen er på plass, går verktøyet gjennom **alle bygg i mellomlageret** og oppretter
anleggene som hører til. Anleggene er i to nivåer:

* **System** – hovedanlegget, knyttet til bygget og kunden.
* **Komponent** – delene under hvert system.

Hvert anlegg kobles mot riktig produkt i Salesforce. Anlegg som ikke finner et matchende
produkt, hoppes over og rapporteres.

## 4. Avtalelinjer (Contract Line Items)

For hver avtale lages **avtalelinjer** – det som faktisk skal leveres og faktureres. Hver linje
knyttes til riktig anlegg og bygg, med antall og pris hentet fra Fokus.

Merk: en linje kan bli opprettet uten anlegg/bygg hvis koblingen mangler der og da – dette
fanges opp og rettes i steg 6.

## 5. Teknisk info (attributter)

Verktøyet legger **teknisk informasjon** på komponentene – f.eks. produktdetaljer og spesifikke
verdier fra Fokus. Dette lagres som attributter på komponent-anleggene i Salesforce.

## 6. Kontroll av avtalelinjer

En egen kontrolljobb går gjennom avtalelinjene og sjekker at de peker på riktig anlegg og bygg.
Mangler eller avviker koblingen, rettes den automatisk. Dette er nødvendig fordi linjer (steg 4)
kan ha blitt opprettet uten disse koblingene.

## 7. Vedlikeholdsplaner

For bygg/system oppretter verktøyet **vedlikeholdsplaner** med tilhørende arbeidsregler (når og
hvor ofte) og hvilke anlegg som inngår. Hver plan knyttes til riktig serviceområde
(ServiceTerritory) basert på avdeling.

## 8. Bygg tilbake til dataplattformen

Til slutt synkroniseres **byggene tilbake til dataplattformen** – Salesforce-id-en legges på
bygget i dP, på samme måte som for kundene. Dermed overtar dP videre oppdatering også for bygg.

## 9. Prosjekter (pr. koststed)

Prosjekter opprettes pr. koststed, med **arbeidsordrer (WorkOrder)** og **arbeidsordrelinjer
(WOLI)**. Verktøyet henter prosjekter og arbeidsordrer fra dataplattformen, oppretter dem i
Salesforce med riktig serviceområde, lokasjon og pris, og fyller inn manglende linjer.

Også her sendes nøklene **tilbake til dataplattformen** – både Salesforce-id og Unit4-id legges
på prosjektet i dP.

---

## Rekkefølgen, kort

```
1. Kunder        → må finnes før avtaler        (daglig, kun nye)  → nøkkel tilbake til dP
2. Avtaler       → kontakter, bygg, avtale, relasjoner   (pr. koststed)
3. Anlegg        → system + komponenter pr. bygg
4. Avtalelinjer  → knyttet til anlegg og bygg
5. Teknisk info  → på komponentene
6. Kontroll      → retter avtalelinjer som mangler kobling
7. Vedlikehold   → planer pr. bygg/system
8. Bygg-synk     → tilbake til dP
9. Prosjekter    → arbeidsordrer + linjer (pr. koststed)  → tilbake til dP
```

Gjennomgående prinsipp: **dataplattformen er fasit**, Salesforce er målet, og når noe er
opprettet skrives nøkkelen tilbake til dP slik at den overtar videre synk.
