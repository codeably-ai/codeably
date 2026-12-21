# PoC app — rules for whoever builds on it

This app is a proof of concept that codeably builds, checks and runs. It starts from codeably's template, so it can be
imported as a ZIP or built in a codeably chat and look and run the same way. Keep to these rules and the import stays
green.

## Shape

- `web/` — React + Vite + TypeScript. The page.
- `api/` — NestJS. Everything under `/api`, plus `/healthz`. In production it also serves the built web.
- `DESIGN.md` — the look. Read it before you style anything; use its tokens (`var(--app-…)`), never raw colours.
- `Dockerfile` — the ONE image the app runs as. Port 8080, a numeric non-root user, one `EXPOSE`.
- `Dockerfile.dev` and `devserver/` — codeably's live preview. Not part of your app: leave them as they are.
- `TEMPLATE_VERSION` — which template this app started from. Leave it as it is.

## Run it

```
npm install
npm run dev        # web on http://localhost:5173, api on port 3000 behind it
npm run build && npm start   # the production shape on http://localhost:8080
```

## Rules

1. **One image, port 8080.** The root `Dockerfile` builds web and api into one image that listens on 8080. No compose
   file, no second container.
2. **No secrets in code.** No keys, passwords, tokens or connection strings in any file, `.env` included (an import
   refuses `.env` files). Everything secret comes from environment variables the platform sets.
3. **Data comes from the platform.** `DB_PROVIDER` (`mssql`, `postgres` or `none`), `DB_URL` and `DB_SCHEMA` say where
   the data lives (`api/src/database.ts`). With `none` the web keeps its data in the browser. All data access in the
   web goes through `web/src/store.ts`, which picks the api or localStorage; components never call `fetch` for data
   themselves. Tables live in the schema `DB_SCHEMA` names.
4. **Sign-in comes from the platform.** With `POC_SIGN_IN=proxy` a sign-in proxy in front of the app names the user in
   request headers (names in `api/src/auth/sign-in-headers.json`); `GET /api/me` answers who it is. With `none`
   nobody signs in. Never build a login form or store passwords.
5. **Connections come through codeably.** Data from a connection codeably gave this PoC (a company database, for
   example) is read through `api/src/data/codeably-data.ts`: the api calls `CODEABLY_DATA_URL` server-side and forwards
   the `x-codeably-viewer` header of the request; the web asks `/api/data/:connection/tables` and
   `/api/data/:connection/query` (a structured query, never SQL). codeably decides which tables, columns and how many
   rows each person may read. Never put a connection string into the app; never read a connection another way.
6. **`/healthz` stays cheap and open.** The platform asks it to know the app is up.
7. **Small and plain.** Add packages only when they earn their place; run `npm install` at the root so the one
   `package-lock.json` stays the truth.
