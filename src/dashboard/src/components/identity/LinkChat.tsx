"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import type { ChatLink } from "@/lib/chatLinksApi";
import { confirmChatLink, platformName, previewChatLink } from "@/lib/chatLinksApi";
import { useCallerIdentity } from "@/hooks/useCallerIdentity";
import { useAccessToken } from "@/hooks/useAccessToken";
import { PageHead } from "@/components/system/PageHead";
import { useDateLocale, useT } from "@/hooks/useT";
import "@/styles/identity.css";

// 2026-12-06-d153a: the page a chat direct message links to. It names the platform and the chat account — Teams'
// display name, Slack's user id — so the person sees what they bind to their sign-in before they confirm.
// 2026-12-07-8c7f: confirming shows a six-digit code; the link takes effect only when that chat account types it in its
// direct message with the bot, so a link someone else sent links nothing unless the code is handed back to them.
// 2026-12-08-f845: two step cards in the identity page's frame — the account facts and one button, then the code, large
// and copyable. No "open Slack/Teams" link: a ChatLink names no workspace or app, so no link to the direct message exists.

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
    <div className="mock-shell mock-runs mock-identity" data-testid="link-chat-view">
      <main className="main">
        <PageHead title={t("identity.linkChat.title")} sub={t("identity.linkChat.sub")} />
        <section className="idn-card idn-link" data-testid="link-chat">
          {confirmed ? <Code link={confirmed} /> : link && <Confirm link={link} confirming={confirming} onConfirm={() => void submit()} />}
          {!link && !error && <p className="idn-note">{t("identity.linkChat.loading")}</p>}
          {error && <p className="idn-error" role="alert" data-testid="link-chat-error">{error}</p>}
        </section>
      </main>
    </div>
  );
}

function Account({ link }: { link: ChatLink }) {
  return (
    <code className="idn-code-chip" data-testid="link-chat-account">
      {link.chatUserName ? `${link.chatUserName} (${link.chatUserId})` : link.chatUserId}
    </code>
  );
}

function Step({ n, title, focus = false }: { n: 1 | 2; title: string; focus?: boolean }) {
  const t = useT();
  // Step 2 replaces the button that was just pressed; focus moves to its heading so keyboard and screen-reader users
  // land on the code rather than on nothing.
  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => {
    if (focus) heading.current?.focus();
  }, [focus]);
  return (
    <div className="idn-step-head">
      <p className="idn-head">{t("identity.linkChat.step", { n: String(n) })}</p>
      <h2 className="idn-step-title" ref={heading} tabIndex={focus ? -1 : undefined} data-testid={`link-chat-step-${n}`}>{title}</h2>
    </div>
  );
}

function Confirm({ link, confirming, onConfirm }: { link: ChatLink; confirming: boolean; onConfirm: () => void }) {
  const t = useT();
  const platform = platformName(link.platform);
  // The signed-in name only when the directory sent a readable one; an opaque object id reads as noise.
  const token = useAccessToken();
  const { identity } = useCallerIdentity(token !== null);
  const signedIn = identity?.authenticated && identity.nameIsReadable !== false ? identity.subject : null;
  return (
    <>
      <Step n={1} title={t("identity.linkChat.confirmTitle", { platform })} />
      <p className="idn-note">{t("identity.linkChat.explain", { platform })}</p>
      <dl className="idn-facts idn-link-facts">
        <div className="idn-fact">
          <dt data-testid="link-chat-ask">{t("identity.linkChat.account", { platform })}</dt>
          <dd><Account link={link} /></dd>
        </div>
        {signedIn && (
          <div className="idn-fact">
            <dt>{t("identity.signedInAs")}</dt>
            <dd data-testid="link-chat-signed-in">{signedIn}</dd>
          </div>
        )}
      </dl>
      <button type="button" className="btn primary idn-link-act" disabled={confirming} data-testid="link-chat-confirm" onClick={onConfirm}>
        {confirming ? t("identity.linkChat.confirming") : t("identity.linkChat.confirm", { platform })}
      </button>
      <p className="idn-note idn-quiet">{t("identity.linkChat.notYours", { platform })}</p>
    </>
  );
}

type CopyState = "idle" | "copied" | "failed";
const COPIED_MS = 3000;

function Code({ link }: { link: ChatLink }) {
  const t = useT();
  const locale = useDateLocale();
  const platform = platformName(link.platform);
  const code = link.confirmationCode ?? "";
  const [copy, setCopy] = useState<CopyState>("idle");
  useEffect(() => {
    if (copy !== "copied") return;
    const reset = setTimeout(() => setCopy("idle"), COPIED_MS);
    return () => clearTimeout(reset);
  }, [copy]);
  const write = async () => {
    try {
      await navigator.clipboard.writeText(code);
      setCopy("copied");
    } catch (err) {
      console.debug("the clipboard refused the code; it stays on screen to type by hand", err);
      setCopy("failed");
    }
  };
  return (
    <>
      <Step n={2} title={t("identity.linkChat.codeTitle")} focus />
      <p className="idn-note" data-testid="link-chat-code-ask">
        {t("identity.linkChat.code", { platform })} <Account link={link} />.
      </p>
      <div className="idn-code-box">
        <span className="idn-code" data-testid="link-chat-code" aria-hidden="true">{code}</span>
        <span className="sr-only">{t("identity.linkChat.codeLabel", { digits: code.split("").join(" ") })}</span>
        <button type="button" className="btn" data-testid="link-chat-copy" onClick={() => void write()}>
          {t("identity.linkChat.copy")}
        </button>
      </div>
      <p className={copy === "failed" ? "idn-error" : "idn-note idn-quiet"} role="status" aria-live="polite" data-testid="link-chat-copy-state">
        {copy === "copied" ? t("identity.linkChat.copied") : copy === "failed" ? t("identity.linkChat.copyFailed") : ""}
      </p>
      <p className="idn-note idn-link-meta">
        {t("identity.linkChat.validUntil", { time: new Date(link.expiresAt).toLocaleTimeString(locale) })}
      </p>
      <p className="idn-warn">{t("identity.linkChat.codeNote")}</p>
      <p className="idn-note idn-quiet">
        <Link href="/identity">{t("identity.linkChat.tokens")}</Link>
      </p>
    </>
  );
}

function reason(err: unknown): string {
  const stated = (err as { reason?: string | null }).reason;
  return stated ?? (err instanceof Error ? err.message : String(err));
}
