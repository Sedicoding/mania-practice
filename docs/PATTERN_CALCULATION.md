# Pattern Calculation System (VSRG / mania)

This document describes the calculation engine in `osu.Game/Practice/VSRGPatternClassifier.cs`.
It is the foundation for library filters, coaching, recommendations and the gameplay systems that will be
built on top of it (density curves, stamina/health drain, section practice, adaptive drills and scoring).

The engine is deliberately:

- **Local and deterministic** - no network, no ML model, no dependency on difficulty calculation or UI.
- **Derived from playable hit objects** - it analyses the mania-converted playable beatmap, not raw `.osu` text.
- **Timing-point aware** - BPM changes are handled by looking up the local beat length for each row delta.
- **Exposure based** - a chart is a mixture of patterns, never a single hard label. Scores are note-weighted
  exposures combined with intensity and normalised to 100.

---

## 1. Input normalisation

### 1.1 Notes

Every playable hit object with a column becomes a `Note`:

| Field | Meaning |
| --- | --- |
| `Time` | start time in ms |
| `End` | hold end time, or `Time` for taps |
| `Column` | zero-based mania column |
| `IsHold` | `End > Time + 1ms` |

Hold notes contribute their **head** to row/pattern detection and their **body** to LN metrics.

### 1.2 Rows (chords)

Notes are clustered into rows: a new row starts when the gap from the previous row start exceeds `2.5ms`.
Each row stores sorted columns, a bit mask, size and hold count.

Most pattern detectors work on rows, so a jumpstream is not confused with a dense single-note stream, and
chords are treated as one rhythmic event.

### 1.3 Timing and snap

A `beatLengthAt(time)` resolver is built from `ControlPointInfo.TimingPoints` (falling back to `60000 / BPM`
when timing points are unavailable). For every row after the first:

- `delta[i] = row[i].Time - row[i-1].Time`
- `beats[i] = delta[i] / beatLengthAt(row[i-1].Time)`
- The interval is quantised to the closest snap in `{1/1, 1/2, 1/3, 1/4, 1/6, 1/8, 1/12, 1/16, 1/24}`
  if it is within 22% of that snap, otherwise it is labelled `irregular`.

Two derived thresholds drive the detectors:

- **Dense cadence gap**: `clamp(beatLength * 0.78, 95ms, 340ms)` - consecutive rows closer than this
  belong to the same dense run.
- **Jack gap**: `clamp(beatLength * 0.90, 120ms, 380ms)` - repeated notes/chords closer than this can
  form jacks or chordjacks.

Rows connected by dense gaps form **dense runs**. Rests break runs; pattern detection never crosses a rest.

---

## 2. Pattern definitions and detectors

All pattern detectors run inside dense runs and assign a **primary category** to each row (except sparse
rows outside dense runs). A row contributes its `Size` (note count) to its category exposure.

### 2.1 Chordjacks

A sequence of at least 3 consecutive chord rows (`Size >= 2`) with jack-sized gaps is a chordjack when:

- average column overlap between consecutive chords is `>= 0.45` (or anchored: one column appears in
  `>= 75%` of chords and overlap `>= 0.25`).

Subtypes are tracked for tags:

- **Jumpjack** - average chord size < 2.5 and jumps dominate.
- **Handjack** - average chord size >= 2.5 or hands are a large share.
- **Quadjack** - quads are at least 5% of all notes in chordjack rows.

Chordjacks take priority over chordstream labels because repeated chords are a distinct motor skill.

### 2.2 Local window: chordstream vs technical

For every non-chordjack row in a dense run, a centred 7-row window (`radius = 3`) is analysed:

- `chordFraction = chord rows / window rows`
- `jumps`, `hands`, `quads` counts among chord rows
- Rhythm regularity from interval CV and snap-class consistency:
  regular when `CV <= 0.30` or `snapConsistency >= 0.72` (with consistency floor).

Classification:

- **Chordstream** when `chordFraction >= 0.25`, at least 2 chords, and rhythm is regular:
  - **Handstreams** if `(hands + quads) / chords >= 0.50`, or `>= 0.30` while hands+quads outnumber
    jumps, or quads exist with heavy share `>= 0.25`.
  - **Jumpstreams** otherwise when jumps are at least 40% of chords or jumps >= hands+quads.
  - Rows include the single notes between chords when the local window is a chordstream. This is why a
    classic `1-2-1-2-1-2` jumpstream counts its single-note rows as jumpstream exposure.
- **Technical** when the window is dense but rhythm is irregular (`!regular`): mixed snaps, dumps, bursts
  and broken rhythms.

Rows in regular windows with low chord fraction are left unassigned for single-note detection.

### 2.3 Single-note patterns

Within dense runs, contiguous unassigned single-note rows form a **single stream segment** (length >= 4
for pattern runs). Three detectors run on the column sequence:

- **Trills** - strict alternation `A B A B ...` between two columns, length >= 4.
  - `|A - B| <= 1` is counted as a **one-hand trill**, larger separation as a two-hand trill.
- **Rolls / staircases** - consistent movement for length >= 4:
  - `+1` or `-1` cyclic movement with wrap-around (`1-2-3-4-1-2-3-4`) is a **roll**.
  - Consistent monotonic non-wrap movement is a **staircase**.
- **Jacks** - consecutive single notes in the same column with jack-sized gaps. Runs of 2-3 are
  **minijacks**, runs of 4+ are **long jacks**. Any single notes left in the segment form the **pure
  stream** exposure.

Independent lane-jack statistics are also collected across the whole chart (all columns), which produces
`MaxJackRun`, `MinijackRatio` and long-jack exposure even inside chord-heavy charts.

### 2.4 Technical / dumpstream

Technical exposure comes from irregular dense windows plus:

- irregular snap share (`SnapComplexity`),
- irregular single dense notes (dumpstream tag when >= 6% of notes),
- mixed minijack + trill charts (a small combo bonus).

`RowConsistency` = `1 - CV` of all dense row deltas gives a quick global regularity measure.

### 2.5 Bracket (7K+)

For key counts >= 7, dense chord rows are inspected for bracket structure:

- both columns in the left outer pair `{0, 1}`,
- both columns in the right outer pair `{N-2, N-1}`,
- or notes present in both outer zones simultaneously.

Bracket exposure is normalised by total notes and scaled by intensity. For < 7K it is zero.

### 2.6 Long notes / hybrid LN

LN metrics are independent of row categories:

- `LongNoteRatio` = hold heads / total notes
- `HoldDurationRatio` = sum of hold durations / chart duration
- `LnCoverageRatio` = union of active hold time / chart duration (clamped 0-1)
- `MaxSimultaneousHolds`, `AverageHoldDurationMs`, `LnReleaseRate` (holds per second)
- `HybridRatio` = taps played while at least one hold is active / total taps

LN raw score combines head share, active coverage, hybrid pressure, simultaneous holds and release rate.
Tags: **Long Notes** (mostly hold heads), **Hybrid LN**, **LN Density**, **LN Releases**.

---

## 3. Density, speed and demand features

| Feature | Definition |
| --- | --- |
| `AverageNps` | total notes / duration seconds |
| `PeakNps` | max notes in any 1000ms window (per second) |
| `BurstNps` | max notes in any 500ms window (per second) |
| `SustainedNps` | mean of the top 10% of 3-second windows sampled at each note |
| `AverageRps` / `PeakRps` | same as above for rows/chords |
| `RowDensity` | rows per second |
| `SpeedDemand` | `0.55 * avgNpsNorm + 0.45 * peakNpsNorm` (0-1) |
| `StaminaDemand` | sustained NPS norm (70%) + global intensity (15%) + sustained/average ratio (15%) |
| `TechnicalDemand` | snap complexity + technical exposure + minijack + irregular share |
| `Intensity` | `0.55 * clamp(avgNps/11) + 0.45 * clamp(peakNps/16)` |

`StaminaDemand` tries to separate charts with one short spike from charts that hold high density for
long stretches; `SustainedNps` is the main signal.

---

## 4. Hand and column features

- **HandBalance**: `|left - right| / (left + right)` where notes left of the centre column go left,
  right go right and an odd centre column splits 0.5/0.5. `0` balanced, `1` one-handed.
- **ColumnEntropy**: normalised Shannon entropy of column note counts (`0` one column, `1` uniform).
- **AnchorRatio**: note share of dense rows where some column appears in at least 68% of a 7-row window.
- **SnapDistribution** / **SnapComplexity**: distribution over snap labels and irregular intervals.

---

## 5. Scoring formula

Raw pattern strength is:

```
Jumpstreams = jumpShare   * (1.20 + 0.70 * intensity)
Streams     = streamShare * (1.15 + 0.85 * intensity)
Handstreams = handShare   * (1.35 + 0.75 * intensity)
Chordjacks  = cjShare     * (1.50 + 0.60 * intensity)
Jacks       = jackShare   * (1.35 + 0.60 * intensity) + minijackShare * 0.35 + longJackShare * 0.25
Trills      = trillShare  * (1.25 + 0.60 * intensity)
Rolls       = rollShare   * (1.15 + 0.60 * intensity)
Technical   = techShare   * 1.50 + snapComplexity * 0.35 + dumpShare * 0.65 + comboBonus
Bracket     = bracketShare * (0.75 + 0.85 * intensity)      (7K+ only)
Long Notes  = holdRatio * 1.35 + lnCoverage * 1.25 + hybrid * 0.35 + simultaneousBonus + releaseBonus
```

Scores are normalised to sum to 100. `DominantPattern` is the maximum score; `SecondaryPattern` is the
runner-up; `Confidence = top / (top + second)` shows how clearly one pattern dominates. If the chart is
too sparse to assign any rows, `Streams = 100` is used as a safe fallback.

### Tags

Tags are generated from exposures and thresholds, prioritised and capped at 6:

1. Chordjack subtypes: `Handjack`, `Jumpjack`, `Quadjack`
2. Chordstreams: `Dense/Light Jumpstream`, `Dense/Light Handstream`, `Quadstream`
3. Single-note patterns: `Trills`, `One-hand Trill`, `Rolls`, `Staircase`
4. Jacks/anchors: `Long Jack`, `Minijack`, `Anchors`
5. Technical: `Technical`, `Dumpstream`
6. Pattern families: `Bracket`, `Long Notes`, `Hybrid LN`, `LN Density`, `LN Releases`
7. Pressure: `High Density`, `Stamina`, `Left/Right-Hand Heavy`, or `Light` fallback

---

## 6. Section profile

The chart is split into equal time slices (~10 seconds each, max 32). Each `VSRGPatternSection` stores:

- start/end time,
- average NPS,
- chord ratio,
- hold ratio,
- dominant pattern and its share,
- local tags (`Dense`, `Sparse`, `LN`).

This is ready for:

- **coaching**: "your worst section is 1:20-1:30, pattern: jumpstream, 19 NPS",
- **recommendations**: match user weaknesses in specific pattern families,
- **gameplay**: section loops, density graph overlays, per-section accuracy targets,
- **adaptive practice**: repeat the highest-difficulty slices instead of replaying the full map.

---

## 7. Future gameplay hooks (next phase)

The classifier exposes the primitives needed for the actual gameplay rework:

- **Density curve**: use `Sections[].AverageNps` or a finer rolling NPS for background pressure,
  progress bars, rate recommendations and warm-up detection.
- **Stamina / health model**: combine `StaminaDemand`, rolling NPS and category tags (chordjack/handstream
  pressure) rather than only miss count. Practice mode can show a stamina bar instead of failing.
- **Per-pattern accuracy**: tag each hit object with its section pattern and attribute judgements to the
  pattern that caused them. This gives "you drop 12% more accuracy in trills" style feedback.
- **Pattern-targeted drills**: filter map sections by dominant pattern and loop them; the classifier
  already provides exact start/end times per section.
- **Rate/HT recommendation**: estimate comfortable rate from `PeakNps`, `SustainedNps` and dominant
  pattern (e.g. jack patterns need more rate reduction than streams at the same NPS).
- **Live difficulty readout**: display current section NPS, chord size and pattern in the gameplay HUD.
- **Judgement tuning**: handstreams/chordjacks could get different visual accent cues or hit lighting
  intensity; the engine knows the pattern of the current row.

## 9. Counted metrics (v4)

`MapAnalysis.CurrentVersion = 4` adds explicit counted metrics to the profile and exposes them in
Library → Overview / Chart Preview (Pattern Counts card) and Results → Analysis:

| Metric | Definition |
| --- | --- |
| `TapNoteCount` (**Rice**) | all non-hold playable notes |
| `HoldNoteCount` (**Holds**) | all hold-note (LN) objects |
| `LongHoldNoteCount` (**Long Notes**) | hold notes lasting >= 500 ms |
| `HoldRowCount` | rows containing at least one hold head |
| `JumpChordCount` | rows with exactly 2 notes (jumps) |
| `HandChordCount` | rows with exactly 3 notes (hands) |
| `QuadChordCount` | rows with 4 or more notes (quads) |
| `ChordRowCount` | all rows with 2+ notes |
| `PureStreamRunCount` | maximal runs of pure single-note stream rows |
| `JumpstreamRunCount` | maximal runs of jumpstream rows (stream + jumps) |
| `HandstreamRunCount` | maximal runs of handstream rows (stream + hands) |
| `ChordstreamRunCount` | jumpstream runs + handstream runs (combined chordstreams) |
| `ChordjackRunCount` | maximal chordjack segments |
| `TrillRunCount` | maximal strict trill segments |
| `RollRunCount` | maximal roll / staircase segments |
| `JackRunCount` | maximal single-note jack runs |
| `TechnicalRunCount` | maximal irregular/technical dense segments |
| `StreamFamilyRunCount` | pure + jump + hand + trill + roll runs (displayed as **Streams**) |
| `StreamFamilyNoteCount` | notes belonging to stream-family rows |

A **run** is a maximal contiguous span of rows sharing the same primary category (minimum length 2).
Combined patterns are differentiated explicitly: **Jumpstreams = stream + jumps**,
**Handstreams = stream + hands**, **Chordstreams = jump + hand runs combined**, while **Trills**,
**Rolls**, **Jacks**, **Chordjacks** and **Technical** are separate counts. The UI reports both the run
count and the note-share percentage for each family.

## 10. Interactive chart preview (Etterna-style, no replay)

`PracticeChartPreview` (Library → Chart Preview tab) loads the playable mania objects and the full
beatmap track, then draws the chart in a mini playfield synced to audio:

- notes scroll into a receptor line with a 1000 ms lead window;
- colours encode chord size: white = rice, blue = jump, green = hand, amber = quad, accent = hold body;
- transport: Play/Pause, Start, -5s / +5s, Prev/Next analysed section;
- timeline scrubber is draggable/clickable and seeks the track directly;
- section markers and clickable section chips jump to analysed pattern sections (evenly sampled up to 10)
  and start playback from that timestamp;
- the current section name and NPS are shown live.

Playback uses the beatmap's real `Track` (`CurrentTime`) as the clock, with `Looping = false` and
`RestartPoint` set to the seek timestamp on play, so the visual and the song stay synchronized without
needing a replay.

## 11. Validation plan

1. **Synthetic fixtures**: generate unit-test charts for pure stream, trill, roll, jumpstream, handstream,
   chordjack and LN hybrid; verify dominant pattern, tags and expected exposures. Put them in the existing
   test project so changes to thresholds are deliberate.
2. **Threshold calibration**: run across the local library and eyeball top-3 patterns/tags against known
   maps; keep the `MapAnalysis.CurrentVersion` bump whenever logic changes.
3. **Stability**: check `Confidence`, `RowConsistency`, `SnapComplexity` on maps with BPM changes and
   odd time signatures; timing-point lookup is already local per row.
4. **Performance**: O(rows * keyCount) with small constant windows; suitable for background analysis and
   future real-time gameplay use.

## 12. Known limitations / next ideas

- Chordstream detection assigns single rows inside chord windows to jump/handstream; highly syncopated
  hybrid charts may need per-hand (left/right) decomposition in addition to row windows.
- Trills in one hand while the other hand jumps ("jumpstream trills") currently contribute to chordstream
  scores; a per-hand column-sequence pass would surface them separately as chord-trills.
- Section profile uses equal-time slices; break-aligned or phrase-aligned slicing would be nicer for
  gameplay loops.
- The analysis is not yet persisted to disk; `MapAnalysis.CurrentVersion` exists so a future Realm/JSON
  cache can invalidate old results cleanly.
- Pattern scores are relative exposures, not star-rating difficulty. Difficulty calculation stays a
  separate layer that can consume these features later.
