import { isSeriesRunPage } from "@/lib/seriesRunAddress";
import { isTicketPage } from "@/lib/tickets/ticketAddress";

// 2026-11-17-d762a: a page that brings its own section bar beside the app sidebar — one ticket's page (8d1ca).
// 2026-11-23-31dcd: and one series' page. The sidebar shows icons only beside one, so the two bars fit.
// 2026-12-14-666cg: Work it out left the list: its conversations' bar became the picker, so the sidebar follows the
// person's own collapse choice there.

/** Whether the page at this path draws its own section bar. */
export function hasSectionBar(pathname: string): boolean {
  return isTicketPage(pathname) || isSeriesRunPage(pathname);
}
