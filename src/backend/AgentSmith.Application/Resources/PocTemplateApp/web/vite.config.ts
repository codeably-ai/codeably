import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import { designTokens } from "./design-tokens.mjs";

// The api runs on port 3000 while developing (npm run dev at the root); everything under /api goes there.
export default defineConfig({
  plugins: [react(), designTokens("../DESIGN.md", "src/tokens.css")],
  server: {
    port: 5173,
    proxy: { "/api": "http://127.0.0.1:3000", "/healthz": "http://127.0.0.1:3000" },
  },
  build: { outDir: "dist", emptyOutDir: true },
});
