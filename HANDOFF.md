# Renma handoff (DEPRECATED)

> This standalone client is deprecated. Future development moves to a modded extension for osu!lazer; this repository is kept for reference. **It is very buggy and needs significant work if you want to use it again.**

See `CHANGELOG.md` for the full history, architecture, storage formats, verified features, known limitations and next steps. It is the primary source of truth for agents working on this repo.

Quick summary of current state:

- The client boots into its own `PracticeMainScreen` (not osu!'s `MainMenu`) with Home, Beatmap Library, Profile/Statistics, Renma AI Coach and native Settings.
- Library includes local beatmap search/filters/collections/favourites, full cover-image header, song preview playback on selection (with hero preview toggle), VSRG pattern analysis v4 (Jumpstreams, Streams, Handstreams, Chordjacks, Jacks, Trills, Rolls, Technical, Bracket, Long Notes + tags/demand metrics/sections + counted Rice/Hands/Holds/Long Notes/pattern-run metrics), interactive audio-synced Chart Preview tab (scrubber, section jumps, no replay), note density graph, accuracy history details and direct play launch.
- Settings includes Appearance, Theme colours/presets (hex parsing fixed), Graphics, four gameplay skins (Owl, Bar, Circle, Arrow) plus osu! skin mode with an installed-skins picker, osu!mania settings (scroll speed/direction/timing colouring/touch/mobile), Key Binds 4K–10K, Gameplay, Audio with automatic offset calibration, Library & Data and About.
- Pattern calculation system methodology, formulas, tags and future gameplay integration plan are documented in `docs/PATTERN_CALCULATION.md`.
- Gameplay uses `PracticePlayerLoader` (minimalist custom loading screen, no osu! logo/top bar, keeps visual/audio/input quick settings) and `PracticePlayer` → custom `PracticeResultsScreen` with Results tabs, offset calibration card and navigation back to the practice main screen.
- Hotkeys: `H` Home, `L` Library, `P` Profile, `G` Guide, `C` Coach, `O` Settings, `Esc` back to Home; Results also supports `R` retry.
- Build with the commands in `AGENTS.md`. If `bin/Debug` is locked by an old process, build with a custom `BaseOutputPath` (e.g. `-p:BaseOutputPath=bin\dev\`).

Next priorities are listed in `CHANGELOG.md` → “Known limitations / next steps for agents”, chiefly replacing remaining upstream osu! fail/pause/HUD visuals with monochrome practice UI and expanding the Guide with the user's additional reference material.
