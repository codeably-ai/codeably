# Connections

A connection is something outside codeably that holds data an agent or a PoC may read: an MCP server or a database. Every connection is read-only. The catalog lives in the [Config studio](config-studio.md) under **Connections**; the git hosts that used to carry that label are now **Git hosts**.

Agents and PoC apps read a database connection through codeably's data layer, which holds the connection string and decides what each read may see (see [Reading a database](#reading-a-database)).

## What a connection holds

| Field | What it says |
|---|---|
| type | `mcp` (an MCP server), `database`, or `mail` (a Microsoft 365 mailbox: delegated, or technical once scoped in Exchange) |
| mode | `technical`: reads with the connection's own credential. `delegated`: reads with the person's own grant; such a connection waits for delegated runs and shows that wherever it is picked |
| transport, url | where it is reached. An MCP server's transport is `auto` (the default; `http` reads as auto), `sse` or `streamable_http` |
| tools | for an MCP server: the tools a run may call. Empty offers none |
| auth secret | the name of a [secret](secrets.md) holding the credential, never the value. The studio refuses a name the Secrets catalog doesn't hold, and a secret a connection names can't be deleted |
| secret header | for an MCP server (`auth_header`): the header the secret is sent in, as is. Empty sends `Authorization: Bearer <secret>` |
| owner | the person it belongs to. Whoever creates a connection owns it unless the entry names someone else |
| frame | who may be shown its data, in persons only: a maximum number of people and a note |
| approved agents | the agent ids or providers allowed to read it; empty allows none |
| description | what it holds, written for the agents that will read it |
| environment | a free label such as `prod` or `staging` |
| provider | for a database: `sqlserver` or `postgres`; its auth secret holds the connection string |
| slice | for a database: the tables and, per table, the columns that may be read, and the columns masked from every model |
| agent row limit | for a database: the most rows one agent call may ask for; empty uses `data_layer.agent_row_limit` |
| client id, mailbox, folders | for mail: the Entra app the person's token is exchanged at (technical: the app that reads), the mailbox read (empty: the person's own; technical: required) and the folders that may be read (default `Inbox`) |
| probe mailbox | for technical mail (`probe_mailbox`): a mailbox outside the app's Exchange scope, which its Test expects refused |

An entry written before connections had a type reads as an MCP server used technically. The YAML key stays `mcp_servers:`:

```yaml
mcp_servers:
  orders-db:
    type: database
    mode: technical
    url: postgres://orders.internal:5432/orders
    auth: orders_db_password
    owner: { principal: 1c0b6a2e-…, name: Ann Example }
    frame: { max_people: 20, note: Sales team only }
    approved_agents: [claude]
    description: Orders and invoices since 2023.
    environment: prod

projects:
  shop:
    mcp_servers: [orders-db]
```

## Who may do what

Two permissions govern the list:

- `connections.write` edits it: creating, changing and deleting connections, in the studio, through the [admin assistant](../how-it-works/admin-assistant.md), by reverting a change and by importing a file. Only `admin` holds it.
- `connections.assign` gives a connection to a PoC or a project. `operator` and `poc` hold it, and a [project binding](../reference/security/access-control.md#project-bindings) can grant it for one project.

Assigning follows one rule: you may give a connection only if you own it, or if you hold `connections.write`. Holding `connections.assign` alone never gives a PoC or a project somebody else's data. The rule looks only at what a change adds: you may keep or remove a connection somebody else gave.

## Giving a connection to a project

A project's connections are the list its runs may read from. Pick them on the project's **identity** tab in the studio, or use the API:

- `GET /api/projects/{name}/connections` lists the connections you may give and those the project holds, each marked.
- `PUT /api/projects/{name}/connections` with `{ "connections": ["orders-db"] }` replaces the list. The change is attributed to you in the studio's change history.

Both need `connections.assign` in that project. `GET /api/connections` lists every connection you may give, installation-wide. No answer names a secret or an address.

## Giving a connection to a PoC

A PoC's makers give it connections on the PoC's **People** tab, under **Connections**. The API is `GET` and `PUT /api/pocs/{pocId}/connections`, with the same body and answer. Both need `connections.assign` and someone who acts on the PoC: one of its makers holding the PoC maker grant, or a PoC admin. A person who can only read every PoC gets 403.

A connection a PoC holds can't be deleted. The refusal names the PoCs; take it from them first.

## Reading a database

Nothing reads a database directly: every read goes through the data layer, and it is a structured query (a table, columns, filters, ordering, a limit), never SQL. The data layer checks, in this order:

1. **Assigned.** A PoC app reads only the connections given to its own PoC. An agent building a PoC reads that PoC's connections; an agent in a run reads its project's.
2. **Technical, or delegated mail.** A delegated connection is read only when it is of type mail: an app reads it with the person's own grant and consent (see [Reading a mailbox](#reading-a-mailbox)); an agent gets its form only.
3. **Approved.** An agent reads only when the connection's approved agents name its catalog id or its provider.
4. **The slice.** The table, the columns, and every column a filter or an ordering names must be in the slice. Operators are `=`, `<>`, `<`, `<=`, `>`, `>=`, `in`, `like` and `is_null`.
5. **Masked columns.** An agent sees a masked column's values as `***` and may not filter or order on it. An app's answer reaches a person and no model, so it gets the values.
6. **Rows per call.** An agent asks for at most the connection's agent row limit, else `data_layer.agent_row_limit` (200): it bounds one answer's size in the model context. An app asks for at most `data_layer.app_max_rows` (1000). A query runs for at most `data_layer.query_timeout_seconds` (30). All three are under Settings → Runs & limits → Data layer.

Each refusal names the rule, the value and the key. The query is read-only by construction: one `SELECT`, identifiers taken from the slice and quoted, every value a parameter, run in a PostgreSQL `READ ONLY` transaction, or on SQL Server in a transaction that is always rolled back. Give the connection a login that can only read the sliced tables (on SQL Server, `db_datareader` or narrower grants) so the source enforces it as well.

To fill the slice, save the connection with its provider and secret, then press **Load tables** in its drawer: codeably lists the source's tables and columns (`GET /api/config/mcp-servers/{id}/schema`, `connections.write`), and you tick the tables, the columns and the masked ones.

### Agents

An agent building a PoC gets the tool `data_read` when its PoC was given a database connection that approves it: `describe` lists the slice, `query` reads rows. Without such a connection the tool isn't offered.

### PoC apps

A PoC app reads at `CODEABLY_DATA_URL`, which the platform sets (it isn't a secret), from its own server code: `GET /api/data/{connection}/tables` and `POST /api/data/{connection}/query`, forwarding the `x-codeably-viewer` header its guard put on the request. codeably takes the PoC and the person from that signed token alone and asks again on every call whether the PoC lets that person in, so a viewer the makers remove loses the data at once (the app's own page stays until its session ends). A public PoC reads no connection. The app holds no credential; the template's `api/src/data/codeably-data.ts` is the client. A preview reads the same way, as the maker who opened it, once it runs the template's dev image 1.3.0.

## Reading a mailbox

A `mail` connection is usually `delegated`: it reads with the access of the person viewing the PoC, never with a credential of its own. It can also be `technical`, reading one mailbox app-only (see [A mailbox read by the app](#a-mailbox-read-by-the-app)). Both work only with Entra ID as the installation's sign-in authority.

**Set it up in Entra.** The API app whose client id is `auth.audience` (or `api://<client id>`) needs the Microsoft Graph delegated permissions `Mail.Read.Shared` and `offline_access`, admin consent, and a client secret. Put that secret in the Secrets catalog and name it as the connection's auth secret; put the app's client id in the connection's client id. The studio refuses the connection, naming the key, when the authority is not Entra, the client id is missing or is not the audience, or no secret is named.

```yaml
mcp_servers:
  team-mailbox:
    type: mail
    mode: delegated
    client_id: 3f1c…
    auth: mail_api_secret
    mailbox: team@example.com
    folders: [Inbox, Orders]
```

**Connect and consent.** A person connects a mailbox connection once: codeably exchanges their sign-in token for a grant on their behalf and keeps its refresh token sealed in the secret vault. A personal access token can't connect. Before a PoC's code reads the connection, the person consents for that PoC on the sign-in page, which shows the PoC, its makers and the question; declining still signs them in, and the PoC's reads then answer "no consent". One consent opens the mailbox to that PoC only.

**What the PoC reads.** The form is `id`, `from`, `to`, `subject`, `received`, `preview` and `has_attachments`, one table per folder. A list filters on `from` (`=`) and `received` (`<`, `<=`, `>`, `>=`) and takes a search text; a read by `id =` adds the text `body` and is refused unless the message lies in that folder. Attachments are not read.

**Your connections.** On Your identity, each person sees the connections they connected, whether the grant is live or expired, when it was last used and which PoCs they allowed. They can withdraw one PoC, connect again after a grant expired, or revoke the connection, which deletes the grant, every consent and the stored token.

**When Exchange refuses the person.** Allow on the sign-in page records the consent and then makes one read, logged like any other. A person with no rights on the mailbox gets 403 `ErrorAccessDenied` from Exchange; the dialog then says so and offers **Request access**, and so does Your connections while that person's latest read of the mailbox stays refused. A request goes to the admins, never to the PoC's makers: codeably cannot change mailbox rights, so it hands over the exact Exchange Online PowerShell, `Add-MailboxFolderPermission … -AccessRights Reviewer` for each slice folder plus `FolderVisible` on the mailbox root, naming the PoC. The server files a request only when the connection is delegated mail, assigned to a PoC that admits the person, and that person's refusal still stands; otherwise it answers the same and files nothing. One request per connection and person is open at a time.

**The request inbox.** Settings → Connections → **Requests** (`connections.write`; a badge counts the open ones) lists every request, open first, with its steps and a copy button. **Done** sets the state only, after you ran the steps outside codeably; **Decline** closes the request. Either takes an optional note, which the requester reads beside the request's state on Your connections. Routes: `GET /api/connections/requests`, `POST /api/connections/requests/{id}/done` and `/decline` (`connections.write`); `POST /api/identity/connections/{connection}/requests` and `GET /api/identity/connections/requests` (`identity.read`; a personal access token can't ask). Every value in the steps must match an allow pattern before it is quoted: an address is `local@domain` with only letters, digits and `. _ % + -` before the `@` and dot-separated labels of letters, digits and `-` after it; a client id is letters, digits and `. _ -`; a folder name is letters, digits, spaces and `. _ - \ ( )`. Anything else, a display name instead of an address or a typographic quote such as `’` or `„` included, gets no PowerShell: the request is still filed, and its steps are one comment line naming the value and why, for you to grant by hand. Only one request per connection and person is open at a time, even when two are sent at once.

### A mailbox read by the app

A technical mail connection reads one shared mailbox with an app-only token, so a PoC shows its mail to everyone it admits without each person's own access. It is held like any technical connection: owner, frame, the PoC's audience and privacy notice, approved agents, the access log, and its folders as the slice.

**Set it up in Entra and Exchange.** Register one app, for example "mail reader", with a client secret. Do **not** give it `Mail.Read` in Entra with admin consent: that grant is tenant-wide and opens every mailbox. Grant `Application Mail.Read` only through Exchange Online's role-based access control for applications, on a management scope that holds the mailboxes it may read. One registration can serve several technical mail connections: widen its management scope per mailbox. Separate registrations work too. The app must not be the sign-in or API app (`auth.audience`, or `api://<it>`); the studio refuses that, naming `client_id`.

```yaml
mcp_servers:
  support-mail:
    type: mail
    mode: technical
    client_id: 8a2e…
    auth: mail_reader_secret
    mailbox: support@example.com
    probe_mailbox: someone-else@example.com
    folders: [Inbox]
```

**Test it.** A technical mail connection reads nothing until its **Test** (in its drawer, after saving; `POST /api/config/mcp-servers/{id}/test`, `connections.write`) finds it scoped. The Test reads the app token's `roles` first: `Mail.*`, `MailboxItem.*`, `MailboxFolder.*` or `full_access_as_app` there is a tenant-wide grant, and the result is **unrestricted**. It then asks Entra for a token for Office 365 Exchange Online itself (`https://outlook.office365.com/.default`), where `full_access_as_app` and `EWS.AccessAsApp` are granted: if Entra issues one with any role, the result is **unrestricted** too; Entra refusing that token, or issuing one without roles, is what a scoped app gets. Then it reads one message id of the mailbox and one of the probe mailbox, a mailbox outside the scope. The mailbox answering and the probe refused (403 `ErrorAccessDenied`) is **scoped**; the mailbox refused is **no access**; the probe answering is **unrestricted**; anything else, a probe that does not exist included, is **failed**. Both reads go to the access log as action `test`, and only Graph's status and code are kept.

The Test holds while the tenant, client id, mailbox, probe mailbox and secret name stay as tested; change any of them and the connection stops reading until you test again. Every Graph token is read again for its roles, so a tenant-wide Graph grant added later stops reads at once and marks the Test unrestricted; a permission on Office 365 Exchange Online added later is found by the next Test only. Two Tests of a connection run at the same moment before it has any stored Test: one is stored, the other answers 409. A management scope widened later in Exchange is **not** detected: test again after any change to the scope.

**The steps on the result.** A **no access** Test shows the PowerShell that scopes the app to the mailbox: `New-ServicePrincipal` (with a placeholder for the enterprise application's object id, under Entra → Enterprise applications), `New-ManagementScope` on the mailbox's address, `New-ManagementRoleAssignment -Role 'Application Mail.Read'` on that scope, and `Test-ServicePrincipalAuthorization`. An **unrestricted** Test first shows how to remove the tenant-wide admin consent in Entra (Microsoft Graph's `Mail.*`, `MailboxItem.*` and `MailboxFolder.*`, and every Office 365 Exchange Online permission), then the same scope steps. The steps can be copied; no request is filed, since whoever runs the Test is the admin who would answer it.

## Connections in runs

A coding run's master reads its project's connections with one tool, `connection_call`. It mounts each connection that is technical and approves the run's agent; called with a connection alone, it lists what that connection offers (an MCP server's listed tools with their input schemas, a database's slice), and with a tool and its arguments it calls it. A database is read through the data layer as above. Every call is written to the access log. The master's prompt lists the connections that answered, with their type, environment and description.

An MCP server is called only for the tools its entry lists under `tools`. To pick them, save the connection and press **Load tools** in its drawer: codeably asks the server for its tools (`GET /api/config/mcp-servers/{id}/tools`, `connections.write`) and pre-ticks the ones the server marks read-only, for you to confirm. That mark is the server's own claim, so check it before you save.

An MCP server that wants its token in a header of its own names it as the connection's **Secret header** (`auth_header`); the secret's value goes in that header as is, with no `Bearer` and no `Authorization`. Two servers that work this way:

```yaml
mcp_servers:
  argocd:
    transport: streamable_http
    url: https://argocd-mcp.example/mcp
    auth: argocd_api_token
    auth_header: x-argocd-api-token
  grafana:
    transport: streamable_http
    url: https://grafana-mcp.example/mcp
    auth: grafana_service_account_token
    auth_header: X-Grafana-Service-Account-Token
```

Each server is deployed with its own target address (`ARGOCD_BASE_URL`, `GRAFANA_URL`), because a connection sends one header and no second one naming where to go. Grafana's MCP server reads per-request credentials over `streamable_http` only, so use that transport for it. A header that shapes or routes the request (`Host`, `Cookie`, `Content-*`, `Proxy-*`, `Connection`, `Transfer-Encoding`, `Upgrade` and the other hop-by-hop headers) or that the MCP transport sets itself (`Accept`, `Mcp-Session-Id`, `Mcp-Protocol-Version`, `Last-Event-ID`) is refused, naming `mcp_servers.<id>.auth_header`: on save in the studio, and again when a run or **Load tools** opens the connection, for an entry that came from YAML or an import.

A connection left out of a run is named on the run's trail with the reason: delegated, not approving the agent, or not answering. The run goes on without it. Only the master holds the tool, never its sub-agents, and a scan's master gets none: a pull request is untrusted input.

## The access log

Every read through the data layer is written to the access log before its answer leaves codeably, refusals included: who asked (a run's agent with its run and agent id, or a PoC app's person by name), which connection and environment, the query as it was sent, how many rows came back, and whether it was answered or refused and why. If the entry can't be written, the read is refused and says so; an installation without a database refuses every read for that reason.

Open it with **Access log** above the connection list, or from a run's page or a PoC's Connections panel, where it opens filtered to that run or PoC. Filter by connection, person, PoC, project, run, outcome and dates; newest first, **Older** reads further back. The route is `GET /api/data/access-log` (`pocs.read`): a holder of `connections.write` reads every entry, anyone else only the entries of the PoCs they act on as a maker.

Entries are kept for `data_layer.access_log_retention_days` (365), under Settings → Runs & limits → Data layer, so the log doesn't grow without bound. A `data-access-purge` run on the installation deletes older ones once a day, whether PoCs are switched on or not. Deleting a run or a PoC leaves its entries in the log.
