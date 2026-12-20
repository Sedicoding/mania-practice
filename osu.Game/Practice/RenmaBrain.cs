using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Practice
{
    internal sealed class RenmaPlayerProfile
    {
        public int PlayCount { get; init; }
        public int PlayedMapCount { get; init; }
        public double AverageAccuracy { get; init; }
        public bool IsRanked => PlayCount >= 3;
        public double OverallRating { get; init; }
        public IReadOnlyDictionary<string, double> SkillsetRatings { get; init; } = new Dictionary<string, double>();
        public string DominantSkillset { get; init; } = "Unranked";
        public string WeakestSkillset { get; init; } = "Jumpstream";
        public IReadOnlyList<string> MostPlayedTypes { get; init; } = Array.Empty<string>();
        public int PreferredKeyCount { get; init; } = 4;
        public double AverageBpm { get; init; }

        public double SkillRating(string name) => SkillsetRatings.TryGetValue(name, out double value) ? value : 0;

        public static RenmaPlayerProfile Build(PracticeDataStore store)
        {
            var scores = store.AllScores;
            var played = store.Entries.Where(e => e.PlayCount > 0).ToList();

            var skillSums = new Dictionary<string, double>();
            var skillCounts = new Dictionary<string, int>();

            double overallSum = 0;
            int overallCount = 0;

            foreach (var entry in played)
            {
                var mina = entry.Analysis?.MinaCalc;

                if (mina == null)
                    continue;

                double accFactor = Math.Clamp(entry.BestAccuracy <= 0 ? 0.85 : entry.BestAccuracy / 0.97, 0.6, 1.0);

                foreach (var (name, value) in mina.AsList())
                {
                    if (value <= 0)
                        continue;

                    if (!skillSums.ContainsKey(name))
                    {
                        skillSums[name] = 0;
                        skillCounts[name] = 0;
                    }

                    skillSums[name] += value * accFactor;
                    skillCounts[name]++;
                }

                overallSum += mina.Overall * accFactor;
                overallCount++;
            }

            var ratings = new Dictionary<string, double>();

            foreach (var key in skillSums.Keys)
                ratings[key] = skillCounts[key] > 0 ? skillSums[key] / skillCounts[key] : 0;

            string dominant = "Unranked";
            string weakest = "Jumpstream";

            if (ratings.Count > 0)
            {
                var ordered = ratings.Where(p => p.Key != "Overall" && p.Value > 0).OrderByDescending(p => p.Value).ToList();

                if (ordered.Count > 0)
                {
                    dominant = ordered[0].Key;
                    weakest = ordered[^1].Key;
                }
            }

            var typeCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in played)
            {
                string dominantType = entry.Analysis?.MinaCalc?.DominantSkillset ?? entry.Analysis?.DominantSkillset ?? $"{(entry.KeyCount)}K";
                string key = $"{(entry.KeyCount)}K · {dominantType}";
                typeCounts[key] = typeCounts.TryGetValue(key, out int count) ? count + 1 : 1;
            }

            var mostPlayed = typeCounts.OrderByDescending(p => p.Value).Take(4).Select(p => p.Key).ToList();

            int preferredKeys = 4;

            if (played.Count > 0)
            {
                preferredKeys = played.GroupBy(e => e.KeyCount).OrderByDescending(g => g.Count()).First().Key;
            }

            return new RenmaPlayerProfile
            {
                PlayCount = scores.Count,
                PlayedMapCount = played.Count,
                AverageAccuracy = scores.Count > 0 ? scores.Average(s => s.Accuracy) : 0,
                OverallRating = overallCount > 0 ? overallSum / overallCount : 0,
                SkillsetRatings = ratings,
                DominantSkillset = dominant,
                WeakestSkillset = weakest,
                MostPlayedTypes = mostPlayed,
                PreferredKeyCount = preferredKeys,
                AverageBpm = played.Count > 0 ? played.Average(e => e.Bpm) : 0,
            };
        }

        public string Describe()
        {
            if (!IsRanked)
                return "Unranked — play a few beatmaps first so Renma can estimate your MinaCalc skillsets.";

            string skills = string.Join(", ", SkillsetRatings.Where(p => p.Key != "Overall" && p.Value > 0)
                                                             .OrderByDescending(p => p.Value)
                                                             .Take(4)
                                                             .Select(p => $"{p.Key} {p.Value:0.0}"));

            return $"MinaCalc level {OverallRating:0.0} overall · {skills} · Avg accuracy {AverageAccuracy * 100:0.0}%";
        }
    }

    internal sealed class RenmaRecommendation
    {
        public PracticeMapEntry Entry { get; init; } = null!;
        public double Score { get; init; }
        public string Reason { get; init; } = string.Empty;
        public double TargetRate { get; init; } = 1.0;
        public string FocusSkillset { get; init; } = string.Empty;
        public double MapOverall { get; init; }
        public string DominantSkillset { get; init; } = string.Empty;
    }

    internal static class RenmaRecommendationEngine
    {
        public static readonly string[] FocusSkillsets =
        {
            "Stream",
            "Jumpstream",
            "Handstream",
            "Stamina",
            "Jackspeed",
            "Chordjack",
            "Technical",
            "LN",
        };

        public static List<RenmaRecommendation> Recommend(PracticeDataStore store, RenmaPlayerProfile profile, int max = 5, string? focusSkillset = null)
        {
            var results = new List<RenmaRecommendation>();
            var candidates = store.Entries.Where(e => e.Analysis?.MinaCalc != null).ToList();

            if (candidates.Count == 0)
                return results;

            string focus = !string.IsNullOrEmpty(focusSkillset) ? focusSkillset : profile.WeakestSkillset;
            var userCollections = store.Collections.Where(c => !c.Name.StartsWith("Renma", StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var entry in candidates)
            {
                var mina = entry.Analysis!.MinaCalc!;
                double score;
                string reason;
                double targetRate = 1.0;
                string dominant = mina.DominantSkillset;

                if (!profile.IsRanked)
                {
                    // Starter maps: relatively accessible MinaCalc charts, preferring 4K strategies.
                    double target = 7.5;
                    score = -Math.Abs(mina.Overall - target);
                    score += entry.KeyCount == 4 ? 1.0 : 0;
                    score -= entry.PlayCount * 0.4;
                    reason = $"Starter pick · MinaCalc {mina.Overall:0.##} overall, {dominant} {mina[Array.IndexOf(MinaCalcResult.SkillsetNames, dominant)]:0.##}. Play a few beatmaps first so Renma can calibrate your level.";
                }
                else
                {
                    double desiredOverall = profile.OverallRating + 0.7;
                    score = -Math.Abs(mina.Overall - desiredOverall) * 1.1;

                    double playerSkill = profile.SkillRating(focus);
                    double mapSkill = mina[Array.IndexOf(MinaCalcResult.SkillsetNames, focus)];
                    double desiredSkill = playerSkill + 0.8;

                    if (mapSkill > 0)
                        score += 1.0 - Math.Abs(mapSkill - desiredSkill) * 0.55;

                    if (entry.KeyCount == profile.PreferredKeyCount)
                        score += 0.8;
                    else if (Math.Abs(entry.KeyCount - profile.PreferredKeyCount) <= 1)
                        score += 0.25;

                    if (profile.AverageBpm > 0)
                        score += Math.Max(0, 1 - Math.Abs(entry.Bpm - profile.AverageBpm) / 80.0) * 0.4;

                    if (entry.Length >= 45 && entry.Length <= 240)
                        score += 0.25;

                    score -= Math.Min(2.0, entry.PlayCount * 0.5);

                    string? sourceCollection = userCollections.FirstOrDefault(c => c.Hashes.Contains(entry.Beatmap.MD5Hash) || c.Hashes.Contains(entry.Beatmap.Hash))?.Name;

                    if (!string.IsNullOrEmpty(sourceCollection))
                    {
                        score += 0.35;
                        reason = BuildReason(entry, mina, focus, playerSkill, mapSkill, targetRate, sourceCollection);
                    }
                    else
                    {
                        reason = BuildReason(entry, mina, focus, playerSkill, mapSkill, targetRate, null);
                    }

                    score += Math.Max(0, 1.5 - Math.Abs(mina.Overall - desiredOverall)) * 0.3;

                    // Find the rate at which this map sits closest to the player's growth zone.
                    if (entry.Analysis.MinaRateCurve.Count > 0)
                    {
                        double bestDistance = double.MaxValue;
                        float bestRate = 1f;

                        foreach (var point in entry.Analysis.MinaRateCurve)
                        {
                            double distance = Math.Abs(point.Value.Overall - (profile.OverallRating + 0.5));

                            if (distance < bestDistance)
                            {
                                bestDistance = distance;
                                bestRate = point.Key;
                            }
                        }

                        targetRate = bestRate;
                    }
                }

                results.Add(new RenmaRecommendation
                {
                    Entry = entry,
                    Score = score,
                    Reason = reason,
                    TargetRate = targetRate,
                    FocusSkillset = focus,
                    MapOverall = mina.Overall,
                    DominantSkillset = dominant,
                });
            }

            return results.OrderByDescending(r => r.Score).Take(max).ToList();
        }

        private static string BuildReason(PracticeMapEntry entry, MinaCalcResult mina, string focus, double playerSkill, double mapSkill, double targetRate, string? sourceCollection)
        {
            int idx = Array.IndexOf(MinaCalcResult.SkillsetNames, focus);
            double mapFocus = idx >= 0 ? mina[idx] : 0;

            string fit = playerSkill > 0 && mapFocus > 0
                ? $"{focus} {mapFocus:0.##} vs your {playerSkill:0.##}"
                : $"{focus} focus";

            string collection = sourceCollection != null ? $" · from your collection \"{sourceCollection}\"" : string.Empty;

            return $"MinaCalc {mina.Overall:0.##} overall · {mina.DominantSkillset} dominant · {fit}{collection}. Target {(targetRate <= 0 ? 1 : targetRate):0.00}x.";
        }

        /// <summary>
        /// Creates/refreshes Renma-managed practice folders from the player's MinaCalc profile.
        /// User-created collections are never modified.
        /// </summary>
        public static List<(string name, int count)> CreatePracticeFolders(PracticeDataStore store, RenmaPlayerProfile profile)
        {
            var created = new List<(string name, int count)>();

            if (!profile.IsRanked)
            {
                var starter = Recommend(store, profile, 8, "Jumpstream");

                if (starter.Count > 0 && store.UpsertCollection("Renma · Starter", starter.Select(r => r.Entry)))
                    created.Add(("Renma · Starter", starter.Count));

                return created;
            }

            var focuses = new List<string>();

            if (!string.IsNullOrEmpty(profile.WeakestSkillset))
                focuses.Add(profile.WeakestSkillset);

            if (!string.IsNullOrEmpty(profile.DominantSkillset) && !focuses.Contains(profile.DominantSkillset))
                focuses.Add(profile.DominantSkillset);

            foreach (string fallback in new[] { "LN", "Jumpstream", "Handstream", "Stamina" })
            {
                if (focuses.Count >= 3)
                    break;

                if (!focuses.Contains(fallback))
                    focuses.Add(fallback);
            }

            foreach (string focus in focuses)
            {
                var recs = Recommend(store, profile, 8, focus);

                if (recs.Count == 0)
                    continue;

                string name = $"Renma · {focus} Focus";

                if (store.UpsertCollection(name, recs.Select(r => r.Entry)))
                    created.Add((name, recs.Count));
            }

            return created;
        }
    }

    internal sealed class RenmaSectionInsight
    {
        public double StartTimeMs { get; init; }
        public double EndTimeMs { get; init; }
        public string DominantPattern { get; init; } = "Mixed";
        public double AverageNps { get; init; }
        public int Total { get; init; }
        public int Hits { get; init; }
        public int Misses { get; init; }
        public double Accuracy { get; init; }
        public double MeanOffset { get; init; }
        public int TopColumn { get; init; } = -1;
        public int TopColumnMisses { get; init; }
        public int LnReleaseErrors { get; init; }
    }

    internal sealed class RenmaAttemptInsight
    {
        public string MapKey { get; init; } = string.Empty;
        public string MapTitle { get; init; } = string.Empty;
        public string MapDifficulty { get; init; } = string.Empty;
        public DateTimeOffset AttemptDate { get; init; }
        public string Summary { get; init; } = string.Empty;
        public string SuggestedAction { get; init; } = string.Empty;
        public string SpreadSummary { get; init; } = string.Empty;
        public double Accuracy { get; init; }
        public int Misses { get; init; }
        public double MeanOffset { get; init; }
        public double UnstableRate { get; init; }
        public string? WeakSectionPattern { get; init; }
        public double WeakSectionStartMs { get; init; }
        public double WeakSectionEndMs { get; init; }
        public double WeakSectionAccuracy { get; init; }
        public int WeakSectionMisses { get; init; }
        public int WeakColumn { get; init; } = -1;
        public double LnReleaseAccuracy { get; init; } = 1;
        public int Count { get; init; }
        public IReadOnlyList<RenmaSectionInsight> Sections { get; init; } = Array.Empty<RenmaSectionInsight>();
        public int[] ColumnTotals { get; init; } = Array.Empty<int>();
        public int[] ColumnMisses { get; init; } = Array.Empty<int>();
        public double[] ColumnAccuracy { get; init; } = Array.Empty<double>();
    }

    internal static class RenmaAttemptTelemetry
    {
        private const string file_name = "attempt-telemetry.jsonl";

        private sealed class PersistedAttempt
        {
            public string MapKey { get; set; } = string.Empty;
            public string MapTitle { get; set; } = string.Empty;
            public string MapDifficulty { get; set; } = string.Empty;
            public DateTimeOffset AttemptDate { get; set; }
            public double Accuracy { get; set; }
            public int Misses { get; set; }
            public double MeanOffset { get; set; }
            public double UnstableRate { get; set; }
            public string Summary { get; set; } = string.Empty;
            public string SuggestedAction { get; set; } = string.Empty;
            public string SpreadSummary { get; set; } = string.Empty;
            public string? WeakSectionPattern { get; set; }
            public double WeakSectionStartMs { get; set; }
            public double WeakSectionEndMs { get; set; }
            public double WeakSectionAccuracy { get; set; }
            public int WeakSectionMisses { get; set; }
            public int WeakColumn { get; set; } = -1;
            public double LnReleaseAccuracy { get; set; } = 1;
            public int Count { get; set; }
            public List<RenmaSectionInsight> Sections { get; set; } = new List<RenmaSectionInsight>();
            public int[] ColumnTotals { get; set; } = Array.Empty<int>();
            public int[] ColumnMisses { get; set; } = Array.Empty<int>();
            public double[] ColumnAccuracy { get; set; } = Array.Empty<double>();
        }

        public static void Save(osu.Framework.Platform.Storage storage, RenmaAttemptInsight insight)
        {
            try
            {
                var persisted = new PersistedAttempt
                {
                    MapKey = insight.MapKey,
                    MapTitle = insight.MapTitle,
                    MapDifficulty = insight.MapDifficulty,
                    AttemptDate = insight.AttemptDate,
                    Accuracy = insight.Accuracy,
                    Misses = insight.Misses,
                    MeanOffset = insight.MeanOffset,
                    UnstableRate = insight.UnstableRate,
                    Summary = insight.Summary,
                    SuggestedAction = insight.SuggestedAction,
                    SpreadSummary = insight.SpreadSummary,
                    WeakSectionPattern = insight.WeakSectionPattern,
                    WeakSectionStartMs = insight.WeakSectionStartMs,
                    WeakSectionEndMs = insight.WeakSectionEndMs,
                    WeakSectionAccuracy = insight.WeakSectionAccuracy,
                    WeakSectionMisses = insight.WeakSectionMisses,
                    WeakColumn = insight.WeakColumn,
                    LnReleaseAccuracy = insight.LnReleaseAccuracy,
                    Count = insight.Count,
                    Sections = insight.Sections.ToList(),
                    ColumnTotals = insight.ColumnTotals,
                    ColumnMisses = insight.ColumnMisses,
                    ColumnAccuracy = insight.ColumnAccuracy,
                };

                string line = System.Text.Json.JsonSerializer.Serialize(persisted);
                var lines = new List<string>();

                if (storage.Exists(file_name))
                {
                    using var readStream = storage.GetStream(file_name, FileAccess.Read, FileMode.Open);
                    using var reader = new StreamReader(readStream);
                    string? existing;

                    while ((existing = reader.ReadLine()) != null)
                    {
                        if (!string.IsNullOrWhiteSpace(existing))
                            lines.Add(existing);
                    }
                }

                lines.Add(line);

                if (lines.Count > 250)
                    lines = lines.Skip(lines.Count - 250).ToList();

                using var writeStream = storage.GetStream(file_name, FileAccess.Write, FileMode.Create);
                using var writer = new StreamWriter(writeStream);

                foreach (string entry in lines)
                    writer.WriteLine(entry);
            }
            catch
            {
                // Attempt telemetry is best-effort local data.
            }
        }

        public static RenmaAttemptInsight? TryLoadLatest(osu.Framework.Platform.Storage storage)
        {
            try
            {
                if (!storage.Exists(file_name))
                    return null;

                using var stream = storage.GetStream(file_name, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);
                string? line;
                string? latestLine = null;

                while ((line = reader.ReadLine()) != null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        latestLine = line;
                }

                if (string.IsNullOrWhiteSpace(latestLine))
                    return null;

                var persisted = System.Text.Json.JsonSerializer.Deserialize<PersistedAttempt>(latestLine!);

                if (persisted == null)
                    return null;

                return new RenmaAttemptInsight
                {
                    MapKey = persisted.MapKey,
                    MapTitle = persisted.MapTitle,
                    MapDifficulty = persisted.MapDifficulty,
                    AttemptDate = persisted.AttemptDate,
                    Accuracy = persisted.Accuracy,
                    Misses = persisted.Misses,
                    MeanOffset = persisted.MeanOffset,
                    UnstableRate = persisted.UnstableRate,
                    Summary = persisted.Summary,
                    SuggestedAction = persisted.SuggestedAction,
                    SpreadSummary = persisted.SpreadSummary,
                    WeakSectionPattern = persisted.WeakSectionPattern,
                    WeakSectionStartMs = persisted.WeakSectionStartMs,
                    WeakSectionEndMs = persisted.WeakSectionEndMs,
                    WeakSectionAccuracy = persisted.WeakSectionAccuracy,
                    WeakSectionMisses = persisted.WeakSectionMisses,
                    WeakColumn = persisted.WeakColumn,
                    LnReleaseAccuracy = persisted.LnReleaseAccuracy,
                    Count = persisted.Count,
                    Sections = persisted.Sections ?? new List<RenmaSectionInsight>(),
                    ColumnTotals = persisted.ColumnTotals ?? Array.Empty<int>(),
                    ColumnMisses = persisted.ColumnMisses ?? Array.Empty<int>(),
                    ColumnAccuracy = persisted.ColumnAccuracy ?? Array.Empty<double>(),
                };
            }
            catch
            {
                return null;
            }
        }
    }

    internal static class RenmaAttemptAnalyzer
    {
        private static double resultWeight(HitResult result) => result switch
        {
            HitResult.Perfect => 1,
            HitResult.Great => 1,
            HitResult.Good => 0.65,
            HitResult.Ok => 0.4,
            HitResult.Meh => 0.2,
            _ => 0,
        };

        public static RenmaAttemptInsight Analyze(PracticeMapEntry? entry, ScoreInfo score)
            => Analyze(entry, score, entry?.Analysis?.PatternSections);

        public static RenmaAttemptInsight Analyze(PracticeMapEntry? entry, ScoreInfo score, IReadOnlyList<VSRGPatternSection>? sections)
            => analyzeCore(score, sections, entry?.Beatmap.ID.ToString() ?? string.Empty, entry?.Title ?? string.Empty, entry?.DifficultyName ?? string.Empty, entry?.UnstableRate);

        public static RenmaAttemptInsight Analyze(ScoreInfo score, IReadOnlyList<VSRGPatternSection>? sections, string mapKey, string mapTitle, string mapDifficulty)
            => analyzeCore(score, sections, mapKey, mapTitle, mapDifficulty, null);

        private static RenmaAttemptInsight analyzeCore(ScoreInfo score, IReadOnlyList<VSRGPatternSection>? sections, string mapKey, string mapTitle, string mapDifficulty, double? entryUnstableRate)
        {
            int totalJudged = score.Statistics.Values.Sum();
            int misses = score.Statistics.TryGetValue(HitResult.Miss, out int missCount) ? missCount : 0;

            var events = score.HitEvents;
            var summaryBuilder = new System.Text.StringBuilder();

            if (events == null || events.Count == 0)
            {
                string fallback = $"Accuracy {score.Accuracy * 100:0.00}% with {misses} miss{(misses == 1 ? string.Empty : "es")}.";
                if (score.MaxCombo > 0)
                    fallback += $" Max combo {score.MaxCombo}.";

                return new RenmaAttemptInsight
                {
                    MapKey = mapKey,
                    MapTitle = mapTitle,
                    MapDifficulty = mapDifficulty,
                    AttemptDate = score.Date,
                    Summary = fallback + " Detailed hit telemetry is not available for this attempt, so section-by-section analysis is unavailable.",
                    SuggestedAction = "Play the map again to record full hit telemetry for section analysis.",
                    Accuracy = score.Accuracy,
                    Misses = misses,
                    UnstableRate = entryUnstableRate ?? 0,
                    Count = totalJudged,
                };
            }

            var hitEvents = events.Where(e => e.HitObject != null).ToList();
            double meanOffset = 0;
            int offsetCount = 0;
            var sectionAccumulator = new Dictionary<int, SectionAccumulator>();
            int lnReleaseTotal = 0;
            int lnReleaseHits = 0;

            int maxColumn = -1;
            var columnTotalsDict = new Dictionary<int, int>();
            var columnMissesDict = new Dictionary<int, int>();
            var columnWeightSum = new Dictionary<int, double>();

            foreach (var hitEvent in hitEvents)
            {
                var hitObject = hitEvent.HitObject;
                bool isMiss = hitEvent.Result.IsMiss() || hitEvent.Result == HitResult.None;
                double weight = isMiss ? 0 : resultWeight(hitEvent.Result);

                int sectionId = 0;

                if (sections != null && sections.Count > 0)
                {
                    sectionId = 0;

                    for (int i = 0; i < sections.Count; i++)
                    {
                        if (hitObject.StartTime >= sections[i].StartTimeMs && hitObject.StartTime < sections[i].EndTimeMs)
                        {
                            sectionId = i;
                            break;
                        }
                    }
                }

                if (!sectionAccumulator.ContainsKey(sectionId))
                    sectionAccumulator[sectionId] = new SectionAccumulator();

                var acc = sectionAccumulator[sectionId];
                acc.Total++;

                if (!isMiss)
                    acc.Hits++;

                if (isMiss)
                    acc.Misses++;

                acc.WeightSum += weight;

                if (!double.IsNaN(hitEvent.TimeOffset) && Math.Abs(hitEvent.TimeOffset) < 500 && (!isMiss || hitEvent.Result == HitResult.Good))
                {
                    acc.OffsetSum += hitEvent.TimeOffset;
                    acc.OffsetCount++;
                    meanOffset += hitEvent.TimeOffset;
                    offsetCount++;
                }

                if (hitObject is IHasColumn hasColumn)
                {
                    int col = hasColumn.Column;

                    if (col > maxColumn)
                        maxColumn = col;

                    columnTotalsDict[col] = columnTotalsDict.TryGetValue(col, out int total) ? total + 1 : 1;

                    if (isMiss)
                    {
                        columnMissesDict[col] = columnMissesDict.TryGetValue(col, out int cMiss) ? cMiss + 1 : 1;
                        acc.ColumnMisses[col] = acc.ColumnMisses.TryGetValue(col, out int sectionColMiss) ? sectionColMiss + 1 : 1;
                    }

                    columnWeightSum[col] = columnWeightSum.TryGetValue(col, out double weightSum) ? weightSum + weight : weight;
                }

                string typeName = hitObject.GetType().Name;
                bool isTail = typeName.Contains("Tail", StringComparison.OrdinalIgnoreCase);

                if (isTail)
                {
                    lnReleaseTotal++;

                    if (!isMiss)
                        lnReleaseHits++;
                    else
                        acc.LnReleaseErrors++;
                }
            }

            var sectionInsights = new List<RenmaSectionInsight>();

            if (sections != null && sections.Count > 0)
            {
                foreach (var pair in sectionAccumulator.OrderBy(p => p.Key))
                {
                    if (pair.Key < 0 || pair.Key >= sections.Count)
                        continue;

                    var section = sections[pair.Key];
                    var acc = pair.Value;
                    var topCol = acc.ColumnMisses.Count > 0
                        ? acc.ColumnMisses.OrderByDescending(p => p.Value).First()
                        : new KeyValuePair<int, int>(-1, 0);

                    sectionInsights.Add(new RenmaSectionInsight
                    {
                        StartTimeMs = section.StartTimeMs,
                        EndTimeMs = section.EndTimeMs,
                        DominantPattern = section.DominantPattern,
                        AverageNps = section.AverageNps,
                        Total = acc.Total,
                        Hits = acc.Hits,
                        Misses = acc.Misses,
                        Accuracy = acc.Total > 0 ? acc.WeightSum / acc.Total : 0,
                        MeanOffset = acc.OffsetCount > 0 ? acc.OffsetSum / acc.OffsetCount : 0,
                        TopColumn = topCol.Key,
                        TopColumnMisses = topCol.Value,
                        LnReleaseErrors = acc.LnReleaseErrors,
                    });
                }
            }
            else
            {
                // No section map available: derive sections from 10-second buckets using the hit events.
                foreach (var pair in sectionAccumulator)
                {
                    var acc = pair.Value;
                    sectionInsights.Add(new RenmaSectionInsight
                    {
                        StartTimeMs = pair.Key * 10000,
                        EndTimeMs = (pair.Key + 1) * 10000,
                        DominantPattern = "Mixed",
                        AverageNps = 0,
                        Total = acc.Total,
                        Hits = acc.Hits,
                        Misses = acc.Misses,
                        Accuracy = acc.Total > 0 ? acc.WeightSum / acc.Total : 0,
                        MeanOffset = acc.OffsetCount > 0 ? acc.OffsetSum / acc.OffsetCount : 0,
                        LnReleaseErrors = acc.LnReleaseErrors,
                    });
                }
            }

            RenmaSectionInsight? weakSection = null;

            foreach (var section in sectionInsights)
            {
                if (section.Total < 2)
                    continue;

                if (weakSection == null
                    || section.Accuracy < weakSection.Accuracy - 0.005
                    || (Math.Abs(section.Accuracy - weakSection.Accuracy) <= 0.005 && section.Misses > weakSection.Misses))
                {
                    weakSection = section;
                }
            }

            int weakColumn = columnMissesDict.Count > 0 ? columnMissesDict.OrderByDescending(p => p.Value).First().Key : -1;
            double lnReleaseAcc = lnReleaseTotal > 0 ? lnReleaseHits / (double)lnReleaseTotal : 1;

            var columnTotals = new int[maxColumn + 1];
            var columnMisses = new int[maxColumn + 1];
            var columnAccuracy = new double[maxColumn + 1];

            for (int col = 0; col <= maxColumn; col++)
            {
                columnTotals[col] = columnTotalsDict.TryGetValue(col, out int t) ? t : 0;
                columnMisses[col] = columnMissesDict.TryGetValue(col, out int m) ? m : 0;
                columnAccuracy[col] = columnTotals[col] > 0 ? columnWeightSum[col] / columnTotals[col] : 1;
            }

            double accuracy = score.Accuracy;
            double mean = offsetCount > 0 ? meanOffset / offsetCount : 0;
            double ur = entryUnstableRate ?? (score.HitEvents.Count > 0 ? score.HitEvents.CalculateUnstableRate()?.Result ?? 0 : 0);

            summaryBuilder.Append($"Accuracy {accuracy * 100:0.00}%");

            if (misses > 0)
                summaryBuilder.Append($" · {misses} miss{(misses == 1 ? string.Empty : "es")}");

            if (offsetCount > 0)
                summaryBuilder.Append($" · avg timing {mean:+0.0;-0.0;0.0} ms");

            if (ur > 0)
                summaryBuilder.Append($" · UR {ur:0}");

            summaryBuilder.Append('.');

            if (weakSection != null)
            {
                summaryBuilder.Append($" Weakest section: {PracticeTheme.FormatTime(weakSection.StartTimeMs)}–{PracticeTheme.FormatTime(weakSection.EndTimeMs)} ({weakSection.DominantPattern}, {weakSection.AverageNps:0.0} NPS) at {weakSection.Accuracy * 100:0}% with {weakSection.Misses} miss{(weakSection.Misses == 1 ? string.Empty : "es")}.");

                if (weakSection.TopColumn >= 0)
                    summaryBuilder.Append($" Most misses in that section landed in column {weakSection.TopColumn + 1}.");

                if (weakSection.LnReleaseErrors > 0)
                    summaryBuilder.Append($" {weakSection.LnReleaseErrors} LN release{(weakSection.LnReleaseErrors == 1 ? string.Empty : "s")} were dropped there.");
            }

            if (weakColumn >= 0)
                summaryBuilder.Append($" Overall, most misses landed in column {weakColumn + 1}.");

            if (lnReleaseTotal >= 3 && lnReleaseAcc < 0.95)
                summaryBuilder.Append($" LN release accuracy was {lnReleaseAcc * 100:0}%.");

            string suggested;

            if (weakSection != null)
            {
                string pattern = weakSection.DominantPattern;
                string colText = weakSection.TopColumn >= 0 ? $" and column {weakSection.TopColumn + 1} hits" : string.Empty;
                suggested = $"Loop {PracticeTheme.FormatTime(weakSection.StartTimeMs)}–{PracticeTheme.FormatTime(weakSection.EndTimeMs)} ({pattern}) at 0.90–0.92x focusing on column {weakSection.TopColumn + 1}{colText} until accuracy there is above 97%, then return to 1.00x.";
            }
            else if (lnReleaseTotal >= 3 && lnReleaseAcc < 0.95)
            {
                suggested = "Practice LN release timing on a hold-focused map at 0.90x before raising rate.";
            }
            else if (misses > 0)
            {
                suggested = "Repeat the map at 0.92x and focus on clean hits before pushing rate.";
            }
            else
            {
                suggested = "Push into a slightly harder map or raise the rate by 0.05x.";
            }

            string spread = columnTotals.Length > 0
                ? "Column accuracy: " + string.Join(" · ", Enumerable.Range(0, columnTotals.Length).Select(c => $"C{c + 1} {columnAccuracy[c] * 100:0}% ({columnMisses[c]} miss{(columnMisses[c] == 1 ? string.Empty : "es")})"))
                : string.Empty;

            return new RenmaAttemptInsight
            {
                MapKey = mapKey,
                MapTitle = mapTitle,
                MapDifficulty = mapDifficulty,
                AttemptDate = score.Date,
                Summary = summaryBuilder.ToString(),
                SuggestedAction = suggested,
                SpreadSummary = spread,
                Accuracy = accuracy,
                Misses = misses,
                MeanOffset = mean,
                UnstableRate = ur,
                WeakSectionPattern = weakSection?.DominantPattern,
                WeakSectionStartMs = weakSection?.StartTimeMs ?? 0,
                WeakSectionEndMs = weakSection?.EndTimeMs ?? 0,
                WeakSectionAccuracy = weakSection?.Accuracy ?? 1,
                WeakSectionMisses = weakSection?.Misses ?? 0,
                WeakColumn = weakColumn,
                LnReleaseAccuracy = lnReleaseAcc,
                Count = totalJudged,
                Sections = sectionInsights,
                ColumnTotals = columnTotals,
                ColumnMisses = columnMisses,
                ColumnAccuracy = columnAccuracy,
            };
        }

        public static RenmaAttemptInsight? AnalyzeLatest(PracticeDataStore store, out PracticeMapEntry? entry, osu.Framework.Platform.Storage? storage = null)
        {
            if (storage != null)
            {
                var persisted = RenmaAttemptTelemetry.TryLoadLatest(storage);

                if (persisted != null)
                {
                    entry = store.Entries.FirstOrDefault(e => !string.IsNullOrEmpty(persisted.MapKey) && e.Beatmap.ID.ToString() == persisted.MapKey)
                            ?? store.Entries.OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue).FirstOrDefault();

                    return persisted;
                }
            }

            entry = store.Entries.Where(e => e.PlayCount > 0)
                         .OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue)
                         .FirstOrDefault();

            if (entry?.Scores.Count == 0)
                return null;

            var latest = entry!.Scores.OrderByDescending(s => s.Date).First();
            return Analyze(entry, latest);
        }

        private sealed class SectionAccumulator
        {
            public int Total;
            public int Hits;
            public int Misses;
            public double WeightSum;
            public double OffsetSum;
            public int OffsetCount;
            public int LnReleaseErrors;
            public readonly Dictionary<int, int> ColumnMisses = new Dictionary<int, int>();
        }
    }
}
