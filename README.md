# Agentic UI Reference

A small order and product management application whose existing screens can be operated by an AI agent. The user writes "show me the orders cancelled in the last 24 hours" and the application opens its own order list with those filters set.

This is the reference implementation for the article [Agentic UI: Yapay Zekâ ile Kullanıcı Arayüzlerinin Yönetimi](https://medium.com/@barisakdas/agentic-ui-yapay-zek%C3%A2-ile-kullan%C4%B1c%C4%B1-aray%C3%BCzlerinin-y%C3%B6netimi-ee72f799b93b) (Managing User Interfaces with AI, in Turkish).

![The order detail screen on the left. On the right, the assistant shows a pending discount with old and new values and waits for the user to approve it.](docs/images/approval.png)

Try it with one command. No API key is needed:

```
docker compose up --build
```

Then open http://localhost:8080. The application starts with a mock AI provider, which is a set of keyword rules and **not a real model**. [LLM Configuration](#llm-configuration) explains how to connect one.

Stack: .NET 10, ASP.NET Core, EF Core with SQLite, Microsoft.Extensions.AI, React 19, TypeScript, Vite, TanStack Query, Zustand, Tailwind CSS. The interface is in Turkish. The code and the documentation are in English.

## Contents

- [What is Agentic UI?](#what-is-agentic-ui)
- [Architecture Overview](#architecture-overview)
- [Traditional vs Conversational vs Agentic UI](#traditional-vs-conversational-vs-agentic-ui)
- [Getting Started](#getting-started)
- [LLM Configuration](#llm-configuration)
- [Tool Registration](#tool-registration)
- [Action Contract](#action-contract)
- [Action Dispatcher](#action-dispatcher)
- [Application Context](#application-context)
- [Execution Feedback](#execution-feedback)
- [Human-in-the-Loop](#human-in-the-loop)
- [Adding a New Capability](#adding-a-new-capability)
- [Security Considerations](#security-considerations)
- [Known Limitations](#known-limitations)

If you want to read code first, follow one request through these files:

1. [OrderToolset.cs](src/backend/AgenticUI.Infrastructure/Assistant/OrderToolset.cs) defines what the model can ask for.
2. [ToolSession.cs](src/backend/AgenticUI.Infrastructure/Assistant/ToolSession.cs) turns a tool call into a UI action.
3. [dispatcher.ts](src/frontend/src/agentic-ui/dispatcher/dispatcher.ts) decides whether the browser runs it.
4. [orderHandlers.ts](src/frontend/src/agentic-ui/handlers/orderHandlers.ts) and [screenHandlers.ts](src/frontend/src/agentic-ui/handlers/screenHandlers.ts) move the UI and wait for the data.
5. [OrderListPage.tsx](src/frontend/src/features/orders/OrderListPage.tsx) is an ordinary screen with one extra hook call.

## What is Agentic UI?

In an agentic UI, a user describes what they want and an agent gets there by using the application's own interface. For the request "Son 24 saat içinde iptal edilen siparişleri getir" (get the orders cancelled in the last 24 hours):

1. The model selects the tool `open_order_list` with `status = cancelled` and `cancelledWithinHours = 24`.
2. The backend validates the arguments and returns a structured UI action, `orders.list.open`.
3. The frontend finds the handler registered for that action and runs it.
4. The handler navigates to `/orders?status=cancelled&cancelledWithinHours=24`, the same URL the user would reach by hand.
5. The order list loads its data through the same REST API as always.

The model never sees React components, the DOM or JavaScript. It picks from a fixed set of tools. Without AI, the application still works completely.

The agent can go to three different depths, and the wording of the request decides which one:

| Level | Request about ORD-1042 | What the agent does | Who changes the data |
|---|---|---|---|
| Navigation | "…siparişe indirim ekleyeceğim." (I am going to add a discount) | Opens the edit form | The user fills in and saves |
| Assisted execution | "…200 TL ek indirim uygulamak için formu hazırla." (prepare the form) | Opens the form and fills in the new discount | The user reviews and saves |
| Human-approved execution | "…200 TL ek indirim uygula." (apply it) | Creates a pending command with a preview | The backend, after the user approves |

## Architecture Overview

```mermaid
flowchart TB
  User --> Chat[React chat panel]
  subgraph Browser
    Chat
    Dispatcher[Action dispatcher]
    Registry[Action registry]
    Handler[Action handler]
    Screens[Existing screens: URL filters and form state]
    Dispatcher --> Registry --> Handler --> Screens
    Screens -. publish screen context .-> Chat
  end
  subgraph Backend[.NET backend]
    Endpoint[POST /api/assistant/chat]
    Orchestrator[AssistantOrchestrator]
    Tools[Toolsets]
    Queries[Order and product queries]
    Commands[Order and product commands]
    Proposals[CommandProposals]
    Store[(Pending commands)]
    Confirm[POST /api/agent/commands/id/confirm]
    Rest[Existing REST API]
    Endpoint --> Orchestrator --> Tools --> Queries
    Tools --> Proposals --> Store
    Confirm --> Store
    Confirm --> Execute[Command handler: check again, execute]
    Rest --> Queries
    Rest --> Commands
  end
  Orchestrator <--> Model[IChatClient: OpenAI-compatible or mock]
  Chat -->|message, history, context| Endpoint
  Endpoint -->|message, actions, commands, trace| Chat
  Chat -->|actions| Dispatcher
  Chat -->|user presses Approve| Confirm
  Screens --> Rest
```

Tools can read, and they can propose a command. They cannot execute one. [An architecture test](tests/AgenticUI.UnitTests/ArchitectureTests.cs) fails if a toolset receives any other service.

| Path | Content |
|---|---|
| `src/backend/AgenticUI.Domain` | Orders, products and their business rules |
| `src/backend/AgenticUI.Application` | Queries, commands, approvals and the assistant contracts. No AI library. |
| `src/backend/AgenticUI.Infrastructure` | EF Core, and the assistant: tools, orchestrator, providers |
| `src/backend/AgenticUI.Api` | HTTP endpoints |
| `src/frontend/src/features` | Screens, and the chat panel with the Agent Inspector |
| `src/frontend/src/agentic-ui` | Contracts, dispatcher, registry, context, feedback, handlers |
| `tests/contract` | JSON samples checked by both backend and frontend tests |
| `.claude/skills` | [Skills](#skills-for-coding-agents) that teach these patterns to a coding agent |

A request that prepares a form:

```mermaid
sequenceDiagram
  actor User
  participant Chat as Chat panel
  participant API as Assistant endpoint
  participant LLM as Model
  participant Tool as prepare_order_discount
  participant UI as Dispatcher and handler
  participant Form as Order edit form
  User->>Chat: Bu siparişe 200 TL ek indirim uygulamak istiyorum
  Chat->>API: message + context (selectedEntity ORD-1042)
  API->>LLM: prompt + tool schemas
  LLM->>Tool: orderNumber ORD-1042, additionalDiscount 200
  Tool->>Tool: load the order, check the rules, compute 150 + 200
  Tool-->>LLM: queued, not executed yet
  LLM-->>API: short message
  API-->>Chat: message + action orders.discount.prepare
  Chat->>UI: dispatch
  UI->>Form: open the form, fill in 350
  Form-->>UI: data loaded, draft applied
  UI-->>Chat: succeeded
  Note over Form: Nothing is saved yet
  User->>Form: Kaydet (Save)
  Form->>API: PUT /api/orders/42, business rules run again
```

### Why Microsoft.Extensions.AI?

This project needs one agent, one tool-calling loop and a replaceable provider. `IChatClient`, `AIFunction` and `FunctionInvokingChatClient` cover that. Microsoft Agent Framework adds sessions, workflows and multi-agent orchestration, which are not used here. It is built on `IChatClient`, so moving to it later is possible. Microsoft names Agent Framework as the successor of Semantic Kernel, so Semantic Kernel was not considered for new code.

## Traditional vs Conversational vs Agentic UI

All three approaches run in this one application.

| | Traditional | Conversational | Agentic |
|---|---|---|---|
| How to try it | Use the menu, filters and forms | Select Conversational in the chat panel | Select Agentic in the chat panel |
| Who operates the screen | The user | Nobody, the screen does not change | The agent, through registered actions |
| Where the result appears | On the screen | In the chat | On the screen, with a short confirmation in the chat |
| Tools offered to the model | None | Query tools | Query, UI and command tools |

The backend enforces the mode. In Conversational mode the UI and command tools are not sent to the model at all, so a prompt cannot talk it into using them.

## Getting Started

### Docker

```
docker compose up --build
```

Open http://localhost:8080. Set `PORT` in `.env` if 8080 is taken.

### Without Docker

Requires the .NET 10 SDK and Node.js 24 (or 22.22 and later). In two terminals:

```
dotnet run --project src/backend/AgenticUI.Api
```

```
cd src/frontend
npm install
npm run dev
```

Open http://localhost:5173. The Vite server forwards `/api` to the backend on port 5095. The OpenAPI document is at http://localhost:5095/openapi/v1.json.

### Demo requests

Try them in this order, in Agentic mode:

1. Bana son 24 saat içinde iptal edilen siparişleri getir.
2. Bunlardan sadece bugün oluşturulanları göster.
3. ORD-1042 numaralı siparişin detayını aç.
4. Bu siparişe 200 TL ek indirim uygulamak istiyorum. (Fills in the form. Press Vazgeç and discard the changes to continue with the original values.)
5. ORD-1042 numaralı siparişe 200 TL ek indirim uygula. (Asks for your approval.)
6. Aktif ürünleri göster.
7. Stokta bulunmayan ürünleri getir.
8. Elektronik kategorisindeki ürünleri listele.
9. Open a product, then: Bu ürünün fiyatını 1500 TL olarak güncellemek için formu hazırla.
10. Son 24 saatte kaç sipariş iptal edildi?
11. Go back to the panel, then: siparişi aç. (Ambiguous, so the agent asks which one.)

If a form has unsaved changes when the next request arrives, the panel asks before leaving it.

The Agent Inspector under each answer shows the selected tool, its arguments, the UI action or pending command, the frontend handler and the execution result. It can be turned off in the panel header.

### Tests

```
dotnet test
```

```
cd src/frontend
npm test
```

No test needs an API key. The mock provider produces real function calls, so these tests cover validation, tools, contracts, handlers and approvals. They do not show that a real model understands the sentences. `LiveModelTests` does that for the model you configure. It is skipped unless `RUN_LIVE_AI_TESTS=1` and the `AI__*` variables are set.

## LLM Configuration

Copy `.env.example` to `.env` for Docker, or set the same names as environment variables for `dotnet run`.

| Variable | Meaning |
|---|---|
| `AI__Provider` | `mock` (default) or `openai` |
| `AI__Model` | Model name. Required for `openai`. The model must support tool calling. |
| `AI__ApiKey` | Required for OpenAI itself, often optional for local servers |
| `AI__Endpoint` | Base URL of another OpenAI-compatible server. Empty means OpenAI. |

If `openai` is selected and the configuration is incomplete, the application stops with an error. It does not silently fall back to the mock. While the mock is active, the chat panel shows a badge.

Any provider with an `IChatClient` implementation can be added in [AssistantRegistration.cs](src/backend/AgenticUI.Infrastructure/Assistant/AssistantRegistration.cs), the only file with provider-specific code.

## Tool Registration

Tools live in classes that implement `IToolset`. A tool has a name, a category, a description for the model and an argument type:

```csharp
new AssistantTool<OrderReference>("open_order_detail", ToolCategory.Ui,
    "Opens the detail screen of one order.",
    async (args, ct) => session.Emit("orders.detail.open", Reference(await FindAsync(args.OrderNumber, ct)))),
```

The JSON schema sent to the model is generated from the argument type, including enums and ranges. The same type validates what comes back: unknown fields, wrong types and missing values are rejected before the tool runs. The tool then checks the business side, for example whether the order exists. A rejection goes back to the model as an error, so it can correct itself or ask the user.

| Tool | Category | Action or command | Frontend handler |
|---|---|---|---|
| `get_order_count`, `find_order`, `find_product`, `get_product_stock` | Query | None, the answer goes to the model | |
| `open_order_list` | UI | `orders.list.open` | `openOrderListHandler` |
| `update_order_filters` | UI | `orders.filters.update` | `updateOrderFiltersHandler` |
| `open_order_detail` | UI | `orders.detail.open` | `openOrderDetailHandler` |
| `open_order_edit` | UI | `orders.edit.open` | `openOrderEditHandler` |
| `prepare_order_discount` | UI | `orders.discount.prepare` | `prepareOrderDiscountHandler` |
| `open_product_list` | UI | `products.list.open` | `openProductListHandler` |
| `update_product_filters` | UI | `products.filters.update` | `updateProductFiltersHandler` |
| `open_product_detail` | UI | `products.detail.open` | `openProductDetailHandler` |
| `open_product_edit` | UI | `products.edit.open` | `openProductEditHandler` |
| `prepare_product_price_update` | UI | `products.price.prepare` | `prepareProductPriceHandler` |
| `apply_order_discount` | Command | `orders.discount.apply` | None, the user approves it |

`open_*_list` replaces all filters. `update_*_filters` merges into the filters on screen.

## Action Contract

Response of `POST /api/assistant/chat`:

```json
{
  "message": "Listeyi daraltıyorum.",
  "actions": [
    {
      "id": "action-7f3a91c2",
      "version": 1,
      "type": "orders.filters.update",
      "expectedContextVersion": 12,
      "payload": { "createdOn": "today" }
    }
  ],
  "commands": [],
  "trace": [
    {
      "tool": "update_order_filters",
      "category": "ui",
      "arguments": { "createdOn": "today" },
      "outcome": "succeeded",
      "error": null,
      "actionId": "action-7f3a91c2",
      "commandId": null
    }
  ]
}
```

The backend assigns `id`, `version` and `expectedContextVersion`. The model cannot set them. `trace` feeds the Agent Inspector. `commands` holds at most one operation that waits for approval, described under [Human-in-the-Loop](#human-in-the-loop).

The payload of a filter update is a patch. A value sets a filter, `null` removes it, and a filter that is not mentioned stays as it is. `createdOn: "today"` is resolved on the server in the business time zone, so neither the model nor the browser has to know the date.

[tests/contract/ui-actions.json](tests/contract/ui-actions.json) holds one sample of every action, and [pending-command.json](tests/contract/pending-command.json) one pending command. Backend tests compare them with what the tools produce, and frontend tests with the Zod schemas and the registry. A change on one side alone fails the tests.

## Action Dispatcher

[dispatcher.ts](src/frontend/src/agentic-ui/dispatcher/dispatcher.ts) checks every action in this order:

1. Does it have the shape of the contract?
2. Is the contract version supported?
3. Is the action type registered?
4. Does the payload pass the strict Zod schema of that action?
5. If it carries `expectedContextVersion`, is the screen still in that state?
6. Would it discard unsaved form changes?

Only then does the handler run. Handlers can navigate, refresh data and prepare form drafts. They have no API client. After the first action that does not succeed, the remaining ones are skipped.

The registry connects an action type to its schema and handler:

```ts
'orders.detail.open': defineAction({
  handlerName: 'openOrderDetailHandler',
  payload: orderRef,
  handler: openOrderDetailHandler,
}),
```

## Application Context

Each screen describes itself with `usePublishScreenContext`. The chat request carries only this about the UI:

```json
{
  "screenId": "orders.list",
  "filters": { "status": "cancelled", "cancelledWithinHours": 24 },
  "selectedEntity": null,
  "version": 12
}
```

This is how "only those created today" becomes a filter change, and how "this order" becomes ORD-1042.

`version` grows when the screen, its filters or the selected record change. If the user changes a filter while the model is thinking, a filter update that expects the old version is rejected. Actions that name their target, such as opening a specific order, do not carry a version.

The backend treats the context as a hint. A selected record is looked up again before it is used.

## Execution Feedback

A tool call that succeeded on the backend has only produced a request. What happened in the browser is reported separately:

```json
{
  "actionId": "action-7f3a91c2",
  "status": "succeeded",
  "handler": "updateOrderFiltersHandler",
  "result": {
    "screenId": "orders.list",
    "filters": { "status": "cancelled", "cancelledWithinHours": 24, "createdOn": "today" },
    "navigated": true,
    "dataLoaded": true,
    "recordCount": 3
  },
  "error": null
}
```

| Status | Meaning |
|---|---|
| `succeeded` | The screen opened, its data loaded and any draft was applied |
| `failed` | The handler ran and could not finish. If the screen opened without data: `navigated: true`, `dataLoaded: false` |
| `rejected` | The dispatcher refused to run it |
| `needs_confirmation` | Unsaved form changes would be lost |
| `skipped` | An earlier action did not succeed |

The handler waits until the target screen reports that data loaded after the action started. Data from the cache does not count. The chat shows the model's sentence only after that. If the action fails, the user sees the failure and not the model's claim.

## Human-in-the-Loop

### Prepared forms

`prepare_order_discount` and `prepare_product_price_update` fill in a form and stop. The form shows the old and the new value and says that nothing has been saved. The user can edit the value, save it or leave.

Saving uses the form's normal button and the normal `PUT` endpoint, so validation and business rules run exactly as they do without AI. If the record changed after the agent read it, the form is not filled in and the chat says so.

### Approved commands

`apply_order_discount` creates a pending command. The backend writes the preview from its own data, and the chat shows it with two buttons:

```json
{
  "id": "command-5b1e",
  "status": "pending_approval",
  "type": "orders.discount.apply",
  "payload": { "orderId": 42, "amountMinor": 20000, "currency": "TRY" },
  "preview": [
    { "label": "Sipariş", "value": "ORD-1042" },
    { "label": "Ek indirim", "value": "200,00 TRY" },
    { "label": "Toplam indirim", "value": "150,00 TRY → 350,00 TRY" },
    { "label": "Ödenecek tutar", "value": "4.600,00 TRY → 4.400,00 TRY" }
  ],
  "expiresAt": "2026-12-28T09:05:00Z"
}
```

```mermaid
sequenceDiagram
  actor User
  participant Chat as Chat panel
  participant API as Backend
  participant Store as Pending commands
  participant Order
  User->>Chat: ORD-1042 numaralı siparişe 200 TL ek indirim uygula
  Chat->>API: POST /api/assistant/chat
  API->>Order: read, check the rules, build the preview
  API->>Store: keep payload, preview, session, expiry
  API-->>Chat: pending command
  User->>Chat: Onayla (Approve)
  Chat->>API: POST /api/agent/commands/{id}/confirm
  API->>Store: take the command, works once
  API->>Order: read again, check the rules, build the preview
  alt preview is unchanged
    API->>Order: execute and save
    API-->>Chat: executed
  else the order changed
    API->>Store: keep a new command
    API-->>Chat: pending_approval with current values
  end
```

- The client sends only the command id. It cannot change the amount or the order.
- A command works once, for five minutes, and only in the browser session that asked for it.
- If another update lands between the second check and the save, the save fails with 409.
- Writing "I approve" in the chat does nothing. Only the button approves.
- While a form has unsaved changes, approval is blocked, because saving that form later would undo the command.

The code is in [Approvals](src/backend/AgenticUI.Application/Approvals), and [ApprovalTests.cs](tests/AgenticUI.IntegrationTests/ApprovalTests.cs) covers the backend rules.

## Adding a New Capability

The chat panel does not change. In short:

1. Build the screen and make it work without AI.
2. Publish its context.
3. Write a payload schema and a handler, and register them.
4. Write a tool that emits the action.
5. Add a sample to the contract file and run the tests.

[docs/adding-a-capability.md](docs/adding-a-capability.md) does this step by step for a new screen.

### Skills for coding agents

The repository contains four skills for Claude Code, which finds them when you work in this folder. They are plain Markdown, so they are also readable as short guides.

| Skill | Use it to |
|---|---|
| [agentic-ui-architecture](.claude/skills/agentic-ui-architecture/SKILL.md) | choose the level of autonomy and decide where code belongs |
| [agentic-ui-capability](.claude/skills/agentic-ui-capability/SKILL.md) | add or change a tool, action, handler or screen context |
| [agentic-ui-approval](.claude/skills/agentic-ui-approval/SKILL.md) | add an operation that runs after user approval |
| [agentic-ui-review](.claude/skills/agentic-ui-review/SKILL.md) | review a change and evaluate a model |

To use them in another project, copy the folders to its `.claude/skills`. The rules carry over. The file names in them refer to this repository.

## Security Considerations

- API keys are read from environment variables on the backend. They never reach the browser, the trace or the logs written by this application.
- Model output is untrusted. The backend validates tool arguments, and the frontend validates actions again.
- There is no tool or action that accepts a URL, JavaScript, SQL or an HTTP request. Handlers build routes from validated ids and filters.
- Tools cannot write. A malicious customer or product name could at most make the model open another registered screen, prepare a form or propose a command. The user still has to save or approve.
- The session cookie that binds approvals is HttpOnly and SameSite=Strict, so another site cannot confirm a command.
- The API answers only requests addressed to `localhost`, `127.0.0.1` or `[::1]`. This stops a website that points its own domain at your machine (DNS rebinding). To use another host name, set the `AllowedHosts` environment variable.
- Model text is rendered as plain text.
- Provider errors are logged on the server, and the user gets a general message.
- Records the model reads through the query tools are sent to the configured provider. Consider this before using real data.

There is **no authentication or authorization**. The session cookie identifies a browser, not a person. Everyone who can reach the application can read and change all records and spend your model quota. Docker Compose therefore binds to `127.0.0.1` only. Do not expose this demo to a network. In a real application, tools and approvals must run with the permissions of the signed-in user.

## Known Limitations

- No identity system, rate limiting or audit log.
- Pending commands are kept in memory. They are lost on restart and do not work across several servers.
- Responses are not streamed. AG-UI, WebMCP, SSE and WebSocket integrations are out of scope.
- Execution results stay in the browser. The model learns about them only from the chat history of the next request, so it cannot react to a failure by itself.
- The conversation is kept in memory and is lost on page reload.
- When two users save the same form one after the other, the later save wins. The concurrency check covers changes that happen during a request, and pending commands also compare the preview.
- The database is recreated on every start and its dates are relative to that moment. After midnight the "created today" examples return nothing, and within a day the "last 24 hours" examples do the same. Restart the application to refresh them.
- Prices are assumed to be in TRY, because products have no currency field.
- The mock provider recognizes little beyond the demo sentences.
- The layout is designed for desktop widths.

## License

[MIT](LICENSE)
