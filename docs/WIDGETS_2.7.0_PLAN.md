# Observer 2.7.0 — Desktop widgets / план реализации

Status: experimental branch; baseline f3627e07db702498b559d099f8c0034737af16a9 (2.6.0).
Do not merge into main or publish a release before Windows acceptance and owner approval.

## Architecture
- Preserve the five WPF modules, read-only collection, reports, credentials policy, updater and all 26 themes. Do not rewrite the networking core.
- One shared operation/state provider for main window, mini island and widgets; updates on Dispatcher with coalescing. Widgets subscribe/unsubscribe; no new polling of routers. Keep state provenance, timestamps, stale/no-data states; never invent traffic rates from historical CSV.
- Widget instances have stable IDs, type, monitor identity, grid coordinates, dimensions, independent theme/appearance and content options. Versioned local persistence, atomic write, invalid-data fallback, no credentials/internal report contents in layout storage.
- Reuse existing operation commands and their can-execute/busy checks. Start requires existing valid authorized targets and session credentials; cancellation goes through existing operation. No duplicate starts. Export/TCP only from the correct current data source.
- Keep the existing window as a fallback. No feature removal: hide duplicated panels, not their services. Offer per-panel modes Main / Widget / Both / Hidden (where nonessential); default Main. Removing the last replacement restores access; global reset restores 2.6 layout. Island has independent toggles.

## Stages (branch only, intermediate builds are Actions artifacts)
1. Core layout model: sizes 1x1, 2x1, 1x2, 2x2, 3x2, 2x3; collision/bounds validation; settings schema and offline tests.
2. Desktop host: borderless WPF windows, not taskbar/Alt-Tab clutter, no focus stealing on updates, not topmost by default; normal Z-order, explicit optional pinning. Main-window minimize preserves widgets; closing Observer ends them. Test Explorer/Win+D, virtual desktops, taskbar, DPI and multiple monitors; avoid undocumented shell hacks unless isolated and tested. Recover missing-monitor layouts.
3. Editor: translucent grid only in edit mode, gallery with live preview, drag/snap/resize and occupied-cell highlighting, reject invalid placements, Done/Cancel, save/restore. Keyboard accessible.
4. Per-instance settings: context menu Open module, Configure, size, Lock position, Edit widgets, Remove. Live preview of font/scale, text/title, background/accent, opacity, radius, border/glow, theme, animation, and type-specific data/controls. Cancel and reset per instance. Respect contrast and reduced motion.
5. Eight widgets: routers, collection (progress/start/stop), connections, TCP, traffic (actual measured data/period only), issues, CMD (bounded recent log), updates. Each size gets meaningful layout, not scaled text; no music/weather. Use own Observer glass styling inspired by references, not copied assets.
6. Integration: add Settings > Widgets and Settings > Island. Independent island content/button switches; hide redundant summaries/console panels via main-window layout settings. When widget is unavailable, preserve accessible module commands and safety/error notices. Never hide sole access to critical functions.
7. Verification: layout and persistence tests, command and state mapping tests, EN/RU, all themes, monitor/DPI, close/minimize, invalid settings, active collection, error recovery, memory/CPU before/after, no extra router traffic. Windows smoke and manual desktop tests; sanitized screenshots. No visual claims from CI alone.
8. Final: increment version to 2.7.0 only after acceptance; merge experimental branch, create stable version/2.7 branch, publish portable EXE, installer and SHA-256. No intermediate releases unless explicitly requested.

## Visual direction
Independent widget theme with inherited Observer default, dark translucent glass, thin border, rounded corners, restrained motion. Compact circular progress (collection), short status chips, inline controls, responsive content per size. Layout grid and side gallery disappear after Done. Keep all 26 existing themes.
