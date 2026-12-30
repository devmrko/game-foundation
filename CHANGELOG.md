# Changelog

## 0.8.0-alpha.2 - 2026-12-30

Parts that were first written inside single games, moved here with their checks:

- C# core: `ChaseSlipstreamPolicy`, `LeadTracker`, `GuestRoomClient` and `RoomNames.HasVersion`, which turns away pages older than the room server.
- Unity: `SecondViewCamera`.
- Godot: `GFTextFit`; `scripts/install-sdk.py`; `scripts/godot_web.py`, the web build shared by the chess and hold'em games.
- JavaScript rules: `rules/playing_cards` (hand ranking, odds, no-limit hold'em for two or more seats).
- `tools/web`: local server with room proxy, step-by-step headless browser, screenshot sheet, folder swap and public file comparison.
- Guides: close races, and playing a finished game the way a child would.

## 0.7.0-alpha.3 - 2026-11-27

- Add independent maintenance HTML / API JSON 503, planned maintenance flags and reusable Nginx configuration from mobile-foundation's pinned portable bundle.
- Preserve application errors and prohibit proxy replay of writes; provide an opt-in browser helper that keeps existing form DOM.
- Deliver deployment tooling to independent consumers and exercise real proxy stop/recovery checks in quality gates.


## 0.7.0-alpha.2 - 2026-11-27

- Reusable consumer workflow and committed gameplay fixes.
- Independent Studio CI using pinned React and Spring packages.
- Install the Maven bundle without cross-repository credentials.
