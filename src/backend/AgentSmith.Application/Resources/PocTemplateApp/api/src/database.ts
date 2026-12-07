import type { TypeOrmModuleOptions } from "@nestjs/typeorm";
import { Item } from "./items/item.entity";

// Where the data lives comes from the platform, never from code:
//   DB_PROVIDER  mssql | postgres | none (default none: the web keeps its data in the browser)
//   DB_URL       postgres://user:password@host:5432/database  or  mssql://user:password@host:1433/database?encrypt=true
//   DB_SCHEMA    the schema this app owns; its tables are created there
export type DatabaseProvider = "mssql" | "postgres" | "none";

export function databaseProvider(env: NodeJS.ProcessEnv): DatabaseProvider {
  const provider = (env.DB_PROVIDER ?? "none").trim().toLowerCase();
  if (provider === "mssql" || provider === "postgres" || provider === "none" || provider === "") return (provider || "none") as DatabaseProvider;
  throw new Error(`DB_PROVIDER '${env.DB_PROVIDER}' is not one of mssql, postgres, none`);
}

export function databaseOptions(env: NodeJS.ProcessEnv): TypeOrmModuleOptions | null {
  const provider = databaseProvider(env);
  if (provider === "none") return null;
  if (!env.DB_URL) throw new Error(`DB_PROVIDER is ${provider} but DB_URL is not set`);
  const common = { schema: env.DB_SCHEMA || undefined, entities: [Item], synchronize: true };
  return provider === "postgres" ? { type: "postgres", url: env.DB_URL, ...common } : { type: "mssql", ...mssqlFrom(env.DB_URL), ...common };
}

// The mssql driver takes no URL, so the URL is read into its parts.
function mssqlFrom(value: string) {
  const url = new URL(value);
  return {
    host: url.hostname,
    port: Number(url.port || 1433),
    username: decodeURIComponent(url.username),
    password: decodeURIComponent(url.password),
    database: url.pathname.replace(/^\//, ""),
    options: {
      encrypt: url.searchParams.get("encrypt") !== "false",
      trustServerCertificate: url.searchParams.get("trustServerCertificate") === "true",
    },
  };
}
