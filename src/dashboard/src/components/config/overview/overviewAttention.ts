import type { PocsSetting } from "@/lib/configApi";
import type { ConfigOverviewView } from "@/lib/configOverviewApi";
import type { T } from "@/lib/i18n/translate";
import type { ConfigCatalog } from "../useConfigCatalog";
import { cardIdOf, instanceIdOf, pocFailed, reminderDay, secretIdOf, unusedSecrets } from "./overviewModel";

// 2026-12-06-6e96b: what on the settings overview needs a person, read from the facts alone: a connection whose
// discovery failed, a PoC that failed or whose scan blocked it, a PoC at or below its target's first reminder day, a
// secret nothing uses, a secret used without a value. No rule for an agent without a run limit: no limit is the default.

export interface OverviewAlert {
  id: string;
  text: string;
  tone: "bad" | "warn";
  /** The card, instance or secret it is about (2026-12-06-322b: a secret is an object of the focus view; the map has
   *  no card for it). */
  focus: string;
}

export interface OverviewAttentionInput {
  catalog: ConfigCatalog;
  pocs: PocsSetting | null;
  view: ConfigOverviewView | null;
}

export function overviewAttention(t: T, { catalog, pocs, view }: OverviewAttentionInput): OverviewAlert[] {
  const alerts: OverviewAlert[] = [];
  for (const d of view?.discovery ?? []) {
    if (!d.lastError) continue;
    alerts.push({
      id: `discovery:${d.connection}`, tone: "bad", focus: cardIdOf("connection", d.connection),
      text: t("config.overview.alert.discovery", { connection: d.connection, error: d.lastError }),
    });
  }
  for (const p of view?.pocs ?? []) {
    if (p.expired) continue;
    if (pocFailed(p.state, p.rollout) || p.scanBlocked) {
      alerts.push({
        id: `poc-failed:${p.id}`, tone: "bad", focus: instanceIdOf(p.id),
        text: p.scanBlocked
          ? t("config.overview.alert.pocScanBlocked", { name: p.name })
          : t("config.overview.alert.pocFailed", { name: p.name }),
      });
    }
    const reminder = reminderDay(pocs?.targets.find((target) => target.name.toLowerCase() === p.target.toLowerCase()));
    if (p.daysLeft !== null && reminder !== null && p.daysLeft <= reminder) {
      alerts.push({
        id: `poc-expires:${p.id}`, tone: "warn", focus: instanceIdOf(p.id),
        text: t("config.overview.alert.pocExpires", { name: p.name, count: p.daysLeft }),
      });
    }
  }
  const unused = unusedSecrets(t, catalog, pocs);
  for (const name of unused) {
    alerts.push({ id: `secret-unused:${name}`, tone: "warn", focus: secretIdOf(name), text: t("config.overview.alert.secretUnused", { name }) });
  }
  for (const s of view?.secrets ?? []) {
    if (s.set || unused.some((name) => name.toLowerCase() === s.name.toLowerCase())) continue;
    alerts.push({ id: `secret-unset:${s.name}`, tone: "bad", focus: secretIdOf(s.name), text: t("config.overview.alert.secretUnset", { name: s.name }) });
  }
  return alerts;
}
