# Adding a capability

This guide gives a new screen agentic support. The example is a customer list with a name filter. Orders and products follow the same pattern, so their code is the best reference when something is unclear.

You will touch these places:

| Step | File | Side |
|---|---|---|
| 1 | `features/customers/customers.ts`, `CustomerListPage.tsx`, `app/router.tsx` | Frontend |
| 2 | `CustomerListPage.tsx` | Frontend |
| 3 | `agentic-ui/handlers/customerHandlers.ts` | Frontend |
| 4 | `agentic-ui/registry/registry.ts` | Frontend |
| 5 | `Infrastructure/Assistant/CustomerToolset.cs`, `AssistantRegistration.cs` | Backend |
| 6 | `tests/contract/ui-actions.json` and tests | Both |

Nothing in `features/assistant` changes.

## 1. Make the screen work without AI

Build the REST endpoint, the page and the route first. If a user cannot do something by hand, the agent should not be able to do it either.

Keep the filters in the URL. The user and the agent then share one mechanism, and the page does not need to know who set a filter.

```ts
// src/frontend/src/features/customers/customers.ts
import { useQuery } from '@tanstack/react-query'
import { z } from 'zod'
import { api, type Page } from '../../lib/api'
import { withFilters } from '../../lib/filterUrl'

export interface Customer {
  id: number
  name: string
}

export const customerFilterSchema = z.strictObject({
  name: z.string().max(100).optional(),
})
export type CustomerFilters = z.infer<typeof customerFilterSchema>

export const customerPaths = {
  list: (filters: CustomerFilters = {}) => withFilters('/customers', filters),
}

export const useCustomers = (filters: CustomerFilters) =>
  useQuery({
    queryKey: ['customers', filters],
    queryFn: () => api.get<Page<Customer>>(withFilters('/api/customers', filters)),
  })
```

`z.strictObject` matters: it rejects fields the schema does not know.

## 2. Publish the screen context

One hook call tells the agent where the user is. It also tells handlers when the data has arrived.

```tsx
// src/frontend/src/features/customers/CustomerListPage.tsx
import { useSearchParams } from 'react-router'
import { queryStatus, usePublishScreenContext } from '../../agentic-ui/context/screenContext'
import { PageHeader, QueryState, TextFilter } from '../../components/ui'
import { readFilters, withFilters } from '../../lib/filterUrl'
import { customerFilterSchema, useCustomers } from './customers'

export function CustomerListPage() {
  const [params, setParams] = useSearchParams()
  const filters = readFilters(customerFilterSchema, params)
  const query = useCustomers(filters)

  usePublishScreenContext({
    screenId: 'customers.list',
    filters,
    ...queryStatus(query),
    recordCount: query.data?.totalCount ?? null,
  })

  if (!query.data || query.isError) return <QueryState error={query.error} onRetry={() => void query.refetch()} />
  return (
    <>
      <PageHeader title="Müşteriler" />
      <TextFilter label="Ad" value={filters.name ?? ''} onCommit={(name) => setParams(withFilters('', { name }).slice(1))} />
      <ul>{query.data.items.map((customer) => <li key={customer.id}>{customer.name}</li>)}</ul>
    </>
  )
}
```

On a detail or edit screen, pass `selectedEntity: { type, id, label }` as well. It is what "this customer" refers to. The label must be something your tools can look up.

Publish only what the agent needs. This object is sent to the model provider.

## 3. Write the handler

`openScreen` navigates and then waits until the screen reports fresh data. Use it for every action that opens something. It produces the right failure when the data does not load.

```ts
// src/frontend/src/agentic-ui/handlers/customerHandlers.ts
import { customerFilterSchema, customerPaths, type CustomerFilters } from '../../features/customers/customers'
import { defineAction, type HandlerContext } from '../dispatcher/dispatcher'
import { openScreen } from './screenHandlers'

const openCustomerListHandler = (filters: CustomerFilters, context: HandlerContext) =>
  openScreen(customerPaths.list(filters), { screenId: 'customers.list', filters }, context)

export const customerActions = {
  'customers.list.open': defineAction({
    handlerName: 'openCustomerListHandler',
    payload: customerFilterSchema,
    handler: openCustomerListHandler,
  }),
}
```

For follow-ups such as "only those created today", add a `*.filters.update` action. Its payload schema is `filterPatchSchema(customerFilterSchema)`, and the tool emits it with `boundToContext: true`. The dispatcher then rejects it if the screen changed in the meantime. `updateOrderFiltersHandler` shows the handler.

To fill in a form, use `prepareForm` in the handler, and `useFormDraft` and `useTrackUnsavedChanges` in the form. `prepareOrderDiscountHandler` and `OrderEditPage.tsx` show the whole path. Do not call the API from a handler.

## 4. Register the action

```ts
// src/frontend/src/agentic-ui/registry/registry.ts
export const actionRegistry: ActionRegistry = {
  ...orderActions,
  ...productActions,
  ...customerActions,
}
```

An action that is missing here is rejected as unknown.

## 5. Write the tool

Assume the application layer has a `CustomerQueries` service and this filter:

```csharp
public record CustomerFilter
{
    [Description("Full or partial customer name.")]
    public string? Name { get; init; }
}
```

```csharp
// src/backend/AgenticUI.Infrastructure/Assistant/CustomerToolset.cs
public sealed class CustomerToolset(CustomerQueries customers) : IToolset
{
    public IEnumerable<AssistantTool> CreateTools(ToolSession session) =>
    [
        new AssistantTool<CustomerFilter>("find_customer", ToolCategory.Query,
            "Finds customers and returns them to you, at most 10. Does not change the screen.",
            async (filter, ct) => await customers.SearchAsync(filter, 1, 10, ct)),

        new AssistantTool<CustomerFilter>("open_customer_list", ToolCategory.Ui,
            "Opens the customer list with exactly these filters.",
            (filter, _) => Task.FromResult(session.Emit("customers.list.open", filter)))
    ];
}
```

Register it in `AssistantRegistration.cs`:

```csharp
services.AddScoped<IToolset, CustomerToolset>();
```

Rules for tools:

- Inject query services, and `CommandProposals` if the tool proposes a change. `ArchitectureTests` enforces this.
- Mark required arguments with the C# `required` keyword.
- Throw `ToolRejectedException` with a clear message when a request cannot be done. The model reads that message.
- When a name matches several records, reject the call and list the candidates. Do not pick one.
- Return only the fields the model needs.
- Say in the description when to use the tool, and how it differs from similar ones.

## 6. Extend the contract and the tests

Add one sample to `tests/contract/ui-actions.json`:

```json
{ "id": "action-1", "version": 1, "type": "customers.list.open", "payload": { "name": "Ayşe" } }
```

Then:

1. In `AssistantTests.Every_action_matches_the_shared_contract_file`, add the tool call that produces the sample, in the same position. Set the screen context there if the tool needs one.
2. In `ArchitectureTests`, add the toolset to the tool list and update the expected number of tools.
3. Add invalid arguments to `Invalid_tool_call_is_rejected_and_produces_no_action`.
4. Add a sentence to `LiveModelTests` and run it with a real model.

The frontend contract test picks up the new sample by itself. It fails until the action is registered.

## Changing data without a form

Implement `ICommandHandler`, register it, and let a `ToolCategory.Command` tool propose the command. `ApplyOrderDiscount.cs` is the complete example. The approval card renders any command, so the frontend does not change. The [agentic-ui-approval skill](../.claude/skills/agentic-ui-approval/SKILL.md) lists the steps and the cases to test.

## Mock provider

To use the new screen with the mock provider, add a rule to `MockChatClient`. A real model needs no such change, because it reads the tool description.

## Checklist

- The screen is complete without the agent.
- Every filter the agent can set is visible and can be cleared by the user.
- The screen publishes its context, including the error state.
- Payload schemas are strict on both sides.
- Nothing is saved without the user pressing a button.
- Tool, action and handler names match: `open_customer_list`, `customers.list.open`, `openCustomerListHandler`.
