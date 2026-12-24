# Step 5 — Order fraud risk scoring (flag `RiskScoring`)

## Purpose

Score every new order for fraud risk with deterministic rules, keep an explainable factor list for
each score, hold fulfilment (never payment) of high-risk orders until an admin reviews them, and
train a shadow machine-learning model from those admin decisions. The model never blocks anything
by itself and never auto-cancels or auto-blocks an order.

## Business rules

- **Rules give the operative score.** Seven rules run against signals already available at checkout
  (no invasive device fingerprinting):
  - `NewAccountHighValue` (25) — account younger than `NewAccountDays` with an order at or above
    `NewAccountAmountThreshold`.
  - `OrderVelocity` (20, or 30 at `VelocityHighOrderThreshold`) — orders in the last
    `VelocityWindowHours`.
  - `PaymentFailureHistory` (15) — failed payment transactions in `PaymentFailureWindowDays`.
  - `AddressChanged` (10) — delivery address differs from the last prior order (requires a prior
    order).
  - `SharedIpVelocity` (25) — several distinct users ordering from the same IP in
    `SharedIpWindowHours`.
  - `UnusualOrderAmount` (20) — order amount at least `UnusualAmountMultiplier` times the
    customer's previous average, when that average is at least `UnusualAmountMinimumAverage`.
  - `MissingUserAgent` (5) — no user agent was captured at checkout.
- **Score** is the sum of triggered rule points, clamped to 0–100. Every triggered rule becomes a
  stored `RiskFactor` (code, label, points, description) so the admin sees why the score happened.
- **Hold, never cancel.** An assessment whose operative score reaches `HoldThreshold` becomes
  `Held`; `MarkOrderAsShipped` and `UpdateOrderStatus` to `Shipped` refuse with a business-rule
  error while the assessment is `Held` or `Rejected`. Payment, cancellation and refund paths are
  never blocked.
- **Admin review** moves a `Held` assessment to `Approved` (releases fulfilment) or `Rejected`
  (keeps fulfilment blocked). Rejection requires a reason. Both decisions are audited
  (`Risk` / `ApproveOrderRisk` or `RejectOrderRisk`) and become training labels
  (`Rejected` = fraud, `Approved` = legitimate).
- **Shadow model.** A logistic-regression model is trained only when the number of labelled
  outcomes reaches `MinimumLabelledOutcomes` (from settings, falling back to configuration) and
  both classes are present. The latest model scores every assessment into `ModelScore` and
  `ShadowModelVersion` while the rules stay operative. Training is deterministic (fixed learning
  rate, iterations, L2 and ordering); precision and recall are computed on a per-class holdout
  (or the full labelled set when it is too small for a holdout).
- **Promotion is explicit.** Promoting a model (`POST /models/{id}/promote`) sets
  `RiskSettings.ModelOperative = true` and demotes any previously operative model. Only then does
  the operative score come from the promoted model; `UpdateRiskSettings` refuses to enable
  `ModelOperative` when no operative model exists.
- **Fail-open.** Scoring runs after the order is created. If any rule throws, the failure is
  recorded on the assessment (`AttemptCount`, `LastError`) and checkout still succeeds; the
  background `RiskAssessmentJob` retries pending assessments up to `MaxScoringAttempts`, trains the
  shadow model when due, and purges assessments older than `RetentionDays`.
- **Privacy.** Only hashes are stored: checkout writes SHA-256 hex digests of the IP address and
  user agent (`Order.IpHash`, `Order.UserAgentHash`, max 64 chars) when the flag is on. The raw
  values are never persisted for risk scoring.
- **Customers see a neutral status only.** `OrderDto.RiskStatus` is `"UnderReview"` when the order
  has a `Held` or `Rejected` assessment and the flag is on; otherwise it is `null`. No score,
  factor or rule name is exposed to customers.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| GET | `/api/v1/admin/risk/assessments?status=` | Admin | Review queue, optionally filtered by status |
| GET | `/api/v1/admin/risk/assessments/{id}` | Admin | Assessment detail with factors and model versions |
| POST | `/api/v1/admin/risk/assessments/{id}/review` | Admin | Approve or reject a held assessment |
| GET | `/api/v1/admin/risk/settings` | Admin | Thresholds, minimum labelled outcomes, retention, model mode |
| PUT | `/api/v1/admin/risk/settings` | Admin | Update the settings above |
| GET | `/api/v1/admin/risk/models` | Admin | Trained models with precision, recall and operative flag |
| POST | `/api/v1/admin/risk/models/train` | Admin | Train a shadow model now |
| POST | `/api/v1/admin/risk/models/{id}/promote` | Admin | Promote a model to operative |

## Events and background work

- `OrderCreatedEvent` → `OrderCreatedRiskHandler` queues and scores the assessment when the flag is
  on.
- `RiskAssessmentJob` (distributed lock `jobs:risk-assessment`, every 10 minutes) retries pending
  assessments, trains the shadow model when new labels exist, and purges expired assessments.

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:RiskScoring` | `true` in `appsettings.json`, `false` in Production | Master switch |
| `RiskScoring:HoldThreshold` | `70` | Score at or above which fulfilment is held |
| `RiskScoring:MinimumLabelledOutcomes` | `50` | Labels required before training |
| `RiskScoring:RetentionDays` | `180` | Risk data retention |
| `RiskScoring:MaxScoringAttempts` | `5` | Retry attempts for pending assessments |
| `RiskScoring:RetryBatchSize` | `50` | Pending assessments per retry run |
| `RiskScoring:PurgeBatchSize` | `200` | Expired assessments per purge run |
| `RiskScoring:QueueListLimit` | `200` | Maximum rows in the admin queue |
| `RiskScoring:ModelTrainingLimit` | `5000` | Maximum labelled outcomes per training run |
| `RiskScoring:NewAccountDays` | `7` | New-account window |
| `RiskScoring:NewAccountAmountThreshold` | `5000000` | New-account high-value amount |
| `RiskScoring:VelocityWindowHours` | `24` | Order velocity window |
| `RiskScoring:VelocityOrderThreshold` | `3` | Standard velocity threshold |
| `RiskScoring:VelocityHighOrderThreshold` | `5` | High velocity threshold |
| `RiskScoring:PaymentFailureWindowDays` | `30` | Failed payment window |
| `RiskScoring:PaymentFailureThreshold` | `2` | Failed payments that trigger the rule |
| `RiskScoring:SharedIpWindowHours` | `24` | Shared IP window |
| `RiskScoring:SharedIpUserThreshold` | `2` | Distinct users sharing an IP |
| `RiskScoring:UnusualAmountMultiplier` | `5` | Multiple of previous average amount |
| `RiskScoring:UnusualAmountMinimumAverage` | `500000` | Minimum previous average for the amount rule |

Runtime settings (`RiskSettings` row) override `HoldThreshold`, `MinimumLabelledOutcomes`,
`RetentionDays` and `ModelOperative`; the rule thresholds come from configuration.

## Migration

`20261224233410_AddRiskScoring` creates `OrderRiskAssessments`, `OrderRiskFactors`, `RiskSettings`,
`RiskModels`, `RiskModelCoefficients`, and adds `IpHash` and `UserAgentHash` to `Orders`.

## Rollback

Set `FeatureManagement:RiskScoring` to `false`: checkout stops hashing signals, no assessment is
queued or scored, the shipping hold is never applied, `OrderDto.RiskStatus` stays `null`, and the
admin endpoints answer with the "feature disabled" failure. Existing rows remain untouched. Revert
the migration to drop the tables and the two order columns.

## Manual verification

1. Place an order with a new account, a high amount and several orders in 24 hours: the assessment
   is created with the triggered factors and a score above the threshold, and its status is `Held`.
2. Try to ship the held order (admin status update or `MarkOrderAsShipped`): the request is refused
   with the review message and the order stays in processing.
3. Approve the assessment in the admin queue: the order can now be shipped and the audit log
   records `ApproveOrderRisk`.
4. Reject another held assessment without a reason: the request is refused; with a reason it becomes
   `Rejected`, remains unshipable and the audit log records `RejectOrderRisk`.
5. Break a rule (for example by injecting a failing rule in a test): checkout still succeeds, the
   assessment stays `Pending` with `AttemptCount` and `LastError`, and the background job retries
   it.
6. With fewer labelled outcomes than the minimum, training is refused with the count message; after
   enough approve/reject decisions, training creates `model-v1` in shadow mode with precision and
   recall, and assessments record `ModelScore` and `ShadowModelVersion` while the rule score stays
   operative.
7. Promote `model-v1`: assessments now use the model score as the operative score and record
   `ModelVersion = model-v1`; try to enable `ModelOperative` before promoting: the request is
   refused.
8. Set the flag off: checkout behaves exactly as before (no hash, no assessment, no hold).
