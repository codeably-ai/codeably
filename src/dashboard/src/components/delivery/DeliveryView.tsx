"use client";

import type { JobsHubClient } from "@/lib/JobsHubClient";
import type { DeliveryPeriod } from "@/lib/deliveryApi";
import { useDelivery } from "@/hooks/useDelivery";
import { useDeliveryFilter } from "@/hooks/useDeliveryFilter";
import { useT } from "@/hooks/useT";
import { isFiltered, resetFilter } from "@/lib/delivery/deliveryFilter";
import { PageHead } from "@/components/system/PageHead";
import { DeliveryPeriodNav, DeliveryPeriodSwitch } from "./DeliveryScope";
import { DeliveryFilterBar } from "./DeliveryFilterBar";
import { DeliveryKpis } from "./DeliveryKpis";
import { DeliveryTimeSplit } from "./DeliveryTimeSplit";
import { DeliveryTimeline } from "./DeliveryTimeline";
import { DeliveryEndCauses } from "./DeliveryEndCauses";
import { DeliveryProjects } from "./DeliveryProjects";
import { DeliveryTickets } from "./DeliveryTickets";

// 2026-10-25-0099c: the Delivery page (design/mockups/delivery-overview.html) — what was worked on when, how long it
// took, how it ended and the key figures, for a day, a week or a month, in the projects the caller may read.
// 2026-11-12-aeddb: previous / next step through past periods; choosing a period returns to its current one.
// 2026-12-14-666cf: the filters (search, kind, outcome, project, started by, dates) live in the URL and are applied by
// the server; the figures say how they are counted, the time split where the time went, the causes filter by their
// outcome, and the rows sort and open their runs. PoCs are rows too.

export function DeliveryView({ client }: { client?: JobsHubClient }) {
  const t = useT();
  const [filter, setFilter] = useDeliveryFilter();
  const { view, failed } = useDelivery(filter, client);
  const choosePeriod = (period: DeliveryPeriod) => setFilter({ ...filter, period, offset: 0, from: null, to: null });

  return (
    <div className="mock-shell mock-system mock-delivery" data-testid="delivery-page">
      <main className="main">
        <PageHead
          title="Delivery"
          sub={t("delivery.page.sub")}
          right={
            <div className="head-right">
              {view && (
                <DeliveryPeriodNav period={view.period} offset={filter.offset} from={view.from} to={view.to}
                  onOffset={(offset) => setFilter({ ...filter, offset })} />
              )}
              <DeliveryPeriodSwitch period={filter.from ? "range" : filter.period} onPeriod={choosePeriod} />
            </div>
          }
        />
        {failed && !view && (
          <p className="sub" data-testid="delivery-failed">
            {t("delivery.page.failed")}{" "}
            {(isFiltered(filter) || filter.offset > 0) && (
              // A stale or hand-edited link the server refuses: back to the period's current span, unfiltered.
              <button type="button" className="link" data-testid="delivery-failed-reset"
                onClick={() => setFilter({ ...resetFilter(filter), offset: 0 })}>
                {t("delivery.filter.reset")}
              </button>
            )}
          </p>
        )}
        {!view && !failed && <p className="sub">{t("delivery.page.reading")}</p>}
        {view && (
          <>
            <DeliveryFilterBar filter={filter} view={view} onFilter={setFilter} />
            <DeliveryKpis current={view.current} previous={view.previous} slots={view.slots} period={view.period} truncated={view.truncated} />
            <DeliveryTimeSplit split={view.time} />
            <DeliveryTimeline tickets={view.tickets} from={view.from} to={view.to} period={view.period} />
            <div className="grid2">
              <DeliveryEndCauses causes={view.endCauses} outcomes={filter.outcomes} onOutcome={(outcomes) => setFilter({ ...filter, outcomes })} />
              <DeliveryProjects projects={view.byProject} />
            </div>
            <DeliveryTickets tickets={view.tickets} />
          </>
        )}
      </main>
    </div>
  );
}
