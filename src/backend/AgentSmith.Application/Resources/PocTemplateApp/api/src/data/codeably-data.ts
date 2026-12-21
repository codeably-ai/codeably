import type { IncomingHttpHeaders } from "node:http";

// Data from a connection comes from codeably, never from a connection string in the app. CODEABLY_DATA_URL (set by the
// platform, not a secret) is codeably's address; the app calls it server-side and forwards the x-codeably-viewer token
// the platform put on the request, which says who is looking. codeably decides what that person may read: the tables
// and columns of the connection's slice, at most a set number of rows per call. The app holds no credential.
export const VIEWER_HEADER = "x-codeably-viewer";

export interface DataFilter {
  column: string;
  op: "=" | "<>" | "<" | "<=" | ">" | ">=" | "in" | "like" | "is_null";
  value?: unknown;
}

export interface DataQuery {
  table: string;
  columns?: string[];
  filters?: DataFilter[];
  orderBy?: { column: string; descending?: boolean }[];
  limit?: number;
  offset?: number;
}

export interface DataAnswer {
  status: number;
  body: unknown;
}

function viewerOf(headers: IncomingHttpHeaders): string | null {
  const value = headers[VIEWER_HEADER];
  return (Array.isArray(value) ? value[0] : value)?.trim() || null;
}

async function call(path: string, headers: IncomingHttpHeaders, env: NodeJS.ProcessEnv, body?: DataQuery): Promise<DataAnswer> {
  const base = env.CODEABLY_DATA_URL?.trim().replace(/\/+$/, "");
  if (!base) return { status: 503, body: "CODEABLY_DATA_URL is not set: this app runs without codeably's data layer." };
  const viewer = viewerOf(headers);
  if (!viewer) return { status: 401, body: "Nobody is signed in, so no data can be read." };
  const response = await fetch(`${base}/api/data/${path}`, {
    method: body ? "POST" : "GET",
    headers: { [VIEWER_HEADER]: viewer, ...(body ? { "content-type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await response.text();
  const json = (response.headers.get("content-type") ?? "").includes("json");
  return { status: response.status, body: json ? JSON.parse(text) : text };
}

/** The tables and columns of a connection this app may read. */
export const dataTables = (connection: string, headers: IncomingHttpHeaders, env: NodeJS.ProcessEnv) =>
  call(`${encodeURIComponent(connection)}/tables`, headers, env);

/** Rows of one table: a structured query, never SQL. */
export const dataQuery = (connection: string, query: DataQuery, headers: IncomingHttpHeaders, env: NodeJS.ProcessEnv) =>
  call(`${encodeURIComponent(connection)}/query`, headers, env, query);
