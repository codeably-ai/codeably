# Connections

A connection is something outside codeably that holds data an agent or a PoC may read: an MCP server or a database. Every connection is read-only. The catalog lives in the [Config studio](config-studio.md) under **Connections**; the git hosts that used to carry that label are now **Git hosts**.

Reading the data is not part of this release. What ships now is the list itself, who may change it, and who may give a connection to a PoC or a project.

## What a connection holds

| Field | What it says |
|---|---|
| type | `mcp` (an MCP server) or `database` |
| mode | `technical`: reads with the connection's own credential. `delegated`: reads with the person's own grant; such a connection waits for delegated runs and shows that wherever it is picked |
| transport, url | where it is reached |
| auth secret | the name of a [secret](secrets.md) holding the credential, never the value. The studio refuses a name the Secrets catalog doesn't hold, and a secret a connection names can't be deleted |
| owner | the person it belongs to. Whoever creates a connection owns it unless the entry names someone else |
| frame | who may be shown its data, in persons only: a maximum number of people and a note |
| approved agents | the agent ids or providers allowed to read it; empty allows none |
| description | what it holds, written for the agents that will read it |
| environment | a free label such as `prod` or `staging` |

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
