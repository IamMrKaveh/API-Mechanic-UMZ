# Phase 2 — PROGRESS

Source baseline: backend and frontend source exports generated 2026-12-22.
Branch: `main` in both repositories. No branches are created for phase 2.

## Step checklist

| Step | Name | Status |
| ---- | ---- | ------ |
| 0 | Baseline verification | PASSED WITH NOT VERIFIED ITEMS |
| 1 | A/B testing framework | PASSED WITH NOT VERIFIED ITEMS |
| 2 | Effective pricing + timed campaigns / flash sales | PASSED WITH NOT VERIFIED ITEMS |
| 3 | Product bundles | pending |
| 4 | Pre-order | pending |
| 5 | Real-time updates (SignalR) | pending |
| 6 | Shipping rate engine + carrier integration | pending |
| 7 | Persian hybrid (keyword + semantic) search | pending |
| 8 | Recommendations, stage 1 and stage 2 | pending |
| 9 | Cross-feature hardening and final report | pending |

## Step 0 — baseline

### Repository state

- Backend `C:\ME\Mechanic\API`: branch `main`, working tree clean, HEAD `fc9dcf13`.
- Frontend `C:\ME\Mechanic\FrontEnd`: branch `main`, working tree clean, HEAD `df0150ad`.
- The frontend carries Angular 22.3.2 on `main`; no `upgrade/angular-22` branch exists, so no
  fast-forward merge was required and the divergence stop condition did not trigger.

### Backend gate (untouched code)

| Check | Result |
| ----- | ------ |
| `dotnet restore` | up to date |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test` | 10,787 passed, 1,656 skipped, 0 failed (12,443 total) |
| `dotnet ef migrations has-pending-model-changes` | no changes since the last migration |
| `dotnet ef database update` (local dev database) | applied `20261222034727_AddAdminPasskeys` |
| API start, `/health/live`, `/health/ready` | 200 / 200 (`/health/details` 401 without an admin token, as designed) |
| Swagger `/swagger/v1/swagger.json` | 200 |
| `DependencyInjectionResolutionTests` | green (part of the full run) |

### Frontend gate (untouched code)

| Check | Result |
| ----- | ------ |
| `npm run regenerate:api` | regenerated, `Changed = false`, no drift in `src/app/core/api/generated` |
| `npm run imports:check` | 1,631 files, 7,530 references, 0 unresolved, 0 ambiguous |
| `npm run lint` | pass (2 pre-existing style-audit warnings) |
| `npm run typecheck:spec` | failed on 4 spec files before the fix below, green after it |
| `npm test` | 812 suites, 8,460 tests passed |
| `npm run build` | success, SSR output included |
| `npm run e2e` | 2 passed, 12 failed, 1 did not run — environment blockers, see NOT VERIFIED |

### Pre-existing failure fixed in its own commit

`npm run typecheck:spec` failed with 11 errors in four spec files. The failures came from phase 1
code and blocked every phase 2 step gate, so they were fixed in a dedicated commit:

- `auth-passkey.mapper.spec.ts` built NSwag DTO classes from object literals; the literals are now
  cast the same way the rest of the suite casts DTOs, and `BufferSource` is narrowed for
  `new Uint8Array(...)`.
- Three product-detail facade specs were missing the required `isGiftCard` field on
  `ProductDetailVm`.

## Decisions

- `Presentation/appsettings.Production.json` and `Presentation/appsettings.Development.json` are
  gitignored in this repository (`.gitignore` line `appsettings.*.json`), so only the tracked
  `Presentation/appsettings.json` carries the phase 2 flags in git. The local production file was
  updated with all phase 2 flags set to `false`; the deployment environment must add the same keys
  before the API starts, because startup validation throws on a missing entry.

- All phase 2 feature flags default to `false` in production; dev/test enable them.
- Commits stay local (no push) because `main` may trigger a deployment.
- Podman is the container runtime; `wsl.exe` is blocked by the sandbox policy in this environment,
  so container-backed tests skip and are recorded as NOT VERIFIED.
- Tax/invoice stays out of scope (phase 3).
- Pre-order: full payment at placement, wallet refund on cancellation before allocation, no mixed
  pre-order/in-stock carts.
- Carriers: manual tracking-code entry plus an `ICarrierClient` abstraction; no third-party carrier
  API is invented.
- Semantic search: configurable embedding service, disabled by default.
- Semantic search and recommendations keep their flags off unless the acceptance metrics improve.

## NOT VERIFIED

| Item | Reason |
| ---- | ------ |
| Container-backed backend tests (1,656 skipped) | Podman needs WSL, and `wsl.exe` is blocked by the sandbox program blacklist. Docker is not installed. |
| `npm run e2e` — 12 scenarios | The suite needs an integration backend that this machine cannot provide: the external location API `https://iran-locations-api.ir/api/v1/fa/states` answers 500, and the default `E2E_PRODUCT_ID` seed does not exist in the local database. Login itself works once the API runs with `Auth__TestOtpCode` and raised OTP limits. |
| Elasticsearch-backed behaviour | No Elasticsearch instance is reachable on this machine. |
| Redis-backed behaviour | Redis answers on `localhost:6379`, but no end-to-end Redis verification was run for phase 2. |
