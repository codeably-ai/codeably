"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { fetchSetting, type PocsSetting } from "@/lib/configApi";
import { fetchConfigOverview, type ConfigOverviewView } from "@/lib/configOverviewApi";
import { refusalIn } from "@/lib/apiResponse";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { useT } from "@/hooks/useT";
import { useConfigCatalogContext } from "../ConfigCatalogProvider";
import { overviewModel, overviewFocus, type OverviewModel } from "./overviewModel";
import { overviewLayout } from "./overviewLayout";
import { overviewAttention } from "./overviewAttention";
import { useOverviewCollapse } from "./useOverviewCollapse";
import { OverviewCard } from "./OverviewCard";
import { OverviewWires } from "./OverviewWires";
import { OverviewPocNode } from "./OverviewPocNode";
import "@/styles/config-overview.css";

// 2026-12-06-6e96b: the settings overview — what runs on what. Projects on the left and PoCs on the right draw on the
// agents, trackers, connections and repositories in the middle. Pointing at a card lights what it uses and what uses
// it; a click keeps it lit. The catalog comes from the config layout; the PoC settings and the runtime facts are read
// once on mount — the facts are a heavy read, so nothing polls.

interface Facts {
  pocs: PocsSetting | null;
  view: ConfigOverviewView | null;
  viewError: Error | null;
  loading: boolean;
}

function useOverviewFacts(): Facts {
  const [facts, setFacts] = useState<Facts>({ pocs: null, view: null, viewError: null, loading: true });
  useEffect(() => {
    const ctl = new AbortController();
    void Promise.all([
      fetchSetting("pocs", ctl.signal).catch(() => null),
      fetchConfigOverview(ctl.signal).then(
        (view) => ({ view, error: null }),
        (error: Error) => ({ view: null, error }),
      ),
    ]).then(([pocs, read]) => {
      if (ctl.signal.aborted) return;
      setFacts({ pocs, view: read.view, viewError: read.error?.name === "AbortError" ? null : read.error, loading: false });
    });
    return () => ctl.abort();
  }, []);
  return facts;
}

/** "uses agent-a, tracker-b; used by project-c" for a card's accessible name. */
function relationWords(model: OverviewModel, id: string, uses: string, usedBy: string): string {
  const name = (cardId: string) => model.cards.find((c) => c.id === cardId)?.name ?? cardId;
  const out = [...new Set(model.relations.filter((r) => r.fromCard === id).map((r) => name(r.toCard)))];
  const into = [...new Set(model.relations.filter((r) => r.toCard === id).map((r) => name(r.fromCard)))];
  return [out.length ? `${uses} ${out.join(", ")}` : "", into.length ? `${usedBy} ${into.join(", ")}` : ""].filter(Boolean).join("; ");
}

export function ConfigOverview() {
  const t = useT();
  const { catalog, loading: catalogLoading, error: catalogError } = useConfigCatalogContext();
  const { pocs, view, viewError, loading: factsLoading } = useOverviewFacts();
  const collapse = useOverviewCollapse();
  const [hover, setHover] = useState<string | null>(null);
  const [pinned, setPinned] = useState<string | null>(null);

  const model = useMemo(() => overviewModel(t, { catalog, pocs, view }), [t, catalog, pocs, view]);
  const layout = useMemo(
    () => overviewLayout(model, { cards: collapse.cards, groups: collapse.groups }),
    [model, collapse.cards, collapse.groups],
  );
  const alerts = useMemo(() => overviewAttention(t, { catalog, pocs, view }), [t, catalog, pocs, view]);
  const focus = useMemo(() => overviewFocus(model, hover ?? pinned), [model, hover, pinned]);

  const enter = useCallback((id: string) => setHover(id), []);
  const leave = useCallback(() => setHover(null), []);
  const pick = useCallback((id: string) => setPinned((was) => (was === id ? null : id)), []);
  // An attention chip opens the group its card sits in, so the pinned card is drawn and lit.
  const pinAlert = (id: string) => {
    const group = model.instances.some((n) => n.id === id) ? "pocs" : model.cards.find((c) => c.id === id)?.group;
    if (group && collapse.groups.has(group)) collapse.toggleGroup(group);
    setPinned(id);
  };

  const refusal = refusalIn(catalogError);
  const loading = catalogLoading || factsLoading;
  const uses = t("config.overview.uses");
  const usedBy = t("config.overview.usedBy");

  return (
    <div className="mock-shell mock-config co-page" data-testid="config-overview">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{t("config.overview.title")}</h1>
            <div className="msub">{t("config.overview.sub")}</div>
          </div>
          <div className="co-tools">
            <button type="button" className="btn" onClick={() => collapse.collapseAll(model.cards.map((c) => c.id))} data-testid="co-collapse-all">
              {t("config.overview.collapseAll")}
            </button>
            <button type="button" className="btn" onClick={collapse.expandAll} data-testid="co-expand-all">
              {t("config.overview.expandAll")}
            </button>
          </div>
        </div>

        {refusal ? (
          <RefusalSurface refusal={refusal} surface={t("config.catalog.surface")} />
        ) : catalogError ? (
          <p className="msub co-error" data-testid="co-load-error">{t("config.catalog.loadFailed", { message: catalogError.message })}</p>
        ) : null}
        {viewError && (
          <p className="msub co-error" data-testid="co-facts-error">{t("config.overview.factsFailed", { message: viewError.message })}</p>
        )}

        {loading ? (
          <div className="empty">{t("config.loading")}</div>
        ) : (
          <>
            {alerts.length > 0 && (
              <section className="co-attention" aria-label={t("config.overview.attention")} data-testid="co-attention">
                <span className="co-attention-l">{t("config.overview.attention")}</span>
                {alerts.map((a) => (
                  <button
                    key={a.id}
                    type="button"
                    className={`co-chip tone-${a.tone}${a.focus && pinned === a.focus ? " pinned" : ""}`}
                    disabled={!a.focus}
                    onClick={() => a.focus && pinAlert(a.focus)}
                    data-testid={`co-alert-${a.id}`}
                  >
                    <span className="co-chip-dot" aria-hidden="true" />
                    {a.text}
                  </button>
                ))}
              </section>
            )}

            <section className="co-map" aria-label={t("config.overview.map")}>
              <div className="co-canvas" style={{ width: layout.width, height: layout.height }}>
                {layout.groups.map((g) => (
                  <div key={g.group.id} className="co-group" style={{ left: g.x, top: g.y, width: g.w }} data-testid={`co-group-${g.group.id}`}>
                    <button
                      type="button"
                      className="co-group-fold"
                      aria-expanded={!g.collapsed}
                      onClick={() => collapse.toggleGroup(g.group.id)}
                      data-testid={`co-group-fold-${g.group.id}`}
                    >
                      <span aria-hidden="true">{g.collapsed ? "▸" : "▾"}</span>
                      <span>{g.group.title}</span>
                      <span className="co-group-n">{g.group.count}</span>
                    </button>
                    <span className="co-group-rule" aria-hidden="true" />
                  </div>
                ))}
                <OverviewWires layout={layout} focus={focus} />
                {layout.cards.filter((c) => !c.hidden).map((c) => (
                  <OverviewCard
                    key={c.card.id}
                    placed={c}
                    focus={focus}
                    pinned={pinned === c.card.id}
                    relationWords={relationWords(model, c.card.id, uses, usedBy)}
                    onEnter={enter}
                    onLeave={leave}
                    onPick={pick}
                    onToggle={collapse.toggleCard}
                  />
                ))}
                {layout.instances.map((n) => (
                  <OverviewPocNode
                    key={n.instance.id}
                    placed={n}
                    focus={focus}
                    pinned={pinned === n.instance.id}
                    onEnter={enter}
                    onLeave={leave}
                    onPick={pick}
                  />
                ))}
              </div>
              <div className="co-legend">
                <span><svg aria-hidden="true" width="28" height="8"><path d="M0 4h28" className="co-legend-solid" /></svg>{t("config.overview.legend.solid")}</span>
                <span><svg aria-hidden="true" width="28" height="8"><path d="M0 4h28" className="co-legend-dashed" /></svg>{t("config.overview.legend.dashed")}</span>
                <span><span className="co-legend-edge" aria-hidden="true" />{t("config.overview.legend.edge")}</span>
              </div>
            </section>

            <section className="co-footer" aria-label={t("config.overview.notOnMap")} data-testid="co-footer">
              <span className="co-footer-l">{t("config.overview.notOnMap")}</span>
              <span data-testid="co-footer-secrets">
                <b>{t("config.overview.footer.secrets", { count: model.footer.secrets })}</b>
                {" · "}{t("config.overview.footer.secretsWhere")}
                {model.footer.unusedSecrets.length > 0 && (
                  <>{" · "}<span className="tone-warn">{t("config.overview.footer.unused", { names: model.footer.unusedSecrets.join(", ") })}</span></>
                )}
              </span>
              <span data-testid="co-footer-mcp">
                <b>{t("config.overview.footer.mcp", { count: model.footer.mcpServers.length })}</b>
                {model.footer.mcpServers.length > 0 && <>{" · "}{model.footer.mcpServers.join(", ")}</>}
              </span>
              <span data-testid="co-footer-design">
                <b>{t("config.overview.footer.design", { count: model.footer.designSources.length })}</b>
                {model.footer.designSources.length > 0 && <>{" · "}{model.footer.designSources.join(", ")}</>}
              </span>
            </section>
          </>
        )}
      </main>
    </div>
  );
}
