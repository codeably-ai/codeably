import type { DialogueSetting } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { CheckField, NumberField, keep } from "./formFields";

/** 2026-12-15-4d80c: the server's defaults, read when a stored dialogue block carries no value. */
const A2A_PUSH_CONFIGS_DEFAULT = 5;
const A2A_PUSH_TIMEOUT_DEFAULT = 15;

/** 2026-12-15-4d80c: A2A push notifications on or off, the webhooks one task may hold, and how long one POST may take. */
export function DialogueA2aPushFields({ value, set }: { value: DialogueSetting; set: (patch: Partial<DialogueSetting>) => void }) {
  const t = useT();
  const configs = value.a2aPushConfigsPerTask ?? A2A_PUSH_CONFIGS_DEFAULT;
  const timeout = value.a2aPushTimeoutSeconds ?? A2A_PUSH_TIMEOUT_DEFAULT;
  return (
    <>
      <CheckField label={t("config.dialogue.a2aPushEnabled.label")} value={value.a2aPushEnabled === true}
        onChange={(v) => set({ a2aPushEnabled: v })} testId="setting-dialogue-a2a-push-enabled"
        help={t("config.dialogue.a2aPushEnabled.help")} />
      <NumberField label={t("config.dialogue.a2aPushConfigs.label")} value={configs}
        onChange={(v) => set({ a2aPushConfigsPerTask: keep(v, configs) })}
        testId="setting-dialogue-a2a-push-configs" help={t("config.dialogue.a2aPushConfigs.help")} />
      <NumberField label={t("config.dialogue.a2aPushTimeout.label")} value={timeout}
        onChange={(v) => set({ a2aPushTimeoutSeconds: keep(v, timeout) })}
        testId="setting-dialogue-a2a-push-timeout" help={t("config.dialogue.a2aPushTimeout.help")} />
    </>
  );
}
