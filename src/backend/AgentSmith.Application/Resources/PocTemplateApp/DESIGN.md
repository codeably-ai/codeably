---
version: alpha
name: poc-app-design
description: "The neutral look of a PoC app, taken from codeably's own tokens: a near-black ground with soft text and one warm brand accent, and a light sibling for every colour. The installation's design.md replaces this file when it has one."

colors:
  app-ground: "#0f0f10"
  app-side: "#131314"
  app-panel: "#161618"
  app-raised: "#1a1a1c"
  app-hover: "#232326"
  app-line: "#222225"
  app-line-strong: "#2e2e33"
  app-text: "#ececec"
  app-text-soft: "#b4b4b8"
  app-mute: "#8c8c93"
  app-faint: "#85858d"
  app-needs: "#e5b450"
  app-person: "#7ab8ff"
  app-proven: "#5fbf8a"
  app-stopped: "#ef7b6c"
  app-brand: "#ff7a3d"
  app-on-brand: "#090c12"
  app-ground-light: "#fbfaf8"
  app-side-light: "#f3f2ee"
  app-panel-light: "#ffffff"
  app-raised-light: "#f6f5f2"
  app-hover-light: "#e9e7e2"
  app-line-light: "#e2dfd8"
  app-line-strong-light: "#cfcbc2"
  app-text-light: "#1c1b19"
  app-text-soft-light: "#47453f"
  app-mute-light: "#646159"
  app-faint-light: "#6e6b63"
  app-needs-light: "#946200"
  app-person-light: "#1f5fbf"
  app-proven-light: "#18773a"
  app-stopped-light: "#bf3020"
  app-brand-light: "#c84a12"
  app-on-brand-light: "#ffffff"

typography:
  body:
    fontFamily: "Inter, system-ui, -apple-system, sans-serif"
    fontSize: 16px
    fontWeight: 400
    lineHeight: 24px
  heading:
    fontFamily: "Inter, system-ui, -apple-system, sans-serif"
    fontSize: 32px
    fontWeight: 500
    lineHeight: 36px
  mono:
    fontFamily: "'IBM Plex Mono', ui-monospace, 'SF Mono', Menlo, monospace"
    fontSize: 14px
    fontWeight: 400
    lineHeight: 21px

rounded:
  sm: 6px
  md: 12px

spacing:
  xs: 4px
  sm: 8px
  md: 12px
  lg: 16px
  xl: 24px
  2xl: 32px
---

# How this app looks

The colours above are the app's tokens. `web/design-tokens.mjs` turns every entry of `colors:` into a CSS custom
property (`app-ground` becomes `--app-ground`) in `web/src/tokens.css` before each build and whenever this file
changes while developing. A key ending in `-light` is the value of the same token in a light colour scheme.

## Rules

- Use the tokens, never a raw colour: `background: var(--app-panel)`, `color: var(--app-text)`.
- `--app-ground` is the page, `--app-panel` a card on it, `--app-raised` something on a card, `--app-line` a border.
- Text is `--app-text`; secondary text `--app-text-soft`; hints and empty states `--app-mute`.
- `--app-brand` is the ONE accent: the primary button of a screen, with `--app-on-brand` as its text. Nothing else
  takes it.
- States: `--app-proven` done or fine, `--app-needs` waiting for someone, `--app-stopped` failed, `--app-person` a
  person or a link.
- Corners are `rounded.md` (12 px) for cards and `rounded.sm` (6 px) for buttons and inputs; spacing steps are the
  ones under `spacing:`.
- One font family (Inter, then the system font); mono only for code.
