# Step 1 — A/B testing framework

## Purpose

Give every later phase 2 feature a measurement layer: deterministic variant assignment, exposure and
conversion capture, and a results view with significance testing. The framework ships behind the
`ABTesting` feature flag and is inert when the flag is off.

## Business rules

- An experiment has a unique key, a name, a primary metric, a traffic allocation (1–100 percent), a
  start and end window, and at least two weighted variants whose weights sum to exactly 100.
- Statuses are `Draft`, `Running`, `Paused` and `Completed`. Details and variants can only be edited
  while the experiment is `Draft`, so a running experiment never changes its variant set.
- Assignment is deterministic: `SHA-256(experimentKey + ":" + subjectKey)` produces an eligibility
  bucket (compared with the traffic allocation) and a selection bucket (compared with the cumulative
  variant weights). The same subject always receives the same variant. `GetHashCode` is never used.
- The subject key is `user:<userId>` when authenticated, otherwise `guest:<X-Guest-Token>`. On login
  the guest assignments are copied to the user subject with the same variant, and the guest exposure
  is carried over so metrics do not split between guest and user.
- The first assignment is persisted; a unique index on `(ExperimentId, SubjectKey)` makes a concurrent
  second insert a no-op that falls back to the stored row.
- Exposure is recorded once per subject and experiment (unique index on `(ExperimentId, SubjectKey)`).
- Conversion is recorded server side from `OrderPaidEvent` and is idempotent per order through the
  unique index on `(ExperimentId, OrderId)`, so a replayed event cannot inflate metrics.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/experiments/assignments?recordExposure=true` | anonymous | Active assignments for the current subject |
| GET | `/api/v1/admin/experiments` | Admin | List experiments |
| GET | `/api/v1/admin/experiments/{id}` | Admin | Experiment detail |
| GET | `/api/v1/admin/experiments/{id}/results` | Admin | Exposures, conversions, rates, z-test |
| POST | `/api/v1/admin/experiments` | Admin | Create a draft experiment |
| PUT | `/api/v1/admin/experiments/{id}` | Admin | Update a draft experiment |
| POST | `/api/v1/admin/experiments/{id}/status` | Admin | `start`, `pause` or `complete` |

## Events

`ExperimentCreatedEvent`, `ExperimentUpdatedEvent`, `ExperimentStartedEvent`, `ExperimentPausedEvent`
and `ExperimentCompletedEvent` are raised by the aggregate and resolved by
`OutboxEventTypeRegistry` like every other domain event.

## Results

The results query returns per-variant exposures, conversions, conversion rate, total revenue and
revenue per subject, the expected and observed traffic share, a two-proportion z-test against the
first variant with p-value and 95 percent confidence interval, a sample ratio mismatch warning
(observed share deviates more than 5 points from the weight) and a minimum sample warning (fewer
than 100 exposures in a variant).

## Configuration

No new configuration keys. The feature is controlled by `FeatureManagement:ABTesting`, which exists
in every appsettings file; production defaults to `false`.

## Migration

`20261222062456_AddExperiments` creates `Experiments`, `ExperimentVariants`, `ExperimentAssignments`,
`ExperimentExposures` and `ExperimentConversions` with the unique indexes described above.

## Rollback

Set `FeatureManagement:ABTesting` to `false`; the public assignments endpoint then returns an empty
list and no experiment code runs. To remove the schema, revert the migration with
`dotnet ef database update <previous-migration>`; no other table references these tables.

## Manual verification

1. Create a draft experiment with two 50/50 variants and start it.
2. Call `GET /api/v1/experiments/assignments` twice with the same `X-Guest-Token`; both responses must
   return the same variant.
3. Place and pay for an order as that subject; open the admin results page and confirm one exposure
   and one conversion for the assigned variant.
4. Replay the same paid-order event; the conversion count must not change.
5. Call the admin results endpoint without an admin token; the API answers `401`.
