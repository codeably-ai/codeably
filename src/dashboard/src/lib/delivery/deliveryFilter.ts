import type { DeliveryPeriod, DeliveryRequest } from "@/lib/deliveryApi";

// 2026-12-14-666cf: the Delivery page's filter lives in its URL, so a copied link reopens the same view. The query
// names follow GET /api/delivery's (period, offset, q, kind, outcome, project, startedBy, from, to); a default value
// is left out. Reset keeps the period and clears the rest.

const PERIODS: readonly DeliveryPeriod[] = ["day", "week", "month"];
const DATE = /^\d{4}-\d{2}-\d{2}$/;

export const NO_FILTER: DeliveryRequest = {
  period: "week", offset: 0, q: "", kinds: [], outcomes: [], projects: [], startedBy: [], from: null, to: null,
};

/** The filter a page address names; anything it does not know reads as its default. */
export function filterFromSearch(search: URLSearchParams): DeliveryRequest {
  const period = search.get("period");
  const offset = Number(search.get("offset") ?? "0");
  const date = (name: string) => {
    const value = search.get(name);
    return value && DATE.test(value) ? value : null;
  };
  const [from, to] = [date("from"), date("to")];
  return {
    period: PERIODS.includes(period as DeliveryPeriod) ? (period as DeliveryPeriod) : NO_FILTER.period,
    offset: Number.isInteger(offset) && offset > 0 ? offset : 0,
    q: search.get("q") ?? "",
    kinds: search.getAll("kind"),
    outcomes: search.getAll("outcome"),
    projects: search.getAll("project"),
    startedBy: search.getAll("startedBy"),
    from: from && to ? from : null,
    to: from && to ? to : null,
  };
}

/** The page address's query for a filter, defaults left out. */
export function searchOfFilter(filter: DeliveryRequest): string {
  const query = new URLSearchParams();
  if (filter.period !== NO_FILTER.period) query.set("period", filter.period);
  if (filter.offset > 0) query.set("offset", String(filter.offset));
  if (filter.q.trim() !== "") query.set("q", filter.q.trim());
  for (const kind of filter.kinds) query.append("kind", kind);
  for (const outcome of filter.outcomes) query.append("outcome", outcome);
  for (const project of filter.projects) query.append("project", project);
  for (const by of filter.startedBy) query.append("startedBy", by);
  if (filter.from && filter.to) {
    query.set("from", filter.from);
    query.set("to", filter.to);
  }
  return query.toString();
}

/** Whether anything beyond the period is filtered — what Reset clears. */
export function isFiltered(filter: DeliveryRequest): boolean {
  return filter.q.trim() !== "" || filter.kinds.length + filter.outcomes.length + filter.projects.length + filter.startedBy.length > 0
    || filter.from !== null;
}

/** Reset: the period stays, every filter goes. */
export function resetFilter(filter: DeliveryRequest): DeliveryRequest {
  return { ...NO_FILTER, period: filter.period, offset: filter.offset };
}

/** A chip switched: on when it was off, off when it was on. */
export function toggled(values: readonly string[], value: string): string[] {
  return values.includes(value) ? values.filter((v) => v !== value) : [...values, value];
}

/** A stable key of a filter, what the read re-runs on. */
export function filterKey(filter: DeliveryRequest): string {
  return `${filter.period}|${filter.offset}|${searchOfFilter(filter)}`;
}
