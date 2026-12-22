"use client";

import { useEffect, useState } from "react";
import { fetchConnectionScopeTest, runConnectionScopeTest, type ConnectionScopeTest, type StudioMcpServer } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { CopyableSteps } from "./CopyableSteps";

/** 2026-12-21-09b1a: the scope Test of a SAVED technical mail connection — the app token's roles, one message id of the
 *  mailbox, one of the probe. Shows the last outcome, whether it still holds the connection as saved, and why it is not
 *  scoped; only a scoped connection reads. 2026-12-21-09b1b: a no_access or unrestricted Test shows the admin's steps. */
export function MailScopeTestField({ draft }: { draft: StudioMcpServer }) {
  const t = useT();
  const [test, setTest] = useState<ConnectionScopeTest | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [running, setRunning] = useState(false);
  useEffect(() => {
    if (!draft.id) return;
    const abort = new AbortController();
    fetchConnectionScopeTest(draft.id, abort.signal).then(setTest, () => undefined);
    return () => abort.abort();
  }, [draft.id]);
  const run = () => {
    setError(null);
    setRunning(true);
    runConnectionScopeTest(draft.id).then(setTest, (e: unknown) => setError(e instanceof Error ? e.message : String(e)))
      .finally(() => setRunning(false));
  };
  return (
    <div className="field" data-testid="form-field-scopeTest">
      <label>{t("config.connection.mail.test")}<span className="help">{t("config.connection.mail.test.help")}</span></label>
      <button type="button" className="btn" disabled={!draft.id || running} onClick={run} data-testid="scope-test-run">
        {t("config.connection.mail.test.run")}
      </button>
      {error && <span className="error" role="alert">{error}</span>}
      {test && (
        <div data-testid="scope-test-result" data-state={test.state}>
          <strong>{t(`config.connection.mail.test.state.${test.state}`)}</strong>
          {!test.current && <span className="help"> {t("config.connection.mail.test.outdated")}</span>}
          <span className="help">
            {" "}{t("config.connection.mail.test.reads", {
              mailbox: test.mailboxStatus === null ? "–" : `${test.mailboxStatus}${test.mailboxCode ? ` ${test.mailboxCode}` : ""}`,
              probe: test.probeStatus === null ? "–" : `${test.probeStatus}${test.probeCode ? ` ${test.probeCode}` : ""}`,
              by: test.by,
            })}
          </span>
          {test.reason && <p className="help" data-testid="scope-test-reason">{test.reason}</p>}
          {test.steps && <CopyableSteps steps={test.steps} testId="scope-test-steps" />}
          {test.stepsRefusal && <p className="help" data-testid="scope-test-steps-refusal">{test.stepsRefusal}</p>}
        </div>
      )}
    </div>
  );
}
