---
name: agentic-ui-architecture
description: Core rules for letting an AI agent operate an existing application UI. Use when designing or explaining an agentic UI, deciding between a query tool, a UI action and an approved command, choosing where code belongs (tool, action contract, dispatcher, handler, screen context), or adding agent support to another application.
---

# Agentic UI architecture

The agent operates the screens an application already has. It does not generate UI, and it never touches the DOM, component state or arbitrary URLs.

## The flow

```
user message + screen context
  -> model selects a tool
  -> backend tool validates the arguments and emits a UI action
  -> frontend dispatcher validates the action and finds its handler
  -> handler uses the router, URL filters or form draft
  -> the existing screen loads data through the existing API
  -> execution result
```

Two results exist and must stay separate. A tool that succeeded has produced a request. The action succeeded only when the screen has loaded its data.

## Choose the level of autonomy

Decide this per operation, before writing code.

| The user | Level | Build |
|---|---|---|
| asks a question | none | Query tool, answer in the chat |
| wants to see something | Navigation | UI tool that opens or filters a screen |
| wants to prepare a change | Assisted execution | UI tool that fills in a form, the user saves |
| tells the agent to make the change | Human-approved execution | Command tool that proposes, the user approves |

Take the lowest level that does the job. If a wrong guess is costly and a form exists, prefer the form. For human-approved execution, use the `agentic-ui-approval` skill.

## Where code belongs

| Concern | Place | Must not |
|---|---|---|
| Understanding the request | Model, guided by tool descriptions | decide permissions or business rules |
| Argument validation, record lookup | Backend tool | write data |
| Action id, contract version, context version | `ToolSession` | come from the model |
| Contract checks, stale context, unsaved changes | Frontend dispatcher | know about orders or products |
| Moving the UI | Handler | call the API |
| Business rules | Domain and application layer | be repeated in prompts |
| Showing messages and approvals | Chat panel | contain feature-specific code |

## Rules that hold everywhere

1. The screen works completely without the agent.
2. Filters live in the URL, so the user and the agent share one mechanism.
3. Tools are specific. Never add a generic `navigate(url)`, `run_sql`, `call_api` or `click(selector)` tool.
4. Validate with a strict schema on both sides. Reject unknown fields.
5. When several records match, reject and list the candidates. The agent asks, it does not pick.
6. Send the minimum context: screen id, filters, selected entity, version. No DOM, no form contents, no full records.
7. An action that depends on what is on screen carries `expectedContextVersion`. An action that names its target does not.
8. Unsaved form changes are never discarded without asking.
9. "Today" is resolved on the server, in the business time zone.
10. The mode (conversational or agentic) is enforced by the list of tools sent to the model, not by the prompt.

## Applying this to another application

Start with one list screen. Move its filters to the URL, publish its context, add one `*.list.open` action and one tool, and get the execution result right. Add follow-up filters next, then a prepared form. Leave approved commands for last.

Reference code: `src/frontend/src/agentic-ui` and `src/backend/AgenticUI.Infrastructure/Assistant`.
