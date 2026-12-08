# Slack Setup Guide

This guide walks through connecting codeably to Slack, from app creation to
first message. It covers both local development (ngrok) and production.

---

## Prerequisites

- A Slack workspace where you have permission to install apps
- codeably running and reachable via a public HTTPS URL
  - Local development: [ngrok](https://ngrok.com) to expose your local port
  - Production: reverse proxy (nginx, Traefik, etc.)

---

## Step 1: Create a Slack App

1. Go to https://api.slack.com/apps
2. Click **Create New App** > **From scratch**
3. Enter:
   - **App Name:** `codeably`
   - **Pick a workspace:** select your workspace
4. Click **Create App**

---

## Step 2: Configure Bot Token Scopes

1. In the left sidebar, go to **OAuth & Permissions**
2. Scroll down to **Scopes > Bot Token Scopes**
3. Add the following scopes:

| Scope | Purpose |
|-------|---------|
| `chat:write` | Post messages to channels |
| `chat:write.public` | Post to channels the bot hasn't joined yet |
| `channels:read` | List channels |
| `channels:history` | Read messages in channels (required for Events API) |
| `app_mentions:read` | Receive `@codeably` mentions |
| `im:write` | Send direct messages |
| `im:history` | Receive direct messages: linking your Slack account to your dashboard sign-in happens in one |
| `reactions:write` | Put an hourglass on a message while codeably works on its answer |

4. Scroll up and click **Install to Workspace**
5. Authorize the app
6. Copy the **Bot User OAuth Token** (starts with `xoxb-`) — you need this later

!!! warning "Reinstall after scope changes"
    After adding scopes later, Slack shows a banner asking you to reinstall.
    You must do this or the new scopes won't take effect.

!!! info "App-Level Token not needed"
    The **App-Level Token** (`xapp-...`) on the Basic Information page is for
    Socket Mode only. codeably uses HTTP webhooks, not Socket Mode.

---

## Step 3: Enable Event Subscriptions

1. In the left sidebar, go to **Event Subscriptions**
2. Toggle **Enable Events** to ON
3. Set the **Request URL** to:
   ```
   https://<your-host>/slack/events
   ```
   Slack immediately sends a `url_verification` challenge. codeably handles
   this automatically — you should see a green checkmark.

   !!! warning "Server must be running first"
       The server must be running and publicly reachable *before* you paste
       the URL. Start ngrok first, then paste the URL.

4. Under **Subscribe to bot events**, add:

| Event | Purpose |
|-------|---------|
| `message.channels` | Messages posted in channels the bot is a member of |
| `app_mention` | Messages that `@mention` the bot directly |
| `message.im` | Direct messages to the bot, where it offers the link to your dashboard sign-in |

5. Click **Save Changes**

---

## Step 4: Enable Interactivity

Required for the question/answer flow (confirmation buttons, choice menus).

1. In the left sidebar, go to **Interactivity & Shortcuts**
2. Toggle **Interactivity** to ON
3. Set the **Request URL** to:
   ```
   https://<your-host>/slack/interact
   ```
4. Click **Save Changes**

---

## Step 5: Retrieve Credentials

You need exactly two values:

| Credential | Where to find it |
|------------|-----------------|
| **Bot Token** | OAuth & Permissions > Bot User OAuth Token (`xoxb-...`) |
| **Signing Secret** | Basic Information > App Credentials > Signing Secret |

---

## Step 6: Configure Environment

Add credentials to your `.env` file:

```bash
SLACK_BOT_TOKEN=xoxb-your-token-here
SLACK_SIGNING_SECRET=your-signing-secret-here
```

---

## Step 7: Start the Server

### Docker Compose (local development)

```bash
docker compose -f deploy/docker-compose.yml up -d server redis
```

The `server` service runs the chat gateway. A run a conversation started from Slack is queued and executed
by the server like any other run, in the sandboxes the server is configured with.

Verify it's running:

```bash
curl http://localhost:6000/health
# Expected: {"status":"ok","timestamp":"..."}
```

!!! tip "Service names"
    The chat gateway service is called `server` in docker-compose.yml (not
    `dispatcher`). It listens on port 8081 internally, mapped to `${DISPATCHER_PORT:-6000}`.

### Kubernetes

```bash
kubectl apply -k k8s/overlays/prod
```

Chat runs use the server's own Kubernetes sandboxes; there is nothing chat-specific to set.

---

## Step 8: Expose Locally via ngrok

Slack needs a public HTTPS URL to deliver events to your local server.

```bash
ngrok http 6000
```

ngrok prints something like:

```
Forwarding  https://abc123.ngrok.io -> http://localhost:6000
```

Use `https://abc123.ngrok.io` as your base URL in Steps 3 and 4.

!!! warning "ngrok URL changes on restart"
    Every time you restart ngrok, you get a new URL. Update both URLs in
    Slack (Event Subscriptions and Interactivity). Use a paid ngrok plan
    with a fixed subdomain to avoid this.

---

## Step 9: Invite the Bot to a Channel

The bot only receives `message.channels` events in channels it is a **member** of.

1. Open any Slack channel (e.g. `#test-agent`)
2. Type `/invite @codeably`

### Direct messages and linking your account

Under **App Home**, turn on the **Messages Tab** and tick "Allow users to send Slash commands and messages from the
messages tab", then reinstall the app (the `im:history` scope and the `message.im` event need it). A person who sends
the bot a direct message and is not linked yet gets a link to `/link-chat` on the dashboard. It works once, for
`dialogue.chat_link_minutes` (30). They sign in, check that the page names their Slack user id, and confirm; the page
shows a six-digit code, which they type in the same direct message to finish (`dialogue.chat_link_attempts`, 3, wrong
codes void it). The link is a personal access token in their name, scope `assist` (act plus the admin assistant), labelled Slack, shown on Your
identity; revoking it ends the link. The link is never posted in a channel. It needs
a token authority, a master key, a database and `dialogue.dashboard_url`; without them no link is offered and the person
is told what is missing: without the dashboard address, that an administrator enters it in Settings > Workflow >
Dialogue > Dashboard address.

---

## Step 10: Test the Integration

Mention the bot in a channel, or write to it directly:

```
@codeably what's open in my-project?
```

The front desk answers you, and only you, in your direct messages with the bot; the thread of your message gets one line
pointing there. In a direct message it answers in place. It reads codeably as you, through the same tools your
dashboard sign-in may use, so it sees exactly the projects, tickets, runs and conversations you can see, and the answer
is yours alone. When nothing in the message settles which project you mean, it asks; mention the bot again in the
thread with your answer, and it reaches the desk with its question (a reply in your direct messages starts afresh). Opening your direct messages needs the `im:write` scope from Step 2. When the bot cannot
write to you there, the thread gets a line asking you to send it a direct message instead, never the answer. An error
handling your message reaches you the same way.

```
@codeably let's talk about #12 in my-project
```

When you want something done (discuss, change, build, fix or file it), the front desk opens a
[Work it out conversation](../../how-it-works/spec-dialogue.md) as you, with what you wrote as its first message. The
thread then shows that conversation: its replies appear there, for everyone in the channel, and your next messages go to it. Starting a run,
merging, cancelling, closing or deploying happens inside that conversation or on the dashboard, never at the front desk.
Runs on the tickets that conversation files post their questions and their end into the thread (see
[What the thread hears after filing](../../how-it-works/spec-dialogue.md#what-the-thread-hears-after-filing)).

The front desk needs a linked account (Step 9), the dashboard API and `dialogue.admin_agent`, the agent it runs on.
Without an agent it says so in the thread and names the key. Each answer is a run on the installation with its own run
id, transcript and cost. A plain channel message that neither mentions the bot nor sits in a thread that shows a
conversation is not answered.

---

## What you can write

| Message | What happens |
|---------|--------------|
| `@codeably what needs me?` | The front desk answers from what your sign-in can see |
| `@codeably what is run 7f3a doing?` | It reads that run and answers |
| `@codeably let's plan the export in my-project` | It opens a Work it out conversation in this thread |
| `@codeably /spec my-project #12` | Links this thread to a new conversation on ticket 12; your next message opens it |
| `@codeably /spec my-project #12 the login fails` | Opens a conversation on ticket 12 at once, with "the login fails" as its first message |

`/spec <project> [ticket] [what you want]`: a number, `#number` or a key such as `ABC-12` right after the project is read as the ticket; every other word after the project, newlines included, is the conversation's first message. `/spec` opens a [spec dialogue](../../how-it-works/spec-dialogue.md) in the thread of the message that asked for it, and every later message in that thread continues it. Send it with the mention: a message that starts with `/` is taken by Slack as a slash command. Approving a proposal from Slack files the ticket but never moves it into a trigger status, so the run starts only when the status the ticket is created in already triggers. Otherwise move it into a trigger status in the tracker.

---

## Troubleshooting

### Bot doesn't respond at all

Check that events reach the server:

```bash
docker compose -f deploy/docker-compose.yml logs server -f
```

If you see no incoming requests, the problem is the URL — either ngrok is not
running, or the Event Subscriptions URL in Slack is outdated.

### "Project X not found in configuration"

A project named in `/spec` or to the front desk must exactly match a key in your
`codeably.yml`. Check what projects are configured:

```bash
grep "^  [a-z]" config/codeably.yml
```

### URL verification fails (no green checkmark)

Check the order:

1. `docker compose -f deploy/docker-compose.yml up -d server redis`
2. `curl http://localhost:6000/health` — must return 200
3. `ngrok http 6000` — must be running
4. Paste the ngrok URL into Slack

### Bot doesn't respond to messages (but URL verification worked)

- `message.channels` must be in the bot event subscriptions
- `channels:history` scope must be added and the app reinstalled
- The bot must be **invited to the channel** (`/invite @codeably`)

### ngrok URL changed after restart

Update both URLs in the Slack App settings:

- **Event Subscriptions** > Request URL
- **Interactivity & Shortcuts** > Request URL

---

## Checklists

### Local Development

- [ ] Slack App created with correct Bot Token Scopes
- [ ] `message.channels` and `app_mention` events subscribed
- [ ] Interactivity enabled with `/slack/interact` URL
- [ ] App installed to workspace (reinstall after scope changes)
- [ ] `.env` contains `SLACK_BOT_TOKEN` and `SLACK_SIGNING_SECRET`
- [ ] `docker compose -f deploy/docker-compose.yml up -d server redis` running
- [ ] `curl http://localhost:6000/health` returns 200
- [ ] ngrok running and URL set in Slack Event Subscriptions + Interactivity
- [ ] Bot invited to at least one channel

### Production

- [ ] Server deployed with stable public HTTPS URL
- [ ] `SLACK_BOT_TOKEN` set in K8s Secret / environment
- [ ] `SLACK_SIGNING_SECRET` set in K8s Secret / environment
- [ ] Slack Event Subscriptions URL pointing to production server
- [ ] Slack Interactivity URL pointing to production server
- [ ] Bot invited to all relevant channels
- [ ] Redis running
