using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;

namespace osu.Game.Practice
{
    internal sealed class VSRGPatternProfile
    {
        public static readonly string[] PatternOrder =
        {
            "Jumpstreams",
            "Streams",
            "Handstreams",
            "Jacks",
            "Chordjacks",
            "Technical",
            "Bracket",
            "Long Notes",
        };

        public IReadOnlyDictionary<string, double> Scores { get; init; } = new Dictionary<string, double>();
        public string DominantPattern { get; init; } = "Streams";
        public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
        public double AverageChordSize { get; init; }
        public int MaxChordSize { get; init; }
        public int MaxJackRun { get; init; }
        public double RowDensity { get; init; }
        public double TrillRatio { get; init; }
        public double DumpstreamRatio { get; init; }
        public double MinijackRatio { get; init; }
        public double StreamNoteRatio { get; init; }
    }

    /// <summary>
    /// Lightweight, local pattern classifier based on the VSRG Profiles Wiki pattern list and
    /// the osu!mania Pattern Repository terminology. It only reads playable mania hit objects.
    /// </summary>
    internal static class VSRGPatternClassifier
    {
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
            public bool HasHold;
            public int Size => Columns.Count;

            public Row(double time)
            {
                Time = time;
            }
        }

        public static VSRGPatternProfile? Analyze(IReadOnlyList<HitObject> objects, int keyCount, double bpm)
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

            double start = notes[0].Time;
            double endTime = notes.Max(n => n.End);
            double durationSeconds = Math.Max(0.5, (endTime - start) / 1000.0);

            // Group notes into rows (chords share an approximate start time).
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
                    current.Columns.Add(note.Column);
                current.HasHold |= note.IsHold;
            }

            double safeBpm = Math.Clamp(bpm > 0 ? bpm : 120, 60, 400);
            double gapThreshold = Math.Clamp(60000.0 / safeBpm * 0.72, 105, 320);
            double jackThreshold = Math.Clamp(60000.0 / safeBpm * 0.9, 130, 380);

            int totalNotes = notes.Count;
            int totalRows = rows.Count;
            double rowDensity = totalRows / durationSeconds;

            double averageChordSize = totalNotes / (double)Math.Max(1, totalRows);
            int maxChordSize = rows.Max(r => r.Size);

            double holdRatio = notes.Count(n => n.IsHold) / (double)totalNotes;
            double tapRatio = 1 - holdRatio;

            double cleanSingleNotes = 0;
            double dumpNotes = 0;
            double jumpStreamNotes = 0;
            double handStreamNotes = 0;
            double quadStreamNotes = 0;
            double streamWindowNotes = 0;
            double streamWindowDuration = 0;

            var streamWindowRows = new List<Row>();

            void processStreamWindow(List<Row> window)
            {
                if (window.Count < 4)
                    return;

                streamWindowRows.AddRange(window);
                streamWindowDuration += Math.Max(0, window[^1].Time - window[0].Time) / 1000.0;

                // Chord counts inside the stream window.
                for (int i = 0; i < window.Count; i++)
                {
                    Row row = window[i];
                    streamWindowNotes += row.Size;

                    if (row.Size == 2)
                        jumpStreamNotes += row.Size;
                    else if (row.Size == 3)
                        handStreamNotes += row.Size;
                    else if (row.Size >= 4)
                        quadStreamNotes += row.Size;
                }

                // Single-note streak consistency within the window.
                int runStart = 0;

                while (runStart < window.Count)
                {
                    if (window[runStart].Size != 1)
                    {
                        runStart++;
                        continue;
                    }

                    int runEnd = runStart;
                    var intervals = new List<double>();

                    while (runEnd + 1 < window.Count && window[runEnd + 1].Size == 1)
                    {
                        double delta = window[runEnd + 1].Time - window[runEnd].Time;
                        if (delta > gapThreshold)
                            break;

                        intervals.Add(delta);
                        runEnd++;
                    }

                    int runLength = runEnd - runStart + 1;

                    if (runLength >= 4)
                    {
                        int runNotes = runLength;
                        bool consistent = true;

                        if (intervals.Count >= 2)
                        {
                            double average = intervals.Average();
                            double variance = intervals.Average(v => (v - average) * (v - average));
                            double cv = average > 0 ? Math.Sqrt(variance) / average : 1;

                            // Dumpstreams are stream-like runs with irregular spacing.
                            consistent = cv <= 0.42;
                        }

                        if (consistent)
                            cleanSingleNotes += runNotes;
                        else
                            dumpNotes += runNotes;
                    }

                    runStart = runEnd + 1;
                }
            }

            var currentWindow = new List<Row>();

            for (int i = 0; i < rows.Count; i++)
            {
                if (currentWindow.Count == 0)
                {
                    currentWindow.Add(rows[i]);
                    continue;
                }

                double delta = rows[i].Time - currentWindow[^1].Time;

                if (delta <= gapThreshold)
                {
                    currentWindow.Add(rows[i]);
                }
                else
                {
                    processStreamWindow(currentWindow);
                    currentWindow = new List<Row> { rows[i] };
                }
            }

            processStreamWindow(currentWindow);

            double singleStreamShare = cleanSingleNotes / totalNotes;
            double jumpShare = jumpStreamNotes / totalNotes;
            double handShare = handStreamNotes / totalNotes;
            double quadShare = quadStreamNotes / totalNotes;
            double dumpShare = dumpNotes / totalNotes;
            double streamNoteRatio = streamWindowNotes / totalNotes;

            // Chordjacks: repeated chords (rows of size >= 2) in dense runs.
            double chordjackNotes = 0;
            double chordjackJumpNotes = 0;
            double chordjackHandNotes = 0;

            int chordRunStart = 0;

            while (chordRunStart < rows.Count)
            {
                if (rows[chordRunStart].Size < 2)
                {
                    chordRunStart++;
                    continue;
                }

                int chordRunEnd = chordRunStart;

                while (chordRunEnd + 1 < rows.Count && rows[chordRunEnd + 1].Size >= 2 &&
                       rows[chordRunEnd + 1].Time - rows[chordRunEnd].Time <= jackThreshold)
                {
                    chordRunEnd++;
                }

                int chordRunRows = chordRunEnd - chordRunStart + 1;

                if (chordRunRows >= 3)
                {
                    for (int i = chordRunStart; i <= chordRunEnd; i++)
                    {
                        chordjackNotes += rows[i].Size;

                        if (rows[i].Size == 2)
                            chordjackJumpNotes += rows[i].Size;
                        else if (rows[i].Size == 3)
                            chordjackHandNotes += rows[i].Size;
                    }
                }

                chordRunStart = chordRunEnd + 1;
            }

            double chordjackShare = chordjackNotes / totalNotes;

            // Pure jump/hand stream presence should not count chordjack rows.
            double pureJumpShare = Math.Max(0, jumpStreamNotes - chordjackJumpNotes) / totalNotes;
            double pureHandShare = Math.Max(0, handStreamNotes - chordjackHandNotes) / totalNotes;

            // Jacks: repeated notes in the same lane.
            var laneTimes = new Dictionary<int, List<double>>();

            foreach (var note in notes)
            {
                if (!laneTimes.TryGetValue(note.Column, out var times))
                {
                    times = new List<double>();
                    laneTimes[note.Column] = times;
                }

                times.Add(note.Time);
            }

            int singleJackPairs = 0;
            int minijackNotes = 0;
            int maxJackRun = 1;

            // Single-note jacks (minijacks / longjacks) are tracked by identifying rows of size 1
            // which repeat a column from the previous dense row.
            for (int i = 1; i < rows.Count; i++)
            {
                Row previous = rows[i - 1];
                Row current = rows[i];

                if (current.Size != 1 || current.Time - previous.Time > jackThreshold)
                    continue;

                if (previous.Columns.Contains(current.Columns[0]))
                    singleJackPairs++;
            }

            foreach (var times in laneTimes.Values)
            {
                int run = 1;

                void finishRun()
                {
                    if (run > maxJackRun)
                        maxJackRun = run;

                    if (run >= 2 && run <= 3)
                        minijackNotes += run;
                }

                for (int i = 1; i < times.Count; i++)
                {
                    if (times[i] - times[i - 1] <= jackThreshold)
                    {
                        run++;
                    }
                    else
                    {
                        finishRun();
                        run = 1;
                    }
                }

                finishRun();
            }
            double singleJackShare = singleJackPairs / (double)totalNotes;
            double minijackShare = minijackNotes / (double)totalNotes;

            // Trills: alternating single notes between exactly two columns.
            double trillNotes = 0;
            int trillStart = 0;

            while (trillStart < rows.Count)
            {
                if (rows[trillStart].Size != 1)
                {
                    trillStart++;
                    continue;
                }

                int trillEnd = trillStart;
                int columnA = rows[trillStart].Columns[0];
                int columnB = -1;

                while (trillEnd + 1 < rows.Count && rows[trillEnd + 1].Size == 1 &&
                       rows[trillEnd + 1].Time - rows[trillEnd].Time <= gapThreshold)
                {
                    int nextColumn = rows[trillEnd + 1].Columns[0];
                    int previousColumn = rows[trillEnd].Columns[0];

                    if (nextColumn == previousColumn)
                        break;

                    if (columnB < 0)
                        columnB = nextColumn;
                    else if (nextColumn != columnA && nextColumn != columnB)
                        break;
                    else if (nextColumn == previousColumn)
                        break;

                    int expected = previousColumn == columnA ? columnB : columnA;
                    if (nextColumn != expected)
                        break;

                    trillEnd++;
                }

                int length = trillEnd - trillStart + 1;

                if (length >= 4 && columnB >= 0)
                    trillNotes += length;

                trillStart = trillEnd + 1;
            }

            double trillShare = trillNotes / totalNotes;

            // Staircase: single notes walking monotonically across columns.
            int staircaseNotes = 0;
            int stairStart = 0;

            while (stairStart < rows.Count)
            {
                if (rows[stairStart].Size != 1)
                {
                    stairStart++;
                    continue;
                }

                int stairEnd = stairStart;
                int direction = 0;

                while (stairEnd + 1 < rows.Count && rows[stairEnd + 1].Size == 1 &&
                       rows[stairEnd + 1].Time - rows[stairEnd].Time <= gapThreshold)
                {
                    int deltaColumn = rows[stairEnd + 1].Columns[0] - rows[stairEnd].Columns[0];

                    if (deltaColumn == 0)
                        break;

                    int newDirection = Math.Sign(deltaColumn);

                    if (direction == 0)
                        direction = newDirection;
                    else if (newDirection != direction)
                        break;

                    stairEnd++;
                }

                int length = stairEnd - stairStart + 1;
                if (length >= 4)
                    staircaseNotes += length;

                stairStart = stairEnd + 1;
            }

            double staircaseShare = staircaseNotes / totalNotes;

            // Bracket: 7K+ X-like / middle-ring patterns.
            double bracketShare = 0;

            if (keyCount >= 7)
            {
                int innerNotes = notes.Count(n => n.Column >= 1 && n.Column <= keyCount - 2);
                bracketShare = innerNotes / (double)totalNotes;
            }

            double densityFactor = Math.Clamp(rowDensity / 8.0, 0, 1);

            double streamRaw = singleStreamShare * 1.15 + dumpShare * 0.35;
            double jumpstreamRaw = pureJumpShare * 1.6 + (pureJumpShare > 0.01 ? singleStreamShare * 0.25 : 0);
            double handstreamRaw = pureHandShare * 1.8 + quadShare * 1.2 + (pureHandShare > 0.008 ? singleStreamShare * 0.2 : 0);
            double chordjackRaw = chordjackShare * 1.5;
            double jackRaw = singleJackShare * 1.7 + minijackShare * 0.45;
            double technicalRaw = minijackShare * 1.6 + trillShare * 1.05 + staircaseShare * 0.5 + (jumpstreamRaw > 0 ? jumpstreamRaw * 0.12 : 0);
            double bracketRaw = keyCount >= 7 ? bracketShare * (0.55 + densityFactor * 0.5) + (chordjackShare > 0 ? 0.05 : 0) : 0;
            double longNotesRaw = holdRatio * 1.6 + (holdRatio > 0.08 && tapRatio > 0.08 ? 0.12 : 0);

            var raw = new Dictionary<string, double>
            {
                ["Jumpstreams"] = Math.Max(0, jumpstreamRaw),
                ["Streams"] = Math.Max(0, streamRaw),
                ["Handstreams"] = Math.Max(0, handstreamRaw),
                ["Jacks"] = Math.Max(0, jackRaw),
                ["Chordjacks"] = Math.Max(0, chordjackRaw),
                ["Technical"] = Math.Max(0, technicalRaw),
                ["Bracket"] = Math.Max(0, bracketRaw),
                ["Long Notes"] = Math.Max(0, longNotesRaw),
            };

            double totalRaw = raw.Values.Sum();

            if (totalRaw <= 0.0001)
            {
                raw["Streams"] = 1;
                totalRaw = 1;
            }

            var scores = raw.ToDictionary(pair => pair.Key, pair => pair.Value / totalRaw * 100.0);
            var dominant = scores.OrderByDescending(pair => pair.Value).First().Key;

            var tags = new List<string>();

            if (chordjackShare >= 0.12)
            {
                if (averageChordSize >= 2.5 || chordjackHandNotes > chordjackJumpNotes * 0.4)
                    tags.Add("Handjack");
                else
                    tags.Add("Speedjack");
            }

            if (jumpShare >= 0.06)
                tags.Add(densityFactor >= 0.65 ? "Dense Jumpstream" : "Light Jumpstream");

            if (handShare >= 0.04)
                tags.Add(densityFactor >= 0.65 ? "Dense Handstream" : "Light Handstream");

            if (quadShare > 0.005 || maxChordSize >= 4)
                tags.Add("Quadstream");

            if (singleJackShare >= 0.06)
                tags.Add(maxJackRun >= 4 ? "Long Jack" : "Minijack");

            if (trillShare >= 0.08)
                tags.Add("Trills");

            if (staircaseShare >= 0.08)
                tags.Add("Staircase");

            if (dumpShare >= 0.1)
                tags.Add("Dumpstream");

            if (holdRatio > 0.3)
                tags.Add(tapRatio > 0.08 ? "Hybrid LN" : "Long Notes");
            else if (holdRatio > 0.08 && tapRatio > 0.1)
                tags.Add("Hybrid LN");

            if (keyCount >= 7 && bracketShare > 0.55 && (streamNoteRatio > 0.25 || chordjackShare > 0.1))
                tags.Add("Bracket");

            if (keyCount >= 7 && streamNoteRatio > 0.3)
                tags.Add("Delay");

            if (minijackShare > 0.04 && trillShare > 0.04)
                tags.Add("Tech");

            tags = tags.Distinct().Take(4).ToList();

            return new VSRGPatternProfile
            {
                Scores = scores,
                DominantPattern = dominant,
                Tags = tags,
                AverageChordSize = averageChordSize,
                MaxChordSize = maxChordSize,
                MaxJackRun = maxJackRun,
                RowDensity = rowDensity,
                TrillRatio = trillShare,
                DumpstreamRatio = dumpShare,
                MinijackRatio = minijackShare,
                StreamNoteRatio = streamNoteRatio,
            };
        }
    }
}
