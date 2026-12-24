# Step 2 — Tiered loyalty program (flag `Loyalty`)

## Purpose

Give customers points for paid orders, release them after delivery plus the return window, let
them redeem points as a discount in checkout, and derive a tier from the eligible spend of a
rolling window. Everything is behind the `Loyalty` flag; with the flag off every loyalty service
call is a no-op and checkout behaves exactly as before.

## Business rules

- **Append-only ledger.** Every movement is a `LoyaltyEntry` with a `(Reason, Reference)` unique
  key, so a repeated event applies exactly once.
- **Two buckets.** `Pending` holds points earned on payment; `Available` holds spendable points.
  `Release` moves points from pending to available and sets an expiry.
- **Release window.** Points become available after delivery plus `Loyalty:ReturnWindowDays`;
  the hourly `LoyaltyMaintenanceJob` performs the release.
- **FIFO expiry.** The same job expires available entries whose `ExpiresAt` has passed, oldest
  first, and writes an `Expire` entry per expired entry.
- **Redemption is a discount before tax**, after code and campaign discounts, capped by
  `Loyalty:MaxRedemptionPercentage` of the amount after those discounts and by the available
  balance. The balance can never go below zero.
- **Reservation and compensation.** Checkout previews the capped redemption, creates the order
  with the combined discount and then reserves the points against the order id. Cancellation,
  expiry and payment failure release the reservation through the same compensation paths as the
  other checkout resources.
- **Reversal.** A full cancellation or return reverses everything; a partial return reverses
  proportionally (`ratio` of the order). Step 7 sub-order returns pass the partial ratio.
- **Tiers** are admin-managed rows (`MinSpend`, `EarnMultiplier`, `FreeShipping`,
  `EarlyCampaignAccessHours`). The tier of a user is the highest active tier whose `MinSpend` is
  not above the eligible spend of the last `Loyalty:TierWindowMonths` months.
- **Early campaign access is enforced server side**: `EffectivePriceResolver` and the public
  active-campaigns query only include upcoming campaigns for a user whose tier grants early access.
- **Free shipping** zeroes the shipping cost in checkout for a user whose tier grants it.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/loyalty/account` | authenticated | Balance, pending, expiring, tier, configuration |
| GET | `/api/v1/loyalty/history` | authenticated | Own ledger entries, paged |
| GET | `/api/v1/loyalty/tiers` | authenticated | Active tiers |
| GET | `/api/v1/admin/loyalty/tiers` | Admin | All tiers |
| POST | `/api/v1/admin/loyalty/tiers` | Admin | Create a tier |
| PUT | `/api/v1/admin/loyalty/tiers/{id}` | Admin | Update a tier |
| POST | `/api/v1/admin/loyalty/adjustments` | Admin | Manual adjustment with a mandatory reason |

Checkout accepts an optional `loyaltyPoints` field.

## Events

| Event | Consumer |
| ----- | -------- |
| `OrderPaidEvent` | `OrderPaidLoyaltyHandler` earns pending points |
| `OrderCancelledEvent` | `OrderCancelledLoyaltyHandler` releases the reservation and reverses a paid order |
| `OrderExpiredEvent` | `OrderExpiredLoyaltyHandler` releases the reservation |
| `OrderStatusChangedEvent` (`Returned`) | `OrderReturnedLoyaltyHandler` reverses the order |

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:Loyalty` | `false` in Production | Master switch |
| `Loyalty:PointValue` | `1000` | Currency value of one point |
| `Loyalty:ReturnWindowDays` | `14` | Days after delivery before points are released |
| `Loyalty:MaxRedemptionPercentage` | `20` | Cap of the redemption against the amount after discounts |
| `Loyalty:PointsExpiryDays` | `365` | Lifetime of released points |
| `Loyalty:TierWindowMonths` | `12` | Rolling window of the eligible spend |

## Migration

`AddLoyalty` creates `LoyaltyEntries` (unique index on `Reason` + `Reference`) and `LoyaltyTiers`.

## Rollback

Set `FeatureManagement:Loyalty` to `false`: earning, release, redemption, tier and early access
return neutral values, the job exits early and checkout ignores `loyaltyPoints`. Revert the
migration to drop both tables.

## Manual verification

1. Pay an order: the account shows pending points and zero available points.
2. Deliver the order and wait past the return window (or run the job): points become available.
3. Redeem in checkout: the discount is capped and the balance never goes negative.
4. Cancel the unpaid order: the reserved points come back.
5. Return a quarter of the order through the service: a quarter of the points is reversed.
6. Give a tier with early access to a high-spend user: upcoming campaigns appear for that user
   only.
