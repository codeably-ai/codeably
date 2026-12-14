"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Search } from "lucide-react";
import { useT } from "@/hooks/useT";
import { palettePlaces, paletteResults, type PaletteItem } from "./paletteResults";
import { usePaletteSources } from "./usePaletteSources";

// 2026-12-14-666ch: the top bar's search — a modal over conversations, tickets, PoCs, series, pages and settings. The
// input is a combobox over one grouped listbox: ↑/↓ move across the groups, Enter goes to the active hit, ⌘Enter /
// Ctrl Enter takes a ticket to its conversation, Esc closes. The native dialog gives the top layer and the backdrop; it
// is opened from the effect because showModal throws on an element that already carries the open attribute
// (ConfirmDialog has the same order and says why).

export interface CommandPaletteProps {
  open: boolean;
  onClose: () => void;
}

const optionId = (at: number) => `tb-palette-option-${at}`;

export function CommandPalette({ open, onClose }: CommandPaletteProps) {
  if (!open) return null;
  return <Palette onClose={onClose} />;
}

function Palette({ onClose }: { onClose: () => void }) {
  const t = useT();
  const router = useRouter();
  const held = useRef<HTMLDialogElement | null>(null);
  const [query, setQuery] = useState("");
  const [active, setActive] = useState(0);
  const sources = usePaletteSources(true);
  const places = useMemo(() => palettePlaces(t), [t]);
  const groups = useMemo(() => paletteResults(t, query, sources, places), [t, query, sources, places]);
  const items = groups.flatMap((g) => g.items);
  const current = items.length === 0 ? -1 : Math.min(active, items.length - 1);

  useEffect(() => {
    const element = held.current;
    if (element === null) return;
    if (typeof element.showModal === "function") element.showModal();
    else element.setAttribute("open", "");
    return () => {
      if (typeof element.close === "function") element.close();
      else element.removeAttribute("open");
    };
  }, []);

  useEffect(() => {
    if (current < 0) return;
    document.getElementById(optionId(current))?.scrollIntoView?.({ block: "nearest" });
  }, [current]);

  const go = (item: PaletteItem, alt: boolean) => {
    onClose();
    router.push(alt && item.altHref ? item.altHref : item.href);
  };

  // The arrows and Enter belong to the input alone, so Enter on the esc button closes rather than goes.
  const onInputKey = (event: React.KeyboardEvent<HTMLInputElement>) => {
    if (event.nativeEvent.isComposing) return;
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      if (items.length === 0) return;
      const step = event.key === "ArrowDown" ? 1 : -1;
      setActive((current + step + items.length) % items.length);
    } else if (event.key === "Enter" && current >= 0) {
      event.preventDefault();
      go(items[current], event.metaKey || event.ctrlKey);
    }
  };

  let at = -1;
  return (
    <dialog
      ref={held}
      className="tb-palette"
      aria-label={t("shell.palette.label")}
      data-testid="command-palette"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      onKeyDown={(event) => {
        if (event.key !== "Escape") return;
        event.preventDefault();
        onClose();
      }}
      onClick={(event) => {
        if (event.target === held.current) onClose();
      }}
    >
      <div className="tb-palette-head">
        <Search size={16} strokeWidth={2} aria-hidden="true" />
        <input
          autoFocus
          role="combobox"
          aria-expanded={items.length > 0}
          aria-controls="tb-palette-list"
          aria-autocomplete="list"
          aria-activedescendant={current >= 0 ? optionId(current) : undefined}
          aria-label={t("shell.palette.input")}
          placeholder={t("shell.palette.input")}
          value={query}
          onKeyDown={onInputKey}
          onChange={(event) => {
            setQuery(event.target.value);
            setActive(0);
          }}
          data-testid="palette-input"
        />
        <button type="button" className="tb-palette-esc" onClick={onClose} aria-label={t("shell.palette.close")}>
          esc
        </button>
      </div>
      <div className="tb-palette-list">
        <div id="tb-palette-list" role="listbox" aria-label={t("shell.palette.results")}>
        {groups.map((group) => (
          <div key={group.key} role="group" aria-labelledby={`tb-palette-group-${group.key}`} data-testid={`palette-group-${group.key}`}>
            <div id={`tb-palette-group-${group.key}`} className="tb-palette-group" role="presentation">
              {group.label}
            </div>
            {group.items.map((item) => {
              at += 1;
              const index = at;
              return (
                <div
                  key={item.id}
                  id={optionId(index)}
                  role="option"
                  aria-selected={index === current}
                  className="tb-palette-option"
                  data-testid={`palette-option-${item.id}`}
                  onMouseMove={() => index !== current && setActive(index)}
                  onClick={() => go(item, false)}
                >
                  <span className="tb-palette-label">{item.label}</span>
                  <span className="tb-palette-sub">{item.sub}</span>
                  {item.altHref && <span className="sr-only">{t("shell.palette.discussShortcut")}</span>}
                  {item.altHref && (
                    // Pointer only: inside an option the keyboard reaches it as ⌘Enter / Ctrl Enter, which the option's name says.
                    <button
                      type="button"
                      tabIndex={-1}
                      aria-hidden="true"
                      className="tb-palette-alt"
                      title={t("shell.palette.discussShortcut")}
                      data-testid={`palette-discuss-${item.id}`}
                      onClick={(event) => {
                        event.stopPropagation();
                        go(item, true);
                      }}
                    >
                      {t("shell.palette.discuss")}
                    </button>
                  )}
                </div>
              );
            })}
          </div>
        ))}
        </div>
        {groups.length === 0 && (
          <p className="tb-palette-empty" data-testid="palette-empty">
            {t("shell.palette.nothing")}
          </p>
        )}
      </div>
    </dialog>
  );
}
