# Buyer projects for agents

A project is one product: the buyer's bid lots and parts, grouped so a shop can bid a lot, a part, or the whole package. Base URL: `https://api.vectarr.com`.

This does not change instant-quote checkout, `dueToday`, `Bid.Shipping`, or rate cards. A shop submits a price. The buyer, comparison, orders, and buyer webhooks show the buyer price for that bid. `estimatedShipping` is copied through unchanged and is not part of the buyer price. On an order it is charged at cost. The shop reads back the price it submitted. The supplier's name, city, and state are not on buyer responses. The label stays `Supplier A`, `Supplier B`, and so on.

The live OpenAPI document is `GET /openapi.json` on the API host. A subset with examples is `docs/openapi/buyer-projects.openapi.json`.

## How this relates to customer projects (PR #5)

Keep them as two concepts.

| | Buyer project (this API) | Customer project (PR #5) |
| --- | --- | --- |
| Who owns it | The buyer | A Vectarr admin |
| What it is | A marketplace RFQ for a whole BOM | An admin-priced BOM with markup |
| Price | The buyer price for a shop bid | An admin-priced quote in USD and INR |
| Who sees it | The owning buyer, and shops after an admin publishes it | Anyone with the share token |

The customer page for a marketplace job is `GET /api/projects/{id}` and `GET /api/projects/{id}/status` on this API. Do not serve that page from the public customer-project payload. That payload is a separate admin-priced quote.

A later link, after PR #5 merges, can store an optional id on each side when Vectarr takes a buyer project in-house as a managed quote. There is no foreign key today, because that table is not on this branch. Do not merge the two tables. Markup and supplier cost stay off this API.

## Auth

Buyer routes accept a JWT or a buyer API key, same as bid lots:

- `Authorization: Bearer <jwt>`
- `X-Api-Key: vbk_...` or `Authorization: ApiKey vbk_...`

Do not send the API key as a Bearer token. Keys are created with `POST /api/buyer/api-keys`.

Shop and admin routes are JWT only. A shop call requires a workshop account. Another buyer's project is 404. A shop reading an unpublished project is 404.

Rate limit on buyer and shop routes: 120 requests per minute. A 429 body is `{ "message": "..." }`.

## Build a project from lots

1. `POST /api/bid-lots` or `POST /api/bid-lots/bulk` to save the BOM. That API is unchanged.
2. `POST /api/projects` with the lot ids the buyer owns.

```json
{
  "name": "Example assembly",
  "clientReference": "PRJ-1",
  "notes": "Ship the machined parts together",
  "currency": "usd",
  "allowSplitBidding": true,
  "offerWholePackage": true,
  "lotIds": ["0c5d1a2e-1111-4222-8333-444455556666"]
}
```

`currency` is 3 to 8 letters. Bids in another currency are rejected. Prices are not converted.

`clientReference` is unique per buyer. A second project with the same value is 409.

`offerWholePackage: true` creates one package named `Whole package` with `kind: "whole"`. That package always means every lot currently on the project.

Created is 201 and returns the project. A lot already on a project is 400. A lot the buyer does not own is 404.

`POST /api/projects/{id}/lots` with `{ "lotIds": ["..."] }` attaches more lots.

### Regroup parts

`POST /api/projects/{id}/parts/move`

```json
{ "partIds": ["..."], "newLot": { "name": "Sheet metal", "process": "sheet", "splitBidding": true } }
```

or `{ "partIds": ["..."], "targetLotId": "..." }`. Send one of `targetLotId` or `newLot`. Part numbers must stay unique in the destination lot. An awarded part cannot be moved. The response is the project.

`PUT /api/projects/{id}/lots/{lotId}` with `{ "splitBidding": false }` closes that lot to per-lot and per-part bids. Package bids can still include it. The project flag `allowSplitBidding` has to be true before a lot can be opened.

`PUT /api/projects/{id}` updates `name`, `notes`, `allowSplitBidding`, and `offerWholePackage`. Turning the whole package off is 409 while a non-withdrawn bid is on it.

### Named sets

`POST /api/projects/{id}/packages`

```json
{ "name": "Machined set", "lotIds": ["..."] }
```

`kind` is `set`. `DELETE /api/projects/{id}/packages/{packageId}` removes a set that has no live bid. The whole package is removed by setting `offerWholePackage` to false.

## Feature flag without calling orders

`GET /api/projects/features` is anonymous and returns `{ "projectOrdersEnabled": false }`. The same boolean is on the project read as `projectOrdersEnabled`. Do not call the order routes to discover the flag.

## Publish

Shops cannot see a project until a Vectarr admin publishes it.

`POST /api/admin/projects/{id}/publish` and `.../unpublish` (JWT, Vectarr admin). Publish also publishes the member bid lots, so their open parts show on `GET /api/public/bid-lots`. Unpublish clears both.

## Shop bids

`GET /api/shop/projects` lists published projects. Each card includes `shipToCity`, `shipToState`, and `shipToCountry` from the first lot that has them. It has no `clientReference`, no buyer email, no street, and no postal code.

`POST /api/shop/projects/{id}/bids`

Part:

```json
{ "scope": "part", "partId": "...", "amount": 18.00, "currency": "usd", "leadDays": 4, "notes": "As drawn" }
```

Lot. Partial coverage is allowed. `partIds` is the parts this price includes.

```json
{ "scope": "lot", "lotId": "...", "partIds": ["..."], "amount": 80.00, "leadDays": 9 }
```

Package. Do not send `partIds`. The server snapshots every current part. A breakdown is optional and, when sent, must list every lot in the package and add up to `amount`.

```json
{
  "scope": "package",
  "packageId": "...",
  "amount": 90.00,
  "leadDays": 12,
  "notes": "Whole product",
  "lotBreakdown": [
    { "lotId": "...", "amount": 60.00 },
    { "lotId": "...", "amount": 30.00 }
  ]
}
```

Amount is the price only. `estimatedShipping` is optional, the same kind of amount, and is omitted when the shop has no estimate. It is never added to `amount`. Lead days are 0 to 3650. A missing quote stays null on the bid. On the order that null adds nothing to `amountDue` and is shown as `Shipping not included`. A quoted zero is free shipping and is included. Do not fold a missing quote into the part price. A second submitted bid from the same shop on the same part, lot, or package is 409 until they `POST /api/shop/projects/{id}/bids/{bidId}/withdraw`.

The shop response shows that shop's bids only, with `supplierLabel: "You"`. Other shops' prices are not included.

## What the buyer sees

`GET /api/projects/{id}` is the page. `GET /api/projects/{id}/status` is the poll document (status, counts, and the per-part timeline). Both send `ETag`. Send `If-None-Match` or `updatedSince` to get 304.

Part status, in order: `draft`, `posted`, `questionsOpen`, `bidsIn`, `awarded`, `inProduction`, `shipped`, `delivered`.

- `draft` until an admin publishes the project.
- `posted` when it is published and nobody has bid or asked a question.
- `questionsOpen` when the buyer or an admin sets `PUT /api/projects/{id}/parts/{partId}/questions` to `{ "open": true }` and there is no submitted bid yet. This flag is not the public Q&A thread.
- `bidsIn` when a submitted bid covers the part.
- `awarded` after award.
- `inProduction`, `shipped`, and `delivered` move forward only, by the buyer, an admin, or the shop that won the part.

The lot and project `status` is the least-advanced part. `statusCounts` lists how many parts are at each status.

A bid on the buyer payload:

```json
{
  "id": "8f5c1c2e-6b4a-4f0e-9c1a-2b7e0d5a9c31",
  "scope": "lot",
  "lotId": "0c5d1a2e-1111-4222-8333-444455556666",
  "packageId": null,
  "status": "submitted",
  "supplierLabel": "Supplier A",
  "awardedSupplier": null,
  "amount": 80.00,
  "estimatedShipping": 15.00,
  "currency": "usd",
  "leadDays": 9,
  "notes": "CNC only",
  "submittedAt": "2026-12-11T00:00:00Z",
  "awardedAt": null,
  "coveredPartIds": ["..."],
  "lotBreakdown": []
}
```

`supplierLabel` is stable: the lowest workshop id on the project is Supplier A, then B, then Z, then AA. It is not the workshop id. `amount` is the buyer price. Phone, email, street, city, state, the shop name, and the shop's postal code are not on this payload, including after award.

An admin `GET /api/admin/projects/{id}` uses the same shape and fills `awardedSupplier` on every bid, still without phone, email, street, or postal code.

## Comparison

`GET /api/projects/{id}/comparison` is deterministic. It does not read a clock except for `generatedAt`.

For each lot that allows split bidding, the best choice is the lowest submitted amount, then the bid that covers more parts, then the shorter lead time, then the bid id. A part-by-part total competes with lot bids. When price and coverage are equal, one lot bid wins over a mix of part bids. Lots with split bidding off are listed and their parts count as uncovered.

`split.amount` is the sum of those prices. `split.estimatedShipping` is the sum of the chosen estimates, or null when any chosen bid omitted shipping. `split.estimatedAllIn` is `amount + estimatedShipping` when both exist, and null otherwise. `estimatedAllInLabel` says quoted shipping is charged at cost on the order, and that a missing estimate is left out of this figure. `split.leadDays` is the longest chosen lead time. The winning bid is chosen on price, not on the all-in estimate. `split.coversAllParts` is false when any part is uncovered. Uncovered parts are listed. They are not given a price.

A package bid is the best for that package only when it covers every part currently in the package. A bid placed before a part was added does not count as complete.

`lowerOption` is `split`, `package`, `tie`, or `neither`. It compares complete plans only. A cheaper partial split does not beat a package that covers every part. Both numbers are still returned.

Closed and awarded bids are listed and are not candidates. Withdrawn bids and bids in another currency are under `excludedBids`.

## Award

`POST /api/projects/{id}/awards` with `{ "bidId": "..." }`. Only the project owner can award. Another buyer is 404. An admin uses `POST /api/admin/projects/{id}/awards` and the award is marked on the buyer's behalf.

`POST /api/projects/{id}/bids/{bidId}/decline` declines one submitted bid. `POST /api/projects/{id}/lots/{lotId}/decline` declines every submitted bid on that lot. The body may be `{ "reason": "..." }` or empty. Declining again returns the same result and does not send another event. A declined bid cannot be awarded.

Awarding a bid closes every other submitted bid that covers any of the same parts. A package bid and a per-lot bid conflict when their parts overlap. A bid on a different lot stays open. A second award cannot reuse a part. A withdrawn, closed, or declined bid cannot be awarded. Award creates the project order in `awaitingPayment`. It does not tell the shop to start.

Awarded parts move to `awarded` on the project and on the bid-lot part.

## Project orders

Feature flag: `ProjectOrders:Enabled` in appsettings. Default **false**. The section name is `ProjectOrders`.

While the flag is off, `POST /api/projects/{id}/orders` and `POST /api/projects/{id}/orders/{orderId}/charge` return 404 `{ "message": "Project orders are not enabled." }` and write nothing.

`GET /api/projects/{id}/orders` and `GET /api/projects/{id}/orders/{orderId}` return that order. They are 404 while the flag is off.

Shop bid, award, and decline events go out on the existing buyer webhook dispatcher as `project.bid_received`, `project.awarded`, and `project.bid_declined`. Each event has the supplier label, the buyer price, `estimatedShipping`, and `leadTimeDays`. It does not include the shop name, city, or state. The shop is not notified by those events.

Award writes one order with `paymentStatus: awaitingPayment`. `amountDue` and `total` are the buyer prices plus each awarded line's quoted shipping at cost. A line whose buyer price is $104 and whose shipping quote is $15 is $119 due. `amount` on the line stays the buyer price. `estimatedShipping` and lead time stay separate. `shipping` is the shipping added into the due amount. When any line omitted a quote, `shippingNote` is `Shipping not included`, that line's `estimatedShipping` stays null, and the line adds nothing. A quoted zero is included as free shipping. The Stripe invoice has one part line per awarded bid and one shipping line per bid. Mark-paid and `invoice.paid` accept only `amountDue`. A shop start notice, `project.authorized_to_start`, is sent once when the order becomes `paid`, and not before. That notice still carries the shop's own price. A second confirmation does not send it again.

An admin creates a draft Stripe invoice with `POST /api/admin/projects/{id}/orders/{orderId}/invoice`. The description is `Vectarr project {referenceNumber}`. Stripe metadata is only `project_order_id` and `reference`. Nothing is sent until `POST /api/admin/projects/{id}/orders/{orderId}/invoice/send`, which stores `hostedInvoiceUrl`. If Stripe is not configured, the order still exists and invoice creation returns `Payments are not configured.` A wire payment is `POST /api/admin/projects/{id}/orders/{orderId}/mark-paid` with method, reference, and amount. A non-admin is 403. `POST /api/admin/projects/{id}/orders/{orderId}/status` moves a paid order to `inProduction` and then `shipped`, or cancels an unpaid or paid order. The buyer reads `paymentStatus`, `amountDue`, and `hostedInvoiceUrl` on the project and on the order. `charge` still does not charge a card.

While project orders are enabled, create returns the order from the awarded bids. A second create with the same awards returns the same order with `replayed: true`. A different award set is 409. Quoted shipping is included in `amountDue` at cost. The charge route still does not charge a card.

`charge` sets `chargeStatus` to `notCharged` and does not call a payment provider. `chargeMessage` says nothing was charged. This path does not use instant-quote checkout.

```json
{
  "id": "...",
  "status": "paymentPending",
  "chargeStatus": "notCharged",
  "chargeMessage": "No payment provider is connected for project orders. Nothing was charged. Instant-quote checkout, dueToday, and Bid.Shipping are not used.",
  "currency": "usd",
  "amountDue": 119.00,
  "total": 119.00,
  "shipping": 15.00,
  "estimatedShipping": 15.00,
  "replayed": false,
  "lines": [
    {
      "bidId": "...",
      "scope": "part",
      "supplierLabel": "Supplier A",
      "amount": 104.00,
      "estimatedShipping": 15.00,
      "leadDays": 6,
      "parts": [{ "id": "...", "partNumber": "BRK-001", "quantity": 4 }]
    }
  ]
}
```

## Deploy

Apply EF Core migration `AddBuyerProjects` on deploy. It includes nullable `estimatedShipping` and was not applied here. It sits after the bid-lot migrations on PR #6.

Rebase note: this migration edits `VectarrPostgresDBContextModelSnapshot`. If bid-lot work adds another migration first, regenerate this one after the rebase. New types are in their own files. `BidLot`, `BidLotPart`, `BidLotService`, and the bid-lot controllers were not edited.
