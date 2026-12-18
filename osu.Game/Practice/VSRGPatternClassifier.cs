using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;

namespace osu.Game.Practice
{
    internal sealed class VSRGPatternSection
    {
        public double StartTimeMs { get; init; }
        public double EndTimeMs { get; init; }
        public double AverageNps { get; init; }
        public double ChordRatio { get; init; }
        public double HoldRatio { get; init; }
        public string DominantPattern { get; init; } = "Mixed";
        public double DominantShare { get; init; }
        public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    }

    internal sealed class VSRGPatternProfile
    {
        public static readonly string[] PatternOrder =
        {
            "Jumpstreams",
            "Streams",
            "Handstreams",
            "Jumps",
            "Hands",
            "Chordjacks",
            "Jacks",
            "Trills",
            "Rolls",
            "Technical",
            "Bracket",
            "Long Notes",
        };

        public IReadOnlyDictionary<string, double> Scores { get; init; } = new Dictionary<string, double>();
        public string DominantPattern { get; init; } = "Streams";
        public string SecondaryPattern { get; init; } = "Streams";
        public double Confidence { get; init; } = 0.5;
        public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
        public IReadOnlyList<VSRGPatternSection> Sections { get; init; } = Array.Empty<VSRGPatternSection>();

        public double AverageChordSize { get; init; }
        public int MaxChordSize { get; init; }
        public int MaxJackRun { get; init; }
        public double RowDensity { get; init; }
        public double TrillRatio { get; init; }
        public double DumpstreamRatio { get; init; }
        public double MinijackRatio { get; init; }
        public double StreamNoteRatio { get; init; }

        public double JumpstreamRatio { get; init; }
        public double StreamRatio { get; init; }
        public double HandstreamRatio { get; init; }
        public double ChordjackRatio { get; init; }
        public double JackRatio { get; init; }
        public double RollRatio { get; init; }
        public double TechnicalRatio { get; init; }
        public double BracketRatio { get; init; }
        public double LongNoteRatio { get; init; }
        public double QuadstreamRatio { get; init; }
        public double OneHandTrillRatio { get; init; }

        public double AverageNps { get; init; }
        public double PeakNps { get; init; }
        public double SustainedNps { get; init; }
        public double BurstNps { get; init; }
        public double AverageRps { get; init; }
        public double PeakRps { get; init; }

        public double HandBalance { get; init; }
        public double ColumnEntropy { get; init; }
        public double AnchorRatio { get; init; }
        public double RowConsistency { get; init; }
        public double SnapComplexity { get; init; }
        public IReadOnlyDictionary<string, double> SnapDistribution { get; init; } = new Dictionary<string, double>();

        public double HoldDurationRatio { get; init; }
        public double LnCoverageRatio { get; init; }
        public double AverageHoldDurationMs { get; init; }
        public int MaxSimultaneousHolds { get; init; }
        public double LnReleaseRate { get; init; }
        public double HybridRatio { get; init; }

        public double SpeedDemand { get; init; }
        public double StaminaDemand { get; init; }
        public double TechnicalDemand { get; init; }
        public double ChordstreamRatio { get; init; }

        // Counted metrics (playable note/chord/pattern occurrences).
        public int TapNoteCount { get; init; }
        public int HoldNoteCount { get; init; }
        public int LongHoldNoteCount { get; init; }
        public int HoldRowCount { get; init; }
        public int SingleRowCount { get; init; }
        public int JumpChordCount { get; init; }
        public int HandChordCount { get; init; }
        public int QuadChordCount { get; init; }
        public int ChordRowCount { get; init; }
        public int PureStreamRunCount { get; init; }
        public int JumpstreamRunCount { get; init; }
        public int HandstreamRunCount { get; init; }
        public int ChordstreamRunCount { get; init; }
        public int ChordjackRunCount { get; init; }
        public int TrillRunCount { get; init; }
        public int RollRunCount { get; init; }
        public int JackRunCount { get; init; }
        public int TechnicalRunCount { get; init; }
        public int StreamFamilyRunCount { get; init; }
        public int StreamFamilyNoteCount { get; init; }
        public double JumpPatternRatio { get; init; }
        public double HandPatternRatio { get; init; }
        public int JumpPatternRunCount { get; init; }
        public int HandPatternRunCount { get; init; }
        public double IrregularSnapRatio { get; init; }
    }

    /// <summary>
    /// Local, deterministic VSRG pattern calculation engine.
    ///
    /// The analysis works only from playable mania hit objects and beatmap timing points. It is deliberately
    /// independent of difficulty calculation and UI code so the same numbers can drive filters, coaching,
    /// recommendations and future live gameplay systems (density curves, stamina drain, section practice).
    ///
    /// Methodology (see docs/PATTERN_CALCULATION.md for the long-form notes):
    ///  1. Notes are clustered into <b>rows</b> (simultaneous chords) with a small tolerance.
    ///  2. Row deltas are interpreted against the local beat length and quantised into snap classes.
    ///  3. Dense runs are segmented and each row receives a primary pattern label:
    ///     chordjack, jumpstream, handstream, jack, trill, roll, stream or technical.
    ///  4. Independent feature extractors measure density, LN pressure, hand balance, anchors, snap variety
    ///     and section-by-section demand.
    ///  5. Exposures are combined with intensity into a normalised 0-100 pattern profile. The labels are
    ///     note-weighted exposures, not a single exclusive classification, so hybrid charts keep a realistic
    ///     pattern mixture.
    /// </summary>
    internal static class VSRGPatternClassifier
    {
        private const int category_jumpstream = 0;
        private const int category_stream = 1;
        private const int category_handstream = 2;
        private const int category_chordjack = 3;
        private const int category_jack = 4;
        private const int category_trill = 5;
        private const int category_roll = 6;
        private const int category_technical = 7;
        private const int category_jump = 8;
        private const int category_hand = 9;

        private static readonly string[] category_pattern_names =
        {
            "Jumpstreams",
            "Streams",
            "Handstreams",
            "Chordjacks",
            "Jacks",
            "Trills",
            "Rolls",
            "Technical",
            "Jumps",
            "Hands",
        };

        private static readonly double[] snap_values =
        {
            1.0,
            0.5,
            1.0 / 3.0,
            0.25,
            1.0 / 6.0,
            0.125,
            1.0 / 12.0,
            1.0 / 16.0,
            1.0 / 24.0,
        };

        private static readonly string[] snap_labels =
        {
            "1/1",
            "1/2",
            "1/3",
            "1/4",
            "1/6",
            "1/8",
            "1/12",
            "1/16",
            "1/24",
        };

        private readonly struct Note
        {
            public readonly double Time;
            public readonly double End;
            public readonly int Column;
            public readonly bool IsHold;

            public Note(double time, double end, int column, bool isHold)
            {
                Time = time;
                End = end;
                Column = column;
                IsHold = isHold;
            }
        }

        private sealed class Row
        {
            public readonly double Time;
            public readonly List<int> Columns = new List<int>();
            public ulong Mask;
            public bool HasHold;
            public int HoldCount;
            public int Size => Columns.Count;

            public Row(double time)
            {
                Time = time;
            }
        }

        private readonly struct DenseRun
        {
            public readonly int Start;
            public readonly int End;

            public DenseRun(int start, int end)
            {
                Start = start;
                End = end;
            }
        }

        public static VSRGPatternProfile? Analyze(IReadOnlyList<HitObject> objects, int keyCount, double bpm, IReadOnlyList<TimingControlPoint>? timingPoints = null)
        {
            var notes = new List<Note>();

            foreach (var hitObject in objects)
            {
                if (hitObject is not IHasColumn hasColumn)
                    continue;

                bool isHold = hitObject is IHasDuration duration && duration.EndTime > hitObject.StartTime + 1;
                double end = hitObject is IHasDuration d ? Math.Max(d.EndTime, hitObject.StartTime) : hitObject.StartTime;
                notes.Add(new Note(hitObject.StartTime, end, hasColumn.Column, isHold));
            }

            if (notes.Count == 0)
                return null;

            notes.Sort((a, b) => a.Time.CompareTo(b.Time));

            int safeKeyCount = Math.Max(1, keyCount);
            double safeBpm = Math.Clamp(bpm > 0 ? bpm : 120, 40, 500);
            double fallbackBeatLength = 60000.0 / safeBpm;

            var orderedTiming = timingPoints?.Where(t => t != null && t.BeatLength > 0).OrderBy(t => t.Time).ToList();
            var timingTimes = orderedTiming?.Select(t => t.Time).ToArray() ?? Array.Empty<double>();
            var timingLengths = orderedTiming?.Select(t => t.BeatLength).ToArray() ?? Array.Empty<double>();

            double beatLengthAt(double time)
            {
                if (orderedTiming == null || orderedTiming.Count == 0)
                    return fallbackBeatLength;

                int index = Array.BinarySearch(timingTimes, time);

                if (index < 0)
                    index = ~index - 1;

                if (index < 0)
                    index = 0;

                double length = timingLengths[Math.Clamp(index, 0, timingLengths.Length - 1)];
                return length > 0 ? length : fallbackBeatLength;
            }

            double denseGapAt(double time) => Math.Clamp(beatLengthAt(time) * 0.78, 95, 340);
            double jackGapAt(double time) => Math.Clamp(beatLengthAt(time) * 0.90, 120, 380);

            // ---------------------------------------------------------------------------------------------
            // 1. Build rows (chords) from the note stream.
            // ---------------------------------------------------------------------------------------------
            var rows = new List<Row>();

            foreach (var note in notes)
            {
                Row? current = rows.Count > 0 ? rows[^1] : null;

                if (current == null || note.Time - current.Time > 2.5)
                {
                    current = new Row(note.Time);
                    rows.Add(current);
                }

                if (!current.Columns.Contains(note.Column))
                {
                    current.Columns.Add(note.Column);

                    if (note.Column >= 0 && note.Column < 63)
                        current.Mask |= 1UL << note.Column;

                    if (note.IsHold)
                    {
                        current.HoldCount++;
                        current.HasHold = true;
                    }
                }
            }

            foreach (var row in rows)
                row.Columns.Sort();

            int totalRows = rows.Count;
            int totalNotes = notes.Count;
            int holdNotes = notes.Count(n => n.IsHold);
            int tapNotes = totalNotes - holdNotes;

            double startTime = notes[0].Time;
            double endTime = notes.Max(n => n.End);
            double durationMs = Math.Max(1000, endTime - startTime);
            double durationSeconds = durationMs / 1000.0;

            // ---------------------------------------------------------------------------------------------
            // 2. Per-row timing / snap information.
            // ---------------------------------------------------------------------------------------------
            var rowDelta = new double[totalRows];
            var rowDense = new bool[totalRows];
            var rowJackGap = new bool[totalRows];
            var rowSnapIndex = new int[totalRows];
            var rowBeats = new double[totalRows];
            var snapCounts = new Dictionary<string, int>();

            rowSnapIndex[0] = -1;

            for (int i = 1; i < totalRows; i++)
            {
                double delta = rows[i].Time - rows[i - 1].Time;
                rowDelta[i] = delta;

                double localBeat = beatLengthAt(rows[i - 1].Time);
                double beats = localBeat > 0 ? delta / localBeat : 0;
                rowBeats[i] = beats;

                rowDense[i] = delta <= denseGapAt(rows[i - 1].Time);
                rowJackGap[i] = delta <= jackGapAt(rows[i - 1].Time);

                int bestSnap = -1;
                double bestError = double.MaxValue;

                for (int s = 0; s < snap_values.Length; s++)
                {
                    double error = Math.Abs(beats - snap_values[s]);

                    if (error < bestError)
                    {
                        bestError = error;
                        bestSnap = s;
                    }
                }

                if (bestSnap >= 0 && bestError <= Math.Max(0.004, snap_values[bestSnap] * 0.22))
                {
                    rowSnapIndex[i] = bestSnap;
                    string label = snap_labels[bestSnap];
                    snapCounts[label] = snapCounts.TryGetValue(label, out int count) ? count + 1 : 1;
                }
                else
                {
                    rowSnapIndex[i] = -1;
                    snapCounts["irregular"] = snapCounts.TryGetValue("irregular", out int count) ? count + 1 : 1;
                }
            }

            // Dense runs: contiguous rows connected by cadence-sized gaps.
            var runs = new List<DenseRun>();
            int runStartIndex = 0;

            for (int i = 1; i <= totalRows; i++)
            {
                if (i == totalRows || !rowDense[i])
                {
                    runs.Add(new DenseRun(runStartIndex, i - 1));
                    runStartIndex = i;
                }
            }

            var rowInDenseRun = new bool[totalRows];
            var runIndexForRow = new int[totalRows];

            for (int r = 0; r < runs.Count; r++)
            {
                for (int i = runs[r].Start; i <= runs[r].End; i++)
                {
                    rowInDenseRun[i] = runs[r].End > runs[r].Start;
                    runIndexForRow[i] = r;
                }
            }

            int[] category = Enumerable.Repeat(-1, totalRows).ToArray();

            // ---------------------------------------------------------------------------------------------
            // 3. Chordjack detection (repeated chords with meaningful finger overlap).
            // ---------------------------------------------------------------------------------------------
            double chordjackNotes = 0;
            double chordjackJumpNotes = 0;
            double chordjackHandNotes = 0;
            double chordjackQuadNotes = 0;
            int chordjackQuadRows = 0;
            int chordjackRows = 0;
            int chordjackMaxRun = 0;

            foreach (var run in runs)
            {
                if (run.End - run.Start + 1 < 3)
                    continue;

                int i = run.Start;

                while (i <= run.End)
                {
                    if (rows[i].Size < 2)
                    {
                        i++;
                        continue;
                    }

                    int j = i;

                    while (j + 1 <= run.End && rows[j + 1].Size >= 2 && rowJackGap[j + 1])
                        j++;

                    int length = j - i + 1;

                    if (length >= 3)
                    {
                        double overlapSum = 0;
                        int overlapPairs = 0;

                        for (int k = i + 1; k <= j; k++)
                        {
                            int shared = popCount(rows[k].Mask & rows[k - 1].Mask);
                            int minSize = Math.Min(rows[k - 1].Size, rows[k].Size);
                            overlapSum += minSize > 0 ? shared / (double)minSize : 0;
                            overlapPairs++;
                        }

                        double averageOverlap = overlapPairs > 0 ? overlapSum / overlapPairs : 0;

                        int maxColumnFrequency = 0;
                        for (int col = 0; col < safeKeyCount; col++)
                        {
                            int freq = 0;
                            for (int k = i; k <= j; k++)
                            {
                                if ((rows[k].Mask & (1UL << col)) != 0)
                                    freq++;
                            }

                            if (freq > maxColumnFrequency)
                                maxColumnFrequency = freq;
                        }

                        double anchorFrequency = maxColumnFrequency / (double)length;
                        bool looksLikeChordjack = averageOverlap >= 0.45 || (anchorFrequency >= 0.75 && averageOverlap >= 0.25);

                        if (looksLikeChordjack)
                        {
                            chordjackMaxRun = Math.Max(chordjackMaxRun, length);

                            for (int k = i; k <= j; k++)
                            {
                                category[k] = category_chordjack;
                                chordjackNotes += rows[k].Size;
                                chordjackRows++;

                                if (rows[k].Size == 2)
                                    chordjackJumpNotes += rows[k].Size;
                                else if (rows[k].Size == 3)
                                    chordjackHandNotes += rows[k].Size;
                                else if (rows[k].Size >= 4)
                                {
                                    chordjackQuadNotes += rows[k].Size;
                                    chordjackQuadRows++;
                                }
                            }

                            i = j + 1;
                            continue;
                        }
                    }

                    i++;
                }
            }

            // ---------------------------------------------------------------------------------------------
            // 4. Local-window classification: chordstreams, technical sections and rhythm regularity.
            // ---------------------------------------------------------------------------------------------
            const int window_radius = 3;

            double irregularDenseNotes = 0;
            double irregularSingleNotes = 0;
            double quadStreamNotes = 0;

            for (int r = 0; r < runs.Count; r++)
            {
                var run = runs[r];

                if (run.End - run.Start + 1 < 3)
                    continue;

                for (int i = run.Start; i <= run.End; i++)
                {
                    if (category[i] == category_chordjack)
                        continue;

                    int wStart = Math.Max(run.Start, i - window_radius);
                    int wEnd = Math.Min(run.End, i + window_radius);
                    int wCount = wEnd - wStart + 1;

                    if (wCount < 3)
                        continue;

                    int chords = 0;
                    int jumps = 0;
                    int hands = 0;
                    int quads = 0;

                    for (int k = wStart; k <= wEnd; k++)
                    {
                        int size = rows[k].Size;

                        if (size >= 2)
                        {
                            chords++;

                            if (size == 2)
                                jumps++;
                            else if (size == 3)
                                hands++;
                            else
                                quads++;
                        }
                    }

                    double chordFraction = chords / (double)wCount;

                    var deltas = new List<double>(wCount);

                    for (int k = wStart + 1; k <= wEnd; k++)
                    {
                        if (rowDense[k])
                            deltas.Add(rowDelta[k]);
                    }

                    bool regular = false;
                    double cv = 1;

                    if (deltas.Count >= 2)
                    {
                        double mean = deltas.Average();
                        double variance = deltas.Average(v => (v - mean) * (v - mean));
                        cv = mean > 0 ? Math.Sqrt(variance) / mean : 1;

                        // Snap consistency: most intervals in the window land on the same snap class.
                        var snapFreq = new Dictionary<int, int>();

                        for (int k = wStart + 1; k <= wEnd; k++)
                        {
                            if (!rowDense[k])
                                continue;

                            int snap = rowSnapIndex[k];
                            snapFreq[snap] = snapFreq.TryGetValue(snap, out int c) ? c + 1 : 1;
                        }

                        double totalLinks = snapFreq.Values.Sum();
                        int dominantSnap = snapFreq.OrderByDescending(pair => pair.Value).First().Key;
                        double snapConsistency = totalLinks > 0 ? snapFreq[dominantSnap] / totalLinks : 0;

                        regular = dominantSnap >= 0 ? (cv <= 0.30 || snapConsistency >= 0.72) && snapConsistency >= 0.55 : cv <= 0.22;
                    }
                    else if (deltas.Count == 1)
                    {
                        regular = rowSnapIndex[wStart + 1] >= 0;
                    }

                    if (chordFraction >= 0.25 && chords >= 2 && regular)
                    {
                        double jumpOfChords = jumps / (double)chords;
                        double heavyOfChords = (hands + quads) / (double)chords;

                        bool handHeavy = heavyOfChords >= 0.50
                                         || (heavyOfChords >= 0.30 && (hands + quads) > jumps)
                                         || (quads > 0 && heavyOfChords >= 0.25);

                        if (handHeavy)
                        {
                            category[i] = category_handstream;

                            if (quads > 0)
                                quadStreamNotes += rows[i].Size;
                        }
                        else if (jumpOfChords >= 0.40 || jumps >= hands + quads)
                        {
                            category[i] = category_jumpstream;
                        }
                        else
                        {
                            category[i] = category_handstream;
                        }
                    }
                    else if (!regular)
                    {
                        irregularDenseNotes += rows[i].Size;

                        if (rows[i].Size == 1)
                        {
                            category[i] = category_technical;

                            if (chordFraction < 0.25)
                                irregularSingleNotes += rows[i].Size;
                        }
                        else if (rows[i].Size == 2)
                        {
                            category[i] = category_jump;
                        }
                        else
                        {
                            category[i] = category_hand;
                        }
                    }
                }
            }

            // ---------------------------------------------------------------------------------------------
            // 5. Single-note pattern detection (trills, rolls, jacks, pure streams).
            // ---------------------------------------------------------------------------------------------
            double trillNotes = 0;
            double oneHandTrillNotes = 0;
            double rollNotes = 0;
            double wrapRollNotes = 0;
            double monotonicRollNotes = 0;
            double jackPatternNotes = 0;

            foreach (var run in runs)
            {
                int start = run.Start;
                int end = run.End;

                if (end - start + 1 < 2)
                    continue;

                // Single-note candidates in this dense run: rows not already claimed by chord patterns.
                // Split where a row is a chord or already assigned to chordjack/technical.
                int index = start;

                while (index <= end)
                {
                    if (rows[index].Size != 1 || category[index] != -1)
                    {
                        index++;
                        continue;
                    }

                    int segStart = index;

                    while (index + 1 <= end && rows[index + 1].Size == 1 && category[index + 1] == -1 && rowDense[index + 1])
                        index++;

                    int segEnd = index;
                    int segLength = segEnd - segStart + 1;

                    if (segLength >= 4)
                    {
                        int[] seq = new int[segLength];
                        double[] segDelta = new double[segLength];

                        for (int k = 0; k < segLength; k++)
                        {
                            seq[k] = rows[segStart + k].Columns[0];
                            segDelta[k] = segStart + k > 0 ? rowDelta[segStart + k] : 0;
                        }

                        int[] segCategory = Enumerable.Repeat(-1, segLength).ToArray();

                        // Trills: strict alternation between two columns.
                        int p = 0;

                        while (p < segLength - 1)
                        {
                            int a = seq[p];
                            int b = seq[p + 1];

                            if (a == b)
                            {
                                p++;
                                continue;
                            }

                            int q = p + 1;

                            while (q + 1 < segLength)
                            {
                                int expected = seq[q] == a ? b : a;

                                if ((seq[q] != a && seq[q] != b) || seq[q + 1] != expected)
                                    break;

                                q++;
                            }

                            int length = q - p + 1;

                            if (length >= 4)
                            {
                                for (int k = p; k <= q; k++)
                                    segCategory[k] = category_trill;

                                trillNotes += length;

                                if (Math.Abs(a - b) <= 1)
                                    oneHandTrillNotes += length;

                                p = q + 1;
                            }
                            else
                            {
                                p++;
                            }
                        }

                        // Rolls / staircases: consistent movement (+1/-1 with wrap, or a monotonic step).
                        p = 0;

                        while (p < segLength - 1)
                        {
                            if (segCategory[p] != -1)
                            {
                                p++;
                                continue;
                            }

                            int step = rollStep(seq[p], seq[p + 1], safeKeyCount);

                            if (step == 0)
                            {
                                p++;
                                continue;
                            }

                            int q = p + 1;

                            while (q + 1 < segLength && segCategory[q] == -1 && rollStep(seq[q], seq[q + 1], safeKeyCount) == step)
                                q++;

                            int length = q - p + 1;

                            if (length >= 4)
                            {
                                for (int k = p; k <= q; k++)
                                {
                                    if (segCategory[k] == -1)
                                        segCategory[k] = category_roll;
                                }

                                rollNotes += length;

                                if (Math.Abs(step) == 100)
                                    wrapRollNotes += length;
                                else
                                    monotonicRollNotes += length;

                                p = q + 1;
                            }
                            else
                            {
                                p++;
                            }
                        }

                        // Jacks: repeated single notes in the same column; consecutive duplicates
                        // become minijacks (2-3) or long jacks (4+).
                        p = 0;

                        while (p < segLength)
                        {
                            if (segCategory[p] != -1)
                            {
                                p++;
                                continue;
                            }

                            int q = p;

                            while (q + 1 < segLength && segCategory[q + 1] == -1 && seq[q + 1] == seq[q] && rowJackGap[segStart + q + 1])
                                q++;

                            int length = q - p + 1;

                            if (length >= 2)
                            {
                                for (int k = p; k <= q; k++)
                                    segCategory[k] = category_jack;

                                jackPatternNotes += length;
                                p = q + 1;
                            }
                            else
                            {
                                p++;
                            }
                        }

                        // Anything left in this dense single run is a pure stream.
                        p = 0;

                        while (p < segLength)
                        {
                            if (segCategory[p] != -1)
                            {
                                p++;
                                continue;
                            }

                            int q = p;

                            while (q + 1 < segLength && segCategory[q + 1] == -1)
                                q++;

                            int length = q - p + 1;

                            // Prefer sub-runs of at least 4 single notes as a clean stream; shorter leftovers are ignored.
                            if (length >= 4)
                            {
                                for (int k = p; k <= q; k++)
                                    segCategory[k] = category_stream;
                            }

                            p = q + 1;
                        }

                        for (int k = 0; k < segLength; k++)
                        {
                            if (segCategory[k] != -1)
                                category[segStart + k] = segCategory[k];
                        }
                    }
                    else if (segLength >= 2)
                    {
                        // Very short dense single runs still register as minijacks when a column repeats.
                        for (int k = 0; k < segLength - 1; k++)
                        {
                            if (rows[segStart + k].Columns[0] == rows[segStart + k + 1].Columns[0] && rowJackGap[segStart + k + 1])
                            {
                                category[segStart + k] = category_jack;
                                category[segStart + k + 1] = category_jack;
                                jackPatternNotes += 2;
                            }
                        }
                    }

                    index++;
                }
            }

            // Note: segCategory overlap safety - rows can be touched by multiple detectors only inside the
            // same run; category is set only once for single runs. For overlapping trill/roll checks above,
            // the later stream/jack pass guards on segCategory == -1.

            // Sparse or non-stream chords outside continuous stream runs are counted as
            // standalone jump (2 notes) or hand (3+ notes) patterns rather than falling into Technical.
            for (int i = 0; i < totalRows; i++)
            {
                if (category[i] != -1)
                    continue;

                if (rows[i].Size == 2)
                    category[i] = category_jump;
                else if (rows[i].Size >= 3)
                    category[i] = category_hand;
            }

            // ---------------------------------------------------------------------------------------------
            // 6. Aggregate pattern exposures from the row labels.
            // ---------------------------------------------------------------------------------------------
            double jumpNotes = 0;
            double streamNotes = 0;
            double handNotes = 0;
            double technicalNotes = 0;
            double jumpPatternNotes = 0;
            double handPatternNotes = 0;

            int maxChordSize = rows.Max(r => r.Size);

            int singleRowCount = rows.Count(r => r.Size == 1);
            int jumpChordCount = rows.Count(r => r.Size == 2);
            int handChordCount = rows.Count(r => r.Size == 3);
            int quadChordCount = rows.Count(r => r.Size >= 4);
            int chordRowCount = totalRows - singleRowCount;

            int countCategoryRuns(int categoryId, int minLength = 2)
            {
                int count = 0;
                int length = 0;

                for (int i = 0; i < totalRows; i++)
                {
                    if (category[i] == categoryId)
                    {
                        length++;
                        continue;
                    }

                    if (length >= minLength)
                        count++;

                    length = 0;
                }

                if (length >= minLength)
                    count++;

                return count;
            }

            int pureStreamRunCount = countCategoryRuns(category_stream);
            int jumpstreamRunCount = countCategoryRuns(category_jumpstream);
            int handstreamRunCount = countCategoryRuns(category_handstream);
            int chordstreamRunCount = jumpstreamRunCount + handstreamRunCount;
            int chordjackRunCount = countCategoryRuns(category_chordjack);
            int trillRunCount = countCategoryRuns(category_trill);
            int rollRunCount = countCategoryRuns(category_roll);
            int jackRunCount = countCategoryRuns(category_jack);
            int technicalRunCount = countCategoryRuns(category_technical);
            int jumpPatternRunCount = countCategoryRuns(category_jump);
            int handPatternRunCount = countCategoryRuns(category_hand);
            int streamFamilyRunCount = pureStreamRunCount + jumpstreamRunCount + handstreamRunCount + trillRunCount + rollRunCount;
            int streamFamilyNoteCount = (int)Math.Round(jumpNotes + streamNotes + handNotes + trillNotes + rollNotes + jackPatternNotes);

            for (int i = 0; i < totalRows; i++)
            {
                switch (category[i])
                {
                    case category_jumpstream:
                        jumpNotes += rows[i].Size;
                        break;

                    case category_stream:
                        streamNotes += rows[i].Size;
                        break;

                    case category_handstream:
                        handNotes += rows[i].Size;
                        break;

                    case category_technical:
                        technicalNotes += rows[i].Size;
                        break;

                    case category_jump:
                        jumpPatternNotes += rows[i].Size;
                        break;

                    case category_hand:
                        handPatternNotes += rows[i].Size;
                        break;
                }
            }

            double jumpShare = jumpNotes / totalNotes;
            double streamShare = streamNotes / totalNotes;
            double handShare = handNotes / totalNotes;
            double chordjackShare = chordjackNotes / totalNotes;
            double jackShare = jackPatternNotes / totalNotes;
            double trillShare = trillNotes / totalNotes;
            double rollShare = rollNotes / totalNotes;
            double technicalShare = technicalNotes / totalNotes;
            double jumpPatternShare = jumpPatternNotes / totalNotes;
            double handPatternShare = handPatternNotes / totalNotes;
            double chordstreamShare = jumpShare + handShare;

            // ---------------------------------------------------------------------------------------------
            // 7. Single-note jack statistics (consecutive rows in the same column).
            // ---------------------------------------------------------------------------------------------
            int maxJackRun = 1;
            int minijackNotes = 0;
            int longJackNotes = 0;

            void finishLaneRun(int length)
            {
                if (length < 2)
                    return;

                if (length > maxJackRun)
                    maxJackRun = length;

                if (length <= 3)
                    minijackNotes += length;
                else
                    longJackNotes += length;
            }

            int laneRunLength = 0;

            for (int i = 0; i < totalRows; i++)
            {
                bool sameSingleJack = i > 0
                                      && rows[i].Size == 1
                                      && rows[i - 1].Size == 1
                                      && rowJackGap[i]
                                      && rows[i].Columns[0] == rows[i - 1].Columns[0];

                if (rows[i].Size == 1)
                {
                    if (sameSingleJack)
                        laneRunLength++;
                    else
                    {
                        finishLaneRun(laneRunLength);
                        laneRunLength = 1;
                    }
                }
                else
                {
                    finishLaneRun(laneRunLength);
                    laneRunLength = 0;
                }
            }

            finishLaneRun(laneRunLength);

            double minijackShare = minijackNotes / totalNotes;
            double longJackShare = longJackNotes / totalNotes;

            // ---------------------------------------------------------------------------------------------
            // 8. Density / speed metrics.
            // ---------------------------------------------------------------------------------------------
            double maxNotesInWindow(double windowMs)
            {
                int endPtr = 0;
                int max = 0;

                for (int i = 0; i < notes.Count; i++)
                {
                    if (endPtr < i)
                        endPtr = i;

                    while (endPtr < notes.Count && notes[endPtr].Time < notes[i].Time + windowMs)
                        endPtr++;

                    int count = endPtr - i;

                    if (count > max)
                        max = count;
                }

                return max;
            }

            int maxRowsInWindow(double windowMs)
            {
                int endPtr = 0;
                int max = 0;

                for (int i = 0; i < totalRows; i++)
                {
                    if (endPtr < i)
                        endPtr = i;

                    while (endPtr < totalRows && rows[endPtr].Time < rows[i].Time + windowMs)
                        endPtr++;

                    int count = endPtr - i;

                    if (count > max)
                        max = count;
                }

                return max;
            }

            double averageNps = totalNotes / durationSeconds;
            double peakNps = maxNotesInWindow(1000);
            double burstNps = maxNotesInWindow(500) / 0.5;
            double averageRps = totalRows / durationSeconds;
            double peakRps = maxRowsInWindow(1000);

            // Sustained speed: average of the top 10% of 3-second windows sampled from each note.
            double sustainedNps = averageNps;

            if (notes.Count >= 8)
            {
                var windowRates = new List<double>();
                int endPtr = 0;

                for (int i = 0; i < notes.Count; i++)
                {
                    if (endPtr < i)
                        endPtr = i;

                    while (endPtr < notes.Count && notes[endPtr].Time < notes[i].Time + 3000)
                        endPtr++;

                    windowRates.Add((endPtr - i) / 3.0);
                }

                windowRates.Sort();
                int take = Math.Max(1, (int)Math.Ceiling(windowRates.Count * 0.10));
                sustainedNps = windowRates.Skip(Math.Max(0, windowRates.Count - take)).Average();
            }

            double densityNorm = Math.Clamp(averageNps / 11.0, 0, 1);
            double peakNorm = Math.Clamp(peakNps / 16.0, 0, 1);
            double intensity = Math.Clamp(densityNorm * 0.55 + peakNorm * 0.45, 0, 1);

            // ---------------------------------------------------------------------------------------------
            // 9. Snap / rhythm profile.
            // ---------------------------------------------------------------------------------------------
            int totalSnapIntervals = snapCounts.Values.Sum();
            double irregularShare = totalSnapIntervals > 0 && snapCounts.TryGetValue("irregular", out int irregularCount)
                ? irregularCount / (double)totalSnapIntervals
                : 0;

            var snapDistribution = new Dictionary<string, double>();

            foreach (var pair in snapCounts)
            {
                snapDistribution[pair.Key] = totalSnapIntervals > 0 ? pair.Value / (double)totalSnapIntervals : 0;
            }

            double snapEntropy = 0;

            foreach (var pair in snapCounts)
            {
                if (pair.Value <= 0 || totalSnapIntervals <= 0)
                    continue;

                double p = pair.Value / (double)totalSnapIntervals;
                snapEntropy -= p * Math.Log(p);
            }

            double snapVariety = snapCounts.Count > 1 ? snapEntropy / Math.Log(snapCounts.Count) : 0;
            double snapComplexity = Math.Clamp(snapVariety * 0.55 + irregularShare * 0.75, 0, 1);

            // Row consistency: how regular consecutive dense rows are across the whole chart.
            var denseDeltas = new List<double>();

            for (int i = 1; i < totalRows; i++)
            {
                if (rowDense[i])
                    denseDeltas.Add(rowDelta[i]);
            }

            double rowConsistency = 1;

            if (denseDeltas.Count >= 2)
            {
                double mean = denseDeltas.Average();
                double variance = denseDeltas.Average(v => (v - mean) * (v - mean));
                double cv = mean > 0 ? Math.Sqrt(variance) / mean : 1;
                rowConsistency = Math.Clamp(1 - cv, 0, 1);
            }

            // ---------------------------------------------------------------------------------------------
            // 10. Hand balance, column entropy, anchors and bracket exposure.
            // ---------------------------------------------------------------------------------------------
            int[] columnCounts = new int[Math.Max(safeKeyCount, 1)];
            double leftWeight = 0;
            double rightWeight = 0;
            double center = (safeKeyCount - 1) / 2.0;

            foreach (var note in notes)
            {
                if (note.Column >= 0 && note.Column < columnCounts.Length)
                    columnCounts[note.Column]++;

                if (note.Column < center)
                    leftWeight += 1;
                else if (note.Column > center)
                    rightWeight += 1;
                else
                {
                    leftWeight += 0.5;
                    rightWeight += 0.5;
                }
            }

            double handBalance = leftWeight + rightWeight > 0 ? Math.Abs(leftWeight - rightWeight) / (leftWeight + rightWeight) : 0;

            double columnEntropy = 0;

            if (safeKeyCount > 1 && totalNotes > 0)
            {
                foreach (int c in columnCounts)
                {
                    if (c <= 0)
                        continue;

                    double p = c / (double)totalNotes;
                    columnEntropy -= p * Math.Log(p);
                }

                columnEntropy = Math.Clamp(columnEntropy / Math.Log(safeKeyCount), 0, 1);
            }

            double anchoredNotes = 0;

            foreach (var run in runs)
            {
                if (run.End - run.Start + 1 < 3)
                    continue;

                for (int i = run.Start; i <= run.End; i++)
                {
                    int wStart = Math.Max(run.Start, i - window_radius);
                    int wEnd = Math.Min(run.End, i + window_radius);
                    int wCount = wEnd - wStart + 1;

                    if (wCount < 3)
                        continue;

                    int bestFrequency = 0;

                    for (int col = 0; col < safeKeyCount; col++)
                    {
                        int frequency = 0;

                        for (int k = wStart; k <= wEnd; k++)
                        {
                            if ((rows[k].Mask & (1UL << col)) != 0)
                                frequency++;
                        }

                        if (frequency > bestFrequency)
                            bestFrequency = frequency;
                    }

                    if (bestFrequency / (double)wCount >= 0.68)
                        anchoredNotes += rows[i].Size;
                }
            }

            double anchorRatio = anchoredNotes / totalNotes;

            double bracketNotes = 0;

            if (safeKeyCount >= 7)
            {
                ulong leftZone = 0b11UL;
                ulong rightZone = 0b11UL << (safeKeyCount - 2);

                for (int i = 0; i < totalRows; i++)
                {
                    if (!rowInDenseRun[i] || rows[i].Size < 2)
                        continue;

                    ulong mask = rows[i].Mask;
                    bool leftPair = (mask & leftZone) == leftZone;
                    bool rightPair = (mask & rightZone) == rightZone;
                    bool cross = (mask & leftZone) != 0 && (mask & rightZone) != 0;

                    if (leftPair || rightPair || cross)
                        bracketNotes += rows[i].Size;
                }
            }

            double bracketShare = keyCountForShare(bracketNotes, totalNotes);

            // ---------------------------------------------------------------------------------------------
            // 11. Long-note profile.
            // ---------------------------------------------------------------------------------------------
            double holdRatio = holdNotes / (double)totalNotes;
            double tapRatio = tapNotes / (double)totalNotes;

            double totalHoldDuration = 0;
            int maxSimultaneousHolds = 0;
            var holdEvents = new List<(double time, int delta)>();
            var holdIntervals = new List<(double start, double end)>();

            foreach (var note in notes)
            {
                if (!note.IsHold)
                    continue;

                totalHoldDuration += Math.Max(0, note.End - note.Time);
                holdEvents.Add((note.Time, 1));
                holdEvents.Add((note.End, -1));
                holdIntervals.Add((note.Time, note.End));
            }

            double lnCoverageMs = 0;

            if (holdEvents.Count > 0)
            {
                holdEvents.Sort((a, b) =>
                {
                    int cmp = a.time.CompareTo(b.time);
                    return cmp != 0 ? cmp : a.delta.CompareTo(b.delta); // ends before starts at equal timestamps
                });

                int active = 0;
                double previousTime = holdEvents[0].time;
                int eventIndex = 0;

                while (eventIndex < holdEvents.Count)
                {
                    double currentTime = holdEvents[eventIndex].time;

                    if (active > 0)
                        lnCoverageMs += Math.Max(0, currentTime - previousTime);

                    while (eventIndex < holdEvents.Count && Math.Abs(holdEvents[eventIndex].time - currentTime) < 0.001)
                    {
                        active += holdEvents[eventIndex].delta;
                        eventIndex++;
                    }

                    if (active > maxSimultaneousHolds)
                        maxSimultaneousHolds = active;

                    previousTime = currentTime;
                }
            }

            double lnCoverageRatio = Math.Clamp(lnCoverageMs / durationMs, 0, 1);
            double averageHoldDurationMs = holdNotes > 0 ? totalHoldDuration / holdNotes : 0;
            double lnReleaseRate = holdNotes / durationSeconds;

            // Taps that happen while a hold is active (hybrid LN pressure).
            double tapsWhileHolding = 0;

            if (tapNotes > 0 && holdIntervals.Count > 0)
            {
                holdIntervals.Sort((a, b) => a.start.CompareTo(b.start));
                int holdIndex = 0;

                foreach (var note in notes)
                {
                    if (note.IsHold)
                        continue;

                    while (holdIndex < holdIntervals.Count && holdIntervals[holdIndex].end <= note.Time)
                        holdIndex++;

                    int probe = holdIndex;
                    bool covered = false;

                    while (probe < holdIntervals.Count && holdIntervals[probe].start <= note.Time)
                    {
                        if (holdIntervals[probe].start <= note.Time && holdIntervals[probe].end > note.Time)
                        {
                            covered = true;
                            break;
                        }

                        probe++;
                    }

                    if (covered)
                        tapsWhileHolding++;
                }
            }

            double hybridRatio = tapNotes > 0 ? tapsWhileHolding / tapNotes : 0;

            // ---------------------------------------------------------------------------------------------
            // 12. Pattern scores (exposure x intensity, then normalised to 100).
            // ---------------------------------------------------------------------------------------------
            double lnRaw = holdRatio * 0.55
                           + lnCoverageRatio * 0.50
                           + hybridRatio * 0.15
                           + Math.Min(0.08, maxSimultaneousHolds / 8.0 * 0.08)
                           + (lnReleaseRate >= 2.0 && holdRatio > 0.08 ? 0.03 : 0);

            if (holdNotes == 0)
                lnRaw = 0;

            double jumpRaw = jumpShare * (1.20 + 0.70 * intensity);
            double streamRaw = streamShare * (1.15 + 0.85 * intensity);
            double handRaw = handShare * (1.35 + 0.75 * intensity);
            double jumpPatternRaw = jumpPatternShare * (1.10 + 0.55 * intensity);
            double handPatternRaw = handPatternShare * (1.20 + 0.65 * intensity);
            double chordjackRaw = chordjackShare * (1.50 + 0.60 * intensity);
            double jackRaw = jackShare * (1.35 + 0.60 * intensity) + minijackShare * 0.35 + longJackShare * 0.25;
            double trillRaw = trillShare * (1.25 + 0.60 * intensity);
            double rollRaw = rollShare * (1.15 + 0.60 * intensity);
            double technicalRaw = technicalShare * 1.45
                                  + snapComplexity * 0.28
                                  + irregularSingleNotes / totalNotes * 0.75
                                  + (minijackShare > 0.04 && trillShare > 0.04 ? 0.10 : 0);
            double bracketRaw = safeKeyCount >= 7 ? bracketShare * (0.75 + 0.85 * intensity) : 0;

            var raw = new Dictionary<string, double>
            {
                ["Jumpstreams"] = Math.Max(0, jumpRaw),
                ["Streams"] = Math.Max(0, streamRaw),
                ["Handstreams"] = Math.Max(0, handRaw),
                ["Jumps"] = Math.Max(0, jumpPatternRaw),
                ["Hands"] = Math.Max(0, handPatternRaw),
                ["Chordjacks"] = Math.Max(0, chordjackRaw),
                ["Jacks"] = Math.Max(0, jackRaw),
                ["Trills"] = Math.Max(0, trillRaw),
                ["Rolls"] = Math.Max(0, rollRaw),
                ["Technical"] = Math.Max(0, technicalRaw),
                ["Bracket"] = Math.Max(0, bracketRaw),
                ["Long Notes"] = Math.Max(0, lnRaw),
            };

            double totalRaw = raw.Values.Sum();

            if (totalRaw <= 0.0001)
            {
                raw["Streams"] = 1;
                totalRaw = 1;
            }

            var scores = raw.ToDictionary(pair => pair.Key, pair => pair.Value / totalRaw * 100.0);
            var orderedScores = VSRGPatternProfile.PatternOrder
                                .Select(name => (name, score: scores.TryGetValue(name, out double value) ? value : 0))
                                .OrderByDescending(pair => pair.score)
                                .ThenBy(pair => Array.IndexOf(VSRGPatternProfile.PatternOrder, pair.name))
                                .ToList();

            string dominant = orderedScores[0].name;
            string secondary = orderedScores[1].name;
            double confidence = orderedScores[0].score + orderedScores[1].score > 0
                ? orderedScores[0].score / (orderedScores[0].score + orderedScores[1].score)
                : 0.5;

            // ---------------------------------------------------------------------------------------------
            // 13. Tags.
            // ---------------------------------------------------------------------------------------------
            var tags = new List<string>();

            if (chordjackShare >= 0.08)
            {
                double chordjackAverageSize = chordjackRows > 0 ? chordjackNotes / chordjackRows : 0;

                if (chordjackAverageSize >= 2.5 || chordjackHandNotes > chordjackJumpNotes * 0.4)
                    tags.Add("Handjack");
                else
                    tags.Add("Jumpjack");

                if (chordjackQuadRows > 0 && chordjackQuadNotes / totalNotes >= 0.05)
                    tags.Add("Quadjack");
            }

            if (jumpShare >= 0.05)
                tags.Add(intensity >= 0.62 ? "Dense Jumpstream" : "Light Jumpstream");

            if (handShare >= 0.04)
                tags.Add(intensity >= 0.62 ? "Dense Handstream" : "Light Handstream");

            if (jumpPatternShare >= 0.05)
                tags.Add("Jump Chords");

            if (handPatternShare >= 0.04)
                tags.Add("Hand Chords");

            if (quadStreamNotes / totalNotes >= 0.01 || (maxChordSize >= 4 && chordstreamShare > 0.1))
                tags.Add("Quadstream");

            if (jackShare >= 0.04 || minijackShare >= 0.05)
                tags.Add(maxJackRun >= 4 ? "Long Jack" : "Minijack");

            if (trillShare >= 0.05)
            {
                tags.Add("Trills");

                if (oneHandTrillNotes >= trillNotes * 0.6 && trillNotes > 0)
                    tags.Add("One-hand Trill");
            }

            if (rollShare >= 0.05)
                tags.Add(monotonicRollNotes >= wrapRollNotes ? "Staircase" : "Rolls");

            if (irregularSingleNotes / totalNotes >= 0.06)
                tags.Add("Dumpstream");

            if (technicalShare >= 0.08 || (technicalShare >= 0.03 && snapComplexity >= 0.50))
                tags.Add("Technical");

            if (safeKeyCount >= 7 && bracketShare >= 0.25)
                tags.Add("Bracket");

            if (holdRatio > 0.35 && tapRatio <= 0.12)
                tags.Add("Long Notes");
            else if (holdRatio > 0.06 && tapRatio > 0.08)
                tags.Add("Hybrid LN");

            if (holdNotes > 0 && lnCoverageRatio >= 0.5)
                tags.Add("LN Density");

            if (holdNotes > 0 && holdRatio > 0.08 && lnReleaseRate >= 2.0)
                tags.Add("LN Releases");

            if (intensity >= 0.70)
                tags.Add("High Density");

            if (staminaDemandFrom(sustainedNps, averageNps, intensity) >= 0.60)
                tags.Add("Stamina");

            if (anchorRatio >= 0.55)
                tags.Add("Anchors");

            if (handBalance >= 0.32)
                tags.Add(leftWeight > rightWeight ? "Left-Hand Heavy" : "Right-Hand Heavy");

            if (orderTagPriority(tags).Count == 0)
                tags.Add("Light");

            tags = tags.Distinct().OrderBy(tagPriority).Take(5).ToList();

            // ---------------------------------------------------------------------------------------------
            // 14. Section profile (time slices for coaching, recommendations and future live gameplay).
            // ---------------------------------------------------------------------------------------------
            int sectionCount = Math.Clamp((int)Math.Ceiling(durationSeconds / 10.0), 1, 32);
            double sectionMs = durationMs / sectionCount;
            var sectionNotes = new int[sectionCount];
            var sectionRows = new int[sectionCount];
            var sectionChords = new int[sectionCount];
            var sectionHolds = new int[sectionCount];
            var sectionWeights = new Dictionary<string, double>[sectionCount];

            for (int s = 0; s < sectionCount; s++)
                sectionWeights[s] = new Dictionary<string, double>();

            int sectionOf(double time) => Math.Clamp((int)((time - startTime) / sectionMs), 0, sectionCount - 1);

            foreach (var note in notes)
            {
                int sec = sectionOf(note.Time);
                sectionNotes[sec]++;

                if (note.IsHold)
                    sectionHolds[sec]++;
            }

            for (int i = 0; i < totalRows; i++)
            {
                int sec = sectionOf(rows[i].Time);
                sectionRows[sec]++;

                if (rows[i].Size >= 2)
                    sectionChords[sec]++;

                if (category[i] >= 0)
                {
                    string key = category_pattern_names[category[i]];
                    sectionWeights[sec][key] = sectionWeights[sec].TryGetValue(key, out double w) ? w + rows[i].Size : rows[i].Size;
                }
            }

            var sections = new List<VSRGPatternSection>(sectionCount);

            for (int s = 0; s < sectionCount; s++)
            {
                double secStart = startTime + s * sectionMs;
                double secEnd = Math.Min(endTime, secStart + sectionMs);
                double secDuration = Math.Max(1, secEnd - secStart);

                string dominantSec = "Mixed";
                double dominantShare = 0;

                if (sectionWeights[s].Count > 0)
                {
                    var top = sectionWeights[s].OrderByDescending(pair => pair.Value).First();
                    double totalWeight = Math.Max(1, sectionWeights[s].Values.Sum());
                    dominantSec = top.Key;
                    dominantShare = top.Value / totalWeight;
                }
                else if (sectionHolds[s] > 0 && sectionHolds[s] >= sectionNotes[s] * 0.6)
                {
                    dominantSec = "Long Notes";
                    dominantShare = sectionHolds[s] / (double)Math.Max(1, sectionNotes[s]);
                }

                var secTags = new List<string>();
                double secNps = sectionNotes[s] / (secDuration / 1000.0);

                if (secNps >= 8)
                    secTags.Add("Dense");
                else if (secNps <= 3)
                    secTags.Add("Sparse");

                if (sectionHolds[s] > 0 && sectionHolds[s] >= sectionNotes[s] * 0.25)
                    secTags.Add("LN");

                sections.Add(new VSRGPatternSection
                {
                    StartTimeMs = secStart,
                    EndTimeMs = secEnd,
                    AverageNps = secNps,
                    ChordRatio = sectionRows[s] > 0 ? sectionChords[s] / (double)sectionRows[s] : 0,
                    HoldRatio = sectionNotes[s] > 0 ? sectionHolds[s] / (double)sectionNotes[s] : 0,
                    DominantPattern = dominantSec,
                    DominantShare = dominantShare,
                    Tags = secTags,
                });
            }

            // ---------------------------------------------------------------------------------------------
            // 15. Demand summary.
            // ---------------------------------------------------------------------------------------------
            double speedDemand = Math.Clamp(0.55 * densityNorm + 0.45 * peakNorm, 0, 1);
            double staminaDemand = staminaDemandFrom(sustainedNps, averageNps, intensity);
            double technicalDemand = Math.Clamp(snapComplexity * 0.55 + technicalShare * 1.1 + (minijackShare * 0.5) + irregularShare * 0.35, 0, 1);

            double streamFamilyShare = Math.Clamp(jumpShare + streamShare + handShare + trillShare + rollShare + jackShare + technicalShare + chordjackShare, 0, 1);

            return new VSRGPatternProfile
            {
                Scores = scores,
                DominantPattern = dominant,
                SecondaryPattern = secondary,
                Confidence = confidence,
                Tags = tags,
                Sections = sections,
                AverageChordSize = totalNotes / (double)Math.Max(1, totalRows),
                MaxChordSize = maxChordSize,
                MaxJackRun = maxJackRun,
                RowDensity = totalRows / durationSeconds,
                TrillRatio = trillShare,
                DumpstreamRatio = irregularSingleNotes / totalNotes,
                MinijackRatio = minijackShare,
                StreamNoteRatio = streamFamilyShare,
                JumpstreamRatio = jumpShare,
                StreamRatio = streamShare,
                HandstreamRatio = handShare,
                ChordjackRatio = chordjackShare,
                JackRatio = jackShare,
                RollRatio = rollShare,
                TechnicalRatio = technicalShare,
                BracketRatio = bracketShare,
                LongNoteRatio = holdRatio,
                QuadstreamRatio = quadStreamNotes / totalNotes,
                OneHandTrillRatio = trillNotes > 0 ? oneHandTrillNotes / trillNotes : 0,
                AverageNps = averageNps,
                PeakNps = peakNps,
                SustainedNps = sustainedNps,
                BurstNps = burstNps,
                AverageRps = averageRps,
                PeakRps = peakRps,
                HandBalance = handBalance,
                ColumnEntropy = columnEntropy,
                AnchorRatio = anchorRatio,
                RowConsistency = rowConsistency,
                SnapComplexity = snapComplexity,
                SnapDistribution = snapDistribution,
                HoldDurationRatio = totalHoldDuration / durationMs,
                LnCoverageRatio = lnCoverageRatio,
                AverageHoldDurationMs = averageHoldDurationMs,
                MaxSimultaneousHolds = maxSimultaneousHolds,
                LnReleaseRate = lnReleaseRate,
                HybridRatio = hybridRatio,
                SpeedDemand = speedDemand,
                StaminaDemand = staminaDemand,
                TechnicalDemand = technicalDemand,
                ChordstreamRatio = chordstreamShare,
                TapNoteCount = tapNotes,
                HoldNoteCount = holdNotes,
                LongHoldNoteCount = notes.Count(n => n.IsHold && n.End - n.Time >= 500),
                HoldRowCount = rows.Count(r => r.HasHold),
                SingleRowCount = singleRowCount,
                JumpChordCount = jumpChordCount,
                HandChordCount = handChordCount,
                QuadChordCount = quadChordCount,
                ChordRowCount = chordRowCount,
                PureStreamRunCount = pureStreamRunCount,
                JumpstreamRunCount = jumpstreamRunCount,
                HandstreamRunCount = handstreamRunCount,
                ChordstreamRunCount = chordstreamRunCount,
                ChordjackRunCount = chordjackRunCount,
                TrillRunCount = trillRunCount,
                RollRunCount = rollRunCount,
                JackRunCount = jackRunCount,
                TechnicalRunCount = technicalRunCount,
                StreamFamilyRunCount = streamFamilyRunCount,
                StreamFamilyNoteCount = streamFamilyNoteCount,
                JumpPatternRatio = jumpPatternShare,
                HandPatternRatio = handPatternShare,
                JumpPatternRunCount = jumpPatternRunCount,
                HandPatternRunCount = handPatternRunCount,
                IrregularSnapRatio = irregularShare,
            };
        }

        private static double keyCountForShare(double count, int total) => total > 0 ? count / total : 0;

        private static double staminaDemandFrom(double sustainedNps, double averageNps, double intensity)
        {
            double sustainedNorm = Math.Clamp(sustainedNps / 9.0, 0, 1);
            double ratio = averageNps > 0 ? Math.Clamp(sustainedNps / averageNps, 1, 2) : 1;
            double endurance = Math.Clamp((ratio - 1) * 0.5, 0, 0.5);
            return Math.Clamp(sustainedNorm * 0.70 + intensity * 0.15 + endurance * 0.25, 0, 1);
        }

        /// <summary>
        /// Returns a canonical roll step: ±100 for wrap-around +1/-1 rolls, the raw delta for monotonic
        /// staircase movement, or 0 when the step is not part of a roll.
        /// </summary>
        private static int rollStep(int from, int to, int keyCount)
        {
            if (from == to)
                return 0;

            if (keyCount > 2)
            {
                if (to == from + 1 || (from == keyCount - 1 && to == 0))
                    return 100;

                if (to == from - 1 || (from == 0 && to == keyCount - 1))
                    return -100;
            }

            int delta = to - from;

            // Ignore wrap-sized jumps as plain monotonic steps unless they were handled above.
            if (keyCount > 2 && Math.Abs(delta) >= keyCount - 1)
                return 0;

            return delta;
        }

        private static int popCount(ulong value)
        {
            int count = 0;

            while (value != 0)
            {
                value &= value - 1;
                count++;
            }

            return count;
        }

        private static int tagPriority(string tag)
        {
            switch (tag)
            {
                case "Handjack":
                case "Jumpjack":
                case "Quadjack":
                    return 0;

                case "Dense Jumpstream":
                case "Light Jumpstream":
                case "Dense Handstream":
                case "Light Handstream":
                case "Quadstream":
                case "Jump Chords":
                case "Hand Chords":
                    return 1;

                case "Trills":
                case "One-hand Trill":
                case "Rolls":
                case "Staircase":
                    return 2;

                case "Long Jack":
                case "Minijack":
                case "Anchors":
                    return 3;

                case "Technical":
                case "Dumpstream":
                    return 4;

                case "Bracket":
                case "Long Notes":
                case "Hybrid LN":
                case "LN Density":
                case "LN Releases":
                    return 5;

                case "High Density":
                case "Stamina":
                    return 6;

                default:
                    return 7;
            }
        }

        private static List<string> orderTagPriority(List<string> tags) => tags.OrderBy(tagPriority).Distinct().ToList();
    }
}
