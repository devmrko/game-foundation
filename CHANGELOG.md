# Changelog

## Unreleased

- .NET: `RoomServer.Run` is the whole program of a game's room server.
- Godot: `GFWebPage` and `GFWebKit` for Web games whose rules are JavaScript. `GFWebPage.leave()` goes back to the page where a game is picked.
- Unity: `GameBuild` (editor) builds the web version. The web page is one shared template that every build copies into the game; `WebPage` says what a game changes on it.
- `web/browser/saved.mjs`: small saves in the browser that never stop a game.
- `tools/web/cdp.mjs`: the browser driver that `browser.mjs`, `cdp-play.mjs`, `cdp-capture.mjs` and the games' own tests share.
- `tools/web/install-rooms.sh` and `swap-routes.sh`: update a room server and the nginx routes, with the way back printed.
- `experiments/unity_core/tests/Checks.cs`: the counting part of the C# check programs.
- JavaScript and the crowded C# files are formatted with prettier and CSharpier; settings are in the repository root.
- Guides: `docs/manual.md`, `docs/developer-guide.md`, `docs/character-guide.md`, and the plan for player feedback (`docs/design/0044-player-feedback.md`, not built yet).
- .NET: `GameFoundation.Rooms.Script` runs room rules written in JavaScript on the room server; `RoomHub.Options.SilentSeconds` and the `ping` message drop lines of phones that lost power (off by default).
- `web/rooms`: browser client for named rooms, with reconnection and the same seat after a reload. `table-room.mjs`, `room-view.mjs` and `room-page.mjs`: friend rooms for card tables (people, dropped lines, turns with a clock, invitation), so that a game adds only its own rules.
- `rules/playing_cards`: `Ring.leave`, for a player who goes away for good in the middle of a hand.
- `scripts/godot_web.py`: `typed=True` keeps the common Korean syllables in the font, for games where players type names.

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
