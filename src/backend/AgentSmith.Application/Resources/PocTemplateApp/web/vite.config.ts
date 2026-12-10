import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { designTokens } from "./design-tokens.mjs";

// The api runs on port 3000 while developing (npm run dev at the root); everything under /api goes there.
export default defineConfig({
  plugins: [react(), designTokens("../DESIGN.md", "src/tokens.css")],
  server: {
    port: 5173,
    hmr: { overlay: false }, // a compile error is a white moment, never a debug page in codeably's preview
    proxy: { "/api": "http://127.0.0.1:3000", "/healthz": "http://127.0.0.1:3000" },
  },
  build: { outDir: "dist", emptyOutDir: true },
});
