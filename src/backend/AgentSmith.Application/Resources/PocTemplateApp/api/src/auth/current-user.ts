import type { IncomingHttpHeaders } from "node:http";
import headerNames from "./sign-in-headers.json";

// Sign-in comes from the platform, never from the app's own login form:
//   POC_SIGN_IN=proxy  a sign-in proxy in front of the app signs people in and passes who they are in the headers
//                      named in sign-in-headers.json (it strips those headers from every incoming request)
//   POC_SIGN_IN=none   nobody signs in (the default)
export type SignInMode = "proxy" | "none";

export interface User {
  id: string;
  email: string | null;
  name: string | null;
}

export function signInMode(env: NodeJS.ProcessEnv): SignInMode {
  return env.POC_SIGN_IN?.trim().toLowerCase() === "proxy" ? "proxy" : "none";
}

/** The signed-in user the proxy named, or null when sign-in is off or the request names nobody. */
export function currentUser(headers: IncomingHttpHeaders, env: NodeJS.ProcessEnv): User | null {
  if (signInMode(env) !== "proxy") return null;
  const read = (name: string) => {
    const value = headers[name.toLowerCase()];
    return (Array.isArray(value) ? value[0] : value)?.trim() || null;
  };
  const id = read(headerNames.id) ?? read(headerNames.email);
  return id ? { id, email: read(headerNames.email), name: read(headerNames.name) } : null;
}
