"use client";

import { useT } from "@/hooks/useT";

// 2026-12-11-470db: an agent leads this conversation over MCP; the page reads along until the person takes it over.
export function DialogLedByAgent({ onTakeOver, taking }: { onTakeOver: () => void; taking: boolean }) {
  const t = useT();
  return (
    <div className="pcw-read-along" role="status" data-testid="dialog-led-by-agent">
      <b>{t("dialog.lead.agentTitle")}</b>
      <span>{t("dialog.lead.agentText")}</span>
      <button type="button" className="btn" onClick={onTakeOver} disabled={taking} data-testid="dialog-take-over">
        {t("dialog.lead.takeOver")}
      </button>
    </div>
  );
}
