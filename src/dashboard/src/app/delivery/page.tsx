import { Suspense } from "react";
import { DeliveryView } from "@/components/delivery/DeliveryView";

// 2026-10-25-0099c: the Delivery page under Insight. The body lives in the view so the page exports only its
// default, satisfying Next's Page-type contract. 2026-12-14-666cf: its filters are read from the URL under this
// Suspense boundary.
export default function DeliveryPage() {
  return (
    <Suspense fallback={null}>
      <DeliveryView />
    </Suspense>
  );
}
