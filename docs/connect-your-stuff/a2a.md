---
title: Connect an agent over A2A
description: How another agent holds a Work it out conversation with codeably over the A2A protocol, version 1.0, JSON-RPC binding.
---

# Connect an agent over A2A

codeably speaks [A2A](https://a2a-protocol.org) 1.0 over its JSON-RPC binding. Another agent finds it by its
Agent Card and holds a Work it out conversation with it: it describes a change, a bug or an idea, answers
codeably's questions, and decides the draft codeably offers. Approving the draft files it in the project's
tracker. This is the same conversation [MCP `talk`](mcp.md#work-it-out-for-another-agent) holds. A2A adds a task
the client can read again, list and cancel.

## The Agent Card

```
https://<dashboard>/.well-known/agent-card.json
```

The card is also served at `/api/a2a/agent-card.json`. Both answer without sign-in. The card names one skill,
`work-it-out`, and one interface: JSON-RPC at `{dialogue.dashboard_url}/api/a2a`, protocol version `1.0`. It
declares streaming and no push notifications. Its `version` is the server's release.

Without `dialogue.dashboard_url` there is no card, because only the installation knows its public address. With
`dialogue.a2a_enabled` off, the card and the endpoint answer 404. Both settings are in Settings > Dialogue,
which shows the card's address.

## Signing in

The endpoint takes the same credentials as the dashboard API: a personal access token (`act` scope) or a token
from the installation's identity provider, as `Authorization: Bearer …`. The card lists a `bearer` scheme always
and an `oidc` scheme pointing at `{authority}/.well-known/openid-configuration` when a token authority is
configured.

`POST /api/a2a` needs `dialog.write` in at least one project. Each act goes through the dashboard's own
conversation routes with your credential, so the permissions, project scope, secret guard and refusals are the
ones the dashboard's message box has.

Every request names the protocol version, as the header `A2A-Version: 1.0` or the query parameter
`?A2A-Version=1.0`. Only `Major.Minor` counts. A request without a version is read as 0.3 and answered with
error -32009, which names 1.0.

## A task is a conversation

A task is one Work it out conversation. Its `id` and `contextId` are both the conversation's id. Its state is read
from the conversation each time you ask:

| State | When |
|---|---|
| `TASK_STATE_SUBMITTED` | The message was sent; the conversation has not opened yet. |
| `TASK_STATE_WORKING` | Nothing has answered your last message yet. |
| `TASK_STATE_INPUT_REQUIRED` | codeably waits for you: a reply, a question, an offered draft, or a line such as a filing or a failed turn. |
| `TASK_STATE_CANCELED` | A person took the conversation over in the dashboard. Further messages are refused with -32004. |

`status.message` carries codeably's side as text parts. When a draft is offered, a data part
`{"proposalId": …, "openQuestions": [...]}` is added. `history` is the transcript; `historyLength` keeps its
latest turns, and 0 leaves it out. Each ticket the conversation filed is an artifact, named by the ticket's
reference, with its row as a data part. A caller without `runs.read` gets no artifacts.

## Methods

| Method | What it does |
|---|---|
| `SendMessage` | Without `taskId` or `contextId` it opens a conversation on `metadata.project`, or on your only project; with several and none named it answers -32602 listing them. With one of them it continues that conversation; both, differing, is -32602. Text parts are the message. A data part `{"decide": {"proposalId": …, "decision": "approve" or "reject"}}` decides an offered draft. File parts (`raw`, `url`) answer -32005. |
| `GetTask` | The conversation as a task now. No open conversation on the id answers -32001. |
| `ListTasks` | Your open conversations that an agent leads, newest activity first, with `contextId`, `status` and `statusTimestampAfter` filters, `pageSize` (50 by default, at most 100) and an opaque `pageToken`. `statusTimestampAfter` keeps a task last updated at that moment or later. `includeArtifacts` adds the artifacts. |
| `CancelTask` | Deletes the conversation and its transcript for good and answers `TASK_STATE_CANCELED`. Only a conversation an agent leads can be canceled: one a person leads in the dashboard, or that no agent has written in, answers -32002 and is left alone. While a turn runs, or for a conversation you do not own, it answers -32002 too. |
| `SendStreamingMessage` | `SendMessage`'s send, answered as a stream of events until the turn settles. See [Streaming](#streaming). |
| `SubscribeToTask` | The task as `GetTask` reads it, then the turn as a stream. A canceled task answers -32004; no open conversation on the id answers -32001. |
| `GetExtendedAgentCard` | -32004: not offered. |
| Push notification config methods | -32003: not offered. |

A blocking `SendMessage` waits until the turn answers, for up to `dialogue.a2a_wait_seconds` (240). That stays
below the 300 seconds after which the ingress and the dashboard's proxy cut a silent request. Past the wait the
task reads `TASK_STATE_WORKING` with a status text saying so; read the reply with `GetTask`. With
`configuration.returnImmediately` it answers as soon as your message is in the conversation, with the state of
your message, never with an earlier reply.
A new conversation is always awaited until it is open, so its id works at once. The open and the wait for the
turn share one budget from the request's arrival.

## Streaming

`SendStreamingMessage` and `SubscribeToTask` answer `text/event-stream`. Each event is one `data:` line that
holds a JSON-RPC response with your request's `id`, and its `result` is a `task` or a `statusUpdate`. A refusal
before the first event, such as -32602 or -32001, is a plain JSON-RPC response, not a stream.

A streamed send sends, in order:

1. The task, `TASK_STATE_SUBMITTED` until a new conversation opens and `TASK_STATE_WORKING` after. It never
   carries an earlier reply.
2. A `TASK_STATE_WORKING` status update for each milestone of the turn: an agent started, a draft file written,
   a review verdict, a question to the person. When one read finds more than five, a line counts the ones it
   leaves out.
3. The settled status update. That is `TASK_STATE_INPUT_REQUIRED`, with the status message `GetTask` would
   give, or `TASK_STATE_CANCELED` when a person takes the conversation over or it is closed or deleted.

Then the stream closes. `SubscribeToTask` sends the current task first. On a working task it follows the turn
the same way. On a task in `TASK_STATE_INPUT_REQUIRED` it waits until your next message lands, then follows the
turn that message starts. That is the order for `returnImmediately`: send, then subscribe. When nothing lands
within the wait, the stream closes with no further event.

A stream with no change for `dialogue.a2a_wait_seconds` (240) sends a `TASK_STATE_WORKING` update saying so and
closes; subscribe again to follow on. While nothing happens, a `: keepalive` comment goes out every 15 seconds
so that no proxy cuts the stream for silence. The stream sets `Cache-Control: no-cache, no-transform` and
`X-Accel-Buffering: no`, so the dashboard's proxy and an nginx ingress pass events on as they come. If the
conversation can no longer be read mid-stream, for example because your token expired, the last event is a
JSON-RPC error.

Status updates carry no artifacts. Read the filed tickets with `GetTask` once the stream has closed.

## Example

```json
{"jsonrpc": "2.0", "id": 1, "method": "SendMessage", "params": {
  "message": {"messageId": "m-1", "role": "ROLE_USER", "parts": [{"text": "Add a dark mode to the settings page"}]},
  "metadata": {"project": "shop"}}}
```

```json
{"jsonrpc": "2.0", "id": 1, "result": {"task": {"id": "d-3f9a0c1b2d4e5f60", "contextId": "d-3f9a0c1b2d4e5f60",
  "status": {"state": "TASK_STATE_INPUT_REQUIRED", "timestamp": "2026-12-15T10:02:11.000Z",
    "message": {"messageId": "d-3f9a0c1b2d4e5f60:status:2", "role": "ROLE_AGENT",
      "parts": [{"text": "Which screens should follow the system theme?"}]}}}}}
```

```json
{"jsonrpc": "2.0", "id": 2, "method": "GetTask", "params": {"id": "d-3f9a0c1b2d4e5f60", "historyLength": 4}}
```

## Where it differs from A2A

- A conversation is one task. A `contextId` without a `taskId` continues that task rather than starting a new one.
- A blocking call answers `TASK_STATE_WORKING` once the wait is spent, instead of waiting without end.
- A stream closes once the turn settles in `TASK_STATE_INPUT_REQUIRED`, not only at a terminal state, because a
  conversation never reaches one. It also closes after `dialogue.a2a_wait_seconds` without a change.
- Milestones are seen only by the server replica that runs the turn. A streamed send is always served there,
  because its send starts the turn. A `SubscribeToTask` served by another replica sends the task and the settled
  update without milestones, and it does not see a question the turn waits on until the turn speaks.
- A stream sends no `artifactUpdate` events. Filed tickets are read with `GetTask` after the stream.
- No task reaches `TASK_STATE_COMPLETED`: a conversation rests in `TASK_STATE_INPUT_REQUIRED` and ends with `CancelTask`.
- `CancelTask` deletes the conversation; a later `GetTask` answers -32001.
- A person who takes the conversation over in the very moment `CancelTask` runs can still lose it: the leader is read just before the delete, and the delete route does not read it again.
- A question a running turn waits on is held by the server replica that runs the turn. A request served by another
  replica reads the task as working until the turn speaks. The delete's refusal while a turn runs is per replica
  too, so a cancel served elsewhere can delete a conversation mid-turn.
- A first message whose conversation the server refuses to open reads `TASK_STATE_SUBMITTED` and then -32001.
  The refusal is not visible to the call, so that `SendMessage` waits out the whole `dialogue.a2a_wait_seconds`
  before it answers.

## One writer at a time

MCP `talk` and A2A share one claim: a conversation an agent writes in is led by the agent, and the dashboard reads
along and offers Take over. After Take over, a message over A2A is answered -32004 and the task reads canceled.
