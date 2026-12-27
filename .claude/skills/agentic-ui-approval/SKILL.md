---
name: agentic-ui-approval
description: How to let an AI agent request a data change that runs only after the user approves it. Use when adding a command tool, a pending command, a confirm endpoint or an approval card, or when reviewing human-in-the-loop behaviour, expiry, replay and concurrent approvals.
---

# Human-approved commands

The agent proposes, the user approves, the backend checks again and executes. The agent never holds something that can execute.

## Add a command

1. Write the payload as a record in the application layer, with a `CommandType` constant. Use ids and exact amounts, as in `ApplyOrderDiscount(OrderId, AmountMinor, Currency)`.
2. Implement `ICommandHandler`:
   - `PreviewAsync` loads current data, runs the business rules and returns label and value rows. Show the old and the new value of everything that changes.
   - `ExecuteAsync` changes the data through the domain object and saves with `SaveOrThrowConflictAsync`.
3. Register it in `DependencyInjection.cs` with `AddScoped<ICommandHandler, ...>()`.
4. Add a tool with `ToolCategory.Command`. It calls `CommandProposals.ProposeAsync` and hands the result to `session.RequestApproval`.
5. Mark the columns the decision depends on as concurrency tokens in `AppDbContext`.
6. Cover the cases below in `ApprovalTests`.

The approval card needs no change. It renders the preview rows of any command.

## What must stay true

| Rule | How it is done here |
|---|---|
| Values cannot change after the proposal | The payload stays on the server. The client sends only the command id. |
| The approval belongs to one session | The id of an HttpOnly, SameSite=Strict cookie is stored with the command. Use the signed-in user as well when there is one. |
| It works once | `PendingCommandStore.Take` removes the command atomically. |
| It expires | Five minutes, checked when the command is taken. |
| Rules run on current data | `ConfirmAsync` builds the preview again before executing. |
| The user approves what will happen | If the new preview differs, nothing runs and a new command is returned. |
| Nothing slips in between check and save | EF Core concurrency tokens make the save fail with 409. |
| The agent cannot approve | No tool reaches `CommandApprovals`, and `ArchitectureTests` checks the dependencies of the toolsets. |

## Mistakes to avoid

- Treating "yes, do it" in the chat as an approval. Only the button counts.
- Letting the model write the text the user approves. The backend writes the preview from its own data.
- Sending the amount or the record id back with the confirmation.
- Pressing the form's Save button from a handler.
- Saying that the change is done in the model's message. It is done when the confirm endpoint answers `executed`.
- Executing while the same record is open in a form with unsaved changes. Saving that form later would undo the command.

## Tests a command needs

Nothing changes on proposal. Several simultaneous approvals execute once. Another session is refused and does not use the command up. An expired, a rejected and an already executed command are refused. A changed record leads to a new approval. A record that no longer allows the operation leads to a business error.

## Before production

The store is in memory. With several servers, or if approvals must survive a restart, keep them in the database. Add authorization at proposal and at confirmation, and an audit record of who approved what.
