# Package uploads for agents

Send a zip of CAD and drawing files, a parts list (`manifest.csv`), and `lots.csv`. Base URL: `https://api.vectarr.com`.

The upload stays **draft** until the buyer or a Vectarr admin publishes it. A saved draft is not on the public library and has no price.

The checked-in OpenAPI subset is `docs/openapi/package-uploads.openapi.json`. The live document is `GET /openapi.json`.

## Auth

Same as bid lots:

- `Authorization: Bearer <jwt>`
- `X-Api-Key: vbk_...` or `Authorization: ApiKey vbk_...`

Do not send the API key as a Bearer token. Create keys with the user JWT at `POST /api/buyer/api-keys`.

## Flow

### 1. Create the upload

`POST /api/package-uploads`

```json
{ "clientReference": "agent-run-1" }
```

`clientReference` is optional. Send `Idempotency-Key` (printable ASCII, at most 200 characters). The same key returns the same upload with `replayed: true`.

Response `201`:

```json
{
  "uploadId": "4f1c2a10-6b4a-4f0e-9c1a-2b7e0d5a9c31",
  "status": "draft",
  "outcome": "pending",
  "title": "Package upload",
  "summary": "Waiting for a zip.",
  "counts": {
    "lotCount": 0,
    "partCount": 0,
    "pieceCount": 0,
    "partFileCount": 0,
    "referenceFileCount": 0,
    "errorCount": 0,
    "warningCount": 0
  },
  "lots": [],
  "bidLotIds": [],
  "publishedAt": null,
  "publishedBy": null
}
```

### 2. Send the zip

`POST /api/package-uploads/{uploadId}/archive`

Multipart field `archive`: one zip.

The zip contains:

- `manifest.csv` (also accepted: `parts.csv`). Columns include `part_number`, `qty`, `material`, `process`, `lot_id`, `file_name`, `file_count`.
- `lots.csv` with `lot_id`, `lot_name`, `kind`, `process`, `part_count`, `piece_count`, `parts`, `folder`, `reference_files`.
- The CAD and drawing files named by the manifest.

Allowed part files: `.step`, `.stp`, `.iges`, `.igs`, `.stl`, `.dxf`, `.pdf`.

If both `manifest.csv` and `manifest.json` are in the zip, the CSV is used. When they list different parts, the validation includes a `manifestConflict` warning.

One file may be named by more than one part or lot. Lot `reference_files` are counted in `referenceFileCount` and are not included in `partFileCount`. A lot with `kind` `finishing`, or a row with `file_count` 0 and no files, does not need CAD. Material may be up to 500 characters.

The response is the validation document. HTTP 200 means the zip was checked. `outcome` says whether it can be published. A second zip on an upload that already has lots is HTTP 409. Create another upload instead.

### 3. Poll status

`GET /api/package-uploads/{uploadId}` is the status page model: `status`, `outcome`, `summary`, `counts`, and one row per lot. Another buyer's id is 404.

`GET /api/package-uploads/{uploadId}/validation` is the same model plus `errors` and `warnings`.

`outcome` is `pending`, `valid`, `validWithWarnings`, or `invalid`.

`status` is `draft` until publish, then `published`.

Counts:

| Field | Meaning |
| --- | --- |
| `lotCount` | Lots in the package |
| `partCount` | Parts |
| `pieceCount` | Sum of quantities |
| `partFileCount` | Part CAD and drawing attachments. A shared file counts once per part. |
| `referenceFileCount` | Lot reference files. Not included in `partFileCount`. |
| `errorCount` | Errors. The package cannot be published. |
| `warningCount` | Warnings. The package can be published. |

Checks:

- Every named file is in the zip (`missingFile` is an error).
- `lots.csv` `part_count`, `piece_count`, and lot rows are compared with the manifest. A mismatch is a warning.
- CSV needs a part number column and a quantity column. Quantity is a whole number from 1 to 100000.
- Material, when set, is letters, numbers, and ordinary punctuation (including `;` and `=`), at most 500 characters.
- Other part text has a length limit: `process_detail` 500, `thickness_mm` 80, `size_mm` 120, `hands` 200, `finish_code` 80, `finish_text` 500, `finish_lot_id` 80. In `lots.csv`: `kind` 80, `process` 120, `folder` 300. Longer values are errors, in a dry run too.
- Extensions outside the allow list are `badExtension` errors.
- A zero-byte file is `emptyFile`. An entry that cannot be inflated is `unreadableFile`.

### 4. Webhook

`upload.validated` is sent to the buyer's webhooks when the zip is checked, including when the package is invalid.

```json
{
  "id": "evt_…",
  "type": "upload.validated",
  "createdAt": "2026-12-11T23:00:00Z",
  "data": {
    "uploadId": "4f1c2a10-6b4a-4f0e-9c1a-2b7e0d5a9c31",
    "outcome": "validWithWarnings",
    "counts": {
      "lotCount": 14,
      "partCount": 228,
      "pieceCount": 575,
      "partFileCount": 606,
      "referenceFileCount": 12,
      "errorCount": 0,
      "warningCount": 2
    },
    "errors": [],
    "warnings": [
      { "severity": "warning", "code": "manifest", "message": "file_count is 99 but 3 part files matched. Lot reference files are not included in that count." }
    ]
  }
}
```

Signature, retries, and URL rules are the same as other buyer webhooks. At most 50 errors and 50 warnings are in the event. The validation endpoint has the full list. `counts` are exact.

### 5. Publish

Nothing is published by the upload itself. Draft lots are not on `GET /api/public/bid-lots`.

`POST /api/package-uploads/{uploadId}/publish` is the buyer. `POST /api/admin/package-uploads/{uploadId}/publish` is a Vectarr admin.

`valid` and `validWithWarnings` can be published. `pending` and `invalid` return HTTP 409. Publishing again returns the same page.

`publishedBy` is `buyer` or `admin`.

## Admin alerts

Any package with at least one error or warning is added to the admin queue. A clean `valid` package is not.

| Method | Path |
| --- | --- |
| GET | `/api/admin/package-upload-alerts?status=open` |
| POST | `/api/admin/package-upload-alerts/{id}/acknowledge` |

These routes require a Vectarr admin JWT.

```json
{
  "alerts": [
    {
      "id": "…",
      "uploadId": "…",
      "ownerIdentityId": 42,
      "outcome": "validWithWarnings",
      "errorCount": 0,
      "warningCount": 2,
      "summary": "14 lots, 228 parts, 575 pieces, 606 part files, 12 lot reference files. Valid with warnings.",
      "status": "open",
      "createdAt": "2026-12-11T23:00:00Z"
    }
  ]
}
```

## Limits

Zip: 500 MB compressed, 2 GB uncompressed, 2000 entries, 150 MB per file. One package can hold 2000 parts and 50 lots. Entry names are never used as filesystem paths.
