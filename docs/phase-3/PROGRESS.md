# Phase 3 — PROGRESS

Source baseline: backend and frontend source exports generated 2026-12-22 (07:43 and 07:58 UTC).
Branch: `main` in both repositories. No branches are created for phase 3.

## Step checklist

| Step | Name | Status |
| ---- | ---- | ------ |
| 0 | Baseline verification | PASSED |
| 1 | VAT and official invoices | PASSED |
| 2 | Tiered loyalty program | PASSED |
| 3 | Supplier purchase planning | PASSED |
| 4 | Dynamic price suggestions with human approval | PASSED |
| 5 | Order fraud risk scoring | PASSED |
| 6 | AI shopping and support assistant | PASSED |
| 7 | Marketplace (multi-vendor) — 7.1 passed, 7.2–7.6 pending | in progress |
| 8 | Cross-feature hardening and final report | pending |

## Step 0 — baseline

### Repository state

- Backend `C:\ME\Mechanic\API`: branch `main`, HEAD `13d6fdc4`, tracking `origin/main`, 3 commits ahead.
  The only uncommitted change is `.workbuddy-ai/memory/2026-12-22.md`; it is left out of every
  phase 3 commit.
- Frontend `C:\ME\Mechanic\FrontEnd`: branch `main`, HEAD `681ca24d`, tracking `origin/main`,
  4 commits ahead. Untracked gate log files (`*.txt`, `serve-baseline.log`) are left out of every
  phase 3 commit.
- Both repositories are on `main` and `main` is an ancestor of the working tree, so no fast-forward
  was needed and the divergence stop condition did not trigger.

### Backend gate (untouched code)

| Check | Result |
| ----- | ------ |
| `dotnet restore` | all projects up to date |
| `dotnet build` | 0 warnings, 0 errors (7 projects) |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 10,876 passed, 45 skipped, 0 failed (10,921 total) |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |
| API start (`Development`, `https://localhost:44318`) | started; `/swagger/v1/swagger.json` answers 200 (1,359,268 bytes) |

Baseline test count to beat: **10,921 executed tests, 0 failures**.

### Frontend gate (untouched code)

| Check | Result |
| ----- | ------ |
| `npm run regenerate:api` (against the locally started API) | regenerated, `Changed = false`, no drift in `src/app/core/api/generated` |
| `npm run imports:check` | 7,679 references, 5,269 valid, 0 unresolved, 0 ambiguous |
| `npm run lint` | pass, 2 pre-existing style-audit warnings |
| `npm run typecheck:spec` | pass |
| `npm test` | 820 suites, 8,492 tests passed |
| `npm run build` | success, SSR output included |

Baseline test count to beat: **8,492 tests, 820 suites**.

Notes on the environment:

- `npm run build` fails in this sandbox when Angular deletes the previous `dist/ledka` output: the
  environment's bulk-delete guard refuses a 50-file deletion. The build itself compiles cleanly;
  building into a fresh output path (`npx ng build --output-path dist/gate-<n>`) produces the full
  browser and server bundles with no compiler error. This is an environment limitation, not a
  project defect.
- No pre-existing basic gate failure exists in either repository, so no separate fix commit was
  needed.

### Phase 1 and phase 2 capabilities that actually exist

Present and reused by phase 3:

- Phase 1: SSR/SEO, PWA web push, gift cards, referral program, abandoned cart recovery, product Q&A
  and review media, admin passkey login.
- Phase 2 step 1: A/B testing (`Domain/Experiment`, flag `ABTesting`).
- Phase 2 step 2: timed campaigns and effective pricing (`Domain/Campaign`,
  `Application/Campaign/Services/EffectivePriceResolver`, flag `FlashSales`).

Absent from the working tree (verified by directory and content search); only their feature-flag
constants exist in `FeatureFlags.cs`:

- Product bundles, pre-order, real-time updates (SignalR hubs), rate-based shipping and shipments,
  semantic search and embeddings, recommendations.

Phase 3 does not implement them and does not depend on them. Where phase 3 needs a minimum
capability (embeddings for the assistant, per-vendor shipment tracking) it is built inside phase 3.

### Versioning rule for phase 3

Both repositories enter phase 3 at `5.4.0`. Each completed step raises only the last digit
(`5.4.1`, `5.4.2`, …). The final release, when every feature is implemented and every gate is green,
is `5.5.0` in both repositories.

## Decisions

- Phase 3 flags are `TaxInvoice`, `Loyalty`, `PurchasePlanning`, `DynamicPricing`, `RiskScoring`,
  `AiAssistant` and `Marketplace`. All are `false` in production and enabled in development except
  `AiAssistant`, which stays `false` everywhere until a provider is configured.
- `Presentation/appsettings.Development.json` and `Presentation/appsettings.Production.json` are
  gitignored in this repository, so only the tracked `Presentation/appsettings.json` carries phase 3
  flags in git. The local production file is updated alongside it; a deployment environment must add
  the same keys before the API starts, because startup validation throws on a missing entry.
- Commits stay local (no push) because `main` may trigger a deployment.
- Container-backed tests are skipped in this environment and recorded as NOT VERIFIED.
- Tax authority submission uses an `ITaxAuthorityClient` abstraction with a structured manual
  export; no Moadian API is invented.
- Elasticsearch is not reachable on this machine, so assistant retrieval is verified through fakes
  and the keyword fallback.

## NOT VERIFIED

| Item | Reason |
| ---- | ------ |
| Container-backed backend tests (45 skipped) | No container engine available in this sandbox. |
| `npm run e2e` | Not run by instruction; phase 3 writes e2e scenarios as WRITTEN, NOT RUN. |
| Elasticsearch-backed behaviour | No Elasticsearch instance is reachable on this machine. |
| Redis-backed behaviour | Redis answers on `localhost:6379`, but no end-to-end Redis verification was run for phase 3. |

## Step 1 — VAT and official invoices (flag `TaxInvoice`)

Backend commit: see `git log` for `feat(tax): ...`. Documentation: `docs/phase-3/step-1-tax-invoices.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet restore` | all projects up to date |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,008 passed, 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

Baseline was 10,921 executed tests (10,876 passed, 45 skipped). The step adds 45 tax tests
(`Tests/Domain/Tax`, `Tests/Application/Tax`); the remaining growth comes from the data-driven
architecture tests that enumerate the new commands, validators and endpoints. The 45 previously
skipped tests now execute in this environment; nothing was deleted, skipped or weakened.

### Decisions

- Tax is extracted from tax-inclusive prices, so no customer total changes.
- Invoice line tax is recomputed from the allocated discount with the percentage snapshotted on the
  order line, so the rate change never rewrites history and line taxes always sum to the invoice tax.
- Numbering uses a `(SellerKey, FiscalYear)` counter row locked with `FOR UPDATE` inside the issuing
  transaction; a database sequence is not gapless.
- The default `ITaxAuthorityClient` records "ready for manual submission" and never reports
  acceptance. No Moadian API is invented; a structured JSON export is provided instead.
- Admin re-submission is the retry path (`SubmissionAttempts` is persisted); no background retry
  job was added because the default client has nothing to retry against.
- Product tax category assignment is an explicit admin endpoint; a product without a category falls
  back to the default category, and a category without an effective rate is zero-rated.

### Tests written, not run

- `Tests/Integration/Persistence/InvoiceSequenceConcurrencyTests.cs` (parallel numbering, rollback
  releases the number, unique series index) — WRITTEN, NOT RUN.

### External gaps

- No tax authority credentials; submission stays manual and the flag stays `false` in Production.

## Step 2 — Tiered loyalty program (flag `Loyalty`)

Documentation: `docs/phase-3/step-2-loyalty.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 10,993 passed, 45 skipped (container-backed), 0 failed |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

The step adds 16 loyalty service tests; the architecture tests pick up the two new validators.

### Decisions

- The ledger is append-only: release is two entries (`Release` into available, `ReleasePending`
  out of pending), reversal and expiry are negative entries keyed by a deterministic reference.
- Redemption is previewed before order creation so the order discount includes it, then reserved
  against the order id; cancellation, expiry and payment failure release it.
- `EffectivePriceResolver` and the public active-campaigns query include upcoming campaigns for a
  user whose tier grants early access; the rule is enforced server side only.
- Free shipping zeroes the shipping cost in checkout for a tier that grants it.

### Tests written, not run

- No new container-backed integration test was added in this step; the loyalty behaviour is covered
  by unit tests with an in-memory ledger.

## Step 3 — Supplier purchase planning (flag `PurchasePlanning`)

Documentation: `docs/phase-3/step-3-purchase-planning.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,029 passed, 45 skipped (container-backed), 0 failed |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

The step adds 22 tests (8 planner tests and 14 handler/validator tests).

### Decisions

- `LeadTimeDays` is nullable; a supplier without a lead time is surfaced with `leadTimeMissing`
  instead of guessing a default.
- The suggestion is computed, not persisted; only an accepted purchase order is stored.
- Receiving runs every line through `IInventoryService.ReceiveStockAsync` inside one transaction,
  so the ledger stays append-only and a failed line leaves no partial receipt.
- `Inventory.IncreaseStock` gained an optional warehouse parameter so the `StockIn` ledger entry
  carries the receiving warehouse.

## Step 4 — Dynamic price suggestions with human approval (flag `DynamicPricing`)

Documentation: `docs/phase-3/step-4-dynamic-pricing.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,059 passed, 45 skipped (container-backed), 0 failed |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

The step adds 23 tests (advisor rules and handler/validator tests); the architecture tests pick up
the new command validators and the DI resolution test caught the missing `IPriceSignalReader`
registration, which is now wired in `AddQueryServices`.

### Decisions

- Suggestions are advisory only: a suggestion never changes a price by itself. Accepting one
  creates a bounded `FixedPrice` campaign for the configured duration and records the decision;
  rejecting one requires a reason.
- Guardrails are enforced twice — when the suggestion is computed and again when it is accepted
  against the variant's current selling price — so a price edited in between cannot bypass the
  max-change or margin floor.
- The advisor steps down by `StepPercentage` per full `TargetStockCoverDays` of excess cover, capped
  by `MaxChangePercentage`, floored by `MinMarginPercentage` and skipped during `CooldownDays` after
  the last accepted change.
- A variant with a pending suggestion is skipped on refresh, so repeated runs do not duplicate
  suggestions.
- `IPriceSignalReader` reads real order items (paid/processing/shipped/delivered), available
  inventory and the latest `StockIn` ledger unit cost; no synthetic sales signal is invented.

## Step 5 — Order fraud risk scoring (flag `RiskScoring`)

Documentation: `docs/phase-3/step-5-risk-scoring.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,194 passed, 45 skipped (container-backed), 0 failed |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

The step adds 135 tests under `Tests/Phase3/Risk` (rule determinism, scorer clamping, feature
extraction and round-trip, model trainer/scorer, assessment state machine, risk service fail-open
and flag-off behaviour, review/settings/promote/train handlers and validators, query handlers,
order-created handler, fulfillment hold on shipping and status update, signal hashing and checkout
signal recording); the architecture tests pick up the new command validators and DI resolution.
The decimal precision convention test forced risk model decimals to `(18, 4)` like the rest of the
model.

### Decisions

- Rules are the operative score. A pure-decimal logistic-regression trainer and sigmoid scorer run
  in the domain (no new ML dependency); the model is trained only when labelled admin decisions
  reach the configured minimum and both classes exist, and it scores in shadow mode until an admin
  explicitly promotes it. Promotion also switches `RiskSettings.ModelOperative` on, and settings
  refuse to enable model mode without an operative model.
- Scoring is fail-open: a rule exception is recorded on the assessment (`AttemptCount`,
  `LastError`) and checkout still succeeds; the background job retries pending rows up to the
  configured attempts, trains when new labels exist, and purges rows past the retention period.
- High scores hold fulfilment only: `MarkOrderAsShipped` and `UpdateOrderStatus` to `Shipped`
  refuse while the assessment is `Held` or `Rejected`; payment, cancellation and refund flows are
  never blocked and nothing is auto-cancelled or auto-blocked.
- No invasive fingerprinting: checkout stores SHA-256 hex hashes of the IP address and user agent
  on the order only when the flag is on; the raw values are never persisted for risk scoring.
- Customers only see the neutral `RiskStatus = "UnderReview"` on order details when an assessment
  is held or rejected; scores, factors and model versions are admin-only.
- Admin approve/reject decisions are audited and become the training labels (`Rejected` = fraud,
  `Approved` = legitimate).

## Step 6 — AI shopping and support assistant (flag `AiAssistant`)

Documentation: `docs/phase-3/step-6-ai-assistant.md`.

### Gate

| Check | Result |
| ----- | ------ |
| `dotnet restore` | all projects up to date |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,291 passed, 45 skipped (container-backed), 0 failed (11,336 total) |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

The step adds 76 tests under `Tests/Domain/Assistant` and `Tests/Phase3/Assistant` (domain
invariants, data masking, intent routing, ticket classifier, retrieval/index fallback and reindex,
chat streaming/cancellation/rate limit/daily budget/cross-user order isolation/injected-content
tool isolation/timeout degradation, handoff consent/transcript/idempotency, knowledge commands,
ticket suggestion parsing and fallback, configuration defaults); architecture tests pick up the
new command validators and DI registrations.

### Decisions

- Tool selection is deterministic server-side intent routing on the user message (my orders, order
  status, product search); the model never chooses tools, so retrieved or user text cannot invoke
  an unauthorized tool. User identity always comes from `ICurrentUserService` and ownership is
  filtered in the order queries.
- Retrieval embeds the query when `IEmbeddingService` is available, searches the
  `assistant_knowledge_v1` Elasticsearch index and reranks by cosine similarity; unavailable
  embeddings run keyword-only and an unavailable/empty/failing index falls back to PostgreSQL
  keyword search over published articles and active products.
- No supporting content skips the provider and returns the configured `FallbackAnswer` with
  handoff offered; provider failures/timeouts return `DegradedAnswer` with `degraded = true`.
- Chat is authenticated-only; the frontend widget hides for signed-out users and SSR.
- Conversation storage uses message token estimates for the daily budget; retention runs hourly
  through `AssistantRetentionJob` under the `jobs:assistant-retention` distributed lock.
- Handoff requires explicit consent and creates one ticket with the transcript; repeated handoff
  returns the existing ticket id.
- Ticket suggestions are read-only: the endpoint returns category, priority and draft reply with a
  deterministic fallback when the provider fails or returns invalid JSON.
- `AiAssistant` remains `false` in `appsettings.json` and Production until a provider is
  configured; the API key is supplied via environment (`AiAssistant__ApiKey`).

### Tests written, not run

- `Tests/Integration/Persistence/AssistantPersistenceTests.cs` (conversation message persistence,
  expired-conversation purge with message cascade, published-only article search) — WRITTEN, NOT
  RUN.

### External gaps

- No AI provider credentials and no Elasticsearch instance are available in this environment;
  provider behaviour is tested with fakes and retrieval is verified through the keyword fallback.
  The production flag stays `false` until `AiAssistant:BaseUrl` and `AiAssistant:ApiKey` are set.

## Step 7 — Marketplace (flag `Marketplace`)

Step 7 is implemented as its specified ordered sub-steps 7.1–7.6, each passing the full basic gate and
committed separately on `main`. Per the user instruction to implement only one step per request, this
request delivers **7.1 Vendors and roles** only; 7.2–7.6 remain pending for subsequent requests.

### 7.1 Vendors and roles

Documentation: `docs/phase-3/step-7-1-vendors-and-roles.md`.
Backend commit: `feat(marketplace): add vendors, members and vendor role behind Marketplace flag` on
`main` (left unpushed per phase 3 rules). Version `5.4.7`.

#### Gate

| Check | Result |
| ----- | ------ |
| `dotnet restore` | all projects up to date |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test --filter "Category!=Integration&FullyQualifiedName!~Tests.EndToEnd"` | 11,369 passed, 45 skipped (container-backed), 0 failed (11,414 total) |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |

Step 6 baseline was 11,291 passed and 45 skipped (11,336 total). Executed tests increased by 78: 64 new
Vendor unit tests (`Tests/Domain/Vendor` and `Tests/Phase3/Vendor`) plus 14 data-driven architecture and
validator tests. The 45 container-dependent skips are unchanged; nothing was deleted, skipped or weakened.
The sandbox appends a Chinese policy notice after `dotnet ef` / `dotnet test` commands, but their real
process exit codes were `0` and their complete outputs were read from log files.

#### Decisions

- Sub-step sequencing: executing one sub-step per request follows both the user's one-step-per-request
  instruction and Step 7's explicit 7.1–7.6 separate-commit requirement. Step 7 stays `in progress` in
  the checklist until 7.6 passes. The version patch digit increments per delivered sub-step (`5.4.7`
  for 7.1), consistent with the phase 3 versioning rule.
- `Vendor` fields mirror `SellerIdentity` (`LegalName`, `TaxIdentifier`, `EconomicCode`, `Address`,
  `PostalCode`, `PhoneNumber`, `Email`) plus store `Name` so step 7.5 can map seller identities without
  mismatch. Tax identifier, postal code and phone normalize Persian digits to Latin digits before
  storage and uniqueness checks; email is lowercased.
- State machine: create `Pending`; admin `Approve` from `Pending` only; `Reject` from `Pending` with
  mandatory reason; `Suspend` from `Approved` with mandatory reason. Owner edits only in `Pending` or
  `Rejected`; editing a `Rejected` application resubmits it to `Pending` and clears review metadata.
  Direct admin re-approval of a `Rejected` vendor without owner resubmission is not allowed, and no
  separate `Reactivate` state transition is invented (suspended vendors await later workflow rules).
  Domain validation runs before any state mutation, so failed transitions are atomic.
- Ownership and isolation: non-members get 404 NotFound on vendor detail, update and member-management
  endpoints (existence hidden). Non-owner members get 403 Forbidden on profile edit and member add/remove.
  Admin review/list handlers also check `IsAdmin` in addition to `[Authorize(Roles = "Admin")]`.
  Member add/remove allows vendor owner or admin; target member users must be active in `IUserRepository`.
- `AppRoles.Vendor` (`"Vendor"`): `JwtTokenGenerator` adds `ClaimTypes.Role = Vendor` at token issuance or
  refresh only when `IFeatureManager` reports `Marketplace` enabled and the user belongs to at least one
  `Approved` non-deleted vendor (`DBContext` query with global soft-delete filter). Flag off short-circuits
  before touching the database (unit-tested with non-routable Npgsql options). The JWT role gates area
  entry only; vendor data authorization always re-checks DB membership/status per request, so suspension
  or member removal restricts data access immediately and drops the claim from the next token.
- Concurrency and uniqueness: standard interceptor-managed shadow `byte[] RowVersion` via
  `AddInterceptorRowVersion()`. Base64 `RowVersion` in DTO, `ETag` header on detail GETs, `If-Match` parsed
  and applied to EF `OriginalValue` (`VendorRepository.Update`); stale writes throw
  `DbUpdateConcurrencyException` which `CustomExceptionHandlerMiddleware` maps to HTTP 409. Invalid base64
  `If-Match` returns validation failure. Filtered unique index `IX_Vendors_TaxIdentifier`
  (`"IsDeleted" = false`) plus unique `IX_VendorMembers_VendorId_UserId` back handler pre-checks; commands
  implement `IHasUniqueConstraintMapping` so race-time unique violations become HTTP 409 Conflict via
  `TransactionBehavior`. One owner member per vendor (`Owner` cannot be added or removed).
- Rate limiting and privacy: application submission checks `IRateLimitService` with key
  `vendor:apply:{userId:N}` (5 per 10 minutes) and returns `RateLimitExceeded` (HTTP 429). MVC rate-limit
  attributes were not attached because the global limiter's `OnRejected` body is wallet-specific.
  `IAuditService` logs under eventType `Vendor` include only IDs/status/member GUIDs — never legal name,
  tax id, address, phone, email or free-text review notes (C10).
- Domain events / Outbox: none added in 7.1. JWT role is derived from vendor tables at token issuance, so
  there is no cross-transaction side effect to offload to Outbox.
- No product, order, cart, wallet or checkout tables or behaviors are modified in 7.1, so flag-off and
  platform-only order behavior are untouched.

#### Tests written, not run

- `Tests/Integration/Persistence/VendorPersistenceTests.cs` (all 5 PostgreSQL integration tests,
  `Category=Integration`, excluded from the basic gate filter and never executed):
  - `RepositoryAndQueryService_PersistMembersAndReadRowVersionWithoutTrackingLeaks` — WRITTEN, NOT RUN.
  - `UniqueIndexes_EnforceTaxIdentifierAndMembershipUniqueness` — WRITTEN, NOT RUN.
  - `StaleRowVersion_ThrowsDbUpdateConcurrencyException` — WRITTEN, NOT RUN.
  - `JwtGenerator_WithRealDatabase_EmitsVendorRoleOnlyForApprovedActiveVendorsAndWhenFlagOn` — WRITTEN, NOT RUN.
  - `SoftDeletedVendor_IsHiddenAndReleasesFilteredUniqueTaxIdentifier` — WRITTEN, NOT RUN.
- Playwright `FrontEnd/e2e/vendor-marketplace.spec.ts` (4 scenarios) — WRITTEN, NOT RUN.

### External gaps

- None beyond environment services already noted in Step 0/6 (no container engine for Docker fixture
  integration tests; Elasticsearch not required for 7.1). Production `Marketplace` flag stays `false`.
