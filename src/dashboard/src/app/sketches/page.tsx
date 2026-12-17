import { SketchesHome } from "@/components/sketches/SketchesHome";

// 2026-12-14-666cb: every sketch of the caller's Work it out and Chat a PoC conversations. 2026-12-16-4915: in the list
// frame (mock-tickets), which pads the page and styles its heading.
export default function SketchesPage() {
  return (
    <div className="mock-shell mock-tickets mock-sketches" data-testid="sketches-home">
      <main className="main">
        <SketchesHome />
      </main>
    </div>
  );
}
