// 2026-12-14-666cg: a typed query that names a ticket by its id — "#123", "123" or a tracker key such as "ABC-123".
// The conversation picker (and 2026-12-14-666ch's search) offers such a query as "discuss in chat", linking
// /spec-dialog?ticket=<id>, where the ticket names its own project (2026-09-25-8e51a).

const NUMBER = /^#?(\d+)$/;
const KEY = /^#?([A-Za-z][A-Za-z0-9]*-\d+)$/;

/** The ticket id the query names, or null when it is not shaped like one. A key's letters are upper-cased. */
export function ticketQuery(query: string): string | null {
  const typed = query.trim();
  const number = NUMBER.exec(typed);
  if (number) return number[1];
  const key = KEY.exec(typed);
  return key ? key[1].toUpperCase() : null;
}
