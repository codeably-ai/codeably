"use client";

import { use } from "react";
import { PocChatWorkspace } from "@/components/pocs/chat/PocChatWorkspace";
import "@/styles/pocs.css";

// 2026-12-07-77d3g: a PoC's own conversation beside its live preview — Chat about it, Continue chat.

interface PageProps {
  params: Promise<{ pocId: string }>;
}

export default function PocOwnChatPage({ params }: PageProps) {
  const { pocId } = use(params);
  const id = Number(decodeURIComponent(pocId));
  return (
    <div className="mock-shell mock-pocs pcw-page" data-testid="poc-chat-page">
      <main className="main pcw-main">
        <PocChatWorkspace key={id} pocId={id} />
      </main>
    </div>
  );
}
