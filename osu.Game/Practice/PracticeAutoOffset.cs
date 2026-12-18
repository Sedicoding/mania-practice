using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Practice
{
    internal readonly struct AutoOffsetResult
    {
        public readonly string Message;
        public readonly bool Applied;
        public readonly double Delta;
        public readonly double NewOffset;

        public AutoOffsetResult(string message, bool applied = false, double delta = 0, double newOffset = 0)
        {
            Message = message;
            Applied = applied;
            Delta = delta;
            NewOffset = newOffset;
        }
    }

    /// <summary>
    /// Collects average timing errors from completed plays and gently adjusts the global audio offset
    /// once a few stable samples are available. Samples are stored locally as a small text file.
    /// </summary>
    internal static class PracticeAutoOffset
    {
        private const string samples_file = "practice-offset-samples.txt";
        private const int minimum_samples = 3;
        private const int maximum_samples = 8;
        private const int minimum_hits = 20;
        private const double minimum_adjustment_ms = 0.5;
        private const double maximum_adjustment_ms = 15.0;

        private readonly struct OffsetSample
        {
            public readonly long Ticks;
            public readonly double Offset;
            public readonly double UnstableRate;

            public OffsetSample(long ticks, double offset, double unstableRate)
            {
                Ticks = ticks;
                Offset = offset;
                UnstableRate = unstableRate;
            }
        }

        public static AutoOffsetResult RecordPlay(Storage storage, OsuConfigManager config, ScoreInfo score)
        {
            try
            {
                if (score.HitEvents.Count < minimum_hits)
                    return new AutoOffsetResult("Waiting for enough timing data. Play a few more notes on this map.");

                var events = score.HitEvents.Where(e => e.Result.IsHit()).ToList();
                if (events.Count < minimum_hits)
                    return new AutoOffsetResult("Waiting for enough timing data. Play a few more notes on this map.");

                double averageOffset = events.Average(e => e.TimeOffset);
                double unstableRate;

                try
                {
                    unstableRate = events.CalculateUnstableRate()?.Result ?? estimateUnstableRate(events);
                }
                catch
                {
                    unstableRate = estimateUnstableRate(events);
                }

                var samples = loadSamples(storage);
                long key = score.Date.UtcTicks;

                if (samples.Count > 0 && samples[^1].Ticks == key)
                    return currentStatus(config, samples.Count);

                samples.Add(new OffsetSample(key, averageOffset, unstableRate));

                if (samples.Count > maximum_samples)
                    samples = samples.Skip(samples.Count - maximum_samples).ToList();

                saveSamples(storage, samples);

                bool enabled = config.GetBindable<bool>(OsuSetting.AutomaticallyAdjustBeatmapOffset).Value;
                if (!enabled)
                {
                    saveSamples(storage, new List<OffsetSample>());
                    return new AutoOffsetResult("Automatic offset calibration is disabled in Settings > Audio.");
                }

                if (samples.Count < minimum_samples)
                    return new AutoOffsetResult($"Collecting timing data: {samples.Count}/{minimum_samples} plays.");

                // Same damping idea as osu!'s local offset adjustment: unstable players influence the suggestion less.
                const double ur_cutoff = 90;
                const double exponential_factor = -0.0116;

                double weightedSum = 0;
                double weightTotal = 0;

                foreach (var sample in samples)
                {
                    double weight = sample.UnstableRate >= ur_cutoff
                        ? Math.Exp(exponential_factor * (sample.UnstableRate - ur_cutoff))
                        : 1;

                    weightedSum += sample.Offset * weight;
                    weightTotal += weight;
                }

                double adjustment = weightTotal > 0 ? weightedSum / weightTotal : 0;
                double delta = -adjustment;

                if (Math.Abs(delta) < minimum_adjustment_ms)
                {
                    saveSamples(storage, new List<OffsetSample>());
                    double current = config.GetBindable<double>(OsuSetting.AudioOffset).Value;
                    return new AutoOffsetResult($"Timing is centred (average {PracticeTheme.Num(adjustment, "+0.0;-0.0;0.0")} ms). No offset change needed.", false, 0, current);
                }

                delta = Math.Clamp(delta, -maximum_adjustment_ms, maximum_adjustment_ms);

                var offsetBindable = config.GetBindable<double>(OsuSetting.AudioOffset);
                double newOffset = Math.Clamp(Math.Round(offsetBindable.Value + delta), -500, 500);
                double appliedDelta = newOffset - offsetBindable.Value;

                offsetBindable.Value = newOffset;
                config.Save();
                saveSamples(storage, new List<OffsetSample>());

                return new AutoOffsetResult(
                    $"Auto offset adjusted by {PracticeTheme.Num(appliedDelta, "+0.0;-0.0;0.0")} ms after {samples.Count} plays. Audio offset is now {PracticeTheme.Num(newOffset, "0.0")} ms.",
                    true,
                    appliedDelta,
                    newOffset);
            }
            catch
            {
                return new AutoOffsetResult("Offset calibration is unavailable for this play.");
            }
        }

        public static AutoOffsetResult GetStatus(Storage storage, OsuConfigManager config)
        {
            try
            {
                var samples = loadSamples(storage);
                return currentStatus(config, samples.Count);
            }
            catch
            {
                return new AutoOffsetResult("Offset calibration is ready.");
            }
        }

        public static void ResetSamples(Storage storage)
        {
            try
            {
                saveSamples(storage, new List<OffsetSample>());
            }
            catch
            {
                // Ignore.
            }
        }

        private static AutoOffsetResult currentStatus(OsuConfigManager config, int sampleCount)
        {
            double currentOffset = config.GetBindable<double>(OsuSetting.AudioOffset).Value;
            bool enabled = config.GetBindable<bool>(OsuSetting.AutomaticallyAdjustBeatmapOffset).Value;

            if (!enabled)
                return new AutoOffsetResult($"Audio offset: {PracticeTheme.Num(currentOffset, "0.0")} ms. Auto calibration is off.", false, 0, currentOffset);

            if (sampleCount <= 0)
                return new AutoOffsetResult($"Audio offset: {PracticeTheme.Num(currentOffset, "0.0")} ms. Timing samples will be collected from completed plays.", false, 0, currentOffset);

            return new AutoOffsetResult($"Audio offset: {PracticeTheme.Num(currentOffset, "0.0")} ms. {sampleCount}/{minimum_samples} calibration plays collected.", false, 0, currentOffset);
        }

        private static double estimateUnstableRate(List<HitEvent> events)
        {
            if (events.Count < 2)
                return 0;

            double average = events.Average(e => e.TimeOffset);
            double variance = events.Average(e => (e.TimeOffset - average) * (e.TimeOffset - average));
            return Math.Sqrt(variance) * 10;
        }

        private static List<OffsetSample> loadSamples(Storage storage)
        {
            var result = new List<OffsetSample>();

            try
            {
                if (!storage.Exists(samples_file))
                    return result;

                using var stream = storage.GetStream(samples_file, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);

                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 3)
                        continue;

                    if (long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks) &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double offset) &&
                        double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double ur))
                    {
                        result.Add(new OffsetSample(ticks, offset, ur));
                    }
                }
            }
            catch
            {
                // Ignore malformed sample files.
            }

            return result;
        }

        private static void saveSamples(Storage storage, List<OffsetSample> samples)
        {
            try
            {
                using var stream = storage.GetStream(samples_file, FileAccess.Write, FileMode.Create);
                using var writer = new StreamWriter(stream);

                foreach (var sample in samples)
                {
                    writer.WriteLine($"{sample.Ticks.ToString(CultureInfo.InvariantCulture)}|{sample.Offset.ToString("R", CultureInfo.InvariantCulture)}|{sample.UnstableRate.ToString("R", CultureInfo.InvariantCulture)}");
                }
            }
            catch
            {
                // Ignore persistence failures.
            }
        }
    }
}
