# mania.practice — Changelog & Agent Guide

This document records everything implemented in the `mania.practice` fork of osu!lazer and gives future agents the current state, architecture, storage formats, known gaps and suggested next steps.

## Project summary

`mania.practice` is an offline, monochrome osu!mania practice client built on osu!lazer. It uses a dedicated root screen instead of osu!'s main menu, local-only scores/storage, a native settings UI, VSRG pattern analysis, four built-in gameplay skins with osu! skin compatibility, a custom loading screen, song previews, and native Results/Profile/Guide/Coach screens.

- Target: Windows desktop (`mania.Practice.Desktop`).
- Ruleset fixed to `mania`; native mania charts and supported standard-to-mania converts are included.
- No account, network or online services required.
- Default skin: **Bar**. Default theme: **Monochrome**.

## Build & run

Use the instructions in `AGENTS.md` (local .NET 10 SDK required; `global.json` pins the SDK band):

```powershell
dotnet build mania.Practice.Desktop/mania.Practice.Desktop.csproj -c Debug
dotnet run --project mania.Practice.Desktop
```

Storage:

- Normal run: `%APPDATA%\mania.practice`
- `--portable`: storage lives next to the executable.
- Dev config file is `game.dev.ini`; runtime logs are under `logs/`.

Note for agents: a crashed/old `mania.practice.exe` process can keep `bin/Debug` DLLs locked on this machine. If that happens, build to a separate `-p:BaseOutputPath=bin\<name>\` folder rather than deleting files.

## Changelog (chronological highlights)

### 1. Initial practice scaffold

- Added dedicated practice project (`mania.Practice.Desktop`), offline API, practice storage and monochrome home screen.
- Fixed ruleset to mania; native mania and standard-to-mania converts can play; other modes remain importable but are not shown as playable modes.
- Local scores, local leaderboard and practice-only storage were verified.

### 2. First menu shell

- Added Home, Beatmap Library, Profile/Statistics, Guide, AI Coach, Settings and custom Results screens.
- Added hotkeys and a standalone `PracticeMainScreen` root screen (no longer an overlay on `MainMenu`).
- Disabled upstream osu! toolbar overlays/hotkeys (including Ctrl+O) while in practice screens.
- Added `PracticeTheme` monochrome colours and reusable `Practice*` UI components.
- Added `PracticePlayer` (extends `SoloPlayer`) returning `PracticeResultsScreen`.

### 3. VSRG pattern detection & profile/coach

- Added `VSRGPatternClassifier` (in `osu.Game/Practice/VSRGPatternClassifier.cs`):
  - Detects **Jumpstreams, Streams, Handstreams, Jacks, Chordjacks, Technical, Bracket, Long Notes** from playable mania hit objects/columns.
  - Computes subtype tags such as Speedjack, Handjack, Dense/Light Jumpstream, Dense/Light Handstream, Quadstream, Minijack, Long Jack, Trills, Staircase, Dumpstream, Hybrid LN, Delay, Tech.
  - Uses `IHasColumn` / `IHasDuration`; no persistence cache yet.
- Library sidebar has **VSRG Patterns** filters and preloads analyses for the first 64 entries; counts refresh after analysis.
- Profile **Pattern Performance** is weighted from local scores and detected pattern shares.
- Results **Pattern Profile** runs detection on the played beatmap.
- AI Coach uses real pattern/score data and includes local rule-based answers for VSRG terms.
- Guide contains expanded VSRG Profiles Wiki / osu!mania Pattern Repository terminology for 4K and 7K patterns, plus **original procedurally generated monochrome lane diagrams** (`PracticePatternDiagram`) — no reference images are reused in the app.

### 4. Native settings

`Settings` now contains:

- **Appearance** — background dim, blur, hit lighting.
- **Theme** — Accent/Text/Background colour pickers (swatches + `#RRGGBB` hex input), presets (Monochrome, Crimson, Ember, Ocean, Violet, Forest, Paper, White & Red), reset. Persisted in `practice-theme.ini`.
- **Graphics** — frame limiter, threading mode, screen mode, renderer (restart note), Show FPS, UI scale, screen scaling, minimise on focus loss, bound to `FrameworkConfigManager`/`OsuConfigManager`.
- **Skins** — Owl / Bar / Circle gameplay skins with preview cards. Persisted in `practice-skin.ini`.
- **osu!mania** — scroll speed, scroll direction, timing-based note colouring, touch overlay, mobile layout. Mania config is accessed through reflection because `osu.Game` cannot reference the mania ruleset assembly.
- **Key Binds** — 4K–10K selection, click-to-rebind key capture overlay (Escape cancels), duplicate-key clearing, reset to defaults; stored in Realm `RealmKeyBinding` rows.
- **Gameplay** — storyboard/video, beatmap skins/hitsounds, key overlay, first-object visibility, etc.
- **Audio** — menu music, hitsound/inactive volume, audio offset, auto-calibrate offset toggle + status + reset samples.
- **Library & Data** — converted beatmaps, star min/max, open library, reload data.
- **About** — version/offline info. (The old “Open full osu! settings” wrapper button was removed.)

### 5. Automatic offset calibration

- Added `PracticeAutoOffset` (`osu.Game/Practice/PracticeAutoOffset.cs`).
- Collects timing samples from completed Results screens when a score has at least 20 hit events.
- Needs **3 plays**; keeps up to 8 samples in `practice-offset-samples.txt`.
- Applies UR damping (same exponential concept as osu!'s local offset control), ignores <0.5 ms delta, clamps each adjustment to ±15 ms, updates `OsuSetting.AudioOffset` (1 ms precision) and resets samples after applying.
- Results shows an **Offset Calibration** card; Settings → Audio shows status and Reset.
- Enabled by default (`OsuSetting.AutomaticallyAdjustBeatmapOffset` default changed to `true`; migration file `practice-auto-offset.flag` enables it once for existing profiles).

### 6. Beatmap library polish

- Library layout has a fixed top control shelf (search, keymode, filter chips, sort) and a separately clipped scroll region below so rows never overlap controls.
- Compact rows **no longer show side thumbnails**; text uses the freed space, row height reduced, list column narrowed (~32%) and detail column widened (~68%).
- Selected beatmap top header is a **wide rounded cover banner** using the actual beatmap background image with a dark scrim, title, artist, keymode/stars pills, favourite button and Play button.
- Note Density graph uses **112 bins** for thinner columns.
- Sidebar counts fixed (previous hitbox width bug in `PracticeSidebarButton`).
- Imported maps refresh storage on Library navigation; analyses preload in background.

### 7. Images / beatmap artwork

- `PracticeAlbumArt` (used by Profile Recent Focus and fallback cases) and `PracticeBeatmapBackgroundSprite` load beatmap backgrounds asynchronously via `DelayedLoadWrapper`.
- Important fix: detached `BeatmapInfo` objects can have no `BeatmapSet.Files`; loading now calls `beatmaps.GetWorkingBeatmap(beatmapInfo, refetch: true)` and prefers the **full** `GetBackground()` texture over the tightly cropped panel texture. Placeholder artwork remains behind the image as fallback.
- Verified with test archives plus user archives in `Downloads` (e.g. `ONE'S AGAIN (Cut Ver.)` `raw.jpg`).

### 8. VSRG visual polish & custom loading screen

- Added `PracticePlayerLoader : PlayerLoader` (`osu.Game/Practice/PracticePlayerLoader.cs`):
  - Replaces osu! loader visuals with a minimalist dark overlay; no osu! logo and no top toolbar (`HideOverlaysOnEnter = true`, footer set to `None`, `LogoArriving` hides logo, base metadata/side content hidden).
  - Shows beatmap cover, title, artist, keymode/stars/difficulty pills, mapper/source.
  - Keeps working Visual/Audio/Input quick settings (background dim/blur, storyboard, beatmap skins/colours, combo colour normalisation, beatmap hitsounds, hitsound volume, audio offset, disable clicks during gameplay) and current skin name, all bound to real config.
  - Monochrome Back button exits the loader.
- `PracticeMainScreen` now pushes `PracticePlayerLoader`.

### 9. Gameplay skins

- Added `PracticeSkinState` (`osu.Game/Practice/PracticeSkinState.cs`): enum `Owl`, `Bar`, `Circle`; persisted in `practice-skin.ini`; default **Bar**.
- Added `PracticeManiaPieces.cs` in `osu.Game.Rulesets.Mania/Objects/Drawables/`:
  - `PracticeManiaNotePiece` — black/white note visuals (hold heads/tails included): Bar = clean horizontal bar; Circle = white circle; Owl = white rounded body with two black eye dots.
  - `PracticeManiaHoldBodyPiece` — matching minimalist hold body stripe.
- Modified `DrawableNote` and `DrawableHoldNote` to use practice pieces instead of `SkinnableDrawable`.
- `Column` forces `AccentColour = White` so Argon column backgrounds/hit targets/explosions become monochrome dark/white.
- `DefaultManiaJudgementPiece` forces white judgement text.
- Settings → Skins has custom monochrome preview cards.

### 10. Architecture & navigation

- `PracticeGame` loader now loads `PracticeMainScreen` (a real `OsuScreen`), not `MainMenu`.
- `PracticeMenu` (inside `PracticeMainScreen`) owns navigation and hotkeys. `MainMenu` practice-overlay integration was removed.
- Hotkeys (when not typing in a textbox): `H` Home, `L` Library, `P` Profile, `G` Guide, `C` Coach, `O` Settings, `Esc` back to Home from non-Home pages. Results screen supports the same plus `R` retry.
- Explicit **Main Menu** sidebar button and **Home** top-nav button added. Results **Return to Menu** uses `OsuGame.PerformFromScreen` targeting `PracticeMainScreen`.
- `OsuGame` changes for fixed ruleset: blocks global actions outside volume controls on practice screens, updates `AttemptExit` to target `PracticeMainScreen`, hides dev build banner in fixed-ruleset mode, skips `SupporterDisplay` on the fixed-ruleset menu.
- `PracticeMainScreen.OnResuming` refreshes data and navigates Home.
- Sidebar pages are created fresh on each navigation (fixed an `ObjectDisposedException` caused by reusing cached views after `Clear()`).
- Input `overlayLayer` in Library starts hidden (`Alpha = 0`) and is only shown for the new-collection dialog.

## Reference skins, loader and navigation fixes

- `PracticePlayerLoader` is now a full opaque replacement for the upstream osu! player loader: the practice overlay background is opaque and upstream loader visuals are suppressed (`PlayerLoader.ShowDefaultContent`), so nothing from osu!'s loader bleeds through.
- Loader metadata now uses unicode title/artist when available, derives the key count from the mania ruleset variant, and resolves the live mania star rating through `BeatmapDifficultyCache` instead of displaying the stored (often osu!standard) `StarRating`.
- `PracticeDataStore` resolves mania star ratings for standard-to-mania converts in the background and no longer treats converted beatmaps' original-ruleset star ratings as mania ratings. This also fixes Library/Overview star numbers and star filtering for converts.
- Skins: added the **Arrow** gameplay skin (green arrow notes and outlined arrow receptors; four-key lanes use left, down, up and right arrows) and redesigned **Circle** to match the reference (large white circular notes, circular outlined receptors with pressed fill, slim white hold body with grey border on a black playfield).
- Practice playfields now use custom dark stage/column backgrounds, dedicated receptors in the hit-target layer, and no upstream Argon key-area icons. Notes/receptors are cleaned up across all four skins.
- Settings → Skins now shows four preview cards in a 2×2 grid.
- On exiting gameplay/loader, `PracticeMainScreen.OnResuming` returns to the page the player came from (Library/song select) instead of always navigating Home.

## Song previews, osu! skin compatibility and pattern calculator v3

- **Song previews**: selecting/tapping a song in the Library now plays its audio preview (using the beatmap's preview time, looping) with a preview toggle button in the hero header. Tapping the selected song restarts it; switching songs or leaving the Library stops the previous track. No main-menu music was added.
- **osu! skin compatibility**: added an **osu! skin** mode (`PracticeGameplaySkin.Osu`) plus an installed-skins picker in Settings -> Skins. When selected, mania gameplay uses the upstream `SkinnableDrawable` path for notes, hold bodies, column backgrounds, key areas, hit targets and stage background, so Argon, Classic, Triangles and imported legacy `.osk` skins work. Drag-and-drop `.osk` import is handled by the existing osu! SkinManager. Built-in Owl/Bar/Circle/Arrow continue to use the native practice visuals.
- **Theme parser fix**: `PracticeTheme.TryParseHex` was passing integer RGB values into `Color4`'s float constructor, turning custom theme colours (e.g. `#08120D`) into white. Custom themes now apply correctly.
- **Pattern calculation engine v3** (`VSRGPatternClassifier`, `MapAnalysis.CurrentVersion = 3`):
  - Timing-point aware row/snap analysis (1/1 through 1/24, irregular detection) with BPM-change support.
  - Explicit detectors for Jumpstreams, Streams, Handstreams/Quadstream, Chordjacks (jump/hand/quad subtypes), single-note Jacks (minijack/long jack), Trills (one/two-hand), Rolls/Staircase, Technical/Dumpstream, Bracket (7K+) and Long Notes/Hybrid LN.
  - New density/stamina features: average/peak/sustained/burst NPS, RPS, Speed/Stamina/Technical demand, row consistency, snap complexity/distribution, hand balance, column entropy and anchor ratio.
  - Time-sliced `VSRGPatternSection` profile for coaching, recommendations and future gameplay hooks.
  - Library Technical Breakdown now shows all 10 pattern bars plus sustained NPS, LN coverage, hand balance and max jack; tags are richer and capped at 6.
  - Design/methodology write-up in `docs/PATTERN_CALCULATION.md`, including future gameplay integration plan (density curve, stamina model, per-pattern accuracy, section loops, rate/HT recommendations).

## Pattern counts and interactive chart preview

- **Counted metrics (analysis v4)**: `VSRGPatternClassifier` / `MapAnalysis` now count Rice (tap notes), Hands (3-note chords), Jumps, Quads, Holds (all LN objects), Long Notes (holds >= 500 ms), Hold Rows, and explicit run counts for Pure Streams, Jumpstreams (stream + jumps), Handstreams (stream + hands), Chordstreams (combined), Chordjacks, Trills, Rolls/Staircases, Jacks/Minijacks and Technical/Dumpstream. Jumpstream and Handstream runs are counted separately from pure streams, chordstreams combine jump+hand runs, and stream-family total is exposed as Streams.
- **On-screen metrics**: Library → Overview and Chart Preview show a new **Pattern Counts** card with 8 headline tiles (Rice, Hands, Holds, Long Notes, Streams, Jumps, Quads, Chordstreams) plus a two-column Pattern Breakdown list with run counts and note-share percentages. Results → Analysis also shows a compact Pattern Counts card.
- **Interactive chart preview (Etterna-style, no replay)**: the old Note Density tab is now **Chart Preview** (`PracticeChartPreview.cs`). It loads playable mania objects and the beatmap's real Track, renders notes in a mini playfield synced to audio (rice white, jumps blue, hands green, quads amber, hold bodies accent), and supports Play/Pause, Start, -5s/+5s, Prev/Next section, draggable timeline scrubber, section markers and clickable section chips that jump directly to analysed timestamps and play. Current timestamp, section name and section NPS update live. Opening Chart Preview stops the Library song-preview track and closes it cleanly on tab/song change.
- `docs/PATTERN_CALCULATION.md` updated with the counted-metric definitions and chart preview design.

## MinaCalc integration, AI Coach integration and skin isolation fixes

- **MinaCalc (Etterna) difficulty engine**: vendored MinaCalc v527 C++ sources under `native/minacalc/` with a small C ABI bridge (`MinaCalcBridge.cpp` -> `minacalc.dll`, copied into the app output). `MinaCalcInterop.cs` serializes playable mania rows (NoteInfo seconds-relative times) and exposes Overall, Stream, Jumpstream, Handstream, Stamina, Jackspeed, Chordjack and Technical skillsets (93% score goal). Library → Overview now shows a **MinaCalc Difficulty** panel with these 8 ratings instead of the earlier subjective Technical Breakdown bars; pattern counts remain as a separate objective card.
- **AI Coach integration**: optional OpenAI-compatible provider (`PracticeAICoach.cs`: Ollama, LM Studio, OpenAI, OpenRouter, etc., local `ai-coach.ini` with endpoint/model/key). Settings → **AI Coach** lets users enable/test the provider with presets and connection test. The AI Coach screen uses the provider when enabled (with local rule-based fallback and error reporting) and sends local player/map context. Library → Pattern Counts has an **Explain with AI** button and shows MinaCalc-aware summaries; AI prompts include MinaCalc skillsets, counts, runs and metrics.
- **Skin overlay isolation**: built-in practice skins no longer leak custom osu! skin elements. When practice visuals are active, StageForeground is empty, HitExplosion uses DefaultHitExplosion, BarLine uses DefaultBarLine, and Argon/Legacy mania skin transformers return null for HitResult and mania components (so custom skin lighting/column beams/foreground/judgements cannot overlay practice notes). External osu! skin mode still uses full upstream skinning.
- **Chart Preview uses the player's skin**: preview now renders the active practice skin (Arrow arrows + outlined arrow receptors, Circle white circles + circular receptors, Bar/Owl bars, or Osu colored bars) with matching subtitle and legend. Circle preview verified visually.
- Pattern classifier v5/v6: isolated jump/hand chords now classify as **Jumps** / **Hands** instead of Technical/Long Notes dominance, Long Notes weights recalibrated, run-count definitions clarified in UI, and Pattern Tags reduced to compact wrapping chips (max 5).
- `native/minacalc/build.ps1` included for reproducible DLL rebuilds.

## Renma overhaul: AI-led practice platform

- **Renma rebrand**: visible branding, About, Home, loader badge and window title now say **Renma** — “AI-led practice platform for osu!mania”. Version `0.2.0`; desktop output is now `Renma.exe`. Storage key remains `mania.practice` so existing profiles, scores, collections, themes and AI config are preserved.
- **Guide removed**: deleted Guide to VSRGs page, home/nav/sidebar entries, hotkey, Results/Statistics guide links and guide-only references. Results actions now point to Renma AI Coach / Attempt debrief.
- **MinaCalc extended with LN (long notes)**: native MinaCalc bridge now accepts hold durations, computes LN pressure/rating from hold coverage, hold density, simultaneous holds and hybrid taps, and returns a 9th **LN** skillset on the MinaCalc scale. Added multi-rate evaluation (0.8x–1.2x) cached as `MinaRateCurve`. Library sorts by **MinaCalc** by default, shows MSD values and LN ratings on cards/hero/details, MinaCalc range filters replace star filters, and MinaCalc + LN appear in the Difficulty panel and Results Analysis card. Star rating is now legacy metadata only.
- **Renma AI Coach rebuilt**: landing screen greets with MinaCalc level, LN/skillset chips, most-played map types; suggests beatmaps from a deterministic recommendation engine using MinaCalc level, weakest skillset, keymode/BPM/length preferences and rate curve. Unranked profiles (fewer than 3 plays) are greeted with **“Play a few beatmaps first”** plus starter picks. Includes latest attempt debrief (accuracy, misses, timing bias, UR, weak section/column/LN release analysis from score hit events), AI practice folder creation and grounded Ask Renma chat with local commands (`create an LN practice folder`) and AI action tags.
- **AI practice folders / collections**: added `UpsertCollection`, `AddToCollection`, `RemoveFromCollection`, `DeleteCollection`, `GetCollection`; Renma generates and refreshes `Renma · {Skillset} Focus` practice collections from MinaCalc weaknesses/play history without touching user collections. Coach and Statistics can create/refresh folders and open them in Library.
- **AI across Profile/Statistics and Settings**: every Profile tab now includes a Renma AI card (MinaCalc profile summary, latest attempt debrief, AI tab analysis, AI folder creation). Every Settings section includes a Renma AI Settings Advisor that reviews settings against profile/timing data and can apply safe setting changes via structured AI actions; AI Coach provider config stays OpenRouter-compatible.
- Added `RenmaBrain.cs` (player profile, recommendation engine, practice folders, attempt/section analyzer).

## Removed custom gameplay skins — osu! skins with original colors

- Removed all built-in Renma gameplay skins (Owl, Bar, Circle, Arrow) and their Settings cards/preview. Gameplay now always uses the player's selected osu! skin (Argon, Classic, Triangles or imported legacy `.osk` skins) with its original colors and components.
- Restored upstream mania skinning: notes, holds, column backgrounds/key areas, hit targets, stage background/foreground, hit explosions, bar lines, judgement pieces and accent colour (`ColumnBackgroundColour` from skin config, defaulting to black) all come from the active osu! skin again. Deleted `PracticeManiaPieces.cs` and `PracticeManiaPlayfieldPieces.cs`, removed practice guards from Argon/Legacy mania transformers.
- Simplified `PracticeSkinState` to osu! skin mode; Chart Preview returned to the generic chord-coloured preview.

## Skin config fix, grounded attempt analysis, large-library performance and osu!lazer transfer

- **Custom skin config loading fixed**: `SkinTypeConverter` now resolves serialized skin component types by full name while ignoring assembly-version/Q assembly-qualified versions; `Skin.parseLayoutInfo` uses it for both `SkinLayoutInfo` and legacy layout arrays. Custom `.osk` skins no longer fail with "Failed to load skin configuration".
- **Chart Preview uses active skin**: preview now resolves `ISkinSource`/`SkinManager`, loads the active osu! skin's `mania-note*`, `mania-note*L` hold-body and `mania-key*` textures, and shows the skin name; falls back to colored bars if a skin has no legacy textures.
- **Grounded Results analysis**: Results now records live attempt telemetry from `ScoreInfo.HitEvents` and adds **Input Spread by Section** (per-section accuracy strip, weak sections with pattern/NPS/misses/column/ LN release errors, per-column spread), replaces generic Weak Sections/Recommendations with actual data-driven findings, and Learning → Renma Debrief shows grounded analysis plus an AI button using only supplied attempt facts. Telemetry is persisted to `attempt-telemetry.jsonl` so Coach/Statistics can analyse attempts after restart.
- **No more guessed AI diagnostics**: attempt/AI prompts now explicitly forbid inferring errors from the player's weakest skillset/profile; they only cite supplied section accuracy, column spread, misses, timing and LN release facts; fallback responses say when telemetry is unavailable.
- Removed **Chordstreams** count from Pattern Counts tiles/breakdown and Results count card.
- Fixed **Accuracy Over Time** blank graph (`RelativeSizeAxes`/height conflict); removed stray **View Guide** button from Results.
- **Transfer from osu!lazer**: startup transfer (`PracticeLazerTransfer`) detects `%APPDATA%\osu`, adopts the lazer Realm database (schema 53) into Renma after backing up the old practice realm and exporting Renma collections, hard-links the ~49k lazer file-store blobs into Renma storage (no duplication), preserving all lazer beatmaps, local scores/attempt records and skins. Collections are restored after migration; Settings → Library & Data has a "Transfer on restart" action and status.
- **Lag fixes for large libraries**: bounded background MinaCalc analysis (40 maps per library pass / 60 in Coach), reduced rate curve to 0.9/1.0/1.1x, removed startup difficulty-calculation storm (only recent played maps), and capped Library list rendering to first 120 results with a hint to search/filter.

## Stability with 13k+ lazer maps: crash fix, analysis cache, MinaCalc stats

- Fixed `IndexOutOfRangeException` crash in Library/Results Pattern Counts after removing the Chordstreams tile (tile loops now iterate dynamically).
- Added persistent `analysis-cache-v{version}.json` cache (Storage-backed) for completed `MapAnalysis` results; cached MinaCalc/analysis loads on startup and saves are debounced. Analysis tasks are throttled to 2 concurrent workers and Library/Coach batches are bounded (40/60 maps, 0.9/1.0/1.1x rates).
- Removed per-row star difficulty requests and startup difficulty-calculation storm for large libraries (only recently played maps warm at startup); Library renders first 120 rows with a hint to search/filter.
- Statistics: played maps are analysed first (max 60, debounced refresh); Map Distribution now shows analysed/played maps instead of 99% Unclassified of 13,916 maps; Playstyle Analysis and Pattern Performance panels now use MinaCalc skillsets/dominant skillsets instead of heuristic pattern categories.

## Deprecation

- Renma standalone client is deprecated. Future development moves to a modded extension for osu!lazer. Repository retained for reference. **The client is very buggy and needs significant work if you want to use it again.**

## Key files

| Area | Files |
|------|-------|
| Root screen & game | `osu.Game/Practice/PracticeGame.cs`, `PracticeMainScreen.cs`, `PracticeMenu.cs`, `PracticePlayer.cs` |
| Theme & shared UI | `PracticeTheme.cs`, `PracticeComponents.cs`, `PracticePatternDiagram.cs` |
| Data / analysis | `PracticeDataStore.cs`, `VSRGPatternClassifier.cs`, `PracticeAutoOffset.cs` |
| Views | `PracticeHomeView.cs`, `PracticeLibraryView.cs`, `PracticeStatisticsView.cs`, `PracticeGuideView.cs`, `PracticeCoachView.cs`, `PracticeSettingsView.cs`, `PracticeResultsScreen.cs` |
| Loader | `PracticePlayerLoader.cs` |
| Skins | `PracticeSkinState.cs`, `osu.Game.Rulesets.Mania/Objects/Drawables/PracticeManiaPieces.cs`, `PracticeManiaPlayfieldPieces.cs`, modified `DrawableNote.cs`, `DrawableHoldNote.cs`, `Column.cs`, `ColumnHitObjectArea.cs`, `Stage.cs`, `DefaultManiaJudgementPiece.cs` |
| Upstream tweaks | `osu.Game/OsuGame.cs`, `osu.Game/Screens/Menu/MainMenu.cs`, `osu.Game/Configuration/OsuConfigManager.cs` |

## Local data files (practice storage)

- `practice-theme.ini` — `background=#RRGGBB`, `accent=#RRGGBB`, `text=#RRGGBB`
- `practice-skin.ini` — `Owl`, `Bar` or `Circle`
- `practice-offset-samples.txt` — `ticks|offsetMs|ur` lines
- `practice-auto-offset.flag` — one-time migration marker enabling auto offset

## Known limitations / next steps for agents

1. **Gameplay HUD / pause / fail overlay are still upstream osu! UI.** The custom loader is native, but failing shows the yellow/red osu! fail overlay, and in-game HUD/pause visuals/combo counter are still osu!-styled. Replacing them with minimalist monochrome versions is a natural next step.
2. **Gameplay skins cover notes/playfield/judgement text only.** Column hit-target/key-area insets and any remaining upstream HUD elements should be audited in Bar/Owl/Circle.
3. **Pattern detection is heuristic.** It is local and non-persistent (version constant `MapAnalysis.CurrentVersion = 4`); the v4 engine adds counted rice/hand/hold/LN/chord/pattern-run metrics on top of the timing-point-aware detectors, demand metrics and section profiles (see `docs/PATTERN_CALCULATION.md`). Accuracy per pattern is not real per-hit accuracy; Profile pattern performance is a weighted estimate from local scores, and Results shows pattern composition. A persistent versioned analysis cache and per-hit timing/pattern attribution are future work.
4. **Auto offset needs live HitEvents.** Persisted Realm scores ignore `HitEvents`, so calibration only collects samples on the live Results pass. If Results is skipped, no sample is collected.
5. **Guide content can be expanded further.** The user mentioned providing more detailed source material later. Do not reuse copyrighted/reference images directly; `PracticePatternDiagram` is the approved original illustration approach. The VSRG Profiles PDF and Pattern Repository image the user supplied are reference material only and are not stored in the repository.
6. **Mania settings access uses reflection** to avoid adding a circular project reference from `osu.Game` to `osu.Game.Rulesets.Mania`. Re-verify setting/enum names if updating osu!lazer.
7. **Key capture is single-key** (no multi-key combinations/modifiers); Reset restores defaults from `maniaRuleset.GetDefaultKeyBindings`.
8. **Stale processes can lock `bin/Debug`.** Build to another output path if needed. Test scripts/screenshots used `--portable` or normal AppData storage.
9. **No automated tests yet** for the practice screens/classifier. Manual smoke checklist: launch → Home → Library (search/filter/scroll/hero image/select) → Settings (Theme/Graphics/Skins/Mania/Key Binds) → play a map (custom loader → notes render in chosen skin) → Results (tabs, retry, Return to Menu) → Profile/Guide/Coach.
10. **Hotkeys are intentionally suppressed while a textbox is focused** so typing `o`, `p`, etc. in search/hex fields works normally.
11. **Default storage is AppData**, separate from the portable build folder used during testing; user-imported maps live in that storage's `files` directory.
12. **Standard-to-mania converts** are included as playable entries; key mode shown comes from the beatmap difficulty circle size.

## Verification snapshot

- Builds with 0 errors against the pinned .NET 10 SDK.
- Verified: Home and navigation hotkeys; Ctrl+O blocked; Library search/filter/scroll/hero image/row layout; beatmap images including user `ONE'S AGAIN (Cut Ver.)`; Profile opens; Guide diagrams; Settings Mania/Key Binds/rebind to Q; Theme swatches/rebuild; Graphics section; custom loader; Bar and Owl gameplay skin visuals; auto offset migration enabled existing profile.

## Previous commits

- `b35f3ee` — initial practice client scaffold.
- `6f7e3ed` — first full monochrome menu shell and results dashboard.
- `0e2ab03` — refinement pass (removed placeholder estimates, preserved archives).
- `5e049ba` — UI polish, VSRG analysis, native settings, skins, custom loader, auto offset, image fixes (current baseline).
