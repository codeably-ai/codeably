# Working from Slack and Teams

You can work with codeably from Slack or Microsoft Teams: ask what is going on, talk a ticket or a new feature through, approve what comes out of it, and answer the questions a run asks. This page is for the person in chat. Setting up the bot is on the [Slack](../reference/setup/slack.md) and [Teams](../reference/setup/teams.md) setup pages, and how the gateway works inside is on [Chat gateway](../reference/host-it/chat-gateway.md).

Chat is a window onto the dashboard, not a second codeably. A conversation you hold in a thread is the same conversation you see under Work it out, and everything you do in chat is done as your own dashboard sign-in.

## Link your chat account once

codeably has to know who you are before it does anything for you. You do this once per chat account.

1. **Send the bot a direct message.** Anything works, "hi" included. If your account isn't linked yet, the bot answers with a link to the dashboard's `/link-chat` page.
2. **Open the link and confirm.** You sign in to the dashboard if you aren't already. The page shows the chat account you are about to link: its name and id when the chat platform sent a name, otherwise the id. It also shows the name you are signed in as, when your sign-in provides a readable one. Check them, then press the button.
3. **Type the code in the direct message.** The page now shows a six-digit code. Type it in your direct message with the bot, from the account the page names. The bot answers "Linked", and from then on that chat account acts as you.

<!-- screenshot: chat-link-dm.png — Slack DM: the bot's message with the link to /link-chat (manual capture) -->
<!-- screenshot: link-chat-confirm.png — dashboard /link-chat, step 1: chat account and sign-in, the confirm button -->
<!-- screenshot: link-chat-code.png — dashboard /link-chat, step 2: the large code with the copy button -->
<!-- screenshot: chat-linked-dm.png — Slack DM: the code typed and the bot's "Linked" answer (manual capture) -->

The page has two steps. The first names the chat account and has one button. The second shows the code in large type with a copy button, names the account to type it from, and says until when the code works.

The link and the code each work for 30 minutes (`dialogue.chat_link_minutes`). Three wrong codes void the code (`dialogue.chat_link_attempts`); send the bot another message for a fresh link.

!!! warning "Never hand the code to anyone"
    The code is what proves the chat account and the dashboard sign-in belong to the same person. A link someone forwards to you links nothing unless you give their chat account the code. If someone asks you for it, don't.

Linking creates a personal access token in your name, labelled Slack or Teams, with the scope `assist` (see [Tokens](#tokens-and-what-chat-may-do) below). It shows under **Your identity** on the dashboard.

To end the link, revoke that token under Your identity. Your next direct message offers the link again. A link also ends when the token expires (`role_mapping.personal_token_max_days`, 90 days by default) or when the server's master key changes past the previous one; the bot then tells you the link has ended and sends a new one.

In a channel, an unlinked person who mentions the bot gets one line, once, asking them to send the bot a direct message. The link itself is only ever sent in a direct message.

## Ask the front desk

Mention the bot in a channel or write to it directly, in plain words:

```
@codeably what needs me?
@codeably what is run 7f3a doing?
@codeably which tickets in shop are waiting for a review?
```

The front desk reads codeably as you, through the same read-only tools your dashboard sign-in may use. It sees exactly the projects, tickets, runs and conversations you can see, and nothing more. When it can't tell which project you mean, it asks. Answer by mentioning the bot again in the same thread.

In a direct message, the answer comes right there. When you ask in a channel, the answer goes to your direct messages with the bot, because it may hold things only you can see. The channel thread gets one line pointing there. If the bot can't write to you directly (in Teams this happens when the app is only installed in a group chat), the thread asks you to message the bot directly instead. It never posts the answer in the channel.

<!-- screenshot: chat-front-desk-channel.png — Slack channel: a mention and the bot's one-line pointer to the DM (manual capture) -->
<!-- screenshot: chat-front-desk-dm.png — Slack DM: the front desk's answer listing projects and open tickets (manual capture) -->

The front desk doesn't start runs, merge, cancel or deploy. Those happen inside a conversation or on the dashboard, where you see what happens. Each answer is a short run of its own on the primary model of the admin agent, with a run id and a cost, like every other run.

## Talk a ticket or a feature through

When you want something done, a Work it out conversation is the place: you talk it through, codeably drafts a spec or a bug ticket, you approve it, and it is filed and built. There are two ways to open one from chat.

**In plain words.** Tell the front desk what you want:

```
@codeably let's talk about #12 in shop
@codeably I want to add gift cards to shop
```

It opens the conversation as you, with what you wrote as its first message.

**With `/spec`.** Send it together with a mention, because Slack takes a message that starts with `/` as one of its own slash commands:

| You write | What happens |
|---|---|
| `@codeably /spec shop` | The thread is linked to a new conversation in `shop`. Your next message there opens it. |
| `@codeably /spec shop #12` | The same, about ticket 12. |
| `@codeably /spec shop #12 the login fails on Safari` | Opens the conversation about ticket 12 at once, with "the login fails on Safari" as its first message. |
| `@codeably /spec shop add gift cards` | Opens a conversation about a new feature at once. |
| `@codeably /spec` | Works when only one project is configured. With several, the bot lists them. |

A number, `#number` or a key such as `ABC-12` right after the project is read as the ticket. Every other word after the project, newlines included, is the conversation's first message.

**A ticket or a new feature.** With a ticket, the conversation is about that ticket: it reads the ticket and its comments, and what you approve continues that ticket. Without one, it is about something new, and what you approve is filed as a new ticket.

The ticket has to exist. If the project's tracker doesn't return it, or the tracker can't be reached at the moment, nothing opens and the bot says so. Check the number, or leave the ticket out to talk about something new.

<!-- screenshot: chat-spec-thread.png — Slack thread: /spec with a ticket, the opening line, the first replies (manual capture) -->

## The thread is the conversation

Once a thread shows a conversation, every message you write there goes to it, and its replies appear there. In Slack that holds for every reply in the thread. In a Teams channel or group chat, the bot only receives messages that @mention it, so mention it in every message you want to reach the conversation. It is the same conversation as on the dashboard: a message written on the dashboard shows up in the thread with who wrote it, and the thread carries a link to the dashboard page.

- **A conversation opened in a channel is public in that thread.** Everyone in the channel sees its replies. Others in the thread act as themselves; when the conversation belongs to someone else, they are told so.
- **A new thread is a new conversation.** One thread shows one conversation.
- **A direct message holds one conversation at a time.** Everything you write to the bot directly goes to it.

**Ending a conversation.** Write `@codeably end` (or `beenden`) in the thread, or `end` in your direct message with the bot; `/spec end` works too. While the conversation is waiting on your answer to a question, a bare `end` is taken as that answer, so use `/spec end` then. The conversation is closed, the thread or direct message is free again, and your next `/spec` or request opens a new one. A closed conversation stays readable under Work it out on the dashboard.

## Proposals and approving

When the conversation has a draft, it arrives as a card: **Approve**, **Reject**, and the other shapes the draft could take (make a bug into a spec, cut a spec into several, and so on). Picking a shape files nothing: it starts another turn in that shape. Writing anything else in the thread is taken as a note, and the draft is revised. The buttons decide the proposal; a typed "approve" or "reject" is a message like any other and decides nothing.

<!-- screenshot: chat-proposal-card.png — Slack thread: a spec proposal card with Approve, Reject and the shapes (manual capture) -->
<!-- screenshot: teams-proposal-card.png — Teams: the same proposal as an Adaptive Card (manual capture) -->

Approving from chat files the ticket but never moves it into a status that starts a run. The run starts on its own when the ticket is created in a status that already triggers one; otherwise move it in the tracker or start it on the dashboard. The full story is on [Spec dialogue](spec-dialogue.md#what-approval-files).

## Questions from runs

A thread keeps following the work it filed. When a run on one of those tickets asks a question, the thread gets the question with a link to the run. When the run ends, the thread hears how: its pull requests, or why it failed.

A question has buttons when a click can answer it: a choice, a yes or no, or an approve or reject, on a run that is parked and waiting. A click answers as you, so it may do what your sign-in may do. If the run has moved on by the time you click (someone answered on the dashboard, or the run asked something new), the bot tells you so instead of answering the wrong question. Questions that need free text or a secret are answered in codeably; their message carries the link. Typing in the thread never answers a run, because typed text goes to the conversation.

<!-- screenshot: chat-run-question.png — Slack thread: a run's question with buttons, and the run-ended line with its pull request (manual capture) -->

## Change codeably's configuration from chat

If you hold the admin role, you can ask for configuration changes in your direct message with the bot:

```
add a project billing that uses the shop-api repository
which agents are configured?
```

This opens the codeably admin conversation, the same [admin assistant](admin-assistant.md) as on the dashboard. It reads the installation's configuration and the names of stored secrets (never their values) and drafts the change as a proposal. Nothing changes until the proposal is approved.

**Configuration changes are approved on the dashboard.** In chat, the proposal arrives as a message without buttons: it lists the changes and links to the conversation in codeably ("Open it in codeably"). There you see each changed setting as before and after, and you approve it. Typing "approve" in the thread approves nothing: it is a message to the conversation. This is on purpose: the assistant reads text other people wrote (tickets, run output), and a change to a connection's address or a server command should be checked where the whole change is visible, not approved from a one-line summary.

<!-- screenshot: chat-admin-dm.png — Slack DM: a configuration request, the admin conversation's reply and the proposal card with its dashboard link (manual capture) -->
<!-- screenshot: admin-assistant.png — existing dashboard screenshot of the drafted change as Now and After -->

The admin conversation only opens in a direct message, because it reads the whole installation. Asked in a channel, the bot says so in one line. Deleting a secret, changing who holds which role, repairs and archives are not possible from chat at all.

**Linked before the admin conversation existed?** A link made earlier carries the scope `act`, which doesn't reach the admin assistant. The bot says so: revoke the chat token under Your identity and link again.

## When the bot says no

| The bot says | Why | What to do |
|---|---|---|
| A link to connect your account | Your chat account isn't linked, or its link ended | Follow it ([Link your chat account](#link-your-chat-account-once)) |
| It can't find the ticket | The tracker doesn't return it, or can't be reached right now | Check the number; or leave it out to talk about something new |
| You can't start a conversation in the project (when you named a ticket), or "codeably refused that" followed by the reason | Your sign-in has no `dialog.write` in that project | Ask an administrator for access |
| The conversation belongs to someone else | Someone else opened the conversation this thread shows | Start your own in a new thread |
| This thread already shows a conversation | One thread holds one conversation | Use a new thread, or end the current one |
| Our direct chat already shows a conversation | Your direct message holds one conversation at a time | End it, then start the next |
| The admin conversation opens only in a direct message | You asked for a configuration change in a channel | Ask in your direct message |
| Changing the configuration needs the admin role | Your sign-in isn't an admin, or your link predates the admin conversation | Re-link, or ask an administrator |
| No agent is set for the front desk | `dialogue.admin_agent` is empty | An administrator picks one under Settings > Workflow > Dialogue |
| The installation has no dashboard address | `dialogue.dashboard_url` is empty | An administrator enters it under Settings > Workflow > Dialogue |

## Tokens and what chat may do

Everything chat does for you, it does as your linked personal token. That token works like any other [personal access token](../reference/security/access-control.md#personal-access-tokens): it stands for you, and its scope narrows what your sign-in may do. It never adds anything. Revoke it, and chat stops acting for you at once.

| Scope | What it reaches | Who uses it |
|---|---|---|
| `read` | The reader bundle: runs, the catalog, diagnostics. No conversations. | A script that only looks |
| `act` | The operator bundle: everything in `read`, plus controlling and deleting runs, initialising projects, connection probes, conversations (`dialog.write`) and reading PoCs | An agent that works; chat links made before the admin conversation |
| `assist` | Everything in `act`, plus the admin assistant | Chat links |
| `admin` | The whole catalog | An administrator's own tooling |

A scope never reaches beyond what your sign-in holds. A chat link carries `assist`, but if you are an operator, it still only reaches what an operator may do.

Through the admin assistant, `assist` reads the configuration and the names and details of stored secrets, and applies a configuration change once it is approved. It doesn't include `secrets.write`, `access.write` or `admin.repair`: secret values, deleting a secret value, the role mapping, repairs and archives stay out of reach from chat.

When the bot acts for you, it doesn't use your token's secret: it never has it. Each of its calls carries a short-lived assertion for your token, valid for 60 seconds and signed with a key derived from the server's master key. The server accepts it only for a token that belongs to a live chat link and gives the call exactly what that token may do at that moment.
