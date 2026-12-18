using System;
using System.Collections.Generic;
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

    internal sealed class RenmaAttemptInsight
    {
        public string Summary { get; init; } = string.Empty;
        public string SuggestedAction { get; init; } = string.Empty;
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
    }

    internal static class RenmaAttemptAnalyzer
    {
        public static RenmaAttemptInsight Analyze(PracticeMapEntry? entry, ScoreInfo score)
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
                    Summary = fallback,
                    SuggestedAction = misses > 0 ? "Loop the hardest section at a slightly lower rate until misses drop." : "Push the rate or move to a slightly harder map.",
                    Accuracy = score.Accuracy,
                    Misses = misses,
                    UnstableRate = entry?.UnstableRate ?? 0,
                };
            }

            var hitEvents = events.Where(e => e.HitObject != null).ToList();
            double meanOffset = 0;
            int offsetCount = 0;
            var columnMisses = new Dictionary<int, int>();
            var sectionStats = new Dictionary<int, (int total, int hits, int misses, double offsetSum, int offsetCount)>();
            var sections = entry?.Analysis?.PatternSections;
            int lnReleaseTotal = 0;
            int lnReleaseHits = 0;

            foreach (var hitEvent in hitEvents)
            {
                var hitObject = hitEvent.HitObject;
                bool isHit = hitEvent.Result.IsHit();
                bool isMiss = hitEvent.Result.IsMiss();

                if (!isMiss && !hitEvent.Result.IsHit())
                    isMiss = true;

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

                if (!sectionStats.ContainsKey(sectionId))
                    sectionStats[sectionId] = (0, 0, 0, 0, 0);

                var stat = sectionStats[sectionId];
                stat.total++;

                if (isHit)
                    stat.hits++;
                else if (isMiss)
                    stat.misses++;

                if (isHit && !double.IsNaN(hitEvent.TimeOffset) && Math.Abs(hitEvent.TimeOffset) < 500)
                {
                    stat.offsetSum += hitEvent.TimeOffset;
                    stat.offsetCount++;
                    meanOffset += hitEvent.TimeOffset;
                    offsetCount++;
                }

                sectionStats[sectionId] = stat;

                if (hitObject is IHasColumn hasColumn)
                {
                    if (isMiss)
                        columnMisses[hasColumn.Column] = columnMisses.TryGetValue(hasColumn.Column, out int count) ? count + 1 : 1;

                    string typeName = hitObject.GetType().Name;
                    bool isTail = typeName.Contains("Tail", StringComparison.OrdinalIgnoreCase);

                    if (isTail)
                    {
                        lnReleaseTotal++;
                        if (isHit)
                            lnReleaseHits++;
                    }
                }
            }

            double accuracy = score.Accuracy;
            double mean = offsetCount > 0 ? meanOffset / offsetCount : 0;

            int weakSectionId = -1;
            double weakAcc = 1;
            int weakMisses = 0;

            foreach (var pair in sectionStats)
            {
                var stat = pair.Value;

                if (stat.total < 3)
                    continue;

                double secAcc = stat.total > 0 ? stat.hits / (double)stat.total : 0;

                if (weakSectionId < 0 || secAcc < weakAcc || (Math.Abs(secAcc - weakAcc) < 0.01 && stat.misses > weakMisses))
                {
                    weakSectionId = pair.Key;
                    weakAcc = secAcc;
                    weakMisses = stat.misses;
                }
            }

            int weakColumn = columnMisses.Count > 0 ? columnMisses.OrderByDescending(p => p.Value).First().Key : -1;
            double lnReleaseAcc = lnReleaseTotal > 0 ? lnReleaseHits / (double)lnReleaseTotal : 1;

            summaryBuilder.Append($"Accuracy {accuracy * 100:0.00}%");

            if (misses > 0)
                summaryBuilder.Append($" · {misses} miss{(misses == 1 ? string.Empty : "es")}");

            if (offsetCount > 0)
                summaryBuilder.Append($" · avg timing {mean:+0.0;-0.0;0.0} ms");

            if (entry?.UnstableRate is > 0)
                summaryBuilder.Append($" · UR {entry.UnstableRate:0}");

            summaryBuilder.Append('.');

            if (weakSectionId >= 0 && sections != null && weakSectionId < sections.Count)
            {
                var section = sections[weakSectionId];
                summaryBuilder.Append($" Weakest section: {PracticeTheme.FormatTime(section.StartTimeMs)}–{PracticeTheme.FormatTime(section.EndTimeMs)} ({section.DominantPattern}, {section.AverageNps:0.0} NPS) at {weakAcc * 100:0}% with {weakMisses} misses.");
            }

            if (weakColumn >= 0)
                summaryBuilder.Append($" Most misses landed in column {weakColumn + 1}.");

            if (lnReleaseTotal >= 3 && lnReleaseAcc < 0.95)
                summaryBuilder.Append($" LN release accuracy was {lnReleaseAcc * 100:0}%.");

            string suggested;

            if (weakSectionId >= 0 && sections != null && weakSectionId < sections.Count)
            {
                var section = sections[weakSectionId];
                suggested = $"Loop {PracticeTheme.FormatTime(section.StartTimeMs)}–{PracticeTheme.FormatTime(section.EndTimeMs)} ({section.DominantPattern}) at 0.90–0.92x, then return to 1.00x.";
            }
            else if (lnReleaseTotal >= 3 && lnReleaseAcc < 0.95)
                suggested = "Practice LN release timing on a hold-focused map at 0.90x before raising rate.";
            else if (misses > 0)
                suggested = "Repeat the map at 0.92x and focus on clean hits before pushing rate.";
            else
                suggested = "Push into a slightly harder map or raise the rate by 0.05x.";

            return new RenmaAttemptInsight
            {
                Summary = summaryBuilder.ToString(),
                SuggestedAction = suggested,
                Accuracy = accuracy,
                Misses = misses,
                MeanOffset = mean,
                UnstableRate = entry?.UnstableRate ?? 0,
                WeakSectionPattern = weakSectionId >= 0 && sections != null && weakSectionId < sections.Count ? sections[weakSectionId].DominantPattern : null,
                WeakSectionStartMs = weakSectionId >= 0 && sections != null && weakSectionId < sections.Count ? sections[weakSectionId].StartTimeMs : 0,
                WeakSectionEndMs = weakSectionId >= 0 && sections != null && weakSectionId < sections.Count ? sections[weakSectionId].EndTimeMs : 0,
                WeakSectionAccuracy = weakAcc,
                WeakSectionMisses = weakMisses,
                WeakColumn = weakColumn,
                LnReleaseAccuracy = lnReleaseAcc,
                Count = totalJudged,
            };
        }

        public static RenmaAttemptInsight? AnalyzeLatest(PracticeDataStore store, out PracticeMapEntry? entry)
        {
            entry = store.Entries.Where(e => e.PlayCount > 0)
                         .OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue)
                         .FirstOrDefault();

            if (entry?.Scores.Count == 0)
                return null;

            var latest = entry!.Scores.OrderByDescending(s => s.Date).First();
            return Analyze(entry, latest);
        }
    }
}
