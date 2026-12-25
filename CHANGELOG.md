# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [5.4.7] - 2026-12-25

### Added

- **Marketplace vendors and roles (phase 3, step 7.1, flag `Marketplace`)**: `Vendor` aggregate
  (`Pending`, `Approved`, `Rejected`, `Suspended`) with legal and tax identity fields aligned with
  `SellerIdentity`, single-owner membership (`Owner` and `Member` roles), `AppRoles.Vendor` and JWT
  role emission for members of approved vendors only when `Marketplace` is enabled, application
  submission with per-user rate limiting, owner edit/resubmit of pending or rejected applications,
  admin approve, reject and suspend with mandatory reasons and non-PII audit logs, owner/admin member
  add/remove with active-user verification, `If-Match`/`RowVersion` optimistic concurrency with ETag
  headers, unique filtered tax identifier and unique membership indexes, migration
  `20261225015622_AddMarketplaceVendors`, and authenticated `Vendors` and admin-only `AdminVendors`
  controllers.

## [5.4.6] - 2026-12-25

### Added

- **AI shopping and support assistant (phase 3, step 6, flag `AiAssistant`)**: `KnowledgeArticle`,
  `Conversation` and `ConversationMessage` aggregates with retention, OpenAI-compatible
  `IChatModelClient`/`IEmbeddingService` clients behind configuration with the key from environment,
  Elasticsearch `assistant_knowledge_v1` indexing with keyword fallback and cosine reranking,
  grounded retrieval with cited sources and no-supporting-content fallback, read-only server-side
  order and product tools with `ICurrentUserService` ownership, phone/address masking and
  untrusted-context handling, SSE chat streaming with cancellation, per-user rate limiting and
  daily token budget, consent-based ticket handoff with transcript, admin knowledge management and
  reindex endpoints, read-only ticket reply suggestions with deterministic fallback,
  `AssistantRetentionJob`, and migration `20261225003737_AddAiAssistant`.

## [5.4.5] - 2026-12-24

### Added

- **Order fraud risk scoring (phase 3, step 5, flag `RiskScoring`)**: `OrderRiskAssessment`
  aggregate with pending, cleared, held, approved and rejected states and stored contributing
  factors, seven deterministic order risk rules with configurable thresholds, `OrderRiskScorer`,
  hashed IP and user-agent signals recorded at checkout, fulfilment hold in shipping and status
  update paths, fail-open scoring with retry in `RiskAssessmentJob`, `RiskSettings` for thresholds,
  minimum labelled outcomes, retention and model mode, shadow logistic-regression model training
  from admin review decisions with precision and recall (`RiskModelTrainer`, `RiskModelScorer`),
  explicit model promotion, admin risk endpoints for the review queue, decisions, settings, models
  and training, neutral `RiskStatus` on customer order details, and migration
  `20261224233410_AddRiskScoring`.

## [5.4.4] - 2026-12-24

### Added

- **Dynamic price suggestions (phase 3, step 4, flag `DynamicPricing`)**: `PriceSuggestion`
  aggregate with pending, accepted and rejected states and an append-only decision trail,
  `PriceAdvisor` domain service deriving guarded markdowns from stock cover, sales velocity, unit
  cost and a step, max-change, margin-floor and cooldown guardrail set, `IPriceSignalReader` over
  real order items, inventory and the stock ledger, admin pricing endpoints to list, refresh,
  accept (creating a bounded `FixedPrice` campaign) and reject suggestions, and migration
  `20261224032021_AddDynamicPricing`.

## [5.4.3] - 2026-12-24

### Added

- **Supplier purchase planning (phase 3, step 3, flag `PurchasePlanning`)**: `Supplier`,
  `SupplierVariant` and `PurchaseOrder` aggregates, the `PurchasePlanner` domain service computing
  reorder points from real sales velocity and lead times with a self-explaining suggestion,
  admin supplier, suggestion and purchase-order endpoints, receiving through
  `IInventoryService.ReceiveStockAsync` into the append-only ledger with the warehouse reference,
  and migration `20261224001543_AddPurchasePlanning`.

## [5.4.2] - 2026-12-23

### Added

- **Tiered loyalty program (phase 3, step 2, flag `Loyalty`)**: append-only points ledger keyed by
  `(Reason, Reference)` with pending and available buckets, tier rules with earn multiplier, free
  shipping and early campaign access, redemption reserved at checkout and released by the
  compensation paths, proportional reversal for partial returns, FIFO expiry in
  `LoyaltyMaintenanceJob`, customer and admin loyalty endpoints, early access in the effective
  price resolver and migration `20261223071643_AddLoyalty`.

## [5.4.1] - 2026-12-23

### Added

- **VAT and official invoices (phase 3, step 1, flag `TaxInvoice`)**: `TaxCategory`, `TaxRate`,
  `SellerIdentity` and `Invoice` aggregates with an immutable snapshot, gapless per-seller and
  per-fiscal-year numbering allocated under a `FOR UPDATE` counter lock, credit notes for
  cancellation and return, per-line tax stored on the order, `ITaxAuthorityClient` with submission
  status, retry and a structured export, admin tax and invoice endpoints, customer invoice
  endpoints with server-side ownership, and migration `20261223055729_AddTaxInvoices`.

## [5.4.0] - 2026-12-23

### Added

- **Phase 3 baseline (step 0)**: `docs/phase-3/PROGRESS.md` records the verified repository state,
  the basic gate results on untouched code (10,921 backend tests, 8,492 frontend tests), the phase 1
  and phase 2 capabilities that actually exist, and the phase 3 decisions. Phase 2 steps 3–9 are
  confirmed absent; phase 3 neither implements nor depends on them.

## [5.3.2] - 2026-12-22

### Added

- **Effective pricing and timed campaigns (phase 2, step 2, flag `FlashSales`)**: `Campaign`
  aggregate with priority, percentage or fixed-price discount, per-user limit, finite quota and a
  discount-code combination switch; batch `IEffectivePriceResolver` used by cart add, checkout
  validation, checkout discount combination and checkout orchestration; conditional quota claim
  (`Claimed + quantity <= Quota`) and single-release compensation wired into the order saga; admin
  campaign endpoints, a public active-campaigns endpoint and the `CampaignWindowJob`. Migration
  `AddCampaigns` adds the campaign tables and `OrderItems.CampaignId`.

## [5.3.1] - 2026-12-22

### Added

- **A/B testing framework (phase 2, step 1, flag `ABTesting`)**: `Experiment` aggregate with
  weighted variants, traffic allocation and lifecycle (`Draft`, `Running`, `Paused`, `Completed`),
  deterministic SHA-256 assignment per subject with guest-to-user merge on login, exposure and
  conversion capture with unique constraints, results query with two-proportion z-test, confidence
  interval, sample ratio mismatch and minimum sample warnings, admin CRUD/lifecycle endpoints and a
  public assignments endpoint. Migration `AddExperiments`.

## [5.3.0] - 2026-12-22

### Added

- **Phase 1 storefront release**: completed and documented all phase 1 features behind feature flags
  (`AbandonedCartRecovery`, `ReferralProgram`, `GiftCards`, `WebPush`, `ProductQnA`, `AdminPasskey`
  and `AdminPasskeyRequired`): abandoned cart recovery journey, referral program, gift cards and
  wallet credit, Web Push subscriptions and notification channel, product Q&A with moderated answers
  and review media, admin passkey login (WebAuthn/Fido2), plus public product rating data and slug
  listing for SSR/sitemap. Production keeps the phase 1 flags off; dev/test enable them.

### Changed

- Container-backed end-to-end tests now skip with an explicit reason when Podman/Docker is
  unreachable (set `MECHANIC_REQUIRE_CONTAINERS=true` to require containers).

## [5.2.9] - 2026-12-22

### Added

- **Admin passkey login (phase 1, flags `AdminPasskey` / `AdminPasskeyRequired`)**:
  `AdminPasskeyCredential` aggregate, `Fido2PasskeyService` (Fido2NetLib 4.3.3) behind
  `IPasskeyService`, one-time challenge store using `ICacheService.GetAndRemoveAsync` (`GETDEL` on
  Redis), begin/complete registration and login commands, list/delete endpoints under
  `/api/v1/auth/admin/passkeys` with rate limits, `PasskeyOptions` (RP ID/origins per environment,
  challenge TTL and re-auth window), `auth_time` JWT claim for recent re-authentication, sign-count
  decrease rejection with security audit event, OTP/Google gate for admins when
  `AdminPasskeyRequired` is on, migration `AddAdminPasskeys`, and ADR-0008.

## [5.2.8] - 2026-12-22

### Added

- **Product Q&A and review media (phase 1, flag `ProductQnA`)**: `ProductQuestion`/`ProductAnswer`
  aggregates with moderation and verified-buyer/admin answer authorization, daily pending limit,
  `QuestionSubmittedEvent` admin notification, public and admin Q&A endpoints, `ReviewMedia` with a
  five-image cap, authenticated review media upload through the media/ClamAV pipeline,
  `Media.ScanStatus` filtering so unscanned media is never returned, migrations `AddProductQuestions`
  and `AddReviewMedia`, and ADR-0007.

## [5.2.7] - 2026-12-22

### Added

- **SSR/SEO public product data (phase 1)**: `PublicProductDetailDto` now exposes `averageRating`
  and `reviewCount`, and `GET /api/v1/products/slugs` returns a paginated list of active product
  ids/slugs/updatedAt for the sitemap. ADR-0006 records the SSR hosting, price unit (`IRT`) and
  structured-data decisions.

## [5.2.6] - 2026-12-22

### Added

- **Web Push backend (phase 1, flag `WebPush`)**: `PushSubscription` aggregate, subscribe/unsubscribe
  commands and VAPID public-key query, `IWebPushSender` with WebPush library, expired-endpoint
  removal on 404/410, WebPush channel in `NotificationService` respecting preferences, `VapidOptions`,
  migration `AddPushSubscriptions`, and ADR-0005.

## [5.2.5] - 2026-12-22

### Added

- **Gift cards and store credit (phase 1, flag `GiftCards`)**: `Product.IsGiftCard`, `GiftCard`
  aggregate with HMAC-SHA256 code hashes, idempotent issuance on `OrderPaidEvent`, one-time full
  redemption to wallet with Redis lock + `xmin` concurrency token, rate limit, void on order cancel,
  `ExpireGiftCardsJob`, `GiftCardOptions`, `POST /api/v1/gift-cards/redeem`, migration `AddGiftCards`,
  and ADR-0004.

## [5.2.4] - 2026-12-22

### Added

- **Referral program (phase 1, flag `ReferralProgram`)**: unique 8-character `ReferralCode` on users,
  `ReferralRelation` aggregate with unique referee/qualified-order constraints, referral capture on
  OTP and Google registration, `GET /api/v1/referral/me`, two-sided wallet rewards on `OrderPaidEvent`,
  reward reversal on `OrderCancelledEvent`, monthly cap and same-phone/loop anti-fraud with
  `WalletFraudAlert` hold, `ReferralOptions`, and migration `AddReferralProgram`.
- ADR-0003 and referral section in cart module docs.

## [5.2.3] - 2026-12-22

### Added

- **Abandoned cart recovery (phase 1, flag `AbandonedCartRecovery`)**: `CartRecoveryJourney`
  aggregate, pure `CartRecoveryDecisionService`, eligible-cart query, idempotent
  `ProcessCartRecoveryBatch` handler and `AbandonedCartRecoveryJob` (5-minute interval).
  Three stages: in-app + email notification after 60 minutes, SMS after 24 hours with explicit
  `SmsConsent`, one-time user-scoped percentage discount after 48 hours. Weekly cap and
  stop-on-order/empty-cart rules are enforced.
- **Notification channel consents**: `SmsConsent`, `EmailConsent`, `WebPushConsent` on
  `NotificationPreference` and `GET/PUT /api/v1/notification-preferences`; generic
  `ISmsService.SendSmsAsync` and `IEmailService` (SMTP / file in Testing).
- **Migration** `AddCartRecoveryJourney`; `AbandonedCartRecovery` options in appsettings and
  `.env.example`; ADR-0002 and cart module documentation.

## [5.2.2] - 2026-12-21

Security-hardening release for the audit items on OTP delivery, wallet
reservation expiry coverage, inventory rollback and production
configuration. Paired with frontend 5.2.x. Full backend suite green on
Podman Postgres: 12,294 passed, 0 failed, 0 skipped; release build with
`-warnaserror` clean and `dotnet list package --vulnerable` empty.

### Fixed

- **`Auth:TestOtpCode` was accepted in Production** (`663a2a7e`):
  `ValidateProductionHardening` did not check the key, so a deployment
  that set it replaced the random OTP with a fixed code and skipped SMS
  delivery entirely. Production startup now fails when the key has a
  value; the key stays allowed in non-production environments.
- **OTP SMS was sent before the transaction committed** (`3d63b077`):
  `SendOtpHandler`, `RequestPhoneChangeOtpHandler` and
  `InitiateWalletTransferHandler` called `OtpService.SendOtpAsync`
  directly inside the handler, so the SMS could be delivered before the
  OTP row was durable and could be sent twice when the Npgsql execution
  strategy retried the operation. Delivery now runs through a scoped
  post-commit action queue that `TransactionBehavior` drains only for the
  outermost call, after commit. **Behaviour change:** if the SMS fails
  after commit, the endpoint returns a failure while the OTP row stays
  persisted and counts against the rate-limit window.
- **Inventory rollback stopped at the first mismatched variant**
  (`28ba4313`): `InventoryService.RollbackReservationsAsync` returned on
  the first `Inventory.ReservationMismatch`, leaving every other variant
  of the same reference reserved forever. The loop now marks the
  mismatched variant for review, logs a warning, continues with the rest
  and saves once; the result is a failure when at least one mismatch
  occurred. Save failures are now logged as errors instead of being
  swallowed.

### Removed

- **Dead `Payment.Callback.SignatureRequired` feature flag** (`36acf46f`):
  no code read it, so it advertised a webhook signature check that never
  existed. The flag, its `FeatureFlags` constant, its entry in
  `FeatureFlags.All` and the key in the base `appsettings.json` and
  `.env.example` are gone. The real webhook defence is unchanged: the
  single-use callback nonce, server-side verification against the
  expected amount, and the gateway IP allow-list.

### Added

- **End-to-end wallet reservation expiry coverage** (`06c3922e`): the
  expiry job now runs against a real mediator and PostgreSQL, proving an
  expired reservation becomes `Released` with the available balance
  restored, and locking the intentional behaviour that a reservation
  without `ExpiresAt` (a withdrawal hold) stays `Active`.
- **Inventory rollback coverage**: an integration test rolls back one
  reference across two variants and asserts both reservations are
  released and persisted in the ledger; unit tests cover the
  continue-on-mismatch path and the save-failure error log.
- **Production configuration gate tests**: the committed
  `appsettings.Production.json` plus a secret-only environment fails
  validation, a complete environment passes, and `Auth:TestOtpCode` in the
  environment is rejected. These cover configuration validation only; they
  do not build the full host.

### Fixed (post-commit queue)

- **Post-commit actions leaked across scopes and attempts**: the queue was
  cleared wholesale on every attempt and drained only when the queue was
  non-empty, so a nested command could drop the actions of an outer scope
  and a retry attempt could re-run or lose actions. `IPostCommitActions`
  now exposes `Mark()` and a mark-scoped `DrainAsync(fromIndex)`; `Clear()`
  is gone. A rejected or throwing operation restores the queue to its mark,
  and draining happens only at the outermost boundary and only from the
  mark.
- **A rejected result inside an ambient transaction left its writes
  behind**: the savepoint path rolled back on exception only. A rejected
  result now rolls back to its savepoint as well, so `IUnitOfWork` honours
  its contract on the nested path too. Providers without savepoint support
  log a warning and drop only the queued actions.
- **A throwing post-commit action aborted the whole drain**: each action's
  exception now becomes a `ServiceResult.Failure`, the remaining actions
  still run, and the exception is recorded through `LogSystemEventAsync`
  as `PostCommitActionException`.

### Added (reverse proxy)

- **`ReverseProxy:DirectlyExposed`** (`ProxySettings`): a production
  deployment must now state its reverse-proxy stance. Without a trusted
  proxy or network, `ForwardedHeaders` reads no header and
  `WebhookIpWhitelistMiddleware` rejects every payment callback; startup
  validation fails unless `ReverseProxy:TrustedProxies` or
  `ReverseProxy:TrustedNetworks` is set, or `DirectlyExposed` is `true`.
  The flag never changes `KnownProxies` or `KnownIPNetworks`.

### Changed

- **`ProductionStartupBootTests` renamed to
  `ProductionConfigurationGateTests`**: the class and its methods claimed
  to boot the host while only running `ValidateRequiredConfiguration`.
- **CI gate restored**: `Microsoft.Bcl.Cryptography` is pinned to 10.0.16
  (GHSA-jhxf-6qff-p2jg is fixed there) in the three projects that pulled
  10.0.2 transitively, and the eight test assertions that dereferenced a
  maybe-null value were made null-safe. `dotnet build -c Release
  -warnaserror` is warning-free and the vulnerability audit is clean.

## [5.2.0] - 2026-12-15

Paired with frontend 5.2.0. Test-and-bugfix release: the full backend
suite ran three times in a row with zero failures and zero skips
(12,246 passed each run, Podman Postgres only), line coverage Domain
97.50% / Application 93.33%, and scoped mutation testing Domain 79.53% /
Application 70.48% (threshold 70%).

### Fixed

- **Empty order idempotency key created orders instead of failing**
  (`40a4d754`): `OrdersController` generated a server-side key when the
  body key was empty, bypassing the validator. Empty keys now reach the
  validator and return 400.
- **Wallet transfer credited before debiting** (`6515428f`): when the
  recipient wallet id sorted first, the recipient was credited before
  the sender debit was attempted, minting money when the sender had
  insufficient balance. The handler now always debits before crediting.
- **`FullName.ToString()` returned the type name** (`aa4cf0b7`):
  recipient display names in wallet transfer preview/confirm showed
  "Domain.User.ValueObjects.FullName". It now returns the actual name,
  so the empty-name fallback works again.
- **Mapster global config race** (`ecd3c837`): concurrent
  `Scan`/`Compile` on `TypeAdapterConfig.GlobalSettings` from parallel
  container builds intermittently threw "Collection was modified".
  Scan/Compile are now serialized, with a concurrent regression test.
- **Test payment factory bypassed in-suite fakes** (`b3c2962d`): the
  Testing-environment replacement factory (random authorities) shadowed
  the E2E host's fake gateways, breaking payment-callback verification
  tests with 404s. The test host re-registers the real factory.

### Added

- **Local-only test database guard** (`a4297e26`): `LocalPostgresConnectionGuard`
  fails fast when a test connection string points at any non-loopback
  host, so test runs can never touch a cloud or shared database.
- **Testing-environment doubles for live stacks** (`b33f720b`):
  `TestingFileSmsService` writes OTP codes to a local directory and
  `TestingPaymentGatewayFactory` serves the mock gateway, enabling
  reproducible local Playwright runs.
- **Strengthened wallet handler tests**: exact messages, lock ordering,
  persistence calls and ledger descriptions for confirm/initiate
  transfer, credit, export and fraud force-freeze flows.

## [5.1.0] - 2026-12-11

Final integration release paired with frontend 5.1.0. The full backend
suite ran against the Podman engine with zero failures and zero skips
(11,795 passed), and the Playwright e2e suite against this API is fully
green (13 passed, 0 skipped) for the first time.

### Fixed

- **Admin order detail never exposed status transitions** (`68c1d295`):
  `GetAdminOrderDetailsAsync` did not populate `AllowedTransitions`, so
  the admin UI offered no status changes at all. It now returns the
  handler-supported transitions from `OrderStatusTransitionResolver`
  (now public and aligned with `UpdateOrderStatusHandler`'s switch:
  Created/Reserved/Failed → Pending, Paid → Processing/Refunded,
  Processing → Shipped, Shipped → Delivered/Returned,
  Delivered → Returned/Refunded, Returned → Refunded).
- **Wallet credit and wallet checkout currency mismatch** (`9aba11b2`):
  admin wallet credit hardcoded IRT and failed with a 500 on IRR wallets
  (the currency `UserCreatedEventHandler` creates); it now operates in
  the wallet's own currency. Wallet checkout converts the order total
  into the wallet currency before debiting (and returns a business
  failure instead of a 500 on incompatible currencies).
- **Test builder stub product cascade** (`381d5396`):
  `ProductVariantBuilder` no longer attaches a stub product by default,
  which had made every container-backed integration test that saved
  variants fail the Brands FK. With an engine reachable
  (Setup-PodmanTestcontainers.ps1) the full suite now runs with no
  skips.

## [5.0.0] - 2026-12-11

Integration release with the frontend 5.0.0: end-to-end journeys against
the real API are green (11 passed, 2 skipped by design), including the
admin order/inventory/user flows, the product-workspace media reorder
regression and the guest-cart merge journey. Verified with the full
backend test suite (10,230 passed; container-backed integration tests
skip cleanly when no Podman engine is reachable from the test host, as
before) and a live run against local PostgreSQL 17.

### Added

- **Local filesystem storage provider** (`51cfde66`): `Storage:Provider=Local`
  selects `LocalFileStorageService`, which shares the S3 provider's
  magic-byte/antivirus/audit pipeline and server-generated names but
  writes to disk (`Storage:LocalBasePath`). Intended for development and
  e2e runs; serve it via `wwwroot` static files with a matching `BaseUrl`.
- **Configurable rate-limit middleware limits** (`2b8558a9`):
  authenticated/anonymous/unknown-IP attempts per window now come from
  `RateLimitMiddlewareOptions` (defaults unchanged: 200/100/30 per
  minute), so automated suites can raise them by configuration instead of
  tripping 429s.
- **Test-environment OTP** (`c3f36ecc`, `551563a3`, `1af30bef`):
  `Auth:TestOtpCode` issues a fixed OTP code and skips the real SMS send
  when set; the per-IP OTP limit is configurable via
  `Auth:OtpIpRateLimitMaxAttempts` (default unchanged).

### Fixed

- **Admin order list returned only the admin's own orders** (`0931c04a`):
  `GetAdminOrdersHandler` passed the current user's id as the user filter;
  the query now carries the requested `UserId` from
  `GetAdminOrdersRequest` (empty = all orders).
- **Inventory reconciliation zeroed stock** (`6cb61b5f`): the endpoint
  always sent `CalculatedStock=0`. The handler now recomputes expected
  stock as the sum of ledger deltas for the variant and adjusts by the
  difference; `ReconcileStockCommand` no longer takes a calculated value.
- **Output-cache eviction could fail a successful save** (`c13984d7`,
  `14ad6d8f`): the library auto-evict interceptor threw
  "Unable to evict entities" on some saves. `SafeAutoEvictInterceptor`
  logs and swallows eviction failures, resolves the dispatcher through a
  fresh scope, and tracks pending tags per `DbContext` instance (plain
  `AsyncLocal` values do not survive EF's interceptor invocation flow).
- **Inventory transactions query 500** (`2bc6e4a9`): filtering by the
  unmapped `EventTypeName` member could not be translated by EF; the
  query now filters by the mapped enum and projects before mapping.
- **Cart item product name** (`aed7ddc8`): new cart items store the real
  product name instead of the SKU.
- **CORS** (`c5b4bc8c`, `fe760c3d`): allow `X-Guest-Token`, `If-Match` and
  `Idempotency-Key` request headers.
- **Test builder cascade-insert** (`381d5396`): `ProductVariantBuilder`
  attached a stub product as a navigation, which EF cascade-inserted
  during integration saves and violated the Brands FK. The stub is now
  opt-in via `WithStubProduct()` for the few handler tests that read it.

## [4.4.4] - 2026-12-09

Layering and dependency cleanup release (no new features, no behavior
changes): checkout orchestration now lives in Application, Application no
longer references EF Core/Npgsql, unused package references are removed,
and dropped domain events are logged instead of swallowed. Verified with a
full solution build (0 warnings, 0 errors), 10,262 unit tests and 157
checkout tests passing, and a live run on .NET SDK 11.0.101 against the
local PostgreSQL 17 database (`/` and both health endpoints Healthy, no
`[ERR]` lines; the MediatR license warning remains in development only).

### Changed

- **Checkout in Application** (`c4bde7da`): the 13 checkout implementations
  (orchestration, validators, order creation, payment processor, strategy
  resolver and the three payment strategies) moved from
  `Infrastructure/Order/Services` to
  `Application/Order/Features/Commands/CheckoutFromCart/Services`, next to
  their interfaces, with DI registrations moved to
  `ApplicationServiceCollection.RegisterCheckoutServices`. `ZarinPalOptions`
  moved to `Application/Payment/Options` (the resolver needs only its
  sandbox flag). The 13 mirror test files moved with them.
- **No EF Core/Npgsql in Application** (`cb80e9cc`, `3c9729b6`):
  `TransactionBehavior` and `AddVariantHandler` no longer catch EF/Npgsql
  exception types directly; constraint classification goes through the new
  provider-agnostic `IDatabaseConstraintClassifier` implemented in
  Infrastructure. The EF Core and Npgsql package references and the global
  EF using were removed from Application. Behavior is preserved (same audit
  events, messages and conflict mapping).

### Fixed

- **Silent event drops** (`f458a37d`): `DomainEventInterceptor` dropped
  domain events whose type name was unresolvable or whose payload failed to
  serialize without any trace. It now logs a warning/error (with the event
  type) while keeping the transaction alive, matching the fail-safe
  handling elsewhere in the outbox pipeline.

### Removed

- **Unused package references** (`c4be8dea`, `387fb601`): BCrypt.Net-Next
  from Domain, OpenTelemetry.Instrumentation.Http from SharedKernel, and
  Microsoft.FeatureManagement from SharedContracts. Application declares a
  direct Microsoft.FeatureManagement reference because it consumes
  `IFeatureManager` itself (previously only transitive via SharedContracts).

### Documentation

- `docs/03-modules/orders.md` and `docs/01-getting-started/configuration.md`
  (`5698407c`): checkout-chain and `ZarinPalOptions` locations updated to
  their Application homes.

## [4.4.3] - 2026-12-09

Startup-cleanup release: running
`dotnet run --project "C:\ME\Mechanic\API\Presentation\Presentation.csproj"`
no longer prints EF model-validation warnings or the audit error that
appeared on every start. Verified with a full solution build
(0 warnings, 0 errors), the full test suite (10,253 unit + 1,520 integration
tests passing) and a live run against a fresh PostgreSQL database
(migrations applied, `/` and `/health/live` return Healthy, no `[ERR]` lines).

### Fixed

- **Audit** (`1bc3cdea`): `LogInformationAsync`/`LogDebugAsync`/
  `LogWarningAsync`/`LogErrorAsync` passed an empty action string, which
  `AuditLog.Create` rejects. The exception was swallowed, so these helpers
  never persisted anything and logged an error on every call. They now pass
  the level name as the action; the tests that pinned the broken behavior
  now assert persistence.
- **Cart** (`601ac0f4`): the `User` navigation was configured with an
  anonymous `HasOne<User>()`, so EF also discovered it by convention and
  created a shadow foreign-key column `Carts.UserId1` next to the real
  `UserId`. The navigation is now bound to `UserId`, and the
  `DropCartShadowUserId1` migration drops the shadow column (it was never
  populated; no data is lost). Apply it with `dotnet ef database update`.
- **Notification preferences** (`dbfdd6bd`, `32b25e09`): added a
  sequence-equality value comparer for the converted
  `DisabledTypeNames` collection, eliminating the model-validation warning
  and making change detection reliable. Client-side only; no migration.
- **Persistence** (`015c2d2f`): marked the `ProductReview.User`,
  `Wallet.Owner`, `WalletLedgerEntry.Owner` and `VariantShipping.Shipping`
  navigations optional. `User`/`Shipping` have global query filters, so EF
  warned that they are the required end of those relationships. The foreign
  keys remain `NOT NULL` and dependent rows stay visible for inactive owners
  (settlements and ledger history are unaffected); no migration is required.

### Added

- **MediatR license key** (`893ad586`): the optional `MediatR:LicenseKey`
  setting (environment variable `MediatR__LicenseKey`, documented in
  `.env.example`) is passed to `AddMediatR` when present. MediatR 14 warns
  at startup without a key; that is allowed in development/testing and a key
  is required in production.

### Documentation

- `docs/01-getting-started/setup-and-run.md` (`56812ea7`): startup
  troubleshooting table (PostgreSQL `28P01` password-authentication
  failures, MediatR license warning, untrusted dev certificate, EF
  model-validation warnings), the `DropCartShadowUserId1` migration note,
  and the `has-pending-model-changes` check.
- `docs/06-testing/testing-strategy.md` (`56812ea7`): test-file counts
  refreshed from the filesystem.
- `docs/03-modules/audit.md` (`56812ea7`): level-helper audit behavior.

## [4.4.2] - 2026-12-09

- Payment: clarify gateway failures and manual review (`a6665d35`, tagged
  `v4.4.2`).

[4.4.4]: https://github.com/IamMrKaveh/API-Mechanic-UMZ/compare/v4.4.3...v4.4.4
[4.4.3]: https://github.com/IamMrKaveh/API-Mechanic-UMZ/compare/v4.4.2...v4.4.3
[4.4.2]: https://github.com/IamMrKaveh/API-Mechanic-UMZ/releases/tag/v4.4.2
