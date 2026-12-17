"use client";

import { use } from "react";
import { SketchPage } from "@/components/sketches/SketchPage";
import type { SketchOrigin } from "@/lib/sketchesApi";

// 2026-12-17-c4a2: one sketch version full size — ?origin=&session=&key=&v= name it.

type Query = Record<"origin" | "session" | "key" | "v", string | string[] | undefined>;

interface PageProps {
  searchParams?: Promise<Partial<Query>>;
}

const one = (value: string | string[] | undefined) => (Array.isArray(value) ? value[0] : value) ?? "";

export default function SketchViewPage({ searchParams }: PageProps) {
  const query = searchParams ? use(searchParams) : {};
  const origin: SketchOrigin = one(query.origin) === "poc" ? "poc" : "work-it-out";
  const version = Number(one(query.v));
  return (
    <div className="mock-shell mock-sketches sk-page-shell" data-testid="sketch-page">
      <main className="main sk-page-main">
        <SketchPage origin={origin} sessionId={one(query.session)} sketchKey={one(query.key)}
          version={Number.isInteger(version) && version > 0 ? version : null} />
      </main>
    </div>
  );
}
