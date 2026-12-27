---
name: agentic-ui-capability
description: Step-by-step procedure for adding an agent capability to this repository, covering the backend tool, UI action, payload schema, handler, screen context and tests. Use when asked to let the assistant open, filter or prepare a new screen or form, or when changing an existing tool, action type or handler.
---

# Add an agentic UI capability

Read `docs/adding-a-capability.md` first. It has complete code for a new screen. This file is the working order and the mistakes to avoid.

If the capability changes data without a form, stop and use the `agentic-ui-approval` skill.

## Order of work

1. **Screen.** Confirm that a user can do the same thing by hand. If not, build that first.
2. **Context.** Call `usePublishScreenContext` in the screen with `queryStatus(query)`. Detail and edit screens also publish `selectedEntity`, with a label the tools can look up.
3. **Contract sample.** Add the action to `tests/contract/ui-actions.json`. Both test suites fail now, and they show what is missing.
4. **Handler.** Put it in `agentic-ui/handlers`. Use `openScreen` for navigation and `prepareForm` for a draft.
5. **Registry.** Spread the new actions into `agentic-ui/registry/registry.ts`.
6. **Tool.** Add an `AssistantTool<TArguments>` to a toolset. Register a new toolset in `AssistantRegistration.cs`.
7. **Tests.** Extend `AssistantTests` with the tool call and with invalid arguments, and update the tool count in `ArchitectureTests`.

`features/assistant` should not change. If it has to, feature knowledge is leaking into the chat panel.

## Names

| Tool | Action | Handler |
|---|---|---|
| `open_order_list` | `orders.list.open` | `openOrderListHandler` |
| `update_order_filters` | `orders.filters.update` | `updateOrderFiltersHandler` |
| `prepare_order_discount` | `orders.discount.prepare` | `prepareOrderDiscountHandler` |

## Writing the tool

- The description tells the model when to use the tool and how it differs from its neighbours. "Opens the order list with exactly these filters. Earlier filters are dropped. Use for new list requests." is useful. "Manages orders" is not.
- Put limits in the argument type: `required`, enums, `[Range]`, `[Description]`. They become part of the schema the model sees.
- `[Range]` only informs the model. Check the same limit in code, as `OrderFilter.EnsureValid` does.
- Look records up by the code the user knows and put the database id in the action payload yourself.
- Throw `ToolRejectedException` with a message the model can act on.
- Return only fields the model needs. Everything returned goes to the model provider.

## Filter updates

- The payload is a patch: a value sets a filter, `null` removes it, a missing field leaves it alone. Build it with `FilterPatch.Create` and read it with `filterPatchSchema` and `mergeFilters`.
- Emit it with `boundToContext: true`, so it is rejected if the user changed the screen in the meantime.
- Send relative days as `createdOn: "today"`, not as a date computed by the model.

## Verify

```
dotnet test
```

```
cd src/frontend
npm run lint
npm test
npm run build
```

Then try the sentence in the running application and read the Agent Inspector. Check the failure case too: stop the API and confirm that the chat does not claim success.

The mock provider only knows keyword rules. Add a rule to `MockChatClient` for the demo, and a sentence to `LiveModelTests` to learn whether a real model picks the right tool.
