# RAVIX Atomic Component Registry & Zero-Regression Architecture (ACR-ZRI)

## 1. Overview
This architectural system guarantees that changes made to one specific UI component (such as User Avatar, Sidebar links, Settings tabs, or Audio generation) **NEVER** cause unintended side-effects or regressions in unrelated components (such as Chat Header dropdowns, modal trapping, or icon sizes).

---

## 2. Master Component Mapping (`ravix-component-map.json`)
Every user-facing feature has a designated component ID, target file, DOM selector, and strict invariants:

| Component ID | Target File | Selector | Key Invariants |
|---|---|---|---|
| `workflow.sidebar` | `workflow-ui.html` | `.sidebar` | Single clean SVG suite arrow; all 7 nav buttons intact |
| `workflow.mode_cards` | `workflow-ui.html` | `.mode-grid` | 4 sequence mode cards |
| `workflow.engines_grid` | `workflow-ui.html` | `#engineList` | Auto-fill grid with no overlapping cards |
| `workflow.settings_modal` | `workflow-ui.html` | `#advancedModal` | Modals must close cleanly; must never enclose `#ravix-agent-dock` |
| `chat.dock` | `workflow-ui.html` | `#ravix-agent-dock` | Direct child of `BODY`; min width 320px, min height 400px |
| `chat.toolbar` | `agent-chat.html` | `.compact-toolbar` | 4-column grid; max height 60px; leading icons max 16px; action buttons max 30px |
| `chat.feed` | `agent-chat.html` | `#feed-mount` | Avatar initials/photo rendering; streaming typing dots; markdown bubbles |
| `chat.composer` | `agent-chat.html` | `#composer-form` | Textarea, Send, Stop, Attach buttons |
| `chat.user_profile` | `workflow-ui.html` | `#tabContentProfile` | Stored in `ravix_user_profile`; cross-synced via `postMessage` |

---

## 3. Strict Rules for AI Agents (Antigravity, Codex, Claude)

1. **Check Component Map First**:
   - Before modifying any UI code, check `ui-registry/ravix-component-map.json` to identify the exact `component_id` and `target_file`.
   - **Do NOT touch unrelated components**. If the user asks for Profile picture/name, modify *only* `chat.user_profile` and `chat.feed`. Do not edit `chat.toolbar` or main modals.

2. **Never Break Header Grid**:
   - `.compact-toolbar` has an exact 4-card grid:
     `minmax(0, 0.85fr) minmax(0, 1.2fr) minmax(0, 0.8fr) minmax(0, 1.55fr)`.
   - `.compact-project-card` must always have `grid-template-columns: minmax(0, 1fr) 30px 30px;` (Project select + Refresh button + Delete button). Never insert extra action buttons into this grid.

3. **Modal Tag Balancing**:
   - Every modal (`#advancedModal`, `#genericModal`, etc.) must balance opening and closing `<div>` tags completely.
   - `#ravix-agent-dock` must remain a direct child of `<body>`. It must **NEVER** be nested inside any modal overlay.

4. **Always Run Pre-Flight Invariant Guard**:
   - Before completing work, run:
     ```bash
     node ui-registry/verify-ui-invariants.js
     ```
   - If any violation is flagged, fix it immediately before releasing or reporting completion.

---

## 4. Pre-Flight Verification Script
The validator at `ui-registry/verify-ui-invariants.js` automatically executes 12 architectural checks:
- Verifies `#ravix-agent-dock` is attached to `BODY` and outside all modal overlays.
- Verifies `#advancedModal` closes properly before subsequent modals.
- Verifies Sequence & Profile tabs both exist with their respective form fields.
- Verifies Chat Header toolbar retains its 4-column layout with 16px icons and 30px action buttons.
- Verifies Chat composer and message streaming helpers are intact.
- Verifies Sidebar suite button contains only a single arrow.
