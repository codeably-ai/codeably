# Slack setup

This guide connects codeably to a Slack workspace, from creating the app to the first answer. It covers production and
local development with ngrok. What people can do once the bot is there is on
[Working from Slack and Teams](../../how-it-works/chat.md).

---

## Before you start

Chat acts as each person's dashboard sign-in, so the installation needs more than the Slack app:

| You need | Why | Where it's set |
|---|---|---|
| A running codeably server behind a public HTTPS URL | Slack delivers events to it | [Docker Compose](../../host-it/docker-compose.md) or [Kubernetes](../../host-it/kubernetes.md); locally, ngrok (Step 7) |
| Dashboard sign-in (a token authority) | A chat account is linked to a sign-in | [Access control](../security/access-control.md) |
| A master key, `CODEABLY_SECRET_MASTER_KEY` | The chat link is a personal token, and tokens are hashed under it | [Secrets](../../configure-it/secrets.md) |
| A database | Links, threads and the front desk's history are rows in it | [Docker Compose](../../host-it/docker-compose.md) |
| The dashboard's address, `dialogue.dashboard_url` | The link a person opens points there | Settings > Workflow > Dialogue > Dashboard address |
| An agent for the front desk, `dialogue.admin_agent` | The front desk runs on it | Settings > Workflow > Dialogue > Admin assistant and chat front desk agent |

Without sign-in, a master key or a database, the bot offers no link and says what is missing. Without the dashboard
address it says that too. Without an agent the front desk answers in one line naming the Settings field.

You also need a Slack workspace where you may install apps.

---

## Step 1: Create the Slack app

1. Go to https://api.slack.com/apps
2. Click **Create New App** > **From scratch**
3. Enter **App Name** `codeably` and pick your workspace
4. Click **Create App**

<!-- screenshot: slack-create-app.png — api.slack.com: the "Create an app" dialog, From scratch (manual capture) -->

---

## Step 2: Bot token scopes

1. Open **OAuth & Permissions**
2. Under **Scopes > Bot Token Scopes**, add:

| Scope | What it's for |
|-------|---------|
| `chat:write` | Post replies |
| `chat:write.public` | Post in channels the bot hasn't joined |
| `channels:read` | Look up channels |
| `channels:history` | Receive messages in channels the bot is in |
| `app_mentions:read` | Receive `@codeably` mentions |
| `im:write` | Open a direct message with a person: private answers and the link go there |
| `im:history` | Receive direct messages: linking happens in one |
| `reactions:write` | Put an hourglass on a message while codeably works on its answer |

3. Click **Install to Workspace** at the top and authorize the app
4. Copy the **Bot User OAuth Token** (`xoxb-…`)

<!-- screenshot: slack-scopes.png — OAuth & Permissions: the Bot Token Scopes list with the seven scopes (manual capture) -->

!!! warning "Reinstall after a scope change"
    When you add a scope later, Slack shows a banner asking you to reinstall the app. Do it, or the new scope has no
    effect.

!!! info "No App-Level Token"
    The App-Level Token (`xapp-…`) on Basic Information is for Socket Mode. codeably receives events over HTTPS and
    doesn't need it.

---

## Step 3: Direct messages

1. Open **App Home**
2. Under **Show Tabs**, turn on the **Messages Tab**
3. Tick **Allow users to send Slash commands and messages from the messages tab**

Without this, people can't write to the bot directly, and linking a chat account needs a direct message.

<!-- screenshot: slack-app-home.png — App Home: Messages Tab on and the "Allow users to send…" box ticked (manual capture) -->

---

## Step 4: Event subscriptions

The server has to be running and reachable before you do this step: Slack checks the URL at once.

1. Open **Event Subscriptions** and turn **Enable Events** on
2. Set the **Request URL** to `https://<your-host>/slack/events`. Slack sends a challenge, and codeably answers it: you
   see a green **Verified**.
3. Under **Subscribe to bot events**, add:

| Event | What it's for |
|-------|---------|
| `app_mention` | Mentions of the bot |
| `message.channels` | Messages in threads the bot follows in channels it is in |
| `message.im` | Direct messages to the bot |

4. Click **Save Changes**, and reinstall when Slack asks

<!-- screenshot: slack-events.png — Event Subscriptions: Request URL verified and the three bot events (manual capture) -->

---

## Step 5: Interactivity

Buttons on cards (approve a proposal, answer a run's question) arrive here.

1. Open **Interactivity & Shortcuts** and turn **Interactivity** on
2. Set the **Request URL** to `https://<your-host>/slack/interact`
3. Click **Save Changes**

<!-- screenshot: slack-interactivity.png — Interactivity & Shortcuts with the /slack/interact URL (manual capture) -->

There is no slash command to configure. `/spec` is written after a mention (`@codeably /spec shop`) and read by
codeably, not by Slack. If an older setup of yours has a `/agentsmith` slash command, delete it under
**Slash Commands**.

---

## Step 6: Give codeably the credentials

You need two values:

| Value | Where in Slack | Variable |
|---|---|---|
| Bot token | OAuth & Permissions > Bot User OAuth Token (`xoxb-…`) | `SLACK_BOT_TOKEN` |
| Signing secret | Basic Information > App Credentials > Signing Secret | `SLACK_SIGNING_SECRET` |

Set both on the server: in `.env` next to the compose file, or in the server's Kubernetes Secret.

```bash
SLACK_BOT_TOKEN=xoxb-your-token
SLACK_SIGNING_SECRET=your-signing-secret
```

Restart the server so it reads them. The server serves `/slack/events` and `/slack/interact` once both are set. There
is no separate chat process.

---

## Step 7: Local development with ngrok

Slack needs a public HTTPS URL. Locally, ngrok gives you one. The server listens on 8081 inside the container and is
published on `SERVER_PORT` (8081 unless you changed it):

```bash
curl http://localhost:8081/health     # must answer 200 first
ngrok http 8081
```

ngrok prints a forwarding address such as `https://abc123.ngrok-free.app`. Use it as `<your-host>` in Steps 4 and 5.

!!! warning "A new ngrok address means new URLs in Slack"
    A free ngrok address changes on every restart. Update both Request URLs (Event Subscriptions and Interactivity)
    each time, or use an ngrok plan with a fixed domain.

For links in chat to open your local dashboard, set `dialogue.dashboard_url` to the dashboard's local address, for
example `http://localhost:4200`, and make sure that address is a redirect URI of your sign-in app registration.

---

## Step 8: Invite the bot and test

1. In a channel, type `/invite @codeably`. The bot only hears channels it's a member of.
2. Send the bot a direct message. It answers with the link to connect your account
   ([how linking works](../../how-it-works/chat.md#link-your-chat-account-once)).
3. Once linked, ask in the channel:

   ```
   @codeably what's open in my-project?
   ```

   The thread gets a line pointing to your direct messages, and the answer is there.

---

## Troubleshooting

### The bot doesn't answer at all

Watch the server log while you write to the bot:

```bash
docker compose -f deploy/docker-compose.yml logs server -f
```

Nothing arrives: the Request URL in Slack is wrong or outdated, or ngrok isn't running. Something arrives but nothing
comes back: check that the event is subscribed (Step 4), the scope is added and the app reinstalled (Step 2), and the
bot is in the channel (Step 8).

### Verification of the Request URL fails

The server has to answer before you paste the URL:

1. `curl http://localhost:8081/health` answers 200
2. `ngrok http 8081` is running
3. Paste the ngrok address with `/slack/events` into Slack

### The direct message gets no link

The bot names what's missing: sign-in, the master key, the database, or the dashboard address
([Before you start](#before-you-start)). If it says nothing at all, the Messages Tab (Step 3) or the `message.im`
event (Step 4) is missing.

### The link opens the wrong dashboard

`dialogue.dashboard_url` points at another installation. Change it under Settings > Workflow > Dialogue > Dashboard
address.

### "Project X not found"

A project named in `/spec` or to the front desk must match a configured project's name. The Config studio lists them.

---

## Checklist

- [ ] Sign-in, a master key, a database, `dialogue.dashboard_url` and `dialogue.admin_agent` are set
- [ ] Slack app created with the seven bot scopes
- [ ] Messages Tab on, messages allowed
- [ ] `app_mention`, `message.channels` and `message.im` subscribed; Request URL verified
- [ ] Interactivity on with `/slack/interact`
- [ ] App installed (and reinstalled after every scope change)
- [ ] `SLACK_BOT_TOKEN` and `SLACK_SIGNING_SECRET` set on the server, server restarted
- [ ] Bot invited to the channels it should serve
- [ ] A direct message offers the link; after linking, a mention gets an answer
