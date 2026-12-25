# Step 7.1 — Vendors and roles (flag `Marketplace`)

Sub-step 7.1 of Step 7 (Marketplace). Step 7 is executed as ordered sub-steps (7.1–7.6), each passing
the full basic gate and committed separately. Sub-steps 7.2 (catalogue/stock ownership), 7.3 (sub-orders),
7.4 (commission/settlement), 7.5 (seller invoices/disputes) and 7.6 (full vendor area, product/cart/order
seller UI) are intentionally not part of this commit.

## Scope and purpose

Introduce the `Vendor` aggregate, its legal and tax identity, single-owner membership model, admin
application review (`Pending` → `Approved` / `Rejected`, `Approved` → `Suspended`), and the `Vendor`
role in `AppRoles` with JWT claim emission for members of approved vendors. Both backend and frontend
(application/status/membership UI and admin review UI) are delivered together; every new endpoint has
a working UI caller.

## Business rules

- **Identity fields.** `Name` (store display name, max 150), `LegalName` (max 200), `TaxIdentifier`
  (required, max 64), optional `EconomicCode` (max 64), `Address` (max 500), `PostalCode` (max 20),
  `PhoneNumber` (max 30) and optional `Email` (max 200). These mirror `SellerIdentity` plus `Name` so a
  later sub-step (7.5) can map an approved vendor to a tax-invoice seller without field mismatch.
  `TaxIdentifier`, `PostalCode` and `PhoneNumber` have Persian digits normalized to Latin digits before
  storage and uniqueness checks, so Persian and Latin spellings of the same identifier collide.
  `Email` is trimmed, length-checked and lowercased; FluentValidation validates email format.
- **Creation and ownership.** `POST /api/v1/vendors` creates a `Pending` vendor for the authenticated
  user from `ICurrentUserService.UserId` (never from the request body) and adds that user as the single
  `Owner` member (`VendorMemberRole.Owner`). `OwnerHasVendorAsync` rejects a second non-deleted owned
  vendor for the same user with HTTP 409 Conflict, and the unique index on `TaxIdentifier` prevents two
  non-deleted vendors sharing a legal tax identity. A user may be a non-owner member of other vendors.
- **State machine and atomic invariants.**
  - `Pending` → `Approved` via admin `Approve` (optional note). Only `Pending` can be approved.
  - `Pending` → `Rejected` via admin `Reject` with a mandatory reason (max 500).
  - `Approved` → `Suspended` via admin `Suspend` with a mandatory reason (max 500).
  - Rejected and Suspended vendors are not re-approved directly: a rejected owner updates and
    resubmits (`PUT /vendors/{id}`) which transitions `Rejected` back to `Pending` and clears
    `ReviewNote`, `ReviewedBy` and `ReviewedAt`. Suspended vendors must be resolved by an admin; reactivate
    or further post-suspension transitions beyond the specified four states are left to later sub-steps.
  - `UpdateProfile` is allowed only in `Pending` or `Rejected`. `AddMember` is allowed only in `Pending`
    or `Approved` (rejected/suspended membership list is frozen against additions). `RemoveMember` is
    allowed for non-owners in any non-deleted state.
  - All domain validations run before any field is mutated, so a failed `Approve`, `Reject` or `Suspend`
    leaves the aggregate state unchanged. Every successful mutation calls `IncrementVersion()` and sets
    `UpdatedAt` from `IDateTimeProvider.UtcNow`.
- **Membership invariants.** Every vendor has exactly one `Owner` created at application time. New
  members added through `AddMember` always receive `VendorMemberRole.Member` (never `Owner`).
  `RemoveMember` refuses removing the `Owner`. Duplicate members are refused in the domain and backed by
  a unique database index. Target users added through `AddVendorMember` must exist and be active
  (`IUserRepository.GetActiveByIdAsync`); otherwise the handler returns 404 NotFound.
- **Server-side authorization and cross-vendor isolation (C9).**
  - `AdminVendorsController` requires `[Authorize(Roles = "Admin")]` and its review/list handlers also
    check `ICurrentUserService.IsAdmin`.
  - `VendorsController` requires an authenticated user. `GetVendorByIdForMember` returns 404 NotFound
    to non-members who are not admins (existence is hidden). `UpdateVendorApplication` allows only the
    owner (outsiders get 404, non-owner members get 403). `AddVendorMember` and `RemoveVendorMember`
    allow the vendor owner or an admin (outsiders get 404, non-owner members get 403). An owner of vendor
    A cannot read or modify vendor B through any endpoint.
  - Every command carries a FluentValidation validator (verified by `CommandValidatorCoverageTests`).

## Vendor role and JWT emission

- `AppRoles.Vendor = "Vendor"` is defined in `SharedKernel/Constants/AppRoles.cs`.
- `JwtTokenGenerator` keeps its existing 2-argument `GenerateAccessToken` signature and optional DI
  dependencies (`DBContext?`, `IFeatureManager?`) so existing callers and unit tests are unchanged.
- On token generation: if `DBContext` or `IFeatureManager` is absent, or `FeatureFlags.Marketplace` is
  disabled in `IFeatureManager`, it short-circuits to `false` **without running any database query**.
- Otherwise it checks `Vendors` (which applies the global `!IsDeleted` filter) for at least one
  `Status == Approved` vendor whose `Members` contains `m.UserId == user.Id.Value`. If true, a
  `ClaimTypes.Role` claim with value `AppRoles.Vendor` is appended next to `AppRoles.User` (and
  `AppRoles.Admin` when applicable).
- Role claims are evaluated at token issuance and token refresh. Removing a member or suspending a
  vendor removes the claim from newly issued/refreshed tokens, and data-level handlers always re-check
  membership and status against the database so access restrictions apply immediately, not after token
  expiry. Later sub-steps (7.2+) must enforce vendor status and ownership in handlers, not only the JWT
  role claim.

## Concurrency, ETag and idempotency

- Optimistic concurrency uses the project-standard shadow `byte[]` `RowVersion` concurrency token via
  `AddInterceptorRowVersion()` (populated by `AuditableEntityInterceptor` on every insert/update).
- `VendorDto.RowVersion` carries the base64 token. `GET` detail endpoints emit an `ETag: "<rowVersion>"`
  response header as well as returning `rowVersion` in the body.
- Mutating endpoints accept `If-Match`. Quotes are stripped by `VendorHttp.StripIfMatch`. Non-base64 or
  empty-decoded tokens are rejected with validation failure before any write. Valid bytes are applied to
  EF's `OriginalValue` in `VendorRepository.Update` after `Update(vendor)`, so a concurrent write causes
  `DbUpdateConcurrencyException`, which `CustomExceptionHandlerMiddleware` maps to HTTP 409 Conflict.
- Unique constraints (C7): filtered unique index `IX_Vendors_TaxIdentifier` (`"IsDeleted" = false`) and
  composite unique index `IX_VendorMembers_VendorId_UserId`. Pre-checks run in handlers and
  `IHasUniqueConstraintMapping` on `SubmitVendorApplicationCommand`, `UpdateVendorApplicationCommand`
  and `AddVendorMemberCommand` lets `TransactionBehavior` translate race-time `UniqueViolation`
  exceptions into HTTP 409 Conflict with Persian messages instead of 500 errors.

## Rate limiting, privacy and auditing

- All endpoints require authentication. Public anonymous submission is not exposed.
- Application submission is rate-limited per authenticated user through `IRateLimitService` with key
  `vendor:apply:{userId}` (5 attempts per 10 minutes); exceeding it returns
  `ErrorType.RateLimitExceeded` (HTTP 429) before any repository write. MVC policy attributes are not
  attached because the global rate-limiter rejection text is wallet-specific.
- Admin review, application submit/update and member add/remove write `IAuditService` entries under
  eventType `Vendor`. Audit `details` contain only entity/member identifiers and status — never legal
  name, tax identifier, address, phone, email or free-text review note (C10).

## Domain events and Outbox

No new domain events or Outbox messages are raised in 7.1. There are no cross-transaction side effects:
the JWT role claim is computed synchronously from the vendor tables at token issuance, and state changes
commit in the ambient `TransactionBehavior` unit of work. `DomainEventInterceptor` behavior is unchanged.

## Endpoints and consumers

| Method | Route | Access | Command / Query | UI / consumer |
| ------ | ----- | ------ | --------------- | ------------- |
| GET | `/api/v1/vendors/me` | Authenticated | `GetMyVendorsQuery` | `VendorApiAdapter.listMine` → `VendorFacade.loadMyVendors` (`/vendor` init, retry) |
| GET | `/api/v1/vendors/{id}` | Owner, member or Admin | `GetVendorByIdForMemberQuery` | `VendorApiAdapter.getById` → `VendorFacade.select` (vendor list click) |
| POST | `/api/v1/vendors` | Authenticated (rate-limited 5/10 min) | `SubmitVendorApplicationCommand` (201) | `VendorApiAdapter.submitApplication` → `VendorFacade.submitApplication` (create form) |
| PUT | `/api/v1/vendors/{id}` | Vendor Owner | `UpdateVendorApplicationCommand` | `VendorApiAdapter.updateApplication` → `VendorFacade.updateApplication` (edit/resubmit form) |
| POST | `/api/v1/vendors/{id}/members` | Vendor Owner or Admin | `AddVendorMemberCommand` | `VendorApiAdapter.addMember` → `VendorFacade.addMember` (add member button) |
| DELETE | `/api/v1/vendors/{id}/members/{userId}` | Vendor Owner or Admin | `RemoveVendorMemberCommand` | `VendorApiAdapter.removeMember` → `VendorFacade.removeMember` (two-step confirm) |
| GET | `/api/v1/admin/vendors` | Admin | `GetAdminVendorsQuery` | `AdminVendorApiAdapter.list` → `AdminVendorFacade.loadVendors` (list, filter, search, refresh) |
| GET | `/api/v1/admin/vendors/{id}` | Admin (member handler also allows member) | `GetVendorByIdForMemberQuery` | `AdminVendorApiAdapter.getById` → `AdminVendorFacade.select` (review button) |
| POST | `/api/v1/admin/vendors/{id}/approve` | Admin | `ApproveVendorCommand` | `AdminVendorApiAdapter.approve` → `AdminVendorFacade.approve` (approve button) |
| POST | `/api/v1/admin/vendors/{id}/reject` | Admin | `RejectVendorCommand` | `AdminVendorApiAdapter.reject` → `AdminVendorFacade.reject` (reject button) |
| POST | `/api/v1/admin/vendors/{id}/suspend` | Admin | `SuspendVendorCommand` | `AdminVendorApiAdapter.suspend` → `AdminVendorFacade.suspend` (suspend button) |

Admin list query parameters: `status` (`Pending`, `Approved`, `Rejected`, `Suspended`, case-insensitive;
invalid or numeric-only values return validation failure) and `search` (`EF.Functions.ILike` on `Name`
and `LegalName`, substring match on `TaxIdentifier`). Results are ordered by `CreatedAt` descending and
capped at 200 rows (matching the admin risk queue cap) and project scalar fields and members without N+1.

## Configuration and feature flag

- Flag: `Marketplace` (`FeatureFlags.Marketplace`), already present in `FeatureFlags.All`,
  `FeatureFlags.cs`, `Presentation/appsettings.json` (`true` in the tracked development-capable base
  config per Step 0), local `Presentation/appsettings.Production.json` (`false`), frontend
  `feature-flag.model.ts` and `environment.ts`.
- No new configuration keys or secrets are introduced.
- Flag-off behavior: every vendor command and query returns the disabled failure message
  (`قابلیت بازارچه فروشندگان غیرفعال است.`), `JwtTokenGenerator` emits no `Vendor` claim and runs no vendor
  DB query, `/vendor` and `/admin/vendors` routes are blocked by `featureFlagGuard('marketplace')`, and
  the admin sidebar item and header link are hidden. Unit tests cover flag-off handler failures and the
  JWT DB short-circuit against non-routable database options.

## Database and migration

- Single EF Core migration: `20261225015622_AddMarketplaceVendors` (`Infrastructure/Persistence/Migrations/`).
- Creates two new tables only — no existing table is altered and no existing data is backfilled:
  - `Vendors`: `Id` (uuid PK), profile/legal fields, `Status` (string, max 32), `ReviewNote`, `ReviewedBy`,
    `ReviewedAt`, `CreatedAt`, `UpdatedAt`, soft-delete columns (`IsDeleted` default false,
    `DeletedAt`, `DeletedBy`), shadow `RowVersion` (`bytea`, concurrency token) and base `Version` (int).
  - `VendorMembers`: `Id` (uuid PK), `VendorId` (FK to `Vendors` with cascade delete), `UserId` (uuid,
    intentionally no FK to `Users` so user lifecycle never cascades into vendor legal records), `Role`
    (string, max 32), `AddedAt`.
- Indexes: `IX_Vendors_TaxIdentifier` unique with filter `"IsDeleted" = false`, `IX_Vendors_Status`,
  `IX_Vendors_Name`, `IX_VendorMembers_VendorId_UserId` unique, `IX_VendorMembers_UserId`.
- Soft-deleted vendors are hidden by `HasQueryFilter(v => !v.IsDeleted)` and release their tax identifier
  for a new registration because of the filtered unique index.

## Rollback

- Set `FeatureManagement:Marketplace` to `false` for an immediate functional rollback: no background jobs
  touch these tables, JWT issuance stops reading them and all endpoints fail closed.
- Code rollback on `main` must use `git revert` of the 7.1 backend/frontend commits (no history rewrite).
- Database rollback before applying: `dotnet ef migrations remove`. After applying: run
  `dotnet ef database update 20261225003737_AddAiAssistant` to execute `Down`, which drops `VendorMembers`
  and then `Vendors`. Back up these tables first if live vendor applications exist, and roll back later
  marketplace sub-step migrations referencing `Vendors` before running this `Down`.

## Manual verification

1. Ensure `FeatureManagement:Marketplace` is `true` (Development default) and apply migration
   `AddMarketplaceVendors`.
2. Sign in as a normal customer and open `/vendor` from the header user menu (`فروشندگی من`). Submit a
   valid application; confirm status «در انتظار تأیید» and that re-submitting is rejected with a conflict
   message. Add a second active user by GUID and confirm removing the owner is rejected.
3. Copy the vendor GUID and query `GET /api/v1/vendors/{id}` with a third unrelated user's bearer token:
   response is HTTP 404. With the owner's token, response is 200 with an `ETag` header.
4. Sign in as admin, open `/admin/vendors` (sidebar «فروشندگان»), filter by `Pending`, open the vendor,
   try rejecting without a reason (button disabled / validator rejects), then approve. Refresh or log in
   again as an approved member and decode the access token: `role` includes `Vendor` and `User`.
5. Suspend the vendor with a reason: next refreshed token lacks `Vendor` while still containing `User`.
6. Set `FeatureManagement:Marketplace` to `false` and restart API: vendor endpoints fail closed, header
   link and admin sidebar item disappear, `/vendor` and `/admin/vendors` redirect to `/`, and new tokens
   carry no `Vendor` role.

## Tests

- Domain: `Tests/Domain/Vendor/VendorDomainTests.cs` (creation/normalization, required fields, state
  transitions, reason requirements, failed-mutation atomicity, member invariants, soft-delete defaults).
- Handlers/validators/queries/security/controllers/JWT:
  `Tests/Phase3/Vendor/VendorApplicationCommandTests.cs`,
  `Tests/Phase3/Vendor/VendorReviewAndMemberTests.cs`,
  `Tests/Phase3/Vendor/VendorQuerySecurityAndControllerTests.cs` (64 executable Vendor unit tests total,
  plus architecture validator/DI coverage).
- Playwright scenarios in `FrontEnd/e2e/vendor-marketplace.spec.ts` (application flow, admin review flow,
  non-admin route guard): **WRITTEN, NOT RUN** (`npm run e2e` not run per instructions).
- PostgreSQL integration tests in `Tests/Integration/Persistence/VendorPersistenceTests.cs` are listed
  under **WRITTEN, NOT RUN** in `PROGRESS.md`.
