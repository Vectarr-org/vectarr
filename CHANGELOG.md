# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Changed

- `GET` workshop available jobs stays open to other shops after the first pending bid. A job leaves that list when it has an accepted bid, a winning bid, or is no longer published. There is still no bidding deadline on a job.
- `POST /api/File/UploadImage` requires the same signed-in JWT as the rest of the API, allows images, PDF, and CAD (STEP, IGES, STL, DXF, DWG), and rejects files over 30 MB.
- Material, process, and finish lists now include PP, PMMA, PC, POM, wire forming, tube cutting, tube coping, tube bending, zinc plating, and conversion coat. Existing enum numbers are unchanged. Bid-lot manifests still accept free-text process values such as CNC, tube, wire, and sheet.

### Added

- Buyer bid lots. `POST /api/bid-lots` and `POST /api/bid-lots/bulk` accept a JSON manifest or a zip (`manifest.csv` / `manifest.json` plus part files, optional `lots.csv`) and group parts into lots. Matching is by relative path or unique file name, with a validation report and `dryRun`. Buyer API keys (`X-Api-Key` or `Authorization: ApiKey`) are stored as a SHA-256 hash and work on the bid-lot routes beside a JWT. `Idempotency-Key` and `clientReference` / `lot_id` make retries safe. Owners read lot and part status with `ETag` / `updatedSince`. Buyer bid JSON omits supplier, workshop, unit cost, and markup. Anonymous `GET /api/public/bid-lots` lists one card per open part, and only after a Vectarr admin publishes the lot (`POST /api/admin/bid-lots/{id}/publish`). The card is `{ id, name, partNumber, process, processKind, material, quantity, city, state, country, status }` with no customer, shop, postal code, or price. `GET /openapi.json` on the API serves the OpenAPI document. Buyer and public bid-lot routes are limited to 120 requests per minute. **Apply EF Core migration `AddBidLots` on deploy.** Webhooks are not included; poll with `ETag`.

- Cookie-free first-party funnel counters. `POST /api/metrics/hit` is anonymous and increments a daily aggregate only: page visits bucketed by referrer (`x.com`, `t.co`, `linkedin.com`, `other`, or `none`) and `quotes_started` when a CAD upload or ballpark begins. The table `Metrics.DailyCounts` stores only date, bucket name, and count — no IP addresses, user agents, cookies, identifiers, or URLs. Request bodies are capped at 1,024 bytes and unknown event or referrer values are rejected. `GET /api/metrics/daily` returns those daily totals (timezone America/Chicago) and is limited to Vectarr admins or a `SiteFunnel:ReadKey` sent as the `X-Metrics-Key` header. An empty or missing key never grants access. **This release adds an EF Core migration (`AddSiteFunnelDailyCounts`) that must be applied on deploy** with `dotnet ef database update` or by running the migration SQL. Set `SiteFunnel:ReadKey` in the server's secret settings file; do not put a real key in the repo `appsettings.json`.

- Shop platform fee tiers (config and calculator only; not charged or stored on an order yet) and marketplace contact redaction: buyers see a shop's city and state only, and bidding shops see a buyer's city and state only until an order is accepted. (#3; already on `main`, awaiting deploy)
