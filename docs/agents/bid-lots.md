# Bid lots for agents

Post a multi-part request for quote, then read status. Base URL: `https://api.vectarr.com`.

This API is for buyers and for the public library. It does not change instant-quote prices, checkout, `Bid.Shipping`, or rate cards. A saved lot has no price until a real bid is recorded later. Nothing here invents a price.

The live OpenAPI document is `GET /openapi.json` (also `/swagger/v1/swagger.json`). `https://vectarr.com/openapi.json` is the Angular app, not this API. A bid-lot subset with examples is checked in at `docs/openapi/bid-lots.openapi.json`.

## Auth

Buyer routes accept either:

- `Authorization: Bearer <jwt>` for a signed-in user
- `X-Api-Key: vbk_...` or `Authorization: ApiKey vbk_...`

Do not send the API key as a Bearer token. Bearer is only the JWT.

Create, list, and revoke keys with the user JWT only. `POST /api/buyer/api-keys` with `{ "name": "quoting agent" }` returns `secret` once. Only the SHA-256 hash is stored. A key cannot create another key. Revoke with `POST /api/buyer/api-keys/{id}/revoke`.

The public library needs no auth.

Buyer and key routes are limited to 120 requests per minute per API key, user, or IP address. A 429 body is `{ "message": "..." }` and may include `Retry-After`.

## Public library

`GET /api/public/bid-lots` is anonymous. It returns one card per part on a lot a Vectarr admin has published, and only while that part is still open:

```json
{
  "lots": [
    {
      "id": "8f5c1c2e-6b4a-4f0e-9c1a-2b7e0d5a9c31",
      "name": "Hub",
      "partNumber": "MC-048",
      "process": "CNC",
      "processKind": "cnc",
      "material": "6061-T6",
      "quantity": 10,
      "city": "Austin",
      "state": "TX",
      "country": "US",
      "status": "open"
    }
  ]
}
```

`id` is the part id (a UUID string). `GET /api/public/bid-lots/{id}` returns that same object. The lot id is not a public card id. Unknown or unpublished ids are 404.

`processKind` is `cnc`, `print`, `tube`, `wire`, `sheet`, or `other`. The current machining library maps `print` to `3d-print` and maps `tube`, `wire`, and `sheet` to `other` until its parser is extended.

There is no customer, shop, postal code, street, cost, markup, or price on this response. Postal code is stored and is visible to the owning buyer on the authenticated lot.

A buyer upload is not public. An admin publishes it with `POST /api/admin/bid-lots/{lotId}/publish` (JWT, Vectarr admin). `unpublish` removes it from the library.

## Create a lot

`POST /api/bid-lots` with a JSON manifest, or `POST /api/bid-lots/bulk` with either:

- multipart field `archive`: a zip containing `manifest.csv` or `manifest.json` (also `parts.csv` / `bom.csv`) and the part files, plus optional `lots.csv`
- multipart field `manifest` plus repeated `files`

`POST /api/bid-lots/validate` is the same as bulk with `dryRun=true`. Dry runs do not save. A dry run is HTTP 200 and `valid` is true or false. A real upload with errors is HTTP 422 and saves nothing. Created is HTTP 201. An identical retry is HTTP 200 with `replayed: true`.

Send `Idempotency-Key` (printable ASCII, at most 200 characters) so a retry of the same body returns the same lots. The same key with a different body is HTTP 409. `clientReference` on a JSON lot, or `lot_id` on a CSV row, is the same idea per lot.

Templates: `GET /api/bid-lots/manifest-template.csv` and `GET /api/bid-lots/manifest-template.json`. Samples live in `docs/bid-lots/`.

### Manifest

CSV or JSON. Part numbers are unique inside a lot. Quantity is a whole number from 1 to 100000. One upload can hold 2000 parts and 50 lots. A bad row rejects the whole upload.

The shop column set is accepted. Unknown columns are copied into the part notes and are not errors. `file_name`, `step_files`, `dxf_files`, and `pdf_files` are `;`-separated relative paths (`lots/LOT-04_example/MC-048/MC-048_a.step`). Paths are matched to zip entries by full relative path, or by file name when that name is unique. `..` and absolute paths are rejected. Allowed part files: `.step`, `.stp`, `.iges`, `.igs`, `.stl`, `.dxf`, `.pdf`.

`lots.csv` columns: `lot_id,lot_name,kind,process,part_count,piece_count,parts,folder,reference_files`. Reference files are attached to the lot. `process` is free text (`CNC`, `tube`, `wire`, `sheet`, and the rest). Requirements may be quoted multi-line text.

A part with no file is a warning, not an error, so a finish-only row can be posted. Extra files are `unmatchedFile` warnings. A named file that is missing is an error.

Zip limits: 500 MB compressed, 2 GB uncompressed, 2000 entries, 150 MB per file. Entry names are never used as filesystem paths.

## Read status

`GET /api/bid-lots` and `GET /api/bid-lots/{id}` are scoped to the signed-in buyer. Another buyer's id is 404. Send `If-None-Match` or `updatedSince` to get 304 when nothing changed. The response `ETag` is weak.

The buyer payload includes part files, ship-to (city, state, postal code, country), and bids. A bid shows amount, currency, lead days, notes, and status. It does not show supplier name, workshop, unit cost, or markup.

`POST /api/bid-lots/{id}/cancel` cancels the lot.

## Not in this API

Webhooks are not implemented. A signed webhook needs a delivery queue, retries, and a secret stored only as a hash. Poll with `If-None-Match` or `updatedSince`. TODO: add webhooks when that can be done without a new paid service.

Shops do not submit bids on these lots yet. The buyer `bids` array stays empty until a later write path records one. That write must keep supplier identity and markup off the buyer and public JSON.

Classic workshop jobs still have no ship-to of their own. Shops bidding on a job still see the posting account's city and state. A published bid-lot part shows the lot or part ship-to instead. Jobs stay on the available-jobs list after the first pending bid and leave when a bid is accepted or the job is no longer published. Jobs have no bidding deadline column.
