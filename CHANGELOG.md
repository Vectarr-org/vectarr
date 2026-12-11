# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Fixed

- The customer project page no longer includes who edited a line. `GET /api/public/projects/{token}` omits `changedBy` (the admin's name or email). That name stays on the admin project payload. Lead time, shipping, customer notes, and option labels that contain an email address, phone number, or web address are rejected on save. If one of those values is already stored, the public payload leaves it out. File links are unchanged.

### Added

- Customer project pages backed by the database. Admins (`Account/AuthInfo` `isVectarrAdmin`, the same check as quote-request admin routes) can create a project, its lines, and per-line options; import or update lines from CSV; and create, rotate, or revoke a private share link. `GET /api/public/projects/{token}` is anonymous and returns only the customer view: name, tax label, line status, what we need from the customer, lead time, shipping, file links, option labels and customer notes, computed USD and INR prices, and recent customer-visible changes. Supplier names, unit costs, cost currency, markup, the exchange rate, and internal notes are not on that response. The share token is 32 random bytes, only its SHA-256 hash is stored, and unknown or revoked tokens answer 404. Poll with `If-None-Match` or `updatedSince`; an unchanged project answers 304. **This release adds an EF Core migration (`AddCustomerProjects`) that must be applied on deploy** with `dotnet ef database update` or by running the migration SQL. No new environment variables.

- Cookie-free first-party funnel counters. `POST /api/metrics/hit` is anonymous and increments a daily aggregate only: page visits bucketed by referrer (`x.com`, `t.co`, `linkedin.com`, `other`, or `none`) and `quotes_started` when a CAD upload or ballpark begins. The table `Metrics.DailyCounts` stores only date, bucket name, and count — no IP addresses, user agents, cookies, identifiers, or URLs. Request bodies are capped at 1,024 bytes and unknown event or referrer values are rejected. `GET /api/metrics/daily` returns those daily totals (timezone America/Chicago) and is limited to Vectarr admins or a `SiteFunnel:ReadKey` sent as the `X-Metrics-Key` header. An empty or missing key never grants access. **This release adds an EF Core migration (`AddSiteFunnelDailyCounts`) that must be applied on deploy** with `dotnet ef database update` or by running the migration SQL. Set `SiteFunnel:ReadKey` in the server's secret settings file; do not put a real key in the repo `appsettings.json`.

- Shop platform fee tiers (config and calculator only; not charged or stored on an order yet) and marketplace contact redaction: buyers see a shop's city and state only, and bidding shops see a buyer's city and state only until an order is accepted. (#3; already on `main`, awaiting deploy)
