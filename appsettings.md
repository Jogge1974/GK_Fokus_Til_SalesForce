# appsettings.json – feltbeskrivelse

Konfigurasjonen leses av `AppConfig`-modulen fra `appsettings.json` i kjøremappen
(`AppContext.BaseDirectory`). Fila er **gitignored** (inneholder hemmeligheter) – bruk
`appsettings.example.json` som mal. Alle seksjoner under.

---

## `Oracle`
Tilkobling til Fokus/Siebel (Oracle). Bygger TNS `DataSource` fra Host/Port/ServiceName.

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `Host` | string | Oracle-server (f.eks. `gkoracle05.gk.no`) |
| `Port` | int | Lytteport (standard `1521`) |
| `ServiceName` | string | Oracle service name (f.eks. `SIEB9P20`) |
| `Username` | string | DB-bruker |
| `Password` | string | DB-passord |
| `ConnectionTimeout` | int | Timeout i sekunder (standard `60`) |
| `Pooling` | bool | Connection pooling av/på (standard `false`) |
| `ValidateConnection` | bool | Valider tilkobling ved åpning (standard `true`) |

## `Sqlite`
Lokal staging-database (repos). Miljø velges med `env`-parameter (`TEST`/`PROD`).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `TestDbPath` | string | Sti til test-db (`repos_sf.db3`) |
| `ProdDbPath` | string | Sti til prod-db (`repos_sf_prod.db3`), brukt av bl.a. Prod2Test |

## `Report`
| Felt | Type | Beskrivelse |
|------|------|-------------|
| `Path` | string | Mappe for CSV-/jobbrapporter (ExpiredKam, FailedCreate, FailedSync, CreatedCustomers, m.fl.). Standard `report` hvis mangler. |

## `Techvask`
Asset-mapping (Techvask-jobben).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `MapWrite` | bool | `true` = skriv mapping til `tbl_sf_asset`; `false` = dry-run |
| `DebugBygg` | string | Kjør kun ett bygg (`bygg_row_id`) for debug, eller `""` for alle |

## `Kunde`
Kunde-synk (UpdateDPAccounts).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `MaxRows` | int | Maks antall kunder å behandle (test). `0` = alle. Ved verdi > 0 stopper loopen etter N kunder. |
| `DebugReskontro` | string | Reskontronr som feilsøkes isolert: kjører **kun** disse kundene og logger i detalj (om de er i køen + paymentStatus, hvilke steg de tar, eier-fallback-kilde og PASS 2-beslutningen). Flere kan angis kommaseparert, f.eks. `"22222,2224,42223"`. `""` = av (kjører alle). |

## `Azure`
Entra ID / OAuth-tenant. `AzureTokenUrl` bygges som `https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token`.

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `TenantId` | string | Entra ID tenant-ID (GUID) |

## `Salesforce`
Asset-eier per miljø (Techvask).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `AssetOwnerTest` | string | Salesforce OwnerId for assets i TEST |
| `AssetOwnerProd` | string | Salesforce OwnerId for assets i PROD |

## `SalesforceTokenProd`
Client-credentials for prod-SF-token (`GetSalesforceTokenProd`). Token-URL bygges fra `Azure:TenantId`.
Tokenet caches i minnet i ~50 min (fornyes automatisk).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `ClientId` | string | App-registreringens client id (GUID) |
| `ClientSecret` | string | Client secret (**hemmelig** – roter ved lekkasje) |
| `Scope` | string | OAuth-scope, f.eks. `api://<app-id>/.default` |
| `Cookie` | string | Valgfri cookie-header (kan være tom `""`) |

## `OAuthScopes`
Navngitte OAuth-scopes (slås opp med `OAuthScope(name)`).

| Felt | Type | Beskrivelse |
|------|------|-------------|
| `WorkOrder` | string | Scope for WorkOrder-API (`api://<app-id>/.default`) |
| `Building` | string | Scope for Building-API (`api://<app-id>/.default`) |

## `ServiceTerritories`
Service-territorie-ID per avdeling og miljø. Slås opp med `ServiceTerritoryId(department, env)`;
foretrekker miljø-spesifikk verdi, faller tilbake til den andre om den mangler.

```json
"ServiceTerritories": {
  "20019": { "Prod": "0HhSh00000006jlKAA" },
  "20116": { "Test": "0Hhba0000003xQ9CAI", "Prod": "0HhSh0000000fSzKAI" }
}
```

| Nøkkel | Beskrivelse |
|--------|-------------|
| `<avdelingsnr>` | Objekt med `Test` og/eller `Prod` → Salesforce ServiceTerritory-ID |

---

## Merk
- `appsettings.json` følger **ikke** med i git (gitignored). Ved ny maskin: kopier fra `appsettings.example.json` og fyll inn ekte verdier.
- Hemmeligheter (`Oracle:Password`, `SalesforceTokenProd:ClientSecret`) skal aldri committes.
