# Step 4 — Dynamic price suggestions (flag `DynamicPricing`)

## Purpose

Suggest markdowns for overstocked variants from real demand and stock cover, let the admin accept
or reject them, and apply an accepted suggestion through the existing effective-price path (a
fixed-price campaign read by `EffectivePriceResolver`). Variant prices are never edited directly.

## Business rules

- **Signals are real**: average daily sales over `DynamicPricing:SalesWindowDays` from paid,
  processing, shipped and delivered orders, available stock (on hand minus reserved), the latest
  stock-in unit cost from the ledger, and the date of the last accepted change.
- **Stock cover** = `availableStock / averageDailySales`. Below the target cover the advisor holds.
  Above it the step grows with the excess: `step × floor(cover / target − 1)`, capped by
  `MaxChangePercentage`.
- **Guardrails**:
  - `MaxChangePercentage` — the change can never exceed this share of the current price.
  - `MinMarginPercentage` — the price floor is `unitCost / (1 − minMargin / 100)`; when the cost is
    unknown the floor is only bounded by the change cap (the explanation says so).
  - `CooldownDays` — no new suggestion and no acceptance within the cooldown of the last accepted
    change for the same variant.
- **Suggestions are markdowns only.** The effective-price path can lower a price through a campaign
  but cannot raise it, so understock is surfaced as "hold" rather than a fake increase.
- **Accepting** re-validates the guardrails against the variant's current price, the cost and the
  cooldown; on success it creates a `FixedPrice` campaign targeted at the variant for
  `CampaignDurationDays` and marks the suggestion accepted with the campaign id.
- **Rejecting** requires a reason, never creates a campaign and leaves the price untouched.
- **Every decision is audited** through `IAuditService` (`Pricing` / `AcceptPriceSuggestion` or
  `RejectPriceSuggestion`) with the variant, the old and new price and the campaign id.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/admin/pricing/suggestions` | Admin | Suggestions with signals and explanation |
| POST | `/api/v1/admin/pricing/suggestions/refresh` | Admin | Compute new suggestions |
| POST | `/api/v1/admin/pricing/suggestions/{id}/accept` | Admin | Accept and apply as a campaign |
| POST | `/api/v1/admin/pricing/suggestions/{id}/reject` | Admin | Reject with a mandatory reason |

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:DynamicPricing` | `false` in Production | Master switch |
| `DynamicPricing:SalesWindowDays` | `30` | Sales velocity window |
| `DynamicPricing:TargetStockCoverDays` | `30` | Target stock cover |
| `DynamicPricing:StepPercentage` | `5` | Step per excess multiple of the target cover |
| `DynamicPricing:MaxChangePercentage` | `15` | Guardrail: maximum change |
| `DynamicPricing:MinMarginPercentage` | `30` | Guardrail: minimum margin |
| `DynamicPricing:CooldownDays` | `7` | Guardrail: cooldown per variant |
| `DynamicPricing:CampaignDurationDays` | `14` | Lifetime of the applied campaign |
| `DynamicPricing:SuggestionLimit` | `200` | Variants scanned per refresh |

## Migration

`AddDynamicPricing` creates `PriceSuggestions`.

## Rollback

Set `FeatureManagement:DynamicPricing` to `false`: the handlers and queries answer with the
"feature disabled" failure and no campaign is created. Revert the migration to drop the table.

## Manual verification

1. Stock a variant well above its sales cover and call refresh: a pending suggestion appears with
   the explanation.
2. Accept it: a fixed-price campaign appears and the storefront price follows the effective price
   path.
3. Try to accept a suggestion whose change exceeds the cap or whose margin falls under the floor:
   the request is refused with the guardrail message.
4. Reject a suggestion: the price and campaigns stay unchanged and the audit log records it.
5. Accept twice for the same variant inside the cooldown: the second attempt is refused.
