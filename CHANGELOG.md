# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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

[4.4.3]: https://github.com/IamMrKaveh/API-Mechanic-UMZ/compare/v4.4.2...v4.4.3
[4.4.2]: https://github.com/IamMrKaveh/API-Mechanic-UMZ/releases/tag/v4.4.2
