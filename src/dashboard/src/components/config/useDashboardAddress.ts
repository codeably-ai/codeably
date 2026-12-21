"use client";

import { useEffect, useState } from "react";
import { fetchDashboardAddress, type DashboardAddressInEffect } from "@/lib/configApi";

// 2026-12-21-4b12: the dashboard address in effect, as the server resolves it — read once, so the settings can say when
// CODEABLY_DASHBOARD_ORIGIN supplies it. A failed read is no address: the field's own help still applies.
export function useDashboardAddress(): DashboardAddressInEffect | null {
  const [inEffect, setInEffect] = useState<DashboardAddressInEffect | null>(null);

  useEffect(() => {
    const abort = new AbortController();
    fetchDashboardAddress(abort.signal).then(setInEffect).catch(() => setInEffect(null));
    return () => abort.abort();
  }, []);

  return inEffect;
}
