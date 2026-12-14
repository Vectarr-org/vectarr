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

A Vectarr admin can upload parts for a client on the admin's own account and then move them. These routes need a Vectarr admin JWT. An API key does not work.

- `GET /api/admin/bid-lots?accountId=7` lists the lots and parts on an account. Without `accountId` it is the admin's own.
- `GET /api/admin/bid-lots/accounts?search=cart` finds accounts by name, email, or company.
- `POST /api/admin/bid-lots/transfer` with `{ "fromAccountId": 1, "toAccountId": 7, "partIds": ["..."] }` moves every part, or none (409 with the reason).

A lot moves whole when all of its parts are named. Otherwise the named parts go to a copy of the lot on the new account, with the same `clientReference`, and the lot's reference files are on both. Moving the rest later joins them to that copy. Lots in a project, lots that are not open, and awarded parts cannot move. Moving never publishes or unpublishes a part.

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

A manufactured part with no file is a warning, not an error. A finishing lot (`kind` `finishing`, or `file_count` 0 and no files listed) may omit CAD and does not warn. Extra files are `unmatchedFile` warnings. A named file that is missing is an error. One file may be listed on several parts or lots. Lot reference files are counted apart from part files. Material may be up to 500 characters. If the zip contains both a CSV manifest and a JSON manifest, the CSV is used. When they disagree, the report includes `manifestConflict`.

For the draft package flow (create an upload, send the zip, poll status, read validation, then publish), see `docs/agents/package-uploads.md`.

Zip limits: 500 MB compressed, 2 GB uncompressed, 2000 entries, 150 MB per file. Entry names are never used as filesystem paths.

## Read status

`GET /api/bid-lots` and `GET /api/bid-lots/{id}` are scoped to the signed-in buyer. Another buyer's id is 404. Send `If-None-Match` or `updatedSince` to get 304 when nothing changed. The response `ETag` is weak.

The buyer payload includes part files, ship-to (city, state, postal code, country), and bids. A bid's `amount` is the buyer price. It also shows currency, lead time, notes, and status. It does not show the supplier name or workshop. The shop's own bid response shows the price that shop submitted. `estimatedShipping` is unchanged.

`POST /api/bid-lots/{id}/cancel` cancels the lot.

## Deadline

Optional UTC bid deadline on the lot and on each part. A part uses its own deadline when set, otherwise the lot deadline.

JSON: `"bidDeadline": "2026-12-31"` or a full ISO date-time. A date with no time means 23:59:59 UTC that day.

CSV column: `bid_deadline` (aliases `deadline`).

`POST /api/bid-lots/{lotId}/deadline` with `{ "bidDeadline": "2026-12-31" }` sets or extends it. `null` clears it. The same body field works on create.

The public library and `GET` workshop available jobs omit items whose deadline is in the past. `GET /api/public/bid-lots/{partId}` still returns a past-deadline part so a client can read it; the list does not.

## Webhooks

`POST /api/buyer/webhooks` with `{ "url": "https://example.com/hooks/vectarr", "apiKeyId": null }`.

The response includes `secret` once (`whsec_...`). It is stored so Vectarr can sign deliveries. List and delivery log do not return it. `apiKeyId` is optional and records which key the hook belongs to. Omit it for an account-wide hook.

Private, loopback, link-local, and metadata addresses are rejected, including a public name that resolves to one of those. Redirects are not followed.

Events: `bid.received`, `bid.accepted`, `bid.declined`, `lot.status_changed`, `lot.deadline_passed`, `upload.validated`, and `webhook.ping`. `bid.received` and `bid.declined` send the buyer price. They do not include the shop name.

Each POST has `X-Vectarr-Signature: t=<unix seconds>,v1=<hex>` and `X-Vectarr-Timestamp`. `v1` is HMAC-SHA256 of `{t}.{raw body}` using the secret. Reject timestamps more than 5 minutes off.

Failed deliveries retry after 1 minute, 5 minutes, 30 minutes, and 2 hours, then stop. `GET /api/buyer/webhooks/{id}/deliveries` is the log. `POST /api/buyer/webhooks/{id}/ping` sends a test event immediately. `POST /api/buyer/webhooks/{id}/revoke` disables the hook.

A buyer accepts a bid with `POST /api/bid-lots/{lotId}/parts/{partId}/bids/{bidId}/accept`. An admin records a received bid with `POST /api/admin/bid-lots/{lotId}/parts/{partId}/bids` and `{ "amount": 40, "currency": "usd", "leadTimeDays": 12, "estimatedShipping": 15, "notes": "Quoted as drawn" }`. That payload does not include a supplier name.

`amount` is the price. `leadTimeDays` is the lead time. `estimatedShipping` is the shop's estimated shipping and is display only. It is not added to `amount`, charged totals, checkout, or `dueToday`. Null is allowed. A shop account, or an API key whose owner is a shop, sends the same fields on `POST /api/bid-lots/parts/{partId}/bids` and `PUT /api/bid-lots/parts/{partId}/bids/{bidId}`. `POST .../bids/{bidId}/withdraw` withdraws that shop's own bid. A buyer account or a buyer API key gets 403 `shop_required`. The response is only that shop's bids plus the public part card (city, state, country). It does not include other shops' prices, the buyer's postal code, or anyone's identity. The buyer's own lot read still lists every bid amount, with no shop name or workshop id. `leadDays` is still accepted on write and is the same number as `leadTimeDays`.

On a classic job bid, estimated shipping is the existing `Bid.Shipping` column, returned as `estimatedShipping`. That column is not recalculated and is not added into the price.

## Email

`BidNotifications:EmailEnabled` defaults to false. When it is false, no "new bid on your part" email is sent. Do not turn it on in this repo. The message uses the existing SMTP2Go sender and does not include the shop name.

## Part questions

Anyone can read questions on a published part. An unpublished part is 404 for questions and for the timeline.

`GET /api/public/bid-lots/{partId}/questions` supports `If-None-Match` and `updatedSince`.

```json
{
  "questions": [
    {
      "id": "6d5b2a14-1c0e-4a3b-9f21-0c5b6a7d8e90",
      "author": "Shop 1",
      "body": "What tolerance is required?",
      "hiddenByModerator": false,
      "createdAt": "2026-12-11T12:00:00Z",
      "updatedAt": "2026-12-11T12:00:00Z",
      "answer": {
        "author": "Buyer",
        "body": "Plus or minus 0.1 mm.",
        "hiddenByModerator": false,
        "createdAt": "2026-12-11T12:10:00Z",
        "updatedAt": "2026-12-11T12:10:00Z"
      }
    }
  ]
}
```

`author` is `Shop 1`, `Shop 2`, and so on. The number is stable for that shop on that part. It is never the shop name. Answers are always `Buyer`, never a person or company name.

`POST /api/bid-lots/parts/{partId}/questions` with `{ "body": "What tolerance is required?" }` is a shop JWT or a shop API key. The buyer who owns the part cannot ask. A non-shop account is refused.

`POST /api/bid-lots/parts/{partId}/questions/{questionId}` edits that shop's question. The previous wording stays in the timeline.

`POST /api/bid-lots/parts/{partId}/questions/{questionId}/answer` with `{ "body": "Plus or minus 0.1 mm." }` is the owning buyer, by JWT or API key. Posting again edits the answer. Anyone else gets 403.

`POST /api/bid-lots/parts/{partId}/questions/{questionId}/report` flags a message. `POST /api/admin/bid-lots/questions/{questionId}/hide` hides it. The public body becomes null and `hiddenByModerator` is true. Users cannot delete a question or an answer.

The limit is 2000 characters and 30 new questions or answers per account each hour, on top of the 120 requests per minute limiter. Contact details are not masked. They are held for review. See the policy below.

## Off-platform contact

`GET /api/public/contact-policy` is anonymous and returns the rule plus the error codes.

Do not put phone numbers, email addresses, links, or messaging handles (WhatsApp, Telegram, WeChat, Instagram, LinkedIn, Skype, `@handles`, or "call me" / "text me" / "reach me at") in lot or part names, descriptions, requirements, notes, manifest free-text columns, questions, answers, bid notes, or messages. This applies to JWT and API-key callers.

A match does not ban the account. It creates a flag and holds that text. Public readers do not see it. The author sees `reviewStatus: "underReview"`. A published part whose own text is held is left off the public list until an admin clears the flag. Questions on a published part stay listed, with `body: null`, until cleared.

Repeated hits are counted on the flag as `authorHitCount`.

A banned account or a banned API key gets **403** `{ "code": "account_banned", "message": "..." }` on create/upload, questions, answers, bids, and messages. A banned key never works again. Banning a user disables all of that user's keys. Their already published parts stay on the public list, and Q&A there is read-only. Pending bids are marked withdrawn. Awarded bids and charged totals are left as they are.

| Method | Path | Body |
| --- | --- | --- |
| GET | `/api/admin/contact-flags?status=open&contentType=question&authorIdentityId=1` | |
| GET | `/api/admin/contact-flags/{id}` | full text and match offsets |
| POST | `/api/admin/contact-flags/{id}/clear` | `{ "reason": "..." }` publishes the content |
| POST | `/api/admin/contact-flags/{id}/remove` | `{ "reason": "..." }` takes the content down |
| POST | `/api/admin/accounts/{identityId}/ban` | `{ "reason": "..." }` |
| POST | `/api/admin/accounts/{identityId}/unban` | `{ "reason": "..." }` |
| POST | `/api/admin/api-keys/{id}/ban` | `{ "reason": "..." }` |
| POST | `/api/admin/api-keys/{id}/unban` | `{ "reason": "..." }` |
| GET | `/api/admin/moderation-audits` | admin, action, reason, timestamp |

These routes require a Vectarr admin JWT. Anyone else gets 403. A missing reason is 400 `reason_required`.

Flag list item:

```json
{
  "id": "<flag-uuid>",
  "contentType": "question",
  "contentId": "<question-uuid>",
  "authorIdentityId": 42,
  "apiKeyId": null,
  "status": "open",
  "patterns": ["email"],
  "snippet": "Email me at shop@example.com",
  "createdAt": "2026-12-11T12:00:00Z",
  "authorHitCount": 2
}
```

Flag detail adds `fullText` and `matches`: `[{ "pattern": "email", "start": 12, "length": 17 }]`.

`GET /api/public/bid-lots/{partId}/timeline` is the ordered history: `partPublished`, `questionAsked`, `questionEdited`, `answerPosted`, `answerEdited`, `partDetailsChanged`, `deadlineChanged`, `bidReceived` (with `bidCount`), `awarded`, and `contentHidden`. Edits include `priorBody`.

A new question sends webhook `qa.question_posted` to the buyer. A new or edited answer sends `qa.answer_posted` to shops that asked a question on that part or have a bid recorded on it. Payloads use the public labels only.

## Not in this API

Shop bidding UI is still a later change. The admin record-bid route is the write path that fires `bid.received` until shops post bids themselves.

Whole-product bids, split lots, and package awards are on buyer projects (`docs/agents/buyer-projects.md`).

Classic jobs now have their own ship-to. Shops see `shipToCity`, `shipToState`, and `shipToCountry` on the job. They do not see `shipToPostalCode` or the buyer's company name on that payload. A paid quote request copies its checkout address onto the linked job. Otherwise a new job copies the profile, and a blank job still falls back to the profile city, state, and country when it is read.
