# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
