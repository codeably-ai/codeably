"use client";

import { useState } from "react";
import type { StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { TextField } from "./formFields";
import { MailScopeTestField } from "./MailScopeTestField";

/** 2026-12-20-7534d: a mail connection's client id (the app registration its on-behalf-of exchange runs as — the audience of
 *  this installation's tokens), the mailbox it reads (empty: each person's own) and its folders, the slice (empty: Inbox).
 *  2026-12-21-09b1a: technical, it reads one mailbox app-only as an app registration of its own: the mailbox and the probe
 *  mailbox its scope Test expects refused are required, and the Test shows whether it is scoped. */
export function MailConnectionFields({ draft, onChange }: { draft: StudioMcpServer; onChange: (next: StudioMcpServer) => void }) {
  const t = useT();
  // The folders as typed, so a comma just written stays until the next name follows it.
  const [folders, setFolders] = useState((draft.folders ?? []).join(", "));
  const technical = draft.mode === "technical";
  return (
    <>
      <TextField label={t("config.connection.mail.clientId")} value={draft.clientId ?? ""} required
        help={t(technical ? "config.connection.mail.clientId.technicalHelp" : "config.connection.mail.clientId.help")} testId="form-field-clientId"
        onChange={(v) => onChange({ ...draft, clientId: v || null })} />
      <TextField label={t("config.connection.mail.mailbox")} value={draft.mailbox ?? ""} required={technical}
        help={t(technical ? "config.connection.mail.mailbox.technicalHelp" : "config.connection.mail.mailbox.help")} testId="form-field-mailbox"
        onChange={(v) => onChange({ ...draft, mailbox: v || null })} />
      {technical && (
        <TextField label={t("config.connection.mail.probe")} value={draft.probeMailbox ?? ""} required
          help={t("config.connection.mail.probe.help")} testId="form-field-probeMailbox"
          onChange={(v) => onChange({ ...draft, probeMailbox: v || null })} />
      )}
      <TextField label={t("config.connection.mail.folders")} value={folders}
        help={t("config.connection.mail.folders.help")} testId="form-field-folders"
        onChange={(v) => {
          setFolders(v);
          onChange({ ...draft, folders: v.split(",").map((f) => f.trim()).filter((f) => f.length > 0) });
        }} />
      {technical && <MailScopeTestField draft={draft} />}
    </>
  );
}
