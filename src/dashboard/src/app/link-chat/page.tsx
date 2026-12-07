"use client";

import { useEffect, useState } from "react";
import { LinkChat } from "@/components/identity/LinkChat";
import { linkCodeOf } from "@/lib/chatLinksApi";

// 2026-12-06-d153a: where a Slack or Teams direct message sends a person to link their chat account.
// 2026-12-07-8c7f: the code is read from the fragment (#link=…), which the browser never sends to a server.
export default function LinkChatPage() {
  const [code, setCode] = useState<string | null | undefined>(undefined);
  useEffect(() => {
    const read = () => setCode(linkCodeOf(window.location.hash));
    read();
    window.addEventListener("hashchange", read);
    return () => window.removeEventListener("hashchange", read);
  }, []);
  return code === undefined ? null : <LinkChat code={code} />;
}
