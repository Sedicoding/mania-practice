# mania.practice

## Build and run

Run `dotnet build mania.Practice.Desktop` or `dotnet run --project mania.Practice.Desktop` with the SDK selected by `global.json`. Build the upstream desktop project with `dotnet build osu.Desktop` to check shared changes.

Pass `--portable` to use storage alongside the executable for an isolated smoke test. An archive path on the command line imports that file on startup.

## Architecture

- The practice desktop project owns startup and uses its own desktop host name and storage. Keep official startup, update registration and IPC in the upstream desktop project.
- `osu.Game/Practice` contains practice-specific composition and menu elements. The entry menu uses the existing solo song select, player and results so core gameplay and skins follow upstream behavior.
- The practice client fixes active gameplay to mania. Keep the bundled rulesets available to the importer so existing beatmap formats and standard-to-mania converts keep working. Validate beatmaps with the existing ruleset compatibility method.
- Keep the practice API offline. Practice scores and maps live in the practice host's storage. Route play to the existing local scoring path.
- Read analysis data from playable mania hit objects. Keep classifiers independent of UI and difficulty calculation. Persist analysis with a version when introducing a cache. Historical attempts should record the beatmap, ruleset and mod context.

## Foundation smoke test

1. Launch the practice menu. Check Play, Settings and Exit.
2. Import a native mania archive and an osu!standard archive. Play a mania difficulty and an available convert.
3. Import a taiko-only or catch-only map. Verify it cannot launch as mania.
4. Complete a map, relaunch, and verify the local score persists. Confirm the official data directory was not used.
5. Verify the Hold Notes figure in the song-select difficulty panel for a mixed note and hold chart.
