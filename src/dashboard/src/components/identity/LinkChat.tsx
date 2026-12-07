"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import type { ChatLink } from "@/lib/chatLinksApi";
import { confirmChatLink, platformName, previewChatLink } from "@/lib/chatLinksApi";
import { useDateLocale, useT } from "@/hooks/useT";

// 2026-12-06-d153a: the page a chat direct message links to. It names the platform and the chat account — Teams'
// display name, Slack's user id — so the person sees what they bind to their sign-in before they confirm.
// 2026-12-07-8c7f: confirming shows a six-digit code; the link takes effect only when that chat account types it in its
// direct message with the bot, so a link someone else sent links nothing unless the code is handed back to them.

export function LinkChat({ code }: { code: string | null }) {
  const t = useT();
  const [link, setLink] = useState<ChatLink | null>(null);
  const [confirmed, setConfirmed] = useState<ChatLink | null>(null);
  const [error, setError] = useState<string | null>(code ? null : t("identity.linkChat.noCode"));
  const [confirming, setConfirming] = useState(false);

  useEffect(() => {
    if (!code) return;
    const abort = new AbortController();
    previewChatLink(code, abort.signal).then(setLink, (err: unknown) => {
      if (!abort.signal.aborted) setError(reason(err));
    });
    return () => abort.abort();
  }, [code]);

  const submit = async () => {
    if (!code) return;
    setConfirming(true);
    setError(null);
    try {
      setConfirmed(await confirmChatLink(code));
    } catch (err) {
      setError(reason(err));
    } finally {
      setConfirming(false);
    }
  };

  return (
    <section className="idn-card" data-testid="link-chat">
      <h2 className="idn-head">{t("identity.linkChat.title")}</h2>
      {confirmed ? <Code link={confirmed} /> : link && <Confirm link={link} confirming={confirming} onConfirm={() => void submit()} />}
      {!link && !error && <p className="idn-note">{t("identity.linkChat.loading")}</p>}
      {error && <p className="idn-error" data-testid="link-chat-error">{error}</p>}
    </section>
  );
}

function Account({ link }: { link: ChatLink }) {
  return <strong data-testid="link-chat-account">{link.chatUserName ? `${link.chatUserName} (${link.chatUserId})` : link.chatUserId}</strong>;
}

function Confirm({ link, confirming, onConfirm }: { link: ChatLink; confirming: boolean; onConfirm: () => void }) {
  const t = useT();
  const platform = platformName(link.platform);
  return (
    <>
      <p className="idn-note" data-testid="link-chat-ask">
        {t("identity.linkChat.ask", { platform })} <Account link={link} />
      </p>
      <p className="idn-note">{t("identity.linkChat.explain", { platform })}</p>
      <button type="button" className="btn primary" disabled={confirming} data-testid="link-chat-confirm" onClick={onConfirm}>
        {confirming ? t("identity.linkChat.confirming") : t("identity.linkChat.confirm", { platform })}
      </button>
    </>
  );
}

function Code({ link }: { link: ChatLink }) {
  const t = useT();
  const locale = useDateLocale();
  return (
    <>
      <p className="idn-note" data-testid="link-chat-code-ask">
        {t("identity.linkChat.code", { platform: platformName(link.platform) })} <Account link={link} />:
      </p>
      <p className="idn-head" data-testid="link-chat-code">{link.confirmationCode}</p>
      <p className="idn-note">{t("identity.linkChat.codeNote", { time: new Date(link.expiresAt).toLocaleTimeString(locale) })}</p>
      <p className="idn-note">
        <Link href="/identity">{t("identity.linkChat.tokens")}</Link>
      </p>
    </>
  );
}

function reason(err: unknown): string {
  const stated = (err as { reason?: string | null }).reason;
  return stated ?? (err instanceof Error ? err.message : String(err));
}
