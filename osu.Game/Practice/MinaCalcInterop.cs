using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;

namespace osu.Game.Practice
{
    internal sealed class MinaCalcResult
    {
        public static readonly string[] SkillsetNames =
        {
            "Overall",
            "Stream",
            "Jumpstream",
            "Handstream",
            "Stamina",
            "Jackspeed",
            "Chordjack",
            "Technical",
            "LN",
        };

        public double Overall { get; init; }
        public double Stream { get; init; }
        public double Jumpstream { get; init; }
        public double Handstream { get; init; }
        public double Stamina { get; init; }
        public double Jackspeed { get; init; }
        public double Chordjack { get; init; }
        public double Technical { get; init; }
        public double Ln { get; init; }
        public double LnPressure { get; init; }
        public double[] Values { get; init; } = Array.Empty<double>();
        public float Rate { get; init; } = 1f;

        public double this[int index] => index >= 0 && index < Values.Length ? Values[index] : 0;

        public IReadOnlyList<(string name, double value)> AsList()
        {
            var list = new List<(string, double)>(SkillsetNames.Length);

            for (int i = 0; i < SkillsetNames.Length; i++)
                list.Add((SkillsetNames[i], this[i]));

            return list;
        }

        public string DominantSkillset
        {
            get
            {
                int best = 1;
                double bestValue = -1;

                for (int i = 1; i < SkillsetNames.Length; i++)
                {
                    if (Values[i] > bestValue)
                    {
                        bestValue = Values[i];
                        best = i;
                    }
                }

                return SkillsetNames[best];
            }
        }
    }

    /// <summary>
    /// P/Invoke bridge to the vendored Etterna MinaCalc C++ implementation (native/minacalc),
    /// extended with Renma LN (long note) pressure/rating and multi-rate evaluation.
    /// </summary>
    internal static class MinaCalcInterop
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MinaCalcNote
        {
            public uint Notes;
            public float RowTime;
            public float HoldDuration;
        }

        private const int native_output_count = 10;

        [DllImport("minacalc", EntryPoint = "minacalc_calc", CallingConvention = CallingConvention.Cdecl)]
        private static extern int native_calc(MinaCalcNote[] notes, int count, uint keycount, float rate, float goal, [Out] float[] output);

        [DllImport("minacalc", EntryPoint = "minacalc_version", CallingConvention = CallingConvention.Cdecl)]
        private static extern int native_version();

        private static readonly object sync = new object();
        private static bool? available;
        private static int? version;

        public static bool IsAvailable
        {
            get
            {
                lock (sync)
                {
                    if (available != null)
                        return available.Value;

                    try
                    {
                        version = native_version();
                        available = version > 0;
                    }
                    catch
                    {
                        available = false;
                    }

                    return available.Value;
                }
            }
        }

        public static int Version
        {
            get
            {
                _ = IsAvailable;
                return version ?? 0;
            }
        }

        public static readonly float[] DefaultRateCurve = { 0.8f, 0.9f, 1.0f, 1.1f, 1.2f };

        public static bool TryCalculate(IReadOnlyList<HitObject> objects, int keyCount, out MinaCalcResult? result, float rate = 1f, float goal = 0.93f)
        {
            bool ok = TryCalculateRates(objects, keyCount, new[] { rate }, out var results, goal);
            result = ok && results.TryGetValue(rate, out var found) ? found : null;
            return result != null;
        }

        /// <summary>
        /// Serializes playable mania hit objects into Etterna NoteInfo rows (including hold durations for
        /// the Renma LN extension) and evaluates MinaCalc at each requested rate.
        /// </summary>
        public static bool TryCalculateRates(IReadOnlyList<HitObject> objects, int keyCount, IReadOnlyList<float> rates, out Dictionary<float, MinaCalcResult> results, float goal = 0.93f)
        {
            results = new Dictionary<float, MinaCalcResult>();

            if (!IsAvailable || objects == null || objects.Count <= 1 || keyCount <= 0 || rates == null || rates.Count == 0)
                return false;

            try
            {
                var raw = new List<(double time, double end, int column)>();

                foreach (var hitObject in objects)
                {
                    if (hitObject is not IHasColumn hasColumn)
                        continue;

                    int column = hasColumn.Column;

                    if (column < 0 || column >= 32)
                        continue;

                    double end = hitObject is IHasDuration durationObject && durationObject.EndTime > hitObject.StartTime + 1
                        ? durationObject.EndTime
                        : hitObject.StartTime;
                    raw.Add((hitObject.StartTime, end, column));
                }

                if (raw.Count <= 1)
                    return false;

                raw.Sort((a, b) => a.time.CompareTo(b.time));

                var rows = new List<(double time, uint mask, double maxEnd)>();

                for (int i = 0; i < raw.Count;)
                {
                    int j = i;
                    uint mask = 0;
                    double maxEnd = raw[i].end;

                    while (j < raw.Count && raw[j].time - raw[i].time <= 2.5)
                    {
                        mask |= 1u << raw[j].column;
                        if (raw[j].end > maxEnd)
                            maxEnd = raw[j].end;
                        j++;
                    }

                    if (mask != 0)
                        rows.Add((raw[i].time, mask, maxEnd));

                    i = j;
                }

                if (rows.Count <= 1)
                    return false;

                double firstTime = rows[0].time;
                var nativeNotes = new MinaCalcNote[rows.Count];

                for (int i = 0; i < rows.Count; i++)
                {
                    nativeNotes[i] = new MinaCalcNote
                    {
                        Notes = rows[i].mask,
                        // MinaCalc (Etterna NoteInfo) expects row times in seconds, relative to the first row.
                        RowTime = (float)((rows[i].time - firstTime) / 1000.0),
                        HoldDuration = (float)Math.Max(0, (rows[i].maxEnd - rows[i].time) / 1000.0),
                    };
                }

                lock (sync)
                {
                    foreach (float rate in rates)
                    {
                        float safeRate = rate <= 0 ? 1f : rate;
                        var output = new float[native_output_count];
                        int ok = native_calc(nativeNotes, nativeNotes.Length, (uint)keyCount, safeRate, goal, output);

                        if (ok == 0)
                            continue;

                        var values = new double[9];

                        for (int i = 0; i < 9; i++)
                            values[i] = output[i];

                        results[safeRate] = new MinaCalcResult
                        {
                            Values = values,
                            Overall = output[0],
                            Stream = output[1],
                            Jumpstream = output[2],
                            Handstream = output[3],
                            Stamina = output[4],
                            Jackspeed = output[5],
                            Chordjack = output[6],
                            Technical = output[7],
                            Ln = output[8],
                            LnPressure = output[9],
                            Rate = safeRate,
                        };
                    }
                }

                return results.Count > 0;
            }
            catch
            {
                results.Clear();
                return false;
            }
        }
    }
}
