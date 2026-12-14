"use client";

import { useCallback, useMemo } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import type { DeliveryRequest } from "@/lib/deliveryApi";
import { filterFromSearch, searchOfFilter } from "@/lib/delivery/deliveryFilter";

// 2026-12-14-666cf: the Delivery filter read from and written to the page's URL (router.replace, no scroll), as the
// ticket page keeps its tab.

const DELIVERY_PATH = "/delivery";

export function useDeliveryFilter(): [DeliveryRequest, (next: DeliveryRequest) => void] {
  const params = useSearchParams();
  const router = useRouter();
  const pathname = usePathname() ?? DELIVERY_PATH;
  const search = params?.toString() ?? "";
  const filter = useMemo(() => filterFromSearch(new URLSearchParams(search)), [search]);
  const set = useCallback((next: DeliveryRequest) => {
    const query = searchOfFilter(next);
    router.replace(query ? `${pathname}?${query}` : pathname, { scroll: false });
  }, [router, pathname]);
  return [filter, set];
}
