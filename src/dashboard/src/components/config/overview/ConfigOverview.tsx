"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { fetchSetting, type PocsSetting } from "@/lib/configApi";
import { fetchConfigOverview, type ConfigOverviewView } from "@/lib/configOverviewApi";
import { refusalIn } from "@/lib/apiResponse";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { useT } from "@/hooks/useT";
import { useConfigCatalogContext } from "../ConfigCatalogProvider";
import { overviewModel, overviewFocus, secretIdOf, type OverviewModel } from "./overviewModel";
import { overviewLayout } from "./overviewLayout";
import { overviewAttention, type OverviewAlert } from "./overviewAttention";
import { foldedCards, useOverviewCollapse } from "./useOverviewCollapse";
import { fitScale, useElementWidth } from "./useElementWidth";
import { defaultFocus, focusGraph, glanceTiles, type FocusKind } from "./overviewFocusView";
import { OverviewGlance, OverviewNeedsALook } from "./OverviewGlance";
import { OverviewObjectList } from "./OverviewObjectList";
import { OverviewFocusPanel } from "./OverviewFocusPanel";
import { OverviewCard } from "./OverviewCard";
import { OverviewWires } from "./OverviewWires";
import { OverviewPocNode } from "./OverviewPocNode";
import "@/styles/config-overview.css";

// 2026-12-06-6e96b: the settings overview — what runs on what. Projects on the left and PoCs on the right draw on the
// agents, trackers, connections and repositories in the middle. Pointing at a card lights what it uses and what uses
// it; a click keeps it lit. The catalog comes from the config layout; the PoC settings and the runtime facts are read
// once on mount — the facts are a heavy read, so nothing polls. 2026-12-14-666ci: a return visit starts from the last
// answer and re-reads behind it.
// 2026-12-06-322b: the page opens on a glance and a focus view — one object in the middle, who uses it on the left, what
// it uses on the right — and the map is the second view, its cards folded and scaled to the width. The view (?view=map)
// and the object in the middle (?focus={id}) are in the address. 2026-12-06-de1f: no trail — Back walks the ?focus history.

export const VIEW_PARAM = "view";
export const FOCUS_PARAM = "focus";

interface Facts {
  pocs: PocsSetting | null;
  view: ConfigOverviewView | null;
  viewError: Error | null;
  loading: boolean;
  /** This mount's read has landed; until then a kept answer may be stale. */
  fresh: boolean;
}

interface Answer {
  pocs: PocsSetting | null;
  view: ConfigOverviewView;
}

// 2026-12-14-666ci: the last answer, kept for the tab, so a return visit shows it at once and re-reads behind it.
let lastAnswer: Answer | null = null;

/** Test hook: forget the kept answer so each test starts with a first visit. */
export function resetOverviewFacts(): void {
  lastAnswer = null;
}

function useOverviewFacts(): Facts {
  const [facts, setFacts] = useState<Facts>(() =>
    lastAnswer
      ? { ...lastAnswer, viewError: null, loading: false, fresh: false }
      : { pocs: null, view: null, viewError: null, loading: true, fresh: false });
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
      if (read.view) {
        // A failed PoC setting read keeps the PoCs the kept answer had.
        lastAnswer = { pocs: pocs ?? lastAnswer?.pocs ?? null, view: read.view };
        setFacts({ ...lastAnswer, viewError: null, loading: false, fresh: true });
        return;
      }
      // A failed re-read keeps the answer on screen and says the read failed.
      const viewError = read.error?.name === "AbortError" ? null : read.error;
      setFacts((shown) => (shown.view
        ? { ...shown, viewError, loading: false, fresh: true }
        : { pocs, view: null, viewError, loading: false, fresh: true }));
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
  const { pocs, view, viewError, loading: factsLoading, fresh } = useOverviewFacts();
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname() ?? "/config";
  const search = params?.toString() ?? "";
  const mode = new URLSearchParams(search).get(VIEW_PARAM) === "map" ? "map" : "focus";
  const focusParam = new URLSearchParams(search).get(FOCUS_PARAM);
  // A focus change is a step a person can go Back from; a view switch and a repaired address replace the entry.
  const address = useCallback((changes: Record<string, string | null>, how: "push" | "replace" = "replace") => {
    const next = new URLSearchParams(search);
    for (const [key, value] of Object.entries(changes)) {
      if (value === null) next.delete(key);
      else next.set(key, value);
    }
    const query = next.toString();
    router[how](query ? `${pathname}?${query}` : pathname, { scroll: false });
  }, [search, router, pathname]);

  const model = useMemo(() => overviewModel(t, { catalog, pocs, view }), [t, catalog, pocs, view]);
  const alerts = useMemo(() => overviewAttention(t, { catalog, pocs, view }), [t, catalog, pocs, view]);
  const graph = useMemo(() => focusGraph(t, model, { catalog, pocs, view }), [t, model, catalog, pocs, view]);
  const tiles = useMemo(() => glanceTiles(graph), [graph]);
  const loading = catalogLoading || factsLoading;
  // Only the first load blanks the page: a later catalog reload keeps the last data on screen.
  const [loaded, setLoaded] = useState(false);
  useEffect(() => {
    if (!loading) setLoaded(true);
  }, [loading]);
  const waiting = loading && !loaded;

  const asked = focusParam?.startsWith("secret:") ? secretIdOf(focusParam.slice("secret:".length)) : focusParam;
  const focusedId = asked && graph.byId.has(asked) ? asked : defaultFocus(graph, alerts);
  // A ?focus= naming nothing here is replaced by what the view shows instead.
  useEffect(() => {
    // 2026-12-14-666ci: not against a kept answer, which may not yet hold what the address names.
    if (loading || !fresh || !focusParam || focusParam === focusedId || !focusedId) return;
    address({ [FOCUS_PARAM]: focusedId });
  }, [loading, fresh, focusParam, focusedId, address]);
  const go = useCallback((id: string) => address({ [FOCUS_PARAM]: id }, "push"), [address]);
  const [kind, setKind] = useState<FocusKind | null>(null);

  const refusal = refusalIn(catalogError);
  const focused = focusedId ? graph.byId.get(focusedId) ?? null : null;

  return (
    <div className="mock-shell mock-config co-page" data-testid="config-overview">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{t("config.overview.title")}</h1>
            <div className="msub">{mode === "map" ? t("config.overview.subMap") : t("config.overview.sub")}</div>
          </div>
          <div className="co-seg co-views" role="group" aria-label={t("config.overview.view.label")}>
            <button type="button" aria-pressed={mode === "focus"} onClick={() => address({ [VIEW_PARAM]: null })} data-testid="co-view-focus">
              {t("config.overview.view.focus")}
            </button>
            <button type="button" aria-pressed={mode === "map"} onClick={() => address({ [VIEW_PARAM]: "map" })} data-testid="co-view-map">
              {t("config.overview.view.map")}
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

        {waiting ? (
          <div className="empty">{t("config.loading")}</div>
        ) : mode === "map" ? (
          <OverviewMap model={model} alerts={alerts} />
        ) : (
          <div className="co-focus-page">
            <OverviewObjectList graph={graph} focused={focusedId} kind={kind} onKind={setKind} onFocus={go} />
            <div className="co-focus-main">
              <OverviewGlance tiles={tiles} kind={kind} onKind={setKind} />
              <OverviewNeedsALook alerts={alerts} focused={focusedId} known={(id) => graph.byId.has(id)} onFocus={go} />
              {focused
                ? <OverviewFocusPanel graph={graph} focused={focused} onFocus={go} />
                : <div className="empty" data-testid="co-focus-empty">{t("config.overview.focus.empty")}</div>}
            </div>
          </div>
        )}
      </main>
    </div>
  );
}

/** The map: every card in three columns with its wires, folded to its head unless opened, scaled down to the width. */
function OverviewMap({ model, alerts }: { model: OverviewModel; alerts: OverviewAlert[] }) {
  const t = useT();
  const collapse = useOverviewCollapse();
  const [hover, setHover] = useState<string | null>(null);
  const [pinned, setPinned] = useState<string | null>(null);
  const [setBox, width] = useElementWidth<HTMLDivElement>();

  const folded = useMemo(() => foldedCards(model.cards.map((c) => c.id), collapse.opened), [model, collapse.opened]);
  const layout = useMemo(() => overviewLayout(model, { cards: folded, groups: collapse.groups }), [model, folded, collapse.groups]);
  const focus = useMemo(() => overviewFocus(model, hover ?? pinned), [model, hover, pinned]);
  const scale = fitScale(layout.width, width);

  const enter = useCallback((id: string) => setHover(id), []);
  const leave = useCallback(() => setHover(null), []);
  const pick = useCallback((id: string) => setPinned((was) => (was === id ? null : id)), []);
  const onMap = (id: string) => model.cards.some((c) => c.id === id) || model.instances.some((n) => n.id === id);
  // An attention chip opens the group its card sits in, so the pinned card is drawn and lit.
  const pinAlert = (id: string) => {
    const group = model.instances.some((n) => n.id === id) ? "pocs" : model.cards.find((c) => c.id === id)?.group;
    if (group && collapse.groups.has(group)) collapse.toggleGroup(group);
    setPinned(id);
  };
  const uses = t("config.overview.uses");
  const usedBy = t("config.overview.usedBy");

  return (
    <>
      <div className="co-map-tools">
        <button type="button" className="btn" onClick={collapse.collapseAll} data-testid="co-collapse-all">
          {t("config.overview.collapseAll")}
        </button>
        <button type="button" className="btn" onClick={() => collapse.expandAll(model.cards.map((c) => c.id))} data-testid="co-expand-all">
          {t("config.overview.expandAll")}
        </button>
      </div>
      <OverviewNeedsALook alerts={alerts} focused={pinned} known={onMap} onFocus={pinAlert} />

      <section className="co-map" aria-label={t("config.overview.map")} data-testid="co-map">
        <div ref={setBox} className="co-map-fit" data-scale={scale.toFixed(3)}>
          <div className="co-map-scaled" style={{ width: layout.width * scale, height: layout.height * scale }}>
            <div
              className="co-canvas"
              style={{ width: layout.width, height: layout.height, transform: scale < 1 ? `scale(${scale})` : undefined }}
            >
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
          </div>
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
  );
}
