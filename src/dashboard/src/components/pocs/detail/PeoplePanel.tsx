"use client";

import { useId, useState, type KeyboardEvent } from "react";
import { Search } from "lucide-react";
import { useT } from "@/hooks/useT";
import {
  addPocMaker, changePocOwner, getPocMakerCandidates, removePocMaker, type PocCandidate, type PocMakers,
} from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";

// 2026-12-01-9351b: who works on the PoC — its owner and its co-makers. The owner and pocs.admin add someone from the people
// who may make PoCs and remove a co-maker; pocs.admin hands the PoC to someone else. A co-maker reads who else is on it.
// The picker loads when it is opened, so the page itself asks nobody's list.
// 2026-12-16-ba62: the picker is a search over the people with a scrolling list, nobody chosen until picked — a select of
// every person stopped working once there were many.

type Picking = { mode: "add" | "owner"; people: PocCandidate[] } | null;

export function PeoplePanel({ pocId, makers, onChanged }: { pocId: number; makers: PocMakers; onChanged: () => void }) {
  const t = useT();
  const [current, setCurrent] = useState(makers);
  const [picking, setPicking] = useState<Picking>(null);
  const [chosen, setChosen] = useState("");
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);

  const run = async (work: () => Promise<PocMakers | void>) => {
    setBusy(true);
    setRefusal(null);
    try {
      const next = await work();
      if (next) {
        setCurrent(next);
        setPicking(null);
        onChanged();
      }
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  const open = (mode: "add" | "owner") => run(async () => {
    const all = await getPocMakerCandidates(pocId);
    const people = mode === "add" ? all.filter((p) => !p.isCoMaker) : all;
    setChosen("");
    setPicking({ mode, people });
  });

  const submit = () => picking && chosen
    && run(() => (picking.mode === "add" ? addPocMaker(pocId, chosen) : changePocOwner(pocId, chosen)));

  return (
    <section className="poc-box poc-people" data-testid="poc-detail-people">
      <h2>{t("pocs.people.title")}</h2>
      <ul className="poc-people-list">
        <li data-testid="poc-people-owner">
          <span>{current.ownerName}</span>
          <span className="poc-meta">{current.youOwn ? t("pocs.people.ownerYou") : t("pocs.people.owner")}</span>
        </li>
        {current.coMakers.map((maker) => (
          <li key={maker.id} data-testid={`poc-people-maker-${maker.id}`}>
            <span>{maker.name}{maker.isYou && <span className="poc-meta">{t("pocs.people.you")}</span>}</span>
            {current.mayManage && (
              <button type="button" className="btn ghost sm" disabled={busy} data-testid={`poc-people-remove-${maker.id}`}
                aria-label={t("pocs.people.removeNamed", { name: maker.name })}
                onClick={() => void run(() => removePocMaker(pocId, maker.id))}>
                {t("pocs.people.remove")}
              </button>
            )}
          </li>
        ))}
      </ul>
      {current.coMakers.length === 0 && <p className="poc-meta">{t("pocs.people.alone", { owner: current.ownerName })}</p>}
      {!current.mayManage && current.coMakers.some((m) => m.isYou) && (
        <p className="poc-meta" data-testid="poc-people-co-maker-note">{t("pocs.people.coMakerNote", { owner: current.ownerName })}</p>
      )}
      {picking ? (
        <PeoplePicker picking={picking} chosen={chosen} busy={busy} onChoose={setChosen} onConfirm={() => void submit()}
          onCancel={() => setPicking(null)} />
      ) : (
        <div className="poc-bar">
          {current.mayManage && (
            <button type="button" className="btn" disabled={busy} data-testid="poc-people-add" onClick={() => void open("add")}>
              {t("pocs.people.add")}
            </button>
          )}
          {current.mayChangeOwner && (
            <button type="button" className="btn ghost" disabled={busy} data-testid="poc-people-change-owner"
              onClick={() => void open("owner")}>
              {t("pocs.people.changeOwner")}
            </button>
          )}
        </div>
      )}
      {refusal && <p className="poc-refusal" role="alert" data-testid="poc-people-refusal">{refusal}</p>}
    </section>
  );
}

/** 2026-12-16-ba62: the people whose name holds the query, case ignored, in the server's order. */
export function matchPeople(people: readonly PocCandidate[], query: string): PocCandidate[] {
  const q = query.trim().toLowerCase();
  return q ? people.filter((p) => p.name.toLowerCase().includes(q)) : [...people];
}

function PeoplePicker({ picking, chosen, busy, onChoose, onConfirm, onCancel }: {
  picking: NonNullable<Picking>; chosen: string; busy: boolean; onChoose: (subject: string) => void; onConfirm: () => void;
  onCancel: () => void;
}) {
  const t = useT();
  const listId = useId();
  const [query, setQuery] = useState("");
  const [active, setActive] = useState(0);
  if (picking.people.length === 0) {
    return (
      <div className="poc-bar" data-testid="poc-people-picker">
        <p className="poc-meta">{t("pocs.people.nobody")}</p>
        <button type="button" className="btn ghost" onClick={onCancel}>{t("pocs.people.cancel")}</button>
      </div>
    );
  }
  const shown = matchPeople(picking.people, query);
  const at = Math.min(active, Math.max(shown.length - 1, 0));
  const optionId = (i: number) => `${listId}-${i}`;
  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      const next = Math.max(0, Math.min(shown.length - 1, at + (e.key === "ArrowDown" ? 1 : -1)));
      setActive(next);
      document.getElementById(optionId(next))?.scrollIntoView?.({ block: "nearest" });
    } else if (e.key === "Enter" && shown[at]) {
      e.preventDefault();
      if (chosen === shown[at].subject) onConfirm();
      else onChoose(shown[at].subject);
    } else if (e.key === "Escape") {
      onCancel();
    }
  };
  const picked = picking.people.find((p) => p.subject === chosen);
  return (
    <div className="poc-picker" data-testid="poc-people-picker" data-mode={picking.mode}>
      <label className="poc-meta" htmlFor={`${listId}-search`}>
        {picking.mode === "add" ? t("pocs.people.pickAdd") : t("pocs.people.pickOwner")}
      </label>
      <div className="poc-picker-search">
        <Search size={14} aria-hidden="true" />
        <input id={`${listId}-search`} type="search" role="combobox" aria-expanded="true" aria-controls={listId}
          aria-autocomplete="list" aria-activedescendant={shown[at] ? optionId(at) : undefined} autoComplete="off" autoFocus
          value={query} disabled={busy} placeholder={t("pocs.people.search")} data-testid="poc-people-search"
          onChange={(e) => { setQuery(e.target.value); setActive(0); }} onKeyDown={onKey} />
        <span className="poc-meta" data-testid="poc-people-count">
          {t("pocs.people.count", { shown: shown.length, all: picking.people.length })}
        </span>
      </div>
      <ul className="poc-picker-list" id={listId} role="listbox" data-testid="poc-people-choice"
        aria-label={picking.mode === "add" ? t("pocs.people.pickAdd") : t("pocs.people.pickOwner")}>
        {shown.map((p, i) => (
          <li key={p.subject} id={optionId(i)} role="option" aria-selected={p.subject === chosen}
            className={i === at ? "active" : undefined} data-testid={`poc-people-option-${p.subject}`}
            onMouseEnter={() => setActive(i)} onClick={() => onChoose(p.subject)}>
            <span>{p.name}</span>
            {p.isCoMaker && <span className="poc-meta">{t("pocs.people.alreadyOn")}</span>}
          </li>
        ))}
        {shown.length === 0 && <li className="poc-picker-none" data-testid="poc-people-none">{t("pocs.people.noMatch", { query: query.trim() })}</li>}
      </ul>
      {picking.mode === "owner" && <p className="poc-meta" data-testid="poc-people-owner-moves">{t("pocs.people.ownerMoves")}</p>}
      <div className="poc-bar">
        <span className="poc-meta poc-picker-picked" data-testid="poc-people-picked">
          {picked ? picked.name : t("pocs.people.pickOne")}
        </span>
        <button type="button" className="btn primary" disabled={busy || !chosen} data-testid="poc-people-confirm" onClick={onConfirm}>
          {picking.mode === "add" ? t("pocs.people.confirmAdd") : t("pocs.people.confirmOwner")}
        </button>
        <button type="button" className="btn ghost" disabled={busy} onClick={onCancel}>{t("pocs.people.cancel")}</button>
      </div>
    </div>
  );
}
