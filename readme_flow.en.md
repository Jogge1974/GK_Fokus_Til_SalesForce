# MigrateFokusToSF – how the migration works

> 🇳🇴 Norsk versjon: [readme_flow.md](readme_flow.md)
>
> A descriptive walkthrough of what the tool actually does, without all the technical detail.
> If you want SQL, API calls and field names, see [readme_details.en.md](readme_details.en.md).
> Overview and setup: [README.md](README.md).

## In short

The tool moves data from GK's legacy line-of-business system **Fokus** (Oracle) into
**Salesforce (ServiceNext)**. Along the way GK's **Data Platform (dP)** is used as the source of
truth, and a local database (SQLite) acts as a staging area so jobs can be re-run without
creating duplicates.

The migration runs in a fixed order because each step builds on the previous one: a contract
can't be created before the customer exists, an asset not before the building exists, and so on.

---

## 1. Customers first (runs daily)

Customers must be in place in Salesforce before anything else can be imported. This job runs
**every day** and creates only the customers that are missing – existing customers are left alone.

The tool fetches active customers from the Data Platform, checks Fokus for whether the customer
has an account manager (KAM) or active contracts, and skips those that have neither (as well as
pure private/employee customers without contracts). For those that should be created, a customer
(Account) is created in Salesforce.

Finally the **Salesforce key is written back to the Data Platform**. After that, the Data
Platform keeps the customer up to date going forward – the tool doesn't need to touch it again.

## 2. Contracts (one by one, per cost center)

Contracts are fetched from Fokus **per cost center**. For each contract the tool:

* **Contact persons:** Creates two contacts – one for building/delivery and one for billing –
  and links them to the customer with the right role.
* **Building:** Creates the building as a location in Salesforce (if it doesn't already exist).
* **The contract:** Creates the contract itself (ServiceContract) and fills in details over
  several passes – contact, business area, payment and invoicing terms, and finally extra values
  such as migration date and price-adjustment index.
* **Relations:** Connects building, contract, contacts and customer so everything hangs together
  in Salesforce.

If one contact fails, the rest doesn't stop – the building and contract are still created.

## 3. Assets

Once the contract is in place, the tool goes through **all buildings in the staging area** and
creates the assets that belong to them. Assets come in two levels:

* **System** – the main installation, linked to the building and the customer.
* **Component** – the parts under each system.

Each asset is matched to the right product in Salesforce. Assets that don't find a matching
product are skipped and reported.

## 4. Contract line items

For each contract, **line items** are created – what is actually to be delivered and invoiced.
Each line is linked to the right asset and building, with quantity and price taken from Fokus.

Note: a line can be created without asset/building if the link is missing at that moment – this
is caught and corrected in step 6.

## 5. Technical info (attributes)

The tool adds **technical information** to the components – e.g. product details and specific
values from Fokus. This is stored as attributes on the component assets in Salesforce.

## 6. Line item validation

A dedicated check job goes through the line items and verifies they point to the right asset and
building. If the link is missing or wrong, it is fixed automatically. This is necessary because
lines (step 4) may have been created without these links.

## 7. Maintenance plans

For buildings/systems the tool creates **maintenance plans** with associated work rules (when and
how often) and which assets are included. Each plan is linked to the right service territory
based on the department.

## 8. Buildings back to the Data Platform

Finally the **buildings are synced back to the Data Platform** – the Salesforce id is added to
the building in dP, just like for customers. From then on dP takes over further updates for
buildings too.

## 9. Projects (per cost center)

Projects are created per cost center, with **work orders (WorkOrder)** and **work order line
items (WOLI)**. The tool fetches projects and work orders from the Data Platform, creates them
in Salesforce with the right service territory, location and price, and fills in any missing
lines.

Here too the keys are sent **back to the Data Platform** – both the Salesforce id and the Unit4
id are added to the project in dP.

---

## The order, briefly

```
1. Customers     → must exist before contracts     (daily, new only)  → key back to dP
2. Contracts     → contacts, building, contract, relations   (per cost center)
3. Assets        → system + components per building
4. Line items    → linked to asset and building
5. Technical info → on the components
6. Validation    → fixes line items missing their link
7. Maintenance   → plans per building/system
8. Building sync → back to dP
9. Projects      → work orders + lines (per cost center)  → back to dP
```

Guiding principle: **the Data Platform is the source of truth**, Salesforce is the target, and
once something is created the key is written back to dP so it takes over further sync.
