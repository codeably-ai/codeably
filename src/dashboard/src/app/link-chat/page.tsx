"use client";

import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { LinkChat } from "@/components/identity/LinkChat";

// 2026-12-06-d153a: where a Slack or Teams direct message sends a person to link their chat account. ?link= is read
// under this Suspense boundary, which the static build requires of a search-param hook.
export default function LinkChatPage() {
  return (
    <Suspense fallback={null}>
      <LinkChatFromAddress />
    </Suspense>
  );
}

function LinkChatFromAddress() {
  return <LinkChat code={useSearchParams()?.get("link") ?? null} />;
}
