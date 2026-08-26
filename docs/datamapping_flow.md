# Datamapping – Fokus/Oracle (Siebel) → Salesforce (ServiceNext)

Källa → bearbetning/matchning → Salesforce-mål, samt beroendekedjan.

> Öppna förhandsvisning i VS Code med **`Ctrl+Shift+V`** (eller högerklicka på fliken → *Open Preview*).

```mermaid
flowchart LR
	%% ---------- KÄLLOR ----------
	subgraph SRC["KÄLLOR"]
		direction TB
		ORA["Oracle / Siebel (Fokus)<br/>SIEBEL.* schema"]
		DP["Data Platform (dP)<br/>Azure API Mgmt"]
	end

	%% ---------- MELLANLAGER ----------
	SQLITE[("SQLite repos_sf.db3<br/>tbl_dP_* / tbl_sf_*<br/>dedup (row-hash), idempotens")]

	%% ---------- BEARBETNING / MATCHNING ----------
	subgraph WASH["BEARBETNING / TVÄTT / MATCHNING"]
		direction TB
		W1["Kunde: filtrera aktiva (paymentStatus=N)<br/>berika m. KAM/kostnadsställe (Oracle)<br/>gating-regler, kategori-/statusmappning"]
		W2["Kontakt: split bygg + faktura<br/>ägaruppslag via KAM → SF User<br/>diff-uppdatering"]
		W3["Bygg: byggkategori NO → SF-kod<br/>dedup mot tbl_sf_Bygg"]
		W4["Avtale: Fag → BusinessSegment<br/>SSB-index → Index, pris-/betalningstyp"]
		W5["Asset: produktmatchning (Product2)<br/>kontouppslag, Condition=TG0"]
		W6["LineItem: produkt+prisbok-matchning<br/>koppla asset + location"]
		W7["Techinfo: matcha AttributeDefinition<br/>filtrera tomma"]
		W8["MaintPlan: RecurrencePattern<br/>WorkType + ServiceTerritory"]
	end

	%% ---------- SALESFORCE MÅL ----------
	subgraph SF["SALESFORCE (ServiceNext) – MÅL"]
		direction TB
		ACC["Account (+ User ägare)"]
		CON["Contact<br/>+ AccountContactRelation"]
		LOC["Location<br/>+ ContactLocation / AssociatedLocation"]
		SC["ServiceContract<br/>+ ServiceContractLocationRelation"]
		AST["Asset (System → Component)"]
		CLI["ContractLineItem"]
		AAT["AssetAttribute<br/>+ AttributeDefinition"]
		MP["MaintenancePlan<br/>+ WorkRule + MaintenanceAsset"]
	end

	%% ---------- REGISTER / UPPSLAG ----------
	subgraph LOOK["REGISTER / UPPSLAG"]
		direction TB
		P2["Product2 (tbl_sf_Product2)"]
		PBE["PricebookEntry"]
		ADEF["AttributeDefinition"]
		EMP["dP Employee → SF User"]
		ST["ServiceTerritory / appsettings.json"]
	end

	%% ---------- FLÖDEN: KÄLLA -> WASH -> MÅL ----------
	DP -->|kund master + adress| W1
	ORA -->|KAM/kostn/status| W1
	W1 --> ACC
	ACC -.->|skriv SF-nyckel tillbaka| DP

	ORA -->|contact_* / billing_*| W2 --> CON
	ORA -->|S_ADDR_PER bygg| W3 --> LOC
	ORA -->|S_DOC_AGREE avtal| W4 --> SC
	ORA -->|S_ASSET system/komp| W5 --> AST
	ORA -->|S_AGREE_ITEM linjer| W6 --> CLI
	ORA -->|S_PROD_INT teknisk info| W7 --> AAT
	ORA -->|S_PM_PLNITM planer| W8 --> MP

	%% ---------- UPPSLAG ----------
	EMP -.-> W2
	P2 -.-> W5
	P2 -.-> W6
	PBE -.-> W6
	ADEF -.-> W7
	ST -.-> W8

	%% ---------- MELLANLAGER ----------
	WASH <--> SQLITE

	%% ---------- BEROENDEKEDJA (mål -> mål) ----------
	ACC ==>|konto måste finnas| CON
	CON ==> LOC ==> SC
	SC ==>|avtal+bygg| AST
	AST ==> CLI
	CLI ==> AAT
	AAT ==> MP

	%% ---------- STIL ----------
	classDef src fill:#DAE5CD,stroke:#50B948,color:#1b3d16;
	classDef wash fill:#B6E4E5,stroke:#009CA6,color:#053b3f;
	classDef sf fill:#BADAFB,stroke:#009DEA,color:#053a5c;
	classDef look fill:#E0E1DD,stroke:#8B8D8E,color:#333;
	classDef store fill:#DFD1A7,stroke:#B9975B,color:#3d2f10;

	class ORA,DP src;
	class W1,W2,W3,W4,W5,W6,W7,W8 wash;
	class ACC,CON,LOC,SC,AST,CLI,AAT,MP sf;
	class P2,PBE,ADEF,EMP,ST look;
	class SQLITE store;
```
