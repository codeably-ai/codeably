import { SketchesHome } from "@/components/sketches/SketchesHome";

// 2026-12-14-666cb: every sketch of the caller's Work it out and Chat a PoC conversations.
export default function SketchesPage() {
  return (
    <div className="mock-shell mock-sketches" data-testid="sketches-home">
      <main className="main">
        <SketchesHome />
      </main>
    </div>
  );
}
