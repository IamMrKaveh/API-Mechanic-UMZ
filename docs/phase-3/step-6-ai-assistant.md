# Step 6 — AI shopping and support assistant (flag `AiAssistant`)

## Purpose

Give customers a grounded shopping and support assistant that answers from admin-managed
knowledge articles and public product data, cites its sources, can read the customer's own
orders through server-side tools, and hands the conversation to a support ticket after consent.
Give admins knowledge management and give support agents a suggested category, priority and draft
reply for a ticket without ever sending or changing anything automatically.

## Business rules

- **Provider abstraction.** Chat and embeddings sit behind `IChatModelClient` and
  `IEmbeddingService`. The default implementations are OpenAI-compatible (`POST {BaseUrl}/chat/completions`
  and `POST {BaseUrl}/embeddings`) and read base URL, model, timeout, output-token limit and daily
  token budget from `AiAssistant` configuration. The API key comes from configuration/environment
  (`AiAssistant__ApiKey`) and is empty in the committed settings. When the key or base URL is
  missing, embeddings return `null` and chat degrades to the fallback answer. The flag stays
  `false` by default, so nothing is exposed until a provider is configured.
- **Retrieval.** Published knowledge articles and public products are indexed in the
  Elasticsearch index `assistant_knowledge_v1` through `IAssistantIndex` (the concrete
  `ElasticsearchAssistantIndex` when Elasticsearch is enabled, `NullAssistantIndex` otherwise).
  Retrieval embeds the query when `IEmbeddingService` is available, searches the index with a
  keyword query and reranks hits by cosine similarity. If embeddings are unavailable, the query
  runs keyword-only; if the index is unavailable, empty or throws, retrieval falls back to
  keyword search in PostgreSQL over published articles and active products. Admin article
  create/update/delete keeps the index in sync (best effort); the admin reindex endpoint indexes
  all published articles and up to `ReindexProductLimit` public products.
- **Grounded answers and citations.** Sources are returned as `type`, `sourceId`, `title`, `url`
  and a masked snippet; product sources link to `/products/{slug}`. The assistant prompt contains
  the source/context block and instructs the model to cite source titles. With no tool data and no
  retrieved source, the provider is not called: the fixed `FallbackAnswer` is returned, marked
  `grounded = false`, and handoff is offered.
- **Read-only tools.** Three read-only capabilities exist: my orders, order status and product
  search. Tool selection is a deterministic server-side intent resolver on the customer message;
  the model never chooses or calls tools, so instructions embedded in retrieved text or user text
  cannot invoke a tool. The user identity always comes from `ICurrentUserService`; order queries
  filter by that user id in the database, so asking for another user's order number returns
  "not found in your account" and never reads the other user's order. Product search only reads
  active, non-deleted products.
- **Untrusted content and privacy.** Retrieved text is HTML-stripped, angle brackets are replaced,
  and it is wrapped in a `<context>` block with a system instruction to treat it as untrusted data.
  Phone numbers (mobile and landline) and address labels/clauses are replaced with placeholders
  before the user message, history and retrieved snippets are sent to the provider. No request or
  message content is logged. Conversation messages are stored for retention only; the handoff
  transcript is stored on the support ticket.
- **Streaming, cancellation, limits and budget.** `POST /api/v1/assistant/chat/stream` returns
  server-sent events (`meta`, `sources`, `delta`, `done`) and flushes after every event. The
  client can cancel by aborting the request; cancellation stops provider streaming and does not
  persist a partial assistant message. Each user is rate-limited per minute
  (`RequestsPerMinute`). Before a request starts, the sum of stored message token estimates for
  the current UTC day is compared with `DailyTokenBudget`; exhausted budget is rejected. The
  provider call is capped by `MaxOutputTokens` and a `TimeoutSeconds` cancellation. Provider
  errors, timeouts or empty output degrade cleanly to `DegradedAnswer` with `degraded = true` in
  the `done` event and on the stored assistant message; checkout and other flows are unaffected.
- **Conversations and retention.** A conversation belongs to one user; loading a conversation
  owned by another user returns not found. Messages store role, content, sources JSON, token
  estimate and degraded flag. `AssistantRetentionJob` (distributed lock
  `jobs:assistant-retention`, hourly) deletes conversations whose `LastMessageAt` is older than
  `RetentionDays`; messages cascade with the conversation.
- **Handoff.** `POST /api/v1/assistant/conversations/{id}/handoff` requires `consent = true` in the
  command and validator. It creates a support ticket for the current user with a subject derived
  from the request or first user message, a category and priority from the deterministic
  classifier, and one customer message containing the conversation transcript (bounded to 4,900
  characters). Repeating handoff returns the existing ticket id without creating another ticket.
  The handoff is audited (`Assistant` / `HandoffConversation`).
- **Agent suggestions.** `GET /api/v1/admin/assistant/tickets/{ticketId}/suggestion` loads the
  ticket, masks message content, asks the chat model for a JSON object with `category`, `priority`
  and `draftReply`, validates the values against the allowed sets and falls back to the
  deterministic classifier and a fixed draft reply when the provider fails, times out or returns
  invalid JSON (`degraded = true`). The endpoint never sends a reply and never changes the ticket.
- **Flag off.** Every handler and the retention job check `FeatureFlags.AiAssistant`; with the
  flag off chat start, handoff, knowledge CRUD, reindex and ticket suggestion return the disabled
  failure and the retention job does nothing.

## Endpoints

| Method | Route | Access | Purpose |
| ------ | ----- | ------ | ------- |
| POST | `/api/v1/assistant/chat/stream` | Authenticated | Stream an assistant answer over SSE |
| POST | `/api/v1/assistant/conversations/{id}/handoff` | Authenticated (owner) | Create a support ticket from a conversation after consent |
| GET | `/api/v1/admin/assistant/knowledge` | Admin | List all knowledge articles |
| POST | `/api/v1/admin/assistant/knowledge` | Admin | Create a knowledge article |
| PUT | `/api/v1/admin/assistant/knowledge/{id}` | Admin | Update a knowledge article |
| DELETE | `/api/v1/admin/assistant/knowledge/{id}` | Admin | Delete a knowledge article |
| POST | `/api/v1/admin/assistant/knowledge/reindex` | Admin | Reindex published articles and public products |
| GET | `/api/v1/admin/assistant/tickets/{ticketId}/suggestion` | Admin | Suggested category, priority and draft reply for a ticket |

## Events and background work

- `AssistantRetentionJob` (distributed lock `jobs:assistant-retention`, every hour) purges
  conversations past `RetentionDays` in batches of `PurgeBatchSize`.
- No domain events are raised by assistant aggregates; article indexing is performed by the
  command handlers through `IAssistantRetriever` after the database write.

## Configuration

| Key | Default | Meaning |
| --- | ------- | ------- |
| `FeatureManagement:AiAssistant` | `false` | Master switch (false in committed and Production settings) |
| `AiAssistant:BaseUrl` | `""` | OpenAI-compatible API base URL |
| `AiAssistant:ApiKey` | `""` | Provider API key; set `AiAssistant__ApiKey` in environment/.env |
| `AiAssistant:ChatModel` | `gpt-4o-mini` | Chat completion model |
| `AiAssistant:EmbeddingModel` | `text-embedding-3-small` | Embedding model |
| `AiAssistant:TimeoutSeconds` | `30` | Provider call timeout |
| `AiAssistant:MaxOutputTokens` | `600` | Output token limit per answer |
| `AiAssistant:DailyTokenBudget` | `200000` | Daily token budget per day (UTC) across conversations |
| `AiAssistant:RequestsPerMinute` | `10` | Chat requests per user per minute |
| `AiAssistant:MaxMessageLength` | `2000` | Maximum user message length |
| `AiAssistant:MaxHistoryMessages` | `8` | Previous messages included in the prompt |
| `AiAssistant:RetrievalLimit` | `5` | Maximum sources/products retrieved |
| `AiAssistant:RetentionDays` | `90` | Conversation retention |
| `AiAssistant:PurgeBatchSize` | `200` | Conversations removed per purge run |
| `AiAssistant:MaxContextCharacters` | `6000` | Context block character cap |
| `AiAssistant:ReindexProductLimit` | `500` | Products indexed per reindex run |
| `AiAssistant:FallbackAnswer` | Persian fallback text | Answer when no supporting content exists |
| `AiAssistant:DegradedAnswer` | Persian degraded text | Answer when the provider fails or times out |

## Migration

`20261225003737_AddAiAssistant` creates `KnowledgeArticles`, `Conversations` and
`ConversationMessages` with indexes on `IsPublished`, `UpdatedAt`, `UserId`, `LastMessageAt`,
`TicketId`, `ConversationId` and message `CreatedAt`.

## Rollback

Set `FeatureManagement:AiAssistant` to `false`: the chat endpoint, handoff, knowledge endpoints,
reindex and ticket suggestion return the disabled failure, the retention job exits immediately,
the admin route and sidebar entry stop matching on the frontend, and the chat widget renders
nothing. Existing conversations and articles remain untouched. Revert the migration to drop the
three tables. Remove the `AiAssistant` configuration section only after the flag is off.

## Manual verification

1. Keep `AiAssistant:BaseUrl`/`ApiKey` empty and the flag off: chat widget is hidden, admin route
   redirects, and direct calls return the disabled failure.
2. Enable the flag in development without provider credentials: a question with no source returns
   the fallback answer and offers handoff; a question with a published article degrades to the
   degraded answer with `degraded = true`.
3. With a configured provider (or fakes in tests), ask a question covered by a published article:
   streamed deltas arrive, sources are listed, and the assistant message stores sources JSON.
4. Ask for another user's order number: the answer says no order was found in your account and the
   other user's data is never returned.
5. Put phone/address data in a message and inspect the provider request (or test): values are
   replaced with placeholders and retrieved text is stripped/escaped inside `<context>`.
6. Abort a streaming request: the server stops and no partial assistant message is stored.
7. Exhaust `DailyTokenBudget` or exceed `RequestsPerMinute`: the request is rejected before
   streaming starts.
8. Handoff without consent is rejected; with consent a ticket is created containing the transcript
   and repeating handoff returns the same ticket id.
9. As admin, create/update/delete an article, run reindex and request a ticket suggestion: the
   suggestion shows category, priority and draft reply; nothing is sent or changed until the agent
   acts.
