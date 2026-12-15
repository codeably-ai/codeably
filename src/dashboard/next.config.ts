import type { NextConfig } from "next";

// p0169f-followup: browser hits localhost:3000; SignalR hub lives on the
// backend (localhost:8081 in dev, server:8081 in compose). The rewrite
// proxies /hub/* through the Next.js server so the browser stays
// same-origin (no CORS, no separate WS endpoint to remember). Target is
// configurable via CODEABLY_BACKEND_URL; defaults match local dev.
// Next.js rewrites forward WebSocket upgrades transparently since v12.
//
// 2026-11-25-7f25a: with output "standalone", rewrites() runs at `next build`,
// not at server boot; the resolved destinations land in
// .next/routes-manifest.json, which is the only place the production server
// reads them from. `next dev` evaluates this function itself, so the variable
// works there as written. The image's docker-entrypoint.sh rewrites the two
// destinations from CODEABLY_BACKEND_URL at container start — keep these
// sources in step with the list it rewrites (dockerEntrypoint.test.ts checks it).
//
// 2026-12-15-4d80a: the A2A Agent Card's well-known address is proxied too, so a
// client that reads it at the dashboard's origin finds it without an ingress
// rule. The proxy waits up to 300 s (Next's default is 30 s), as the ingress
// does: a blocking A2A SendMessage waits up to 240 s and MCP talk 40 s.

const nextConfig: NextConfig = {
  output: "standalone",
  reactStrictMode: true,
  experimental: { proxyTimeout: 300_000 },
  async rewrites() {
    const backendUrl = process.env.CODEABLY_BACKEND_URL || "http://localhost:8081";
    return [
      { source: "/hub/:path*", destination: `${backendUrl}/hub/:path*` },
      { source: "/api/:path*", destination: `${backendUrl}/api/:path*` },
      { source: "/.well-known/agent-card.json", destination: `${backendUrl}/.well-known/agent-card.json` },
    ];
  },
};

export default nextConfig;
