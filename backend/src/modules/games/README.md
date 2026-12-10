# Games

Owner: Timed trading drills and scoring.

Status: scaffold. The manifest is registered as an immersive module in `ScaffoldModuleCatalog`; no drills, scoring or leaderboard exist yet.

Expose `GamesModule` when behaviour lands. Keep scoring rules in `domain`/`application`, customer play endpoints in `api/customer`, and any leaderboard integration behind ports.
