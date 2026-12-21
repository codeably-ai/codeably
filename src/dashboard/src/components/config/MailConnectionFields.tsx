"use client";

import { useState } from "react";
import type { StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { TextField } from "./formFields";

/** 2026-12-20-7534d: a mail connection's client id (the app registration its on-behalf-of exchange runs as — the audience of
 *  this installation's tokens), the mailbox it reads (empty: each person's own) and its folders, the slice (empty: Inbox). */
export function MailConnectionFields({ draft, onChange }: { draft: StudioMcpServer; onChange: (next: StudioMcpServer) => void }) {
  const t = useT();
  // The folders as typed, so a comma just written stays until the next name follows it.
  const [folders, setFolders] = useState((draft.folders ?? []).join(", "));
  return (
    <>
      <TextField label={t("config.connection.mail.clientId")} value={draft.clientId ?? ""} required
        help={t("config.connection.mail.clientId.help")} testId="form-field-clientId"
        onChange={(v) => onChange({ ...draft, clientId: v || null })} />
      <TextField label={t("config.connection.mail.mailbox")} value={draft.mailbox ?? ""}
        help={t("config.connection.mail.mailbox.help")} testId="form-field-mailbox"
        onChange={(v) => onChange({ ...draft, mailbox: v || null })} />
      <TextField label={t("config.connection.mail.folders")} value={folders}
        help={t("config.connection.mail.folders.help")} testId="form-field-folders"
        onChange={(v) => {
          setFolders(v);
          onChange({ ...draft, folders: v.split(",").map((f) => f.trim()).filter((f) => f.length > 0) });
        }} />
    </>
  );
}
