# Teams setup

This guide connects codeably to Microsoft Teams: the app registration, the Azure Bot, the app package and the first
answer. What people can do once the bot is there is on [Working from Slack and Teams](../../how-it-works/chat.md).

!!! info "Beta"
    The Teams adapter works, but has seen less use than Slack. Report what you run into.

---

## Before you start

### Which Microsoft 365 works

The bot is a custom Teams app, so you need a **work or school tenant** (Microsoft Entra ID) with Teams in which custom
apps may be uploaded:

| Tenant | Works? |
|---|---|
| Microsoft 365 Business Basic, Standard or Premium; Office 365 / Microsoft 365 E3 or E5 | Yes, when uploading custom apps is allowed (below) |
| A Microsoft 365 developer sandbox tenant | Yes, and the easiest place to try it |
| Microsoft 365 Personal or Family, the free Teams for personal use | No: these consumer accounts can't add custom bots |

Uploading custom apps is a tenant setting. In the Teams admin center, check **Teams apps > Manage apps > Org-wide app
settings** (custom apps allowed) and **Teams apps > Setup policies** (upload custom apps on for the people who test).

### What the installation needs

Chat acts as each person's dashboard sign-in, so codeably needs:

- a server behind a public HTTPS URL (locally: ngrok, Step 4);
- dashboard sign-in (a token authority, see [Access control](../security/access-control.md));
- a master key, `CODEABLY_SECRET_MASTER_KEY`;
- a database;
- `dialogue.dashboard_url`, the dashboard's address, under Settings > Workflow > Dialogue > Dashboard address;
- `dialogue.admin_agent`, the agent the front desk runs on, under Settings > Workflow > Dialogue.

The [Slack guide](slack.md#before-you-start) explains each one. You also need an Azure subscription in which you may
create app registrations and an Azure Bot.

---

## Step 1: App registration

1. In the [Azure Portal](https://portal.azure.com), open **Microsoft Entra ID** > **App registrations** > **New
   registration**
2. Enter **Name** `codeably Bot`; **Supported account types**: *Accounts in this organizational directory only
   (Single tenant)*; leave the redirect URI empty
3. Click **Register**
4. Copy the **Application (client) ID**: this is `TEAMS_APP_ID`
5. Copy the **Directory (tenant) ID**: this is `TEAMS_TENANT_ID`

Then create a secret:

1. Open **Certificates & secrets** > **New client secret**
2. Give it a description and an expiry, click **Add**
3. Copy the **Value** at once: this is `TEAMS_APP_PASSWORD`. It is shown only once.

<!-- screenshot: azure-app-registration.png — Azure Portal: the app registration's Overview with client and tenant id (manual capture) -->

!!! note "Single tenant or multi-tenant"
    Azure has created no new multi-tenant bots since 31 July 2025, so a new bot is *Single Tenant* and codeably takes
    its Bot Framework token from your own directory (`TEAMS_APP_TYPE=SingleTenant`, Step 3). A bot created as
    multi-tenant before that date keeps working: leave `TEAMS_APP_TYPE` unset. A *User-Assigned Managed Identity* bot
    isn't supported: its token comes from Azure App Service's identity endpoint, which a Docker or Kubernetes host
    doesn't have.

---

## Step 2: Azure Bot

1. In the Azure Portal, search for **Azure Bot** and click **Create**
2. Enter a **Bot handle** (`codeably`) and choose a pricing tier (F0, free, is enough to try it)
3. Under **Microsoft App ID**, set **Type of App** to **Single Tenant**, choose **Use existing app registration**, and
   paste `TEAMS_APP_ID` as the App ID and `TEAMS_TENANT_ID` as the App tenant ID
4. Click **Create**

Then, on the bot resource:

1. **Channels** > **Microsoft Teams**: accept the terms and click **Apply**
2. **Configuration** > **Messaging endpoint**: `https://<your-host>/api/teams/messages`

<!-- screenshot: azure-bot-endpoint.png — Azure Bot > Configuration: the messaging endpoint (manual capture) -->
<!-- screenshot: azure-bot-teams-channel.png — Azure Bot > Channels: Microsoft Teams enabled (manual capture) -->

---

## Step 3: Give codeably the credentials

Set four variables on the server, in `.env` next to the compose file or in the server's Kubernetes Secret:

```bash
TEAMS_APP_ID=<Application (client) ID>
TEAMS_APP_PASSWORD=<client secret value>
TEAMS_TENANT_ID=<Directory (tenant) ID>
TEAMS_APP_TYPE=SingleTenant
```

Restart the server so it reads them. `TEAMS_APP_TYPE` matches the **Type of App** on the Azure Bot's Configuration page:
`SingleTenant` makes codeably ask your directory (`TEAMS_TENANT_ID`) for its Bot Framework token; unset or
`MultiTenant` keeps the multi-tenant authority for a bot created before 31 July 2025. `TEAMS_TENANT_ID` is also the
tenant the bot opens one-to-one chats in when a message doesn't say its own. A wrong `TEAMS_APP_TYPE`, or `SingleTenant`
without `TEAMS_TENANT_ID`, leaves the server running; the connection check (`/config/connection-check`) shows Teams as unreachable with a
line naming the variable to fix.

---

## Step 4: Local development with ngrok

The server listens on 8081 inside the container and is published on `SERVER_PORT` (8081 unless you changed it):

```bash
curl http://localhost:8081/health     # must answer 200 first
ngrok http 8081
```

Set the messaging endpoint (Step 2) to the ngrok address plus `/api/teams/messages`, for example
`https://abc123.ngrok-free.app/api/teams/messages`. A free ngrok address changes on every restart; update the endpoint
each time.

---

## Step 5: The app package

Teams installs the bot from a ZIP with a manifest and two icons.

1. Copy the template [`manifest.json`](teams/manifest.json) (in this repository at
   `docs/reference/setup/teams/manifest.json`) and replace both `<TEAMS_APP_ID>` with your Application ID. Fill in
   `developer` with your organization's name and URLs.
2. Make two icons:

| Icon | Size | Format |
|------|------|--------|
| `color.png` | 192 × 192 px | full colour |
| `outline.png` | 32 × 32 px | white outline on a transparent background |

3. Zip the three files at the top level of the archive, not in a folder:

```bash
zip codeably-teams.zip manifest.json color.png outline.png
```

The manifest gives the bot three scopes: `personal` (a one-to-one chat with the bot), `team` (channels) and
`groupChat`.

---

## Step 6: Upload to Teams

1. In Teams, open **Apps** > **Manage your apps** > **Upload an app**
2. Choose **Upload a custom app** (or **Upload an app to your org's app catalog**, if you're an admin and want everyone
   to find it) and pick `codeably-teams.zip`
3. Click **Add**

To use it in a channel, add the app to the team (**Apps** > the app > **Add to a team**).

<!-- screenshot: teams-upload-app.png — Teams: Manage your apps > Upload an app (manual capture) -->

---

## Step 7: Link your account and test

1. Open a chat with the bot (the app's **Chat** tab) and write anything. It answers with a link to connect your Teams
   account to your dashboard sign-in. Open it, confirm, and type the six-digit code the page shows into the same chat
   ([how linking works](../../how-it-works/chat.md#link-your-chat-account-once)).
2. In a channel of a team that has the app, ask:

   ```
   @codeably what's open in my-project?
   ```

   The answer goes to your one-to-one chat with the bot, and the channel thread gets a line pointing there.

<!-- screenshot: teams-link-dm.png — Teams one-to-one chat: the link message and the "Linked" answer (manual capture) -->

The bot can only open your one-to-one chat when the app is installed for you personally or in a team you belong to.
Where the app is installed only in a group chat, the thread asks you to write to the bot directly instead.

In a channel or a group chat, Teams passes the bot only the messages that @mention it. Mention it in every message you
want to reach a conversation, replies in its thread included.

!!! note "Card buttons in Teams are not verified"
    Teams sends a click on a card button (Approve, Reject, a run question's choices) to the bot as a message without
    text, and codeably doesn't read those messages yet. Until that is fixed, type `@codeably approve` or
    `@codeably reject` in the thread, and answer a run's question on the dashboard through the link it carries.

---

## Environment variables

| Variable | What it is | Required |
|----------|-------------|----------|
| `TEAMS_APP_ID` | App registration's Application (client) ID | Yes |
| `TEAMS_APP_PASSWORD` | App registration's client secret | Yes |
| `TEAMS_TENANT_ID` | Directory (tenant) ID | Yes |
| `TEAMS_APP_TYPE` | `SingleTenant` for a bot created since 31 July 2025; unset or `MultiTenant` for an older multi-tenant bot | For a single-tenant bot |

---

## Troubleshooting

### The bot doesn't answer at all

1. Watch the server log while you write to the bot: `docker compose -f deploy/docker-compose.yml logs server -f`
2. Check that the messaging endpoint is your public address plus `/api/teams/messages`
3. Check that the Teams channel is enabled on the Azure Bot
4. Check the connection check (`/config/connection-check`) and the server log for the bot's token. A single-tenant bot
   without `TEAMS_APP_TYPE=SingleTenant` asks the multi-tenant authority, which refuses an app registered in one
   directory. Messages then arrive and get no answer, and codeably prints:

   ```text
   The Bot Framework token request to https://login.microsoftonline.com/botframework.com/oauth2/v2.0/token was refused (400, unauthorized_client): AADSTS700016: Application with identifier '<app id>' was not found in the directory 'Bot Framework'. If the bot is Single Tenant, set TEAMS_APP_TYPE=SingleTenant and TEAMS_TENANT_ID to its directory, then restart.
   ```

   A wrong `TEAMS_APP_TYPE`, or `SingleTenant` without `TEAMS_TENANT_ID`, is logged once at startup as
   `Teams will not answer: …` with the variable to fix.

### "Teams JWT validation failed" in the log

`TEAMS_APP_ID` must match the app registration's Application ID exactly. The client secret may have expired: create a
new one and update `TEAMS_APP_PASSWORD`.

### The upload fails, or "Upload a custom app" is missing

The ZIP must hold `manifest.json`, `color.png` and `outline.png` at its top level, with icons of the right size.
Validate the manifest against the
[Teams manifest schema](https://learn.microsoft.com/en-us/microsoftteams/platform/resources/schema/manifest-schema).
A missing upload option is the tenant's policy ([Which Microsoft 365 works](#which-microsoft-365-works)).

### The one-to-one chat gets no link

The bot says that linking needs sign-in, a master key and a database, and names a missing dashboard address on its own
([What the installation needs](#what-the-installation-needs)).

---

## Checklist

- [ ] Work or school tenant; custom app upload allowed
- [ ] Sign-in, a master key, a database, `dialogue.dashboard_url` and `dialogue.admin_agent` set
- [ ] App registration with a client secret
- [ ] Azure Bot with the Teams channel and the messaging endpoint
- [ ] `TEAMS_APP_ID`, `TEAMS_APP_PASSWORD`, `TEAMS_TENANT_ID` and, for a single-tenant bot, `TEAMS_APP_TYPE=SingleTenant`
  set on the server, server restarted
- [ ] App package uploaded; app added to the teams it should serve
- [ ] A one-to-one chat offers the link; after linking, a mention gets an answer
