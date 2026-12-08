// Everything the web asks the api, in one place. The api lives on the same origin under /api.

export interface AppConfig {
  /** "database": items live in the api's database; "browser": in this browser's localStorage. */
  storage: "database" | "browser";
  /** "proxy": a sign-in proxy in front of the app names the user; "none": nobody signs in. */
  signIn: "proxy" | "none";
}

export interface User {
  id: string;
  email: string | null;
  name: string | null;
}

export async function getJson<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, init);
  if (!response.ok) throw new Error(`${init?.method ?? "GET"} ${path} answered ${response.status}`);
  return (await response.json()) as T;
}

export const fetchConfig = () => getJson<AppConfig>("/api/config");

/** The signed-in user, or null when nobody is signed in. */
export const fetchMe = () => getJson<{ user: User | null }>("/api/me").then((answer) => answer.user);
