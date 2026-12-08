"use client";

import { use } from "react";
import { PocChatWorkspace } from "@/components/pocs/chat/PocChatWorkspace";
import "@/styles/pocs.css";

// 2026-12-07-77d3g: Chat a PoC — a new conversation; ?dialog= keeps it across a reload until it has shaped its PoC.

interface PageProps {
  searchParams?: Promise<{ dialog?: string | string[] }>;
}

export default function PocChatPage({ searchParams }: PageProps) {
  const query = searchParams ? use(searchParams) : {};
  const dialog = Array.isArray(query.dialog) ? query.dialog[0] : query.dialog;
  return (
    <div className="mock-shell mock-pocs pcw-page" data-testid="poc-chat-page">
      <main className="main pcw-main">
        {/* No key: the first message replaces the address with ?dialog=, and the workspace keeps what it holds. */}
        <PocChatWorkspace dialogId={dialog ?? null} />
      </main>
    </div>
  );
}
