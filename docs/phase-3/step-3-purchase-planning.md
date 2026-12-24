# Step 3 — Supplier purchase planning (flag `PurchasePlanning`)

## Purpose

Suggest purchase quantities from real sales velocity and lead times, let the admin accept or edit
them as a purchase order, and receive the stock into a warehouse through the inventory ledger.
Nothing is ordered automatically. Everything is behind the `PurchasePlanning` flag.

## Business rules

- **Suppliers carry a lead time.** `LeadTimeDays` is optional; a supplier without it is surfaced on
  the suggestion row (`leadTimeMissing: true`) with no reorder point and no suggested quantity.
- **Sales velocity is real.** Average daily sales is the quantity sold in paid, processing, shipped
  and delivered orders over `PurchasePlanning:SalesWindowDays`, divided by the window.
- **Reorder point** = `ceil(averageDailySales × (leadTimeDays + safetyDays))`.
- **Suggested quantity** = `max(0, reorderPoint − (onHand − reserved + incoming))`, so it is never
  negative and counts both reserved stock and pending purchase orders.
- **The suggestion explains itself.** Every row carries the window, units sold, average daily sales,
  lead time, safety days, reorder point, on-hand, reserved, incoming and a Persian explanation.
- **Nothing is ordered automatically.** A suggestion becomes a purchase order only when the admin
  creates it; the admin may edit the lines before receiving.
- **Receiving uses the existing inventory pipeline**: every line calls
  `IInventoryService.ReceiveStockAsync` inside one transaction, which writes an append-only
  `StockLedgerEntry` of type `StockIn` carrying the warehouse and the purchase order reference.
  The order moves to `Received` only after every line succeeded.
- **One purchase order is received or cancelled once**; a cancelled order can no longer be edited
  or received.
- **Variant → supplier** is an explicit admin assignment; at most one primary supplier per variant.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/admin/purchase/suppliers` | Admin | Suppliers |
| POST | `/api/v1/admin/purchase/suppliers` | Admin | Create a supplier |
| PUT | `/api/v1/admin/purchase/suppliers/{id}` | Admin | Update a supplier (including lead time) |
| PUT | `/api/v1/admin/purchase/variants/{variantId}/supplier` | Admin | Set the primary supplier of a variant |
| GET | `/api/v1/admin/purchase/suggestions` | Admin | Suggestions with their explanation |
| GET | `/api/v1/admin/purchase/orders` | Admin | Purchase orders |
| GET | `/api/v1/admin/purchase/orders/{id}` | Admin | One purchase order |
| POST | `/api/v1/admin/purchase/orders` | Admin | Create an order from accepted or edited lines |
| PUT | `/api/v1/admin/purchase/orders/{id}/lines` | Admin | Edit lines of a pending order |
| POST | `/api/v1/admin/purchase/orders/{id}/receive` | Admin | Receive into a warehouse |
| POST | `/api/v1/admin/purchase/orders/{id}/cancel` | Admin | Cancel a pending order |

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:PurchasePlanning` | `false` in Production | Master switch |
| `PurchasePlanning:SalesWindowDays` | `30` | Sales velocity window |
| `PurchasePlanning:SafetyDays` | `7` | Safety days added to the lead time |
| `PurchasePlanning:SuggestionLimit` | `200` | Variants considered per run |

## Migration

`20261224001543_AddPurchasePlanning` creates `Suppliers`, `SupplierVariants` and `PurchaseOrders`
with `PurchaseOrderLines`.

## Rollback

Set `FeatureManagement:PurchasePlanning` to `false`: every handler returns the "feature disabled"
failure and the query endpoints stop answering. Revert the migration to drop the three tables.

## Manual verification

1. Create a supplier with a lead time and assign it to a variant.
2. Sell the variant over the window: the suggestion shows the reorder point, the inputs and the
   suggested quantity.
3. Change the lead time: the reorder point and the suggestion move.
4. Create an order from the suggestion, edit a quantity and receive it into a warehouse: the stock
   ledger gains a `StockIn` entry per line with the warehouse and the order reference.
5. Clear the lead time: the suggestion is flagged `leadTimeMissing` and proposes nothing.
