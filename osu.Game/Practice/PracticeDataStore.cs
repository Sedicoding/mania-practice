using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text.Json;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using Realms;

namespace osu.Game.Practice
{
    internal sealed class PracticeMapEntry
    {
        public BeatmapInfo Beatmap { get; }
        public BeatmapSetInfo Set { get; }

        public string Title { get; }
        public string Artist { get; }
        public string Creator { get; }
        public string DifficultyName { get; }
        public string SearchText { get; }
        public int KeyCount { get; }
        public double Stars { get; set; }
        public double Bpm { get; }
        public double Length { get; }

        public List<ScoreInfo> Scores { get; } = new List<ScoreInfo>();
        public double BestAccuracy { get; set; }
        public double AverageAccuracy { get; set; }
        public DateTimeOffset? LastPlayed { get; set; }
        public double? UnstableRate { get; set; }
        public MapAnalysis? Analysis { get; set; }
        public bool AnalysisUnavailable { get; set; }

        public string TitleDisplay => Title;
        public string ArtistDisplay => Artist;
        public string KeyModeLabel => $"{KeyCount}K";
        public string LengthText => PracticeTheme.FormatTime(Length);
        public string BpmText => Bpm > 0 ? PracticeTheme.Num(Bpm, "0.##") : "—";
        public string StarsText => Stars > 0 ? PracticeTheme.Num(Stars, "0.##") : "—";
        public int PlayCount => Scores.Count;
        public bool HasPlayed => PlayCount > 0;

        public PracticeMapEntry(BeatmapSetInfo set, BeatmapInfo beatmap, Ruleset maniaRuleset)
        {
            Set = set;
            Beatmap = beatmap;

            Title = !string.IsNullOrWhiteSpace(beatmap.Metadata.TitleUnicode) ? beatmap.Metadata.TitleUnicode : beatmap.Metadata.Title;
            Artist = !string.IsNullOrWhiteSpace(beatmap.Metadata.ArtistUnicode) ? beatmap.Metadata.ArtistUnicode : beatmap.Metadata.Artist;
            Creator = beatmap.Metadata.Author.Username;
            DifficultyName = string.IsNullOrWhiteSpace(beatmap.DifficultyName) ? "Normal" : beatmap.DifficultyName;
            KeyCount = maniaRuleset.GetVariantForBeatmap(beatmap);

            // Converted beatmaps carry the star rating of their original ruleset (e.g. osu!standard),
            // not the mania rating shown and played in this client. Those are resolved through the mania difficulty cache instead.
            Stars = beatmap.Ruleset.ShortName.Equals(PracticeGame.ruleset_name, StringComparison.OrdinalIgnoreCase) && beatmap.StarRating > 0
                ? beatmap.StarRating
                : -1;
            Bpm = beatmap.BPM;
            Length = beatmap.Length;

            SearchText = $"{Title} {Artist} {Creator} {DifficultyName} {beatmap.Metadata.Tags} {KeyCount}K".ToLowerInvariant();
        }
    }

    internal sealed class PracticeCollectionInfo
    {
        public Guid ID { get; }
        public string Name { get; }
        public HashSet<string> Hashes { get; }

        public PracticeCollectionInfo(Guid id, string name, IEnumerable<string> hashes)
        {
            ID = id;
            Name = name;
            Hashes = new HashSet<string>(hashes, StringComparer.OrdinalIgnoreCase);
        }
    }

    internal sealed class MapAnalysis
    {
        public const int CurrentVersion = 7;

        public int Version { get; init; } = CurrentVersion;
        public int TotalNotes { get; init; }
        public int HoldNotes { get; init; }
        public double DurationMs { get; init; }
        public double AverageNps { get; init; }
        public double PeakNps { get; init; }
        public double ChordRatio { get; init; }
        public double HoldRatio { get; init; }
        public double Bpm { get; init; }
        public string DominantSkillset { get; init; } = "Streams";
        public Dictionary<string, double> PatternScores { get; init; } = new Dictionary<string, double>();
        public List<string> PatternTags { get; init; } = new List<string>();
        public double RowDensity { get; init; }
        public double AverageChordSize { get; init; }
        public int MaxChordSize { get; init; }
        public int MaxJackRun { get; init; }
        public double[] Timeline { get; init; } = Array.Empty<double>();
        public List<VSRGPatternSection> PatternSections { get; init; } = new List<VSRGPatternSection>();
        public double Confidence { get; init; }
        public double SustainedNps { get; init; }
        public double BurstNps { get; init; }
        public double TrillRatio { get; init; }
        public double HandBalance { get; init; }
        public double ColumnEntropy { get; init; }
        public double AnchorRatio { get; init; }
        public double HoldDurationRatio { get; init; }
        public double LnCoverageRatio { get; init; }
        public double AverageHoldDurationMs { get; init; }
        public int MaxSimultaneousHolds { get; init; }
        public double SpeedDemand { get; init; }
        public double StaminaDemand { get; init; }
        public double TechnicalDemand { get; init; }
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
        public int JumpPatternRunCount { get; init; }
        public int HandPatternRunCount { get; init; }
        public double JumpPatternRatio { get; init; }
        public double HandPatternRatio { get; init; }
        public double JumpstreamRatio { get; init; }
        public double HandstreamRatio { get; init; }
        public double TechnicalRatio { get; init; }
        public double DumpstreamRatio { get; init; }
        public double SnapComplexity { get; init; }
        public double RowConsistency { get; init; }
        public double HybridRatio { get; init; }
        public double IrregularSnapRatio { get; init; }
        public MinaCalcResult? MinaCalc { get; init; }
        public Dictionary<float, MinaCalcResult> MinaRateCurve { get; init; } = new Dictionary<float, MinaCalcResult>();

        public string DominantPattern => DominantSkillset;

        public double DensityScore => Math.Clamp(AverageNps / 12.0, 0, 1);
        public double PeakDensityScore => Math.Clamp(PeakNps / 18.0, 0, 1);
        public double ChordScore => Math.Clamp(ChordRatio, 0, 1);
        public double LongNoteScore => Math.Clamp(HoldRatio, 0, 1);
    }

    internal partial class PracticeDataStore : Component
    {
        private readonly BeatmapManager beatmaps;
        private readonly RealmAccess realm;
        private readonly RulesetStore rulesets;
        private readonly BeatmapDifficultyCache difficultyCache;
        private readonly IAPIProvider api;
        private readonly Storage storage;
        private readonly Dictionary<string, MapAnalysis> analysisCache = new Dictionary<string, MapAnalysis>();
        private bool analysisCacheSaveScheduled;
        private const string analysis_cache_prefix = "analysis-cache-v";

        private readonly ConcurrentDictionary<Guid, Task<MapAnalysis?>> pendingAnalysis = new ConcurrentDictionary<Guid, Task<MapAnalysis?>>();
        private readonly SemaphoreSlim analysisSemaphore = new SemaphoreSlim(2);
        private readonly ConcurrentDictionary<Guid, byte> pendingDifficulty = new ConcurrentDictionary<Guid, byte>();
        private readonly ConcurrentDictionary<Guid, double?> starCache = new ConcurrentDictionary<Guid, double?>();

        public List<PracticeMapEntry> Entries { get; } = new List<PracticeMapEntry>();
        public List<ScoreInfo> AllScores { get; } = new List<ScoreInfo>();
        public List<PracticeCollectionInfo> Collections { get; } = new List<PracticeCollectionInfo>();
        public RulesetInfo? ManiaRuleset { get; private set; }

        public event Action? Changed;

        public PracticeDataStore(BeatmapManager beatmaps, RealmAccess realm, RulesetStore rulesets, BeatmapDifficultyCache difficultyCache, IAPIProvider api, Storage storage)
        {
            this.beatmaps = beatmaps;
            this.realm = realm;
            this.rulesets = rulesets;
            this.difficultyCache = difficultyCache;
            this.api = api;
            this.storage = storage;
            loadAnalysisCache();
        }

        public string LocalUsername
        {
            get
            {
                string? username = api.LocalUser.Value?.Username;
                return string.IsNullOrWhiteSpace(username) || username.Equals("Guest", StringComparison.OrdinalIgnoreCase) ? "Local Player" : username;
            }
        }

        public void Load()
        {
            var loadStopwatch = System.Diagnostics.Stopwatch.StartNew();
            ManiaRuleset = rulesets.GetRuleset(PracticeGame.ruleset_name);

            Entries.Clear();
            AllScores.Clear();
            Collections.Clear();

            if (ManiaRuleset != null)
            {
                loadBeatmaps();
                attachCachedAnalyses();
            }

            loadScores();
            loadCollections();
            PracticeLazerTransfer.RestoreCollectionsIfNeeded(realm);
            loadCollections();

            // Resolve mania difficulty ratings only for recently played entries on startup; large osu!lazer libraries
            // must not trigger thousands of background difficulty calculations and freeze gameplay.
            foreach (var entry in Entries.Where(e => e.PlayCount > 0).OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue).Take(20))
                RequestDifficulty(entry, _ => { });

            loadStopwatch.Stop();
            Logger.Log($"Renma data store loaded {Entries.Count} beatmap difficulties, {AllScores.Count} scores and {Collections.Count} collections in {loadStopwatch.ElapsedMilliseconds} ms.");
            Changed?.Invoke();
        }

        private void loadBeatmaps()
        {
            var maniaRuleset = ManiaRuleset!.CreateInstance();
            foreach (var set in beatmaps.GetAllUsableBeatmapSets())
            {
                foreach (var beatmap in set.Beatmaps)
                {
                    if (beatmap.Hidden)
                        continue;

                    if (!beatmap.AllowGameplayWithRuleset(ManiaRuleset!, allowConversion: true))
                        continue;

                    Entries.Add(new PracticeMapEntry(set, beatmap, maniaRuleset));
                }
            }

            Entries.Sort((a, b) =>
            {
                int title = string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
                if (title != 0)
                    return title;
                return string.Compare(a.DifficultyName, b.DifficultyName, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void loadScores()
        {
            try
            {
                var scores = realm.Run(r =>
                {
                    int userId = api.LocalUser.Value?.Id ?? 1;
                    return r.GetAllLocalScoresForUser(userId)
                            .AsEnumerable()
                            .Where(s => s.Ruleset?.ShortName == PracticeGame.ruleset_name)
                            .OrderByDescending(s => s.Date)
                            .ToList()
                            .Detach();
                });

                AllScores.AddRange(scores);

                foreach (var entry in Entries)
                {
                    entry.Scores.Clear();
                    entry.Scores.AddRange(AllScores.Where(s => matchesScore(entry, s)));

                    if (entry.Scores.Count > 0)
                    {
                        entry.BestAccuracy = entry.Scores.Max(s => s.Accuracy);
                        entry.AverageAccuracy = entry.Scores.Average(s => s.Accuracy);
                        entry.LastPlayed = entry.Scores.Max(s => s.Date);

                        var best = entry.Scores.OrderByDescending(s => s.Accuracy).First();
                        if (best.HitEvents.Count > 0)
                        {
                            try
                            {
                                entry.UnstableRate = best.HitEvents.CalculateUnstableRate()?.Result;
                            }
                            catch
                            {
                                entry.UnstableRate = null;
                            }
                        }
                    }
                    else
                    {
                        entry.BestAccuracy = 0;
                        entry.AverageAccuracy = 0;
                        entry.LastPlayed = null;
                        entry.UnstableRate = null;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to load local practice scores.");
            }
        }

        private static bool matchesScore(PracticeMapEntry entry, ScoreInfo score)
        {
            if (score.BeatmapInfo != null && score.BeatmapInfo.ID == entry.Beatmap.ID)
                return true;

            return !string.IsNullOrEmpty(score.BeatmapHash) && string.Equals(score.BeatmapHash, entry.Beatmap.Hash, StringComparison.OrdinalIgnoreCase);
        }

        private void loadCollections()
        {
            try
            {
                var realmCollections = realm.Run(r => r.All<BeatmapCollection>().OrderBy(c => c.Name).AsEnumerable().ToList().Detach());

                foreach (var collection in realmCollections)
                {
                    Collections.Add(new PracticeCollectionInfo(collection.ID, collection.Name, collection.BeatmapMD5Hashes));
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to load local collections.");
            }
        }

        public void CreateCollection(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return;

            realm.Write(r => r.Add(new BeatmapCollection(name.Trim())));
            loadCollections();
            Changed?.Invoke();
        }

        private static string entryHash(PracticeMapEntry entry) => !string.IsNullOrEmpty(entry.Beatmap.MD5Hash) ? entry.Beatmap.MD5Hash : entry.Beatmap.Hash;

        public bool IsFavourite(PracticeMapEntry entry)
        {
            string hash = entryHash(entry);
            return Collections.Any(c => (c.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase) || c.Name.Equals("Favourites", StringComparison.OrdinalIgnoreCase)) && (c.Hashes.Contains(hash) || c.Hashes.Contains(entry.Beatmap.Hash)));
        }

        public bool ToggleFavourite(PracticeMapEntry entry)
        {
            string hash = entryHash(entry);
            bool added = false;

            try
            {
                realm.Write(r =>
                {
                    var collection = r.All<BeatmapCollection>()
                                      .AsEnumerable()
                                      .FirstOrDefault(c => c.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase) || c.Name.Equals("Favourites", StringComparison.OrdinalIgnoreCase));

                    if (collection == null)
                    {
                        collection = new BeatmapCollection("Favorites");
                        r.Add(collection);
                    }

                    if (collection.BeatmapMD5Hashes.Contains(hash))
                    {
                        collection.BeatmapMD5Hashes.Remove(hash);
                        added = false;
                    }
                    else
                    {
                        collection.BeatmapMD5Hashes.Add(hash);
                        added = true;
                    }

                    collection.LastModified = DateTimeOffset.UtcNow;
                });

                loadCollections();
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to toggle favourite beatmap.");
            }

            return added;
        }

        public void RequestDifficulty(PracticeMapEntry entry, Action<double> onLoaded)
        {
            if (entry.Stars > 0)
            {
                onLoaded(entry.Stars);
                return;
            }

            if (starCache.TryGetValue(entry.Beatmap.ID, out double? cached))
            {
                if (cached != null)
                {
                    entry.Stars = cached.Value;
                    onLoaded(cached.Value);
                }
                return;
            }

            pendingDifficulty.TryAdd(entry.Beatmap.ID, 0);

            var ruleset = ManiaRuleset ?? entry.Beatmap.Ruleset;

            difficultyCache.GetDifficultyAsync(entry.Beatmap, ruleset, Array.Empty<Mod>())
                           .ContinueWith(task =>
                           {
                               double? stars = task.IsCompletedSuccessfully && task.GetResultSafely() != null ? task.GetResultSafely()!.Value.Stars : null;
                               Schedule(() =>
                               {
                                   pendingDifficulty.TryRemove(entry.Beatmap.ID, out _);
                                   if (stars != null)
                                   {
                                       starCache[entry.Beatmap.ID] = stars;
                                       entry.Stars = stars.Value;
                                       onLoaded(stars.Value);
                                   }
                               });
                           }, TaskScheduler.Default);
        }

        public void RequestAnalysis(PracticeMapEntry entry, Action<MapAnalysis?> onLoaded)
        {
            if (entry.Analysis != null)
            {
                onLoaded(entry.Analysis);
                return;
            }

            if (entry.AnalysisUnavailable)
            {
                onLoaded(null);
                return;
            }

            Task<MapAnalysis?> task = pendingAnalysis.GetOrAdd(entry.Beatmap.ID, _ => Task.Run(() =>
            {
                analysisSemaphore.Wait();

                try
                {
                    return computeAnalysis(entry);
                }
                finally
                {
                    analysisSemaphore.Release();
                }
            }));

            task.ContinueWith(t =>
            {
                MapAnalysis? analysis = t.IsCompletedSuccessfully ? t.GetResultSafely() : null;

                Schedule(() =>
                {
                    pendingAnalysis.TryRemove(entry.Beatmap.ID, out _);
                    if (analysis != null)
                    {
                        entry.Analysis = analysis;
                        analysisCache[entry.Beatmap.ID.ToString()] = analysis;
                        scheduleAnalysisCacheSave();
                    }
                    else
                    {
                        entry.AnalysisUnavailable = true;
                    }

                    onLoaded(analysis);
                });
            }, TaskScheduler.Default);
        }

        private string getAnalysisCacheFilename() => $"{analysis_cache_prefix}{MapAnalysis.CurrentVersion}.json";

        private void loadAnalysisCache()
        {
            try
            {
                string filename = getAnalysisCacheFilename();

                if (!storage.Exists(filename))
                    return;

                using var stream = storage.GetStream(filename, FileAccess.Read, FileMode.Open);
                var loaded = JsonSerializer.Deserialize<Dictionary<string, MapAnalysis>>(stream);

                if (loaded != null)
                {
                    analysisCache.Clear();

                    foreach (var pair in loaded)
                        analysisCache[pair.Key] = pair.Value;

                    Logger.Log($"Loaded {analysisCache.Count} cached MinaCalc analyses.");
                }
            }
            catch (Exception ex)
            {
                Logger.Log($"Failed to load analysis cache: {ex.Message}");
            }
        }

        private void attachCachedAnalyses()
        {
            if (analysisCache.Count == 0)
                return;

            foreach (var entry in Entries)
            {
                if (analysisCache.TryGetValue(entry.Beatmap.ID.ToString(), out var cached))
                    entry.Analysis = cached;
            }
        }

        private void scheduleAnalysisCacheSave()
        {
            if (analysisCacheSaveScheduled)
                return;

            analysisCacheSaveScheduled = true;
            Scheduler.AddDelayed(saveAnalysisCache, 1200);
        }

        private void saveAnalysisCache()
        {
            analysisCacheSaveScheduled = false;

            try
            {
                using var stream = storage.GetStream(getAnalysisCacheFilename(), FileAccess.Write, FileMode.Create);
                JsonSerializer.Serialize(stream, analysisCache);
            }
            catch (Exception ex)
            {
                Logger.Log($"Failed to save analysis cache: {ex.Message}");
            }
        }

        private MapAnalysis? computeAnalysis(PracticeMapEntry entry)
        {
            try
            {
                if (ManiaRuleset == null)
                    return null;

                var working = beatmaps.GetWorkingBeatmap(entry.Beatmap, refetch: true);
                var playable = working.GetPlayableBeatmap(ManiaRuleset, Array.Empty<Mod>());

                var objects = playable.HitObjects;
                if (objects.Count == 0)
                    return null;

                MinaCalcInterop.TryCalculateRates(objects, entry.KeyCount, MinaCalcInterop.DefaultRateCurve, out var minaCurve);
                MinaCalcResult? minaResult = minaCurve.TryGetValue(1f, out var calculatedMina) ? calculatedMina : null;

                double start = objects.Min(h => h.StartTime);
                double end = objects.Max(h => h is IHasDuration d ? Math.Max(d.EndTime, h.StartTime) : h.StartTime);
                double duration = Math.Max(1000, end - start);

                int totalNotes = objects.Count;
                int holdNotes = objects.Count(h => h is IHasDuration d && d.EndTime > h.StartTime + 1);

                var groups = objects.GroupBy(h => (long)Math.Round(h.StartTime)).ToList();
                double chordGroups = groups.Count(g => g.Count() > 1);
                double chordRatio = groups.Count == 0 ? 0 : chordGroups / groups.Count;

                double averageNps = totalNotes / (duration / 1000.0);

                double peakNps = 0;
                if (objects.Count > 0)
                {
                    int windowEndIndex = 0;
                    for (int i = 0; i < objects.Count; i++)
                    {
                        double windowStart = objects[i].StartTime;
                        if (windowEndIndex < i)
                            windowEndIndex = i;

                        while (windowEndIndex < objects.Count && objects[windowEndIndex].StartTime < windowStart + 1000)
                            windowEndIndex++;

                        peakNps = Math.Max(peakNps, windowEndIndex - i);
                    }
                }

                const int bins = 112;
                var counts = new int[bins];
                foreach (var hitObject in objects)
                {
                    int bin = (int)Math.Floor((hitObject.StartTime - start) / duration * (bins - 1));
                    counts[Math.Clamp(bin, 0, bins - 1)]++;
                }
                int maxCount = Math.Max(1, counts.Max());
                double[] timeline = counts.Select(c => c / (double)maxCount).ToArray();

                double holdRatio = totalNotes == 0 ? 0 : holdNotes / (double)totalNotes;

                var profile = VSRGPatternClassifier.Analyze(objects, entry.KeyCount, entry.Bpm, playable.ControlPointInfo?.TimingPoints);

                string dominant = profile?.DominantPattern ?? "Streams";
                Dictionary<string, double> patternScores = profile != null
                    ? profile.Scores.ToDictionary(p => p.Key, p => p.Value)
                    : new Dictionary<string, double> { ["Streams"] = 100 };

                return new MapAnalysis
                {
                    TotalNotes = totalNotes,
                    HoldNotes = holdNotes,
                    DurationMs = duration,
                    AverageNps = averageNps,
                    PeakNps = peakNps,
                    ChordRatio = chordRatio,
                    HoldRatio = holdRatio,
                    Bpm = entry.Bpm,
                    DominantSkillset = dominant,
                    PatternScores = patternScores,
                    PatternTags = profile?.Tags?.ToList() ?? new List<string>(),
                    RowDensity = profile?.RowDensity ?? 0,
                    AverageChordSize = profile?.AverageChordSize ?? (totalNotes / (double)Math.Max(1, groups.Count)),
                    MaxChordSize = profile?.MaxChordSize ?? groups.Max(g => g.Count()),
                    MaxJackRun = profile?.MaxJackRun ?? 1,
                    Timeline = timeline,
                    PatternSections = profile?.Sections?.ToList() ?? new List<VSRGPatternSection>(),
                    Confidence = profile?.Confidence ?? 0,
                    SustainedNps = profile?.SustainedNps ?? 0,
                    BurstNps = profile?.BurstNps ?? 0,
                    TrillRatio = profile?.TrillRatio ?? 0,
                    HandBalance = profile?.HandBalance ?? 0,
                    ColumnEntropy = profile?.ColumnEntropy ?? 0,
                    AnchorRatio = profile?.AnchorRatio ?? 0,
                    HoldDurationRatio = profile?.HoldDurationRatio ?? 0,
                    LnCoverageRatio = profile?.LnCoverageRatio ?? 0,
                    AverageHoldDurationMs = profile?.AverageHoldDurationMs ?? 0,
                    MaxSimultaneousHolds = profile?.MaxSimultaneousHolds ?? 0,
                    SpeedDemand = profile?.SpeedDemand ?? 0,
                    StaminaDemand = profile?.StaminaDemand ?? 0,
                    TechnicalDemand = profile?.TechnicalDemand ?? 0,
                    TapNoteCount = profile?.TapNoteCount ?? (totalNotes - holdNotes),
                    HoldNoteCount = profile?.HoldNoteCount ?? holdNotes,
                    LongHoldNoteCount = profile?.LongHoldNoteCount ?? 0,
                    HoldRowCount = profile?.HoldRowCount ?? 0,
                    SingleRowCount = profile?.SingleRowCount ?? 0,
                    JumpChordCount = profile?.JumpChordCount ?? 0,
                    HandChordCount = profile?.HandChordCount ?? 0,
                    QuadChordCount = profile?.QuadChordCount ?? 0,
                    ChordRowCount = profile?.ChordRowCount ?? 0,
                    PureStreamRunCount = profile?.PureStreamRunCount ?? 0,
                    JumpstreamRunCount = profile?.JumpstreamRunCount ?? 0,
                    HandstreamRunCount = profile?.HandstreamRunCount ?? 0,
                    ChordstreamRunCount = profile?.ChordstreamRunCount ?? 0,
                    ChordjackRunCount = profile?.ChordjackRunCount ?? 0,
                    TrillRunCount = profile?.TrillRunCount ?? 0,
                    RollRunCount = profile?.RollRunCount ?? 0,
                    JackRunCount = profile?.JackRunCount ?? 0,
                    TechnicalRunCount = profile?.TechnicalRunCount ?? 0,
                    StreamFamilyRunCount = profile?.StreamFamilyRunCount ?? 0,
                    StreamFamilyNoteCount = profile?.StreamFamilyNoteCount ?? 0,
                    JumpPatternRunCount = profile?.JumpPatternRunCount ?? 0,
                    HandPatternRunCount = profile?.HandPatternRunCount ?? 0,
                    JumpPatternRatio = profile?.JumpPatternRatio ?? 0,
                    HandPatternRatio = profile?.HandPatternRatio ?? 0,
                    JumpstreamRatio = profile?.JumpstreamRatio ?? 0,
                    HandstreamRatio = profile?.HandstreamRatio ?? 0,
                    TechnicalRatio = profile?.TechnicalRatio ?? 0,
                    DumpstreamRatio = profile?.DumpstreamRatio ?? 0,
                    SnapComplexity = profile?.SnapComplexity ?? 0,
                    RowConsistency = profile?.RowConsistency ?? 0,
                    HybridRatio = profile?.HybridRatio ?? 0,
                    IrregularSnapRatio = profile?.IrregularSnapRatio ?? 0,
                    MinaCalc = minaResult,
                    MinaRateCurve = minaCurve,
                };
            }
            catch (Exception ex)
            {
                Logger.Log($"Failed to analyse beatmap {entry.Title}: {ex.Message}");
                return null;
            }
        }

        public PracticeCollectionInfo? GetCollection(string name)
        {
            return Collections.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Creates (or replaces the contents of) a collection such as a Renma AI practice folder.
        /// Existing user-created collections with the same name are updated only when explicitly requested by the caller.
        /// </summary>
        public bool UpsertCollection(string name, IEnumerable<PracticeMapEntry> entries)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            string trimmed = name.Trim();
            var hashes = entries.Select(entryHash).Where(h => !string.IsNullOrEmpty(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            try
            {
                realm.Write(r =>
                {
                    var collection = r.All<BeatmapCollection>()
                                      .AsEnumerable()
                                      .FirstOrDefault(c => c.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

                    if (collection == null)
                    {
                        collection = new BeatmapCollection(trimmed);
                        r.Add(collection);
                    }

                    collection.BeatmapMD5Hashes.Clear();

                    foreach (string hash in hashes)
                        collection.BeatmapMD5Hashes.Add(hash);

                    collection.LastModified = DateTimeOffset.UtcNow;
                });

                loadCollections();
                Changed?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to upsert beatmap collection.");
                return false;
            }
        }

        public bool AddToCollection(string name, IEnumerable<PracticeMapEntry> entries)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            string trimmed = name.Trim();
            var hashes = entries.Select(entryHash).Where(h => !string.IsNullOrEmpty(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            try
            {
                realm.Write(r =>
                {
                    var collection = r.All<BeatmapCollection>()
                                      .AsEnumerable()
                                      .FirstOrDefault(c => c.Name.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

                    if (collection == null)
                    {
                        collection = new BeatmapCollection(trimmed);
                        r.Add(collection);
                    }

                    foreach (string hash in hashes)
                    {
                        if (!collection.BeatmapMD5Hashes.Contains(hash))
                            collection.BeatmapMD5Hashes.Add(hash);
                    }

                    collection.LastModified = DateTimeOffset.UtcNow;
                });

                loadCollections();
                Changed?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to add maps to collection.");
                return false;
            }
        }

        public bool RemoveFromCollection(string name, IEnumerable<PracticeMapEntry> entries)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            var hashes = entries.Select(entryHash).Where(h => !string.IsNullOrEmpty(h)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            try
            {
                bool changed = false;

                realm.Write(r =>
                {
                    var collection = r.All<BeatmapCollection>()
                                      .AsEnumerable()
                                      .FirstOrDefault(c => c.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

                    if (collection == null)
                        return;

                    foreach (string hash in hashes)
                        changed |= collection.BeatmapMD5Hashes.Remove(hash);

                    if (changed)
                        collection.LastModified = DateTimeOffset.UtcNow;
                });

                if (changed)
                {
                    loadCollections();
                    Changed?.Invoke();
                }

                return changed;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to remove maps from collection.");
                return false;
            }
        }

        public bool DeleteCollection(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            try
            {
                bool deleted = false;

                realm.Write(r =>
                {
                    var collection = r.All<BeatmapCollection>()
                                      .AsEnumerable()
                                      .FirstOrDefault(c => c.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

                    if (collection == null)
                        return;

                    r.Remove(collection);
                    deleted = true;
                });

                if (deleted)
                {
                    loadCollections();
                    Changed?.Invoke();
                }

                return deleted;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to delete collection.");
                return false;
            }
        }

        public IEnumerable<PracticeMapEntry> GetRecentPlays()
        {
            return Entries.Where(e => e.LastPlayed != null).OrderByDescending(e => e.LastPlayed);
        }

        public IEnumerable<PracticeMapEntry> GetCollectionEntries(PracticeCollectionInfo collection)
        {
            return Entries.Where(e => collection.Hashes.Contains(e.Beatmap.MD5Hash) || collection.Hashes.Contains(e.Beatmap.Hash));
        }

        public IEnumerable<PracticeMapEntry> GetFavourites()
        {
            var favouriteCollections = Collections.Where(c => c.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase) || c.Name.Equals("Favourites", StringComparison.OrdinalIgnoreCase)).ToList();

            if (favouriteCollections.Count == 0)
                return Enumerable.Empty<PracticeMapEntry>();

            var hashes = favouriteCollections.SelectMany(c => c.Hashes).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return Entries.Where(e => hashes.Contains(e.Beatmap.MD5Hash) || hashes.Contains(e.Beatmap.Hash));
        }
    }
}
