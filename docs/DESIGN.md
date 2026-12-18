---
name: "ICTU Campus Maintenance — Precision Ops Cockpit (v2)"
description: "High-precision, Linear-inspired engineering operations design system with 100% unified stroke SVG iconography, tabular monospace telemetry, and visual SLA/KPI bars for ICTU classroom fault reporting and dispatch."
colors:
  canvas-base: "#F6F8FB"
  canvas-warm: "#EEF2F7"
  surface-card: "#FFFFFF"
  surface-subtle: "#F1F5F9"
  surface-elevated: "#FFFFFF"
  border-hairline: "#DCE3ED"
  border-strong: "#BFC9D9"
  ink-primary: "#0B1220"
  ink-secondary: "#475569"
  ink-muted: "#64748B"

  role-student: "#2563EB"
  role-student-hover: "#1D4ED8"
  role-student-soft: "#EFF6FF"
  role-coordinator: "#0F172A"
  role-coordinator-hover: "#1E293B"
  role-coordinator-soft: "#EFF4FA"
  role-technician: "#059669"
  role-technician-hover: "#047857"
  role-technician-soft: "#ECFDF5"
  role-admin: "#4F46E5"
  role-admin-hover: "#4338CA"
  role-admin-soft: "#EEF2FF"

  status-received: "#2563EB"
  status-received-bg: "#EFF6FF"
  status-needs-info: "#D97706"
  status-needs-info-bg: "#FFFBEB"
  status-assigned: "#6D28D9"
  status-assigned-bg: "#F5F3FF"
  status-in-progress: "#0284C7"
  status-in-progress-bg: "#E0F2FE"
  status-resolved: "#059669"
  status-resolved-bg: "#ECFDF5"
  status-closed: "#475569"
  status-closed-bg: "#F1F5F9"
  status-cancelled: "#DC2626"
  status-cancelled-bg: "#FEF2F2"

  priority-urgent: "#DC2626"
  priority-urgent-bg: "#FEF2F2"
  priority-routine: "#D97706"
  priority-routine-bg: "#FFFBEB"
  priority-scheduled: "#475569"
  priority-scheduled-bg: "#F1F5F9"

  canvas-base-dark: "#090D16"
  surface-card-dark: "#111827"
  surface-subtle-dark: "#182235"
  border-hairline-dark: "#23304A"
  border-strong-dark: "#334568"
  ink-primary-dark: "#F1F5F9"
  ink-secondary-dark: "#94A3B8"
  ink-muted-dark: "#64748B"

typography:
  display:
    fontFamily: "'Segoe UI Variable Display', 'Inter', 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif"
    fontSize: "1.45rem"
    fontWeight: "750"
    lineHeight: "1.22"
    letterSpacing: "-0.025em"
  heading:
    fontFamily: "'Segoe UI Variable Display', 'Inter', 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif"
    fontSize: "1.0625rem"
    fontWeight: "700"
    lineHeight: "1.32"
    letterSpacing: "-0.018em"
  body:
    fontFamily: "'Segoe UI Variable Text', 'Inter', 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif"
    fontSize: "0.9rem"
    fontWeight: "400"
    lineHeight: "1.5"
  label:
    fontFamily: "'Segoe UI Variable Text', 'Inter', 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif"
    fontSize: "0.84rem"
    fontWeight: "600"
    lineHeight: "1.35"
  caption:
    fontFamily: "'Segoe UI Variable Text', 'Inter', 'Segoe UI', -apple-system, BlinkMacSystemFont, Roboto, sans-serif"
    fontSize: "0.78rem"
    fontWeight: "500"
    lineHeight: "1.35"
  code:
    fontFamily: "'Cascadia Mono', 'JetBrains Mono', 'Consolas', ui-monospace, monospace"
    fontSize: "0.8125rem"
    fontWeight: "600"
    lineHeight: "1.35"

rounded:
  xs: "4px"
  sm: "6px"
  md: "8px"
  lg: "12px"
  xl: "16px"
  full: "9999px"

spacing:
  "1": "4px"
  "2": "8px"
  "3": "12px"
  "4": "16px"
  "5": "20px"
  "6": "24px"
  "8": "32px"
  touch-min: "44px"
  touch-primary: "48px"
  rail-width: "236px"

iconography:
  library: "Custom inline Lucide-compatible 24x24 SVG stroke icons"
  strokeWidth: "1.9"
  strokeLinecap: "round"
  strokeLinejoin: "round"
  emojiPolicy: "ZERO OS emojis anywhere in navigation, buttons, badges, cards, toasts, or empty states."

components:
  primary-cta:
    minHeight: "{spacing.touch-primary}"
    borderRadius: "{rounded.md}"
    background: "{colors.role-student}"
    color: "#FFFFFF"
  category-tile:
    minHeight: "58px"
    borderRadius: "{rounded.md}"
    background: "{colors.surface-card}"
    border: "{colors.border-hairline}"
    activeBorder: "{colors.role-student}"
    activeBackground: "{colors.role-student-soft}"
  room-grid-chip:
    minHeight: "42px"
    borderRadius: "{rounded.sm}"
    fontFamily: "{typography.code.fontFamily}"
    fontWeight: "700"
  kpi-telemetry-card:
    borderRadius: "{rounded.lg}"
    background: "{colors.surface-card}"
    border: "{colors.border-hairline}"
    barHeight: "5px"
  kanban-card:
    borderRadius: "{rounded.md}"
    background: "{colors.surface-card}"
    border: "{colors.border-hairline}"
    priorityStripeWidth: "3px"
  photo-slot:
    width: "92px"
    height: "92px"
    borderRadius: "{rounded.md}"
---

# Brand & Style — Precision Ops Cockpit (v2)

**Precision Ops Cockpit** aligns ICTU's identity as a University of Information and Communication Technology with an unmistakable engineering operations aesthetic inspired by Linear and modern flight-control tools. Every screen favors crisp `1px` hairline structural framing, tight geometric radii (`6px–12px`), high-contrast tabular monospace metadata, and **100% unified stroke SVG iconography** with zero raw OS emojis.

# Colors & Dark Ops Mode

- **Light Mode:** Architectural Slate-White canvas (`{colors.canvas-base}`), pure white card panels (`{colors.surface-card}`), crisp hairline borders (`{colors.border-hairline}`), deep Obsidian ink (`{colors.ink-primary}`).
- **Dark Mode (Obsidian Cockpit):** Deep navy-obsidian canvas (`{colors.canvas-base-dark}`), elevated dark slate cards (`{colors.surface-card-dark}`), hairline steel borders (`{colors.border-hairline-dark}`), and high-legibility signal accents.
- **Role-Coded Identity (`html[data-role]`):**
  - **Student (`{colors.role-student}`):** Electric Cobalt — crisp, immediate focus on reporting flow.
  - **Coordinator (`{colors.role-coordinator}` / `#38BDF8` dark):** Obsidian Navy / Cyan Ops — calm precision for queue triage, SLA tracking, and closure verification.
  - **Technician (`{colors.role-technician}`):** Live Signal Emerald — high visibility for active field repair execution.
  - **SuperAdmin (`{colors.role-admin}`):** Structured Indigo — cleanly separates catalog/QR configuration from operational dispatch.

# Iconography Contract (Zero Emojis)

- Every icon across topbar, sidebar rail, tabs, buttons, status pills, priority pills, category tiles, room banners, toasts, and empty states MUST be rendered through the centralized `icon(name, size)` inline SVG helper in `wwwroot/js/ui-helpers.js`.
- Uniform stroke weight (`1.9px`), rounded linecaps/joins, `currentColor` inheritance so every icon adapts automatically to role accent, semantic status tint, and Light/Dark modes.

# Typography & Telemetry

- Display & section headings use tight tracking (`-0.025em`) in crisp sentence case.
- `{typography.code}` (`Cascadia Mono / JetBrains Mono / Consolas`) with `font-variant-numeric: tabular-nums` highlights every operational identifier: `TicketCode`, `RoomNumber` (`C2 · 201`), `QrToken`, `AccountCode`, KPI counters, and SLA durations (`SM-1`..`SM-5`).

# Key Signature Surfaces (v2)

1. **Obsidian Blueprint Auth Cockpit:** Split layout pairing a dark architectural grid hero panel (live ICTU scope chips + crisp SVG value pillars + QR pre-fill placard) with a razor-sharp sign-in/sign-up card and role-coded demo switcher.
2. **1-Tap Building & Floor Room Grid (Student):** Replaces dual OS dropdowns with building segmented tabs (`C2`, `C3`, `C4`, `C5`, `C6`) and floor-grouped monospace room chips (`C2-201`) so reporting from a corridor takes 2 taps without leaving the page.
3. **Telemetry KPI & SLA Bars (Coordinator):** Every queue counter and Team 5 Pilot Metric (`SM-1`..`SM-5`) renders a crisp proportional horizontal progress bar alongside its tabular figure and status tone.
4. **Structured Field Job Cards (Technician):** High-contrast monospace room signage block (`C2 · 201` / `Tầng 2`), crisp `3px` priority edge indicator, and unmistakable full-width primary field CTAs.
5. **High-Contrast Printable QR Poster Modal (SuperAdmin):** Solid opaque poster card over frosted dark backdrop (`rgba(9, 13, 22, 0.78)` + `blur(6px)`), zero background bleed-through, direct `@media print` output.
