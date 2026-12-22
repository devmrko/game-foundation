# Game Foundation development

- Scope: a Godot addon consumed by game projects; shared runtime, genre modules, and JSON content stay separate.
- Before visual, input, or UI work, follow `addons/game_foundation/CREATION_GUIDE.md`: inspect web references, define a small sample, and verify it at game size before expanding.
- Change public content/save/module contracts only after updating docs/design.
- Reuse Godot engine features. Check existing Python/Java Foundation interfaces before adding server functionality.
- Run `bash scripts/test.sh`; packaging changes also require `python3 scripts/package-addon.py` and a generated-project smoke run.
- Keep engine binaries, caches, generated games, and builds out of source control. Preserve font license notices.
- Describe the implemented genre examples precisely; distinguish 2D examples from full genre, 3D, multiplayer, or module-composition support.
- Durable personal/project knowledge belongs in the vector-knowledge MCP. Local design/source/validation documents are original project evidence, not a parallel memory store.

## Reuse and quality checks

- Read docs/design/quality-contract.md before changing reusable behavior; preserve the existing public/security contracts.
- Run `bash scripts/check-quality.sh`; add a failing regression for recurring defects and update the shared implementation.
- Distinguish automated checks, independent consumer execution, actual UI observation and untested environments.
- Global quality procedure lookup: knowledge `c7085828-a0ad-4b6c-becd-9c65598947ef`; read its current exact revision through vector-knowledge.

- Before choosing or extending a genre, read addons/game_foundation/CONSUMER_GUIDE.md; racing is one example, not the common game model.
- Before implementing a new genre feature, follow docs/design/0039-arcade-racing-common-framework.md: verify genre essentials from references first, extract reusable Core (engine-free) + Adapter modules under <=500 lines/file using Strategy/Template Method/Observer patterns, and keep keyboard/HUD controls aligned.

## Feature development

- Before feature work, read addons/game_foundation/DEVELOPMENT.md for the reuse map, change workflow and completion evidence.
