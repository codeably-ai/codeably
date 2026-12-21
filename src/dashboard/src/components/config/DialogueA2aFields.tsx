import type { DialogueSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { CheckField, NumberField, keep } from "./formFields";
import { DialogueA2aPushFields } from "./DialogueA2aPushFields";

/** 2026-12-15-4d80a: the server's defaults, read when a stored dialogue block carries no value. */
const A2A_WAIT_DEFAULT = 240;

/** 2026-12-15-4d80a: where an A2A client finds codeably — the card at the dashboard's own address; none without one. */
export function agentCardUrl(dashboardUrl: string | null | undefined): string | null {
  const base = (dashboardUrl ?? "").trim().replace(/\/+$/, "");
  return base ? `${base}/.well-known/agent-card.json` : null;
}

/**
 * 2026-12-15-4d80a: A2A on or off, how long a blocking SendMessage waits, and the Agent Card's address — read-only,
 * built from the dashboard address above, so the operator can hand it to another agent. 2026-12-15-4d80c: and push.
 * 2026-12-21-4b12: an empty field takes `fallback`, the address the server resolves from CODEABLY_DASHBOARD_ORIGIN.
 */
export function DialogueA2aFields({ value, set, fallback = null }: {
  value: DialogueSetting; set: (patch: Partial<DialogueSetting>) => void; fallback?: string | null;
}) {
  const t = useT();
  const card = agentCardUrl(value.dashboardUrl) ?? agentCardUrl(fallback);
  return (
    <>
      <CheckField label={t("config.dialogue.a2aEnabled.label")} value={value.a2aEnabled !== false}
        onChange={(v) => set({ a2aEnabled: v })} testId="setting-dialogue-a2a-enabled"
        help={t("config.dialogue.a2aEnabled.help")} />
      <NumberField label={t("config.dialogue.a2aWait.label")} value={value.a2aWaitSeconds ?? A2A_WAIT_DEFAULT}
        onChange={(v) => set({ a2aWaitSeconds: keep(v, value.a2aWaitSeconds ?? A2A_WAIT_DEFAULT) })}
        testId="setting-dialogue-a2a-wait" help={t("config.dialogue.a2aWait.help")} />
      <DialogueA2aPushFields value={value} set={set} />
      <div className="field">
        <label>
          {t("config.dialogue.a2aCard.label")}
          <span className="help">{t("config.dialogue.a2aCard.help")}</span>
        </label>
        <code data-testid="setting-dialogue-a2a-card">{card ?? t("config.dialogue.a2aCard.none")}</code>
      </div>
    </>
  );
}
