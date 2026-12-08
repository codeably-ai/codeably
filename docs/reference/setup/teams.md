# Teams Setup Guide

This guide walks through connecting codeably to Microsoft Teams. It covers
Azure Bot registration, local development with ngrok, and sideloading the app.

!!! info "Beta"
    The Teams adapter is functional but has not been tested with the Bot
    Framework Emulator yet. Report issues if you encounter them.

---

## Prerequisites

- An Azure account with permission to create App Registrations
- A Microsoft Teams tenant where you can sideload custom apps
- codeably running and reachable via a public HTTPS URL
  - Local development: [ngrok](https://ngrok.com) to expose your local port
  - Production: reverse proxy (nginx, Traefik, etc.)

---

## Step 1: Create an Azure AD App Registration

1. Go to the [Azure Portal](https://portal.azure.com) > **Azure Active Directory** > **App registrations**
2. Click **New registration**
3. Enter:
   - **Name:** `codeably Bot`
   - **Supported account types:** Accounts in any organizational directory (Multitenant)
   - **Redirect URI:** leave empty
4. Click **Register**
5. Copy the **Application (client) ID** — this is your `TEAMS_APP_ID`
6. Copy the **Directory (tenant) ID** — this is your `TEAMS_TENANT_ID`

### Create a Client Secret

1. In the app registration, go to **Certificates & secrets**
2. Click **New client secret**
3. Enter a description (e.g. `codeably-bot`) and choose an expiry
4. Click **Add**
5. Copy the **Value** immediately — this is your `TEAMS_APP_PASSWORD`

!!! warning "Secret visibility"
    The secret value is only shown once. If you lose it, you must create a new one.

---

## Step 2: Create an Azure Bot Resource

1. In the Azure Portal, search for **Azure Bot** and click **Create**
2. Enter:
   - **Bot handle:** `codeably`
   - **Pricing tier:** F0 (free) for development
   - **Microsoft App ID:** Select "Use existing app registration"
   - **App ID:** paste your `TEAMS_APP_ID` from Step 1
3. Click **Create**

### Enable the Teams Channel

1. Open your Azure Bot resource
2. Go to **Channels**
3. Click **Microsoft Teams**
4. Accept the terms and click **Apply**

### Set the Messaging Endpoint

1. Go to **Configuration**
2. Set the **Messaging endpoint** to:
   ```
   https://<your-host>/api/teams/messages
   ```
   For local development, this is your ngrok URL (see Step 4).

---

## Step 3: Configure Environment

Add the credentials to your `.env` file:

```bash
TEAMS_APP_ID=<Application (client) ID from Step 1>
TEAMS_APP_PASSWORD=<Client secret value from Step 1>
TEAMS_TENANT_ID=<Directory (tenant) ID from Step 1>
```

---

## Step 4: Start the Server

### Docker Compose (local development)

```bash
docker compose -f deploy/docker-compose.yml up -d server redis
```

The `server` service already includes the Teams adapter. Verify it's running:

```bash
curl http://localhost:6000/health
```

### Expose via ngrok

```bash
ngrok http 6000
```

Copy the HTTPS URL (e.g. `https://abc123.ngrok.io`) and set it as the
messaging endpoint in the Azure Bot Configuration (Step 2):

```
https://abc123.ngrok.io/api/teams/messages
```

!!! warning "ngrok URL changes on restart"
    Every time you restart ngrok, update the messaging endpoint in the
    Azure Bot Configuration. Use a paid ngrok plan with a fixed subdomain
    to avoid this.

---

## Step 5: Create the Teams App Manifest

Teams requires an app package (ZIP file) containing a manifest and two icons
to sideload the bot.

### Icon Requirements

| Icon | Size | Format | Description |
|------|------|--------|-------------|
| `color.png` | 192 x 192 px | PNG | Full-color app icon, shown in the Teams app catalog |
| `outline.png` | 32 x 32 px | PNG, transparent background | Monochrome outline, shown in the Teams activity bar |

Create both icons with your own branding.

### manifest.json

A template is provided at [`docs/setup/teams/manifest.json`](teams/manifest.json).
Replace `<TEAMS_APP_ID>` with your actual Application ID from Step 1.

### Build the App Package

Create a ZIP file containing exactly three files at the root level:

```bash
cd docs/setup/teams
zip codeably-teams.zip manifest.json color.png outline.png
```

---

## Step 6: Sideload into Teams

1. Open Microsoft Teams
2. Go to **Apps** (left sidebar)
3. Click **Manage your apps** (bottom left)
4. Click **Upload an app** > **Upload a custom app**
5. Select `codeably-teams.zip`
6. Click **Add**

The bot is now available. You can message it directly or add it to a channel.

### Link your Teams account

Send the bot a direct message (the manifest's `personal` scope). If your Teams account is not linked yet, the bot
answers with a link to `/link-chat` on the dashboard. It works once, for `dialogue.chat_link_minutes` (30). Sign in,
check that the page names your Teams name, and confirm; then type the six-digit code the page shows in the same
one-to-one chat to finish. The link is a personal access token in your name, scope `assist` (act plus the admin assistant),
labelled Teams, shown on Your identity; revoking it ends the link. The link is only offered in a one-to-one chat, never in
a channel, and needs a token authority, a master key, a database and `dialogue.dashboard_url`. Without them the person is
told what is missing: without the dashboard address, that an administrator enters it in Settings > Workflow > Dialogue >
Dashboard address.

### Add to a Channel

1. Open a channel
2. Click **+** to add a tab, or go to channel settings > **Connectors/Apps**
3. Search for "codeably" and add it
4. `@codeably what's open in my-project?` in the channel

---

## Step 7: Test the Integration

Send a message to the bot in a direct chat, or mention it in a channel:

```
@codeably what's open in my-project?
```

Expected: in a direct chat the front desk answers there. In a channel or group chat it answers you, and only you, in
your one-to-one chat with the bot, and the thread gets one line pointing there. It reads codeably as you, through the
tools your dashboard sign-in may use, and asks which project you mean when the message does not settle it; mention the
bot again in the thread with your answer, and it reaches the desk with its question (a reply in the one-to-one chat
starts afresh). A Teams chat with the bot (the `personal` scope) is a direct message; in a channel,
mention the bot. The bot opens the one-to-one chat itself, in the tenant the message came from (else
`TEAMS_TENANT_ID`). The Bot Framework allows that only when the app is installed for you personally or in a team you
belong to, so where the app is installed only in a group chat, the thread gets a line asking you to message the bot
directly instead, never the answer. An error handling your message reaches you the same way.

```
@codeably let's talk about #42 in my-project
```

Expected: a Work it out conversation opens as you, with what you wrote as its first message, and the conversation shows
it: its replies arrive there and your next messages go to it. Runs are started inside that conversation or on the
dashboard. The front desk runs on the agent `dialogue.admin_agent` names; without one it says so and names the Settings field where
an administrator picks it (Settings > Workflow > Dialogue > Admin assistant and chat front desk agent).

```
@codeably /spec my-project
```

Opens a [spec dialogue](../../how-it-works/spec-dialogue.md) in this conversation; every later message in it continues the design conversation. Proposals come back as Adaptive Cards with approve, reject and the other shapes the proposal could take. Approving from Teams files the ticket but never moves it into a trigger status, so the run starts only when the status the ticket is created in already triggers.

---

## Environment Variables

| Variable | Description | Required |
|----------|-------------|----------|
| `TEAMS_APP_ID` | Azure AD App Registration client ID | Yes |
| `TEAMS_APP_PASSWORD` | Azure AD App Registration client secret | Yes |
| `TEAMS_TENANT_ID` | Azure AD tenant ID | Yes |
| `REDIS_URL` | Redis connection string | Yes |

---

## Troubleshooting

### Bot doesn't respond at all

1. Check the server logs:
   ```bash
   docker compose -f deploy/docker-compose.yml logs server -f
   ```
2. Verify the messaging endpoint URL in Azure Bot Configuration matches your
   ngrok URL + `/api/teams/messages`
3. Verify the Teams channel is enabled in the Azure Bot resource

### "Teams JWT validation failed" in logs

- The `TEAMS_APP_ID` must match the App Registration's Application ID exactly
- The `TEAMS_APP_PASSWORD` may have expired — create a new client secret

### Bot responds but the run does not start

- The reply says why: an unknown project, a ticket that already has a run in flight, or a
  run that does not fit the capacity budget right now (a ticket run then waits in the
  capacity queue under the run id the reply names)
- Otherwise find the run id on the dashboard's runs board and read its trail

### Sideload fails

- Ensure the ZIP contains exactly `manifest.json`, `color.png`, `outline.png`
  at the root (not nested in a folder)
- Validate `manifest.json` against the
  [Teams manifest schema](https://learn.microsoft.com/en-us/microsoftteams/platform/resources/schema/manifest-schema)
- Verify `color.png` is 192x192 and `outline.png` is 32x32

### ngrok URL changed after restart

Update the messaging endpoint in Azure Portal > Azure Bot > Configuration.

---

## Checklists

### Local Development

- [ ] Azure AD App Registration created
- [ ] Client secret created and copied
- [ ] Azure Bot resource created with Teams channel enabled
- [ ] `.env` contains `TEAMS_APP_ID`, `TEAMS_APP_PASSWORD`, `TEAMS_TENANT_ID`
- [ ] `docker compose -f deploy/docker-compose.yml up -d server redis` running
- [ ] `curl http://localhost:6000/health` returns 200
- [ ] ngrok running and URL set as messaging endpoint in Azure Bot
- [ ] App manifest created with correct `botId`
- [ ] Icons created (192x192 color.png, 32x32 outline.png)
- [ ] App sideloaded into Teams
- [ ] Bot responds to a test message

### Production

- [ ] Server deployed with stable public HTTPS URL
- [ ] `TEAMS_APP_ID` set in K8s Secret / environment
- [ ] `TEAMS_APP_PASSWORD` set in K8s Secret / environment
- [ ] `TEAMS_TENANT_ID` set in K8s Secret / environment
- [ ] Messaging endpoint set to production URL
- [ ] Redis running
