import { type FormEvent, useEffect, useState } from "react";
import { fetchMe, type User } from "./api";
import { type Item, store } from "./store";

export function App() {
  const [items, setItems] = useState<Item[]>([]);
  const [text, setText] = useState("");
  const [user, setUser] = useState<User | null>(null);

  useEffect(() => {
    void store.list().then(setItems);
    void fetchMe().then(setUser).catch(() => setUser(null));
  }, []);

  const add = async (event: FormEvent) => {
    event.preventDefault();
    if (!text.trim()) return;
    const item = await store.add(text.trim());
    setItems((current) => [...current, item]);
    setText("");
  };

  const remove = async (id: string) => {
    await store.remove(id);
    setItems((current) => current.filter((item) => item.id !== id));
  };

  return (
    <main className="page">
      <header className="head">
        <h1>PoC app</h1>
        {user && <span className="who">{user.name ?? user.email ?? user.id}</span>}
      </header>
      <form className="card add" onSubmit={add}>
        <input value={text} onChange={(event) => setText(event.target.value)} placeholder="Write something" aria-label="New item" />
        <button type="submit" className="primary">Add</button>
      </form>
      <ul className="card list">
        {items.length === 0 && <li className="empty">Nothing here yet.</li>}
        {items.map((item) => (
          <li key={item.id}>
            <span>{item.text}</span>
            <button type="button" onClick={() => void remove(item.id)} aria-label={`Remove ${item.text}`}>Remove</button>
          </li>
        ))}
      </ul>
    </main>
  );
}
