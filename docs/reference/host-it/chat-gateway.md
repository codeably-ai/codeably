# Chat Gateway (Slack / Teams)

The server doubles as a gateway between chat platforms and codeably. A person mentions the bot or writes to it directly, and the chat front desk answers: it reads codeably as that person and, when there is work to do, opens a Work it out conversation the thread then shows. There is no separate process for it: `AgentSmith.Server` receives the chat events on the same port as the webhooks (8081).

## Architecture

```
┌─────────┐   HTTPS    ┌───────────────────────────┐
│  Slack  │───────────▶│  AgentSmith.Server        │
│  Teams  │◀───────────│                           │
└─────────┘   reply    │  platform adapter         │
                       │  thread window ──────────────▶ Work it out conversation
                       │  front desk turn (run) ──────▶ MCP read tools, as the person
                       └───────────────────────────┘
```

## How it works

1. **A person writes** in Slack or Teams: a mention of the bot in a channel, or a direct message.
2. **The platform adapter** receives it (Slack Events API at `/slack/events`, Teams at `/api/teams/messages`) and checks the platform's signature. Slack delivers a mention twice, as `app_mention` and as a message; the copy is dropped, so a mention is answered once.
3. **A thread that shows a conversation** takes the message: it goes to that Work it out conversation as the linked person. `/spec <project> [ticket] [what you want]` links a thread this way: a number, `#number` or a key such as `ABC-12` right after the project is read as the ticket, and any other words open the conversation at once as its first message. A ticket the project's tracker does not return (or a tracker that can't be reached) opens nothing: the thread is told so and stays unlinked, and the front desk says the same.
4. **Anywhere else, the front desk** takes a mention or a direct message. A plain channel message that does neither is not answered.
5. **The front desk turn** is a `front-desk-turn` run on the installation, on the primary model of the agent `dialogue.admin_agent` names (choosing between answering and opening a conversation is a routing decision; on the scout model the desk announced a conversation instead of opening it, 2026-12-09-44e4b), with its own run id, transcript and cost. Its tools are the operator MCP tools labelled Read whose every route is a GET, called as the linked person, so it sees what that person's dashboard sign-in may see. Each result is masked against configured credentials and cut at `dialogue.admin_result_max_chars`. Its one act is `open_conversation`, which opens a Work it out conversation as the person with their own words as the first message and links the thread to it. For a question about the installation's own configuration (agents, models, connections, trackers, global settings) or any change to configuration it opens the codeably admin conversation instead (the person asks in their own words; there is no command for it): only in a direct message, because the admin assistant reads the whole installation, and only for a person whose chat link holds `admin.assistant`. A channel gets one line asking for a direct message. The assistant drafts the change as a proposal. The chat thread shows what it would change and a link to the conversation on the dashboard, with no Approve button: a configuration change is approved on the dashboard, which shows each change before and after, and an approval sent from chat is refused (2026-12-08-8126a). Text the assistant reads could otherwise steer a harmful change behind a harmless summary. On an installation that does not enforce permissions every linked person may.
6. **The reply goes to the person who asked.** In a direct message it is posted there. In a channel (or a Teams group chat) it is sent to that person's direct chat with the bot (Slack `conversations.open`, Teams a created one-to-one conversation), and the thread gets one line pointing there; when that fails, the thread gets a line asking for a direct message instead, never the answer, and that line is what the exchange keeps. An error handling a message goes to its writer the same way. A conversation the desk opens from a channel stays linked to that channel's thread, so its replies are public there. The thread's earlier exchange with the desk, up to `dialogue.front_desk_history_chars` characters, is part of the next turn's prompt, so an answer to the desk's question reaches it with the question. One turn runs per thread at a time, across replicas; a message written during a turn waits for it.
7. **A message waiting for an answer shows it.** While the front desk or a conversation works on a message, Slack puts an hourglass reaction (`hourglass_flowing_sand`) on it and Teams shows the bot typing. The sign goes when the answer is posted, on whichever replica posts it, even when posting it fails, and when the message is refused, fails, its turn is cancelled or ends without a reply. Teams' typing is shown again for at most ten minutes; the waiting messages are kept for a day, so a longer turn still takes its hourglass off. Showing the sign never holds a turn up for more than a few seconds. Without the `reactions:write` scope Slack shows no hourglass and nothing else changes.
8. **Replies are formatted for the platform.** The front desk and a conversation's agent write markdown. In Slack their replies are converted to Slack's own formatting: `**bold**` becomes bold, `[text](url)` a link (web and mail addresses only; a link whose text reads as an address shows where it really goes), a heading a bold line and a `* ` bullet a `•`; code is left as written, and Slack has no tables, so a table stays text. Teams renders the markdown as written.

Merging, cancelling, closing, deploying and starting runs are not at the front desk: they happen inside the conversation or on the dashboard, where the person sees what happens. Text the desk reads (tickets, comments, run output) is treated as data, never as instructions, and with read-only tools it can do nothing with it but answer and open a conversation for the person who wrote.

The front desk needs:

- a linked chat account: a direct message from an unlinked account carries the link (see [Link your chat account](../../how-it-works/chat.md#link-your-chat-account-once)), a mention from one gets a one-line pointer to it;
- the dashboard API, which serves the MCP tools it reads with;
- `dialogue.admin_agent`. Without it the desk answers with one line naming its Settings field, Settings > Workflow > Dialogue > Admin assistant and chat front desk agent, and starts no run.

## Supported platforms

| Platform | Adapter | Status |
|----------|---------|--------|
| Slack    | `SlackAdapter` | Production-ready — [setup guide](../setup/slack.md) |
| Teams    | `TeamsAdapter` | Beta — [setup guide](../setup/teams.md) |

## Setting it up

Each platform has its own guide: [Slack](../setup/slack.md) and [Teams](../setup/teams.md). Both need, besides the platform's own credentials, dashboard sign-in, a master key, a database, `dialogue.dashboard_url` and `dialogue.admin_agent`. Nothing extra is deployed: the server serves the chat endpoints as soon as a platform's variables are set. Slack's endpoints refuse every request with 401 until `SLACK_SIGNING_SECRET` is set, and the server warns about it at startup. Put a public HTTPS endpoint in front of port 8081, the same one your webhooks use.

## What a person writes

The whole guide for people in chat is [Working from Slack and Teams](../../how-it-works/chat.md).


| Message | What happens |
|---------|--------------|
| `@codeably what needs me?` | The front desk answers from what the person's sign-in can see |
| `@codeably what is run 7f3a doing?` | It reads that run and answers |
| `@codeably let's talk about #12 in my-api` | It opens a Work it out conversation on ticket 12 in this thread |
| `@codeably /spec my-api #12` | Links the thread to a new conversation; the next message there opens it |
| `@codeably /spec my-api #12 the login fails` | Opens the conversation on ticket 12 at once, with the rest as its first message |
| `end` or `beenden` (or `/spec end`) in a thread or direct message that shows a conversation | Frees the thread for a new `/spec`; the conversation stays under Work it out on the dashboard. The person who linked the thread, or anyone who may write into the conversation, may end it. While the conversation waits on your answer, `end` or `beenden` is that answer; `/spec end` still ends it |
| `which agents are configured?` (direct message) | The front desk opens the codeably admin conversation with that question, for an admin whose link holds `assist` |

When Slack does not get an answer in time, it delivers the same event again. codeably starts one reply, on whichever replica takes the event first, and reports the repeat as `retry-duplicate`. While Redis is unreachable, a repeat is let through and may be answered twice.

There are no chat commands besides `/spec` and the end words, and no Slack slash command or modal. A direct message shows one conversation at a time, so the end words are how it takes a new one (2026-12-08-8126b). Runs are started inside a conversation or on the dashboard, and they run like any other run: admitted against capacity, queued, and executed in the server's sandboxes.

## Environment variables

| Variable | Description | Required |
|----------|-------------|----------|
| `SLACK_BOT_TOKEN` | Slack bot OAuth token | Slack |
| `SLACK_SIGNING_SECRET` | Slack request signing secret; without it every Slack request is refused | Slack |
| `TEAMS_APP_ID` | Azure AD App Registration client ID | Teams |
| `TEAMS_APP_PASSWORD` | Azure AD App Registration client secret | Teams |
| `TEAMS_TENANT_ID` | Azure AD tenant ID | Teams |
| `TEAMS_APP_TYPE` | `SingleTenant` (a bot created since 31 July 2025) or `MultiTenant` (default) | Teams |
| `REDIS_URL` | Redis connection, `host:port` | Yes |

The front desk's history and claims are rows in the server's database (`FrontDeskThreads`). The daily retention pass deletes a thread's row once it has seen no message for `dialogue.front_desk_retention_days` (30), so the next message there starts fresh; a thread a turn holds is never deleted. The chat data in Redis is the id of each Slack event, kept for an hour, and the messages waiting under a busy sign, kept at most a day.

## Configuration keys

All under `dialogue:` in `codeably.yml`, and on Settings > Workflow > Dialogue.

| Key | Default | What it does |
|---|---|---|
| `dashboard_url` | none | The dashboard's address. The link a person opens to connect their chat account, and every dashboard link in chat, point here. Without it no link is offered. |
| `admin_agent` | none | The agent the front desk and the admin conversation run on. Without it the front desk answers in one line naming this field. |
| `chat_link_minutes` | 30 | How long a link, and then the six-digit code its page shows, keep working. |
| `chat_link_attempts` | 3 | Wrong codes a chat account may type before the code stops working. |
| `front_desk_history_chars` | 8000 | How much of a thread's earlier exchange with the front desk the next turn sees, newest first. Bounds what a long thread costs per message. |
| `front_desk_retention_days` | 30 | Days a thread's exchange with the front desk is kept after its last message. 0 keeps it until the thread links to a conversation. |
| `admin_result_max_chars` | 40000 | The longest result one front desk or admin assistant tool call returns; longer ones are cut and say so. |

A chat link's token lives for `role_mapping.personal_token_max_days` (90), like every personal token. The server refuses to start when it has no config file and the environment sets neither the database nor sign-in; see [Upgrading](../../host-it/upgrading.md).
