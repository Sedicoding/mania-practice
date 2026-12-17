# mania.practice handoff

The practice client uses osu!lazer. The first milestone is a playable Windows build with a monochrome home screen, mania-only gameplay, and local scores. Play opens the existing song select. Native mania and supported standard-to-mania converts can play. Other modes stay available to the importer, and the client does not allow switching gameplay modes.

## Verified

- The self-contained Windows x64 build compiles and launches.
- An imported native 4K chart and a standard-to-mania convert both opened in gameplay and reached results. A taiko difficulty in the same archive was excluded from song select.
- The native chart displayed one hold note out of four objects, or 25%. Its completed attempt appeared on the local leaderboard.
- Settings opens from the new home screen. The practice API stays offline and the client has dedicated storage.

## Next milestone

Build the monochrome beatmap library from the user's reference. Keep the existing import, map filters, mania conversion, star ratings and play flow. Start with a searchable list and selected-map details populated by real data. Extend the existing hold-note statistic with note density before adding pattern classification or smart collections.

The profile, results dashboard, HUD, VSRG guide and optional AI coaching are later milestones. Use `AGENTS.md` for build commands, architectural boundaries and the smoke-test checklist.
