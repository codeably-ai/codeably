"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { CONNECTION_REQUESTS_PATH, fetchConnectionRequests } from "@/lib/connectionRequestsApi";
import { useT } from "@/hooks/useT";

/** 2026-12-21-09b1b: the Requests button above the connection list, with a badge counting open requests. A caller without
 *  connections.write is refused the count, and sees no badge. */
export function ConnectionRequestsLink() {
  const t = useT();
  const [open, setOpen] = useState<number | null>(null);
  useEffect(() => {
    const abort = new AbortController();
    fetchConnectionRequests(abort.signal).then((inbox) => setOpen(inbox.open), () => setOpen(null));
    return () => abort.abort();
  }, []);
  return (
    <Link href={CONNECTION_REQUESTS_PATH} className="btn" data-testid="config-connection-requests-link">
      {t("connectionRequests.link")}
      {open !== null && open > 0 && <span className="badge" data-testid="config-connection-requests-badge"> {open}</span>}
    </Link>
  );
}
