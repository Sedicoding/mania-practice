# mania.practice handoff

See `CHANGELOG.md` for the full history, architecture, storage formats, verified features, known limitations and next steps. It is the primary source of truth for agents working on this repo.

Quick summary of current state:

- The client boots into its own `PracticeMainScreen` (not osu!'s `MainMenu`) with Home, Beatmap Library, Profile/Statistics, Guide to VSRGs, AI Coach and native Settings.
- Library includes local beatmap search/filters/collections/favourites, full cover-image header, VSRG pattern analysis (Jumpstreams, Streams, Handstreams, Jacks, Chordjacks, Technical, Bracket, Long Notes + tags), note density graph, accuracy history details and direct play launch.
- Settings includes Appearance, Theme colours/presets, Graphics, three black-and-white gameplay skins (Owl, Bar, Circle), osu!mania settings (scroll speed/direction/timing colouring/touch/mobile), Key Binds 4K–10K, Gameplay, Audio with automatic offset calibration, Library & Data and About.
- Gameplay uses `PracticePlayerLoader` (minimalist custom loading screen, no osu! logo/top bar, keeps visual/audio/input quick settings) and `PracticePlayer` → custom `PracticeResultsScreen` with Results tabs, offset calibration card and navigation back to the practice main screen.
- Hotkeys: `H` Home, `L` Library, `P` Profile, `G` Guide, `C` Coach, `O` Settings, `Esc` back to Home; Results also supports `R` retry.
- Build with the commands in `AGENTS.md`. If `bin/Debug` is locked by an old process, build with a custom `BaseOutputPath` (e.g. `-p:BaseOutputPath=bin\dev\`).

Next priorities are listed in `CHANGELOG.md` → “Known limitations / next steps for agents”, chiefly replacing remaining upstream osu! fail/pause/HUD visuals with monochrome practice UI and expanding the Guide with the user's additional reference material.
