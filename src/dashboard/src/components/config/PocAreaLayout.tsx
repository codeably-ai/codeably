"use client";

import { useState, type ReactNode } from "react";
import { useT } from "@/hooks/useT";
import type { PocAreaStatus } from "./pocTargetAreas";

// 2026-12-10-110b: the PoC settings' one layout — a list of areas on the left, each with its state dot when it has one,
// and ONE area open on the right. PocArea is that open area: its title and what it is for, its fields, the rarely used
// ones under More options, and its own buttons at the foot.

export interface PocAreaItem {
  id: string;
  name: string;
  summary?: string;
  status?: PocAreaStatus;
}

export function PocAreaLayout({ label, items, open, onOpen, testId, children }: {
  label: string; items: PocAreaItem[]; open: string; onOpen: (id: string) => void; testId: string; children: ReactNode;
}) {
  const t = useT();
  return (
    <div className="pset-split">
      <nav aria-label={label} className="pset-nav" data-testid={`${testId}-nav`}>
        {items.map((item) => (
          <button key={item.id} type="button" className="pset-nav-item" aria-current={item.id === open ? "true" : undefined}
            data-testid={`${testId}-nav-${item.id}`} data-status={item.status} onClick={() => onOpen(item.id)}>
            {item.status && (
              <span className={`pset-dot ${item.status}`} role="img" aria-label={t(`config.pocs.area.status.${item.status}`)} />
            )}
            <span className="pset-nav-text">
              <span className="pset-nav-name">{item.name}</span>
              {item.summary && <span className="pset-nav-sum">{item.summary}</span>}
            </span>
          </button>
        ))}
      </nav>
      <section className="pset-panel" aria-label={items.find((i) => i.id === open)?.name}>
        {children}
      </section>
    </div>
  );
}

export function PocArea({ title, help, badge, more, moreOpen, actions, testId, children }: {
  title: string; help?: string; badge?: ReactNode; more?: ReactNode; moreOpen?: boolean; actions?: ReactNode; testId: string;
  children?: ReactNode;
}) {
  const t = useT();
  // Opened for the operator once, on mount; afterwards the operator alone opens and closes it.
  const [openAtFirst] = useState(moreOpen ?? false);
  return (
    <div className="pset-area" data-testid={testId}>
      <div className="pset-head">
        <div>
          <h3>{title}</h3>
          {help && <p>{help}</p>}
        </div>
        {badge}
      </div>
      {children && <div className="pset-fields">{children}</div>}
      {more && (
        <details className="pset-more" open={openAtFirst || undefined} data-testid={`${testId}-more`}>
          <summary>{t("config.pocs.area.more")}</summary>
          <div className="pset-fields">{more}</div>
        </details>
      )}
      {actions && <div className="pset-actions">{actions}</div>}
    </div>
  );
}
