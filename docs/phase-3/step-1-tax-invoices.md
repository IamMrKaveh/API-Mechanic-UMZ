# Step 1 — VAT and official invoices (flag `TaxInvoice`)

## Purpose

Give every paid order an immutable official invoice with a gapless per-seller, per-fiscal-year
number, extract VAT from tax-inclusive prices without changing any customer total, and produce
credit notes for cancellations and returns. Everything is behind the `TaxInvoice` feature flag;
with the flag off checkout, orders and the order detail page behave exactly as before.

## Business rules

- **Prices are tax inclusive.** Tax is extracted from the price, never added to it, so the amount
  the customer pays does not change when a rate is configured.
- **No rate is hardcoded.** Rates belong to a tax category and carry `EffectiveFrom` /
  `EffectiveTo`. With no effective rate the line is zero-rated; the admin list reports
  `effectivePercentage: null` for that category so the UI can warn.
- **Shipping taxability is a setting** (`Tax:ShippingIsTaxable`). When it is on, shipping tax is
  extracted with the default category's effective rate.
- **A product uses its own tax category, otherwise the default category.** The category and the
  percentage are snapshotted on the order line at checkout, so a later rate change cannot alter
  the history of an existing order or invoice.
- **One invoice per paid order.** It is issued from `OrderPaidEvent`. Issuing is idempotent: a
  duplicate paid event finds the existing invoice and issues nothing.
- **Numbering is gapless per (seller, fiscal year).** The counter row is locked with `FOR UPDATE`
  inside the issuing transaction, so concurrent issuers serialize and a rolled-back transaction
  releases its lock without consuming a number. A database sequence alone would not be gapless.
- **Issued invoices are never edited or deleted.** Cancellation (`OrderCancelledEvent` on a paid
  order) and return (`OrderStatusChangedEvent` to `Returned`) issue a credit note that copies the
  original seller, buyer and lines.
- **Existing orders are not backfilled.** An admin issues them explicitly.
- **Submission to the tax authority is an abstraction** (`ITaxAuthorityClient`) with a status and
  a retry counter; the default implementation records that the invoice is ready for manual
  submission. No Moadian API is invented. A structured JSON export is available for manual filing.

## Rounding rules (pinned by tests)

1. Every money amount is rounded to 2 decimals, `MidpointRounding.AwayFromZero`.
2. Line tax is extracted from the tax-inclusive line amount: `tax = round(taxable * rate / (100 + rate), 2)`.
3. Line net is `taxable - tax`, so `net + tax` always equals the taxable amount exactly.
4. Invoice tax is the sum of the already-rounded line taxes plus the rounded shipping tax, never a
   re-computation from the invoice total. Line taxes therefore always sum to the invoice tax.
5. A zero rate (or no effective rate) yields zero tax and leaves the amount untouched.
6. The order discount is allocated proportionally over the lines; the last line absorbs the
   rounding remainder, so the allocated discounts always sum to the order discount.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/invoices/{id}` | owner or Admin | One invoice with its lines |
| GET | `/api/v1/invoices/orders/{orderId}` | owner or Admin | Invoice and credit notes of an order |
| GET | `/api/v1/admin/tax/categories` | Admin | Tax categories with the effective percentage |
| POST | `/api/v1/admin/tax/categories` | Admin | Create a category (optionally the default) |
| GET | `/api/v1/admin/tax/rates` | Admin | Rates, optionally filtered by category |
| POST | `/api/v1/admin/tax/rates` | Admin | Create a rate with an effective window |
| GET | `/api/v1/admin/tax/seller-identities` | Admin | Seller identities |
| PUT | `/api/v1/admin/tax/seller-identities` | Admin | Create or update a seller identity |
| PUT | `/api/v1/admin/tax/products/{productId}/category` | Admin | Assign or clear a product tax category |
| GET | `/api/v1/admin/tax/invoices` | Admin | Paginated invoice and credit-note list |
| POST | `/api/v1/admin/tax/invoices/issue` | Admin | Issue an invoice for an existing paid order |
| POST | `/api/v1/admin/tax/invoices/credit-notes` | Admin | Issue a credit note with a mandatory reason |
| POST | `/api/v1/admin/tax/invoices/{id}/submission` | Admin | Submit (or re-submit) to the tax authority |
| GET | `/api/v1/admin/tax/invoices/{id}/export` | Admin | Structured export for manual submission |

Ownership is enforced server side on the two customer endpoints: a user who does not own the
invoice or the order receives `403`, and the flag-off path fails before any repository call.

## Events

| Event | Consumer |
| ----- | -------- |
| `OrderPaidEvent` | `OrderPaidInvoiceHandler` issues the invoice |
| `OrderCancelledEvent` (paid only) | `OrderCancelledCreditNoteHandler` issues a credit note |
| `OrderStatusChangedEvent` (`Returned`) | `OrderReturnedCreditNoteHandler` issues a credit note |
| `InvoiceIssuedEvent`, `CreditNoteIssuedEvent` | Written to the outbox with the invoice transaction |

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:TaxInvoice` | `false` in Production | Master switch |
| `Tax:ShippingIsTaxable` | `false` | Shipping is taxed with the default category rate |
| `Tax:FiscalYearStartMonth` | `3` | Fiscal year start month |
| `Tax:FiscalYearStartDay` | `21` | Fiscal year start day |
| `Tax:DefaultSellerKey` | `platform` | Seller identity used for platform-owned orders |

## Migration

`20261223055729_AddTaxInvoices` creates `TaxCategories`, `TaxRates`, `SellerIdentities`,
`Invoices`, `InvoiceLines` and `InvoiceSequences`, adds `Products.TaxCategoryId` and the
`OrderItems` tax columns. Existing rows get safe defaults (`TaxAmount = 0`,
`TaxPercentage = 0`, `TaxCurrency = 'IRT'`); no invoice is backfilled.

## Rollback

Set `FeatureManagement:TaxInvoice` to `false`: checkout stores no tax, no invoice is issued, the
handlers return early and every tax endpoint answers with the "feature disabled" failure. Revert
the migration to drop the tax tables, `Products.TaxCategoryId` and the `OrderItems` tax columns.

## Manual verification

1. Create a tax category, mark it default, then a 10 percent rate effective from today.
2. Assign the category to a product, buy it and pay: the order line stores the category and the
   percentage, and the customer total is unchanged.
3. `GET /api/v1/invoices/orders/{orderId}` returns one invoice whose line taxes sum to
   `taxAmount`.
4. Re-deliver the paid event (or call the admin issue endpoint twice): still one invoice.
5. Read the invoice with another user's token: `403`.
6. Change the rate to 20 percent: the existing invoice keeps its original tax.
7. Cancel the paid order: a credit note `CN-<year>-<seq>` appears and references the original.
8. `GET /api/v1/admin/tax/invoices/{id}/export` returns the structured JSON for manual filing.
