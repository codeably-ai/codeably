// The ONE place the web keeps its data. With a database (DB_PROVIDER set on the api) items go through /api/items;
// without one they stay in this browser's localStorage. Components use `store` and never know which.
import { fetchConfig, getJson } from "./api";

export interface Item {
  id: string;
  text: string;
  createdAt: string;
}

interface Backend {
  list(): Promise<Item[]>;
  add(text: string): Promise<Item>;
  remove(id: string): Promise<void>;
}

const KEY = "poc-app.items";

const browser: Backend = {
  async list() {
    return JSON.parse(localStorage.getItem(KEY) ?? "[]") as Item[];
  },
  async add(text) {
    const item = { id: crypto.randomUUID(), text, createdAt: new Date().toISOString() };
    localStorage.setItem(KEY, JSON.stringify([...(await browser.list()), item]));
    return item;
  },
  async remove(id) {
    localStorage.setItem(KEY, JSON.stringify((await browser.list()).filter((item) => item.id !== id)));
  },
};

const database: Backend = {
  list: () => getJson<Item[]>("/api/items"),
  add: (text) => getJson<Item>("/api/items", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ text }),
  }),
  async remove(id) {
    await fetch(`/api/items/${encodeURIComponent(id)}`, { method: "DELETE" });
  },
};

let chosen: Promise<Backend> | null = null;

function backend(): Promise<Backend> {
  chosen ??= fetchConfig().then((config) => (config.storage === "database" ? database : browser));
  return chosen;
}

export const store: Backend = {
  list: async () => (await backend()).list(),
  add: async (text) => (await backend()).add(text),
  remove: async (id) => (await backend()).remove(id),
};
