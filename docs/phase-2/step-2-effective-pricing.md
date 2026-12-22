# Step 2 — Effective pricing and timed campaigns (flash sales)

## Purpose

Introduce a single effective-price resolver shared by the storefront, cart and checkout, and a
timed campaign model with priority, per-user limits, finite quota and a combination rule for
discount codes. Everything is behind the `FlashSales` feature flag; with the flag off every price
is the normal variant price.

## Business rules

- A campaign has a window (`StartAt`, `EndAt`), a priority, a discount (`Percentage` or
  `FixedPrice`), an optional per-user limit, a `AllowDiscountCodes` switch and one or more targets
  (`Variant`, `Product` or `Category`). At least one target is required.
- Statuses: `Scheduled`, `Active`, `Ended`, `Cancelled`. A campaign becomes active at its start
  time through `CampaignWindowJob` (runs every minute under a distributed lock) or manually through
  the admin status endpoint.
- Effective price resolution picks the applicable campaign with the highest priority; ties go to
  the lower price. A campaign price never exceeds the normal price and never drops to zero or
  below.
- Per-user limit: when a user already holds the allowed quantity in un-released claims for a
  campaign, that campaign no longer applies to that user.
- Quota: `TryClaimQuotaAsync` performs a single conditional `UPDATE` (`Claimed + quantity <=
  Quota`), so one hundred parallel buyers of a five-unit quota produce exactly five claims and the
  rest fail with «سهمیه کمپین برای این محصول به پایان رسیده است.».
- A claim is released exactly once per order (`ReleasedAt IS NULL` guard) on payment failure,
  order cancellation and order expiry; the quota counter is decremented in the same transaction.
- Discount codes cannot be combined with campaign lines whose campaign has `AllowDiscountCodes`
  set to false; the checkout fails with «کد تخفیف با کمپین این محصول قابل جمع نیست.».
- Checkout validates the cart price against the current effective price; a drifted price asks the
  customer to refresh the cart.

## Where the resolver is used

| Place | Behaviour |
| ----- | --------- |
| `AddItemToCartHandler` | Cart line stores the effective unit price at add time |
| `CheckoutCartItemBuilderService` | Attaches the campaign id when the cart price equals the effective price |
| `CheckoutPriceValidatorService` | Rejects checkout when the effective price drifted from the cart price |
| `CheckoutDiscountApplicatorService` | Enforces the campaign / discount-code combination rule |
| `CheckoutOrchestrationService` | Claims quota inside the preparation transaction, releases it on compensation |
| `OrderProcessManagerSaga` | Releases quota on `OrderCancelledEvent` and `OrderExpiredEvent` |
| `CampaignWindowJob` | Marks due campaigns started or ended every minute |

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/campaigns/active` | anonymous | Active campaigns with targets and quotas |
| GET | `/api/v1/admin/campaigns` | Admin | List campaigns |
| POST | `/api/v1/admin/campaigns` | Admin | Create a scheduled campaign |
| POST | `/api/v1/admin/campaigns/{id}/status` | Admin | `start`, `end` or `cancel` |

## Frontend

- `CampaignFacade` loads active campaigns in the browser only and exposes `priceFor(subject)` as a
  signal; the product detail page shows the campaign price, a percentage badge, the campaign name
  and end time, and the sold-out state.
- Admin area `/admin/campaigns` (guarded by `flashSales`) lists campaigns and creates new ones.
- Category targeting is applied by the API at cart/checkout time; the product detail page does not
  carry a category id, so the client-side badge covers variant and product targets.

## Configuration

`FeatureManagement:FlashSales` exists in every appsettings file; production defaults to `false`.
No new options sections.

## Migration

`20261222070636_AddCampaigns` creates `Campaigns`, `CampaignTargets`, `CampaignQuotas`,
`CampaignClaims` and adds `CampaignId` to `OrderItems`.

## Rollback

Set `FeatureManagement:FlashSales` to `false`: the resolver returns normal prices, the public
campaign endpoint returns an empty list and the window job exits early. Revert the migration to
drop the campaign tables and the `OrderItems.CampaignId` column.

## Manual verification

1. Create a campaign on a seeded variant with a 25 percent discount and quota 5, then start it.
2. Add the variant to a guest cart: the cart line unit price is 75 percent of the normal price.
3. `GET /api/v1/campaigns/active` lists the campaign with its target and quota.
4. `GET /api/v1/admin/campaigns` without an admin token answers `401`.
5. Creating a campaign without targets answers `400`.
