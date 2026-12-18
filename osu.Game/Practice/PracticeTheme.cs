using System;
using System.Globalization;
using System.IO;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal static class PracticeTheme
    {
        public const string VERSION = "0.2.0";

        private const string theme_file_name = "practice-theme.ini";

        public static readonly Color4 DefaultBackground = new Color4(14, 14, 16, 255);
        public static readonly Color4 DefaultAccent = new Color4(245, 245, 247, 255);
        public static readonly Color4 DefaultText = new Color4(245, 245, 247, 255);

        public static Color4 Background { get; private set; } = DefaultBackground;
        public static Color4 BackgroundDeep { get; private set; } = new Color4(8, 8, 10, 255);
        public static Color4 Sidebar { get; private set; } = new Color4(17, 17, 19, 255);
        public static Color4 Surface { get; private set; } = new Color4(22, 22, 24, 255);
        public static Color4 SurfaceRaised { get; private set; } = new Color4(29, 29, 32, 255);
        public static Color4 SurfaceHover { get; private set; } = new Color4(38, 38, 42, 255);
        public static Color4 Border { get; private set; } = new Color4(42, 42, 46, 255);
        public static Color4 BorderSoft { get; private set; } = new Color4(32, 32, 36, 255);
        public static Color4 BorderStrong { get; private set; } = new Color4(64, 64, 70, 255);

        public static Color4 TextPrimary { get; private set; } = DefaultText;
        public static Color4 TextSecondary { get; private set; } = new Color4(165, 165, 175, 255);
        public static Color4 TextMuted { get; private set; } = new Color4(108, 108, 118, 255);

        public static Color4 Accent { get; private set; } = DefaultAccent;
        public static Color4 AccentText { get; private set; } = new Color4(13, 13, 15, 255);

        public static void ApplyTheme(Color4 background, Color4 accent, Color4 textPrimary)
        {
            Background = opaque(background);
            Accent = opaque(accent);
            TextPrimary = opaque(textPrimary);

            bool light = luminance(Background) > 0.55f;
            Color4 contrast = light ? new Color4(0, 0, 0, 255) : new Color4(255, 255, 255, 255);

            BackgroundDeep = light ? blend(Background, new Color4(255, 255, 255, 255), 0.03f) : blend(Background, contrast, 0.01f);
            Sidebar = blend(Background, contrast, 0.014f);
            Surface = blend(Background, contrast, 0.038f);
            SurfaceRaised = blend(Background, contrast, 0.068f);
            SurfaceHover = blend(Background, contrast, 0.105f);
            BorderSoft = blend(Background, contrast, 0.078f);
            Border = blend(Background, contrast, 0.118f);
            BorderStrong = blend(Background, contrast, 0.23f);

            TextSecondary = blend(TextPrimary, Background, 0.38f);
            TextMuted = blend(TextPrimary, Background, 0.62f);
            AccentText = luminance(Accent) > 0.55f ? new Color4(13, 13, 15, 255) : new Color4(245, 245, 247, 255);
        }

        public static void ResetTheme() => ApplyTheme(DefaultBackground, DefaultAccent, DefaultText);

        public static void Load(Storage storage)
        {
            try
            {
                if (!storage.Exists(theme_file_name))
                {
                    ResetTheme();
                    return;
                }

                using var stream = storage.GetStream(theme_file_name, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);

                Color4 background = DefaultBackground;
                Color4 accent = DefaultAccent;
                Color4 text = DefaultText;

                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    int eq = line.IndexOf('=');
                    if (eq < 0)
                        continue;

                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();

                    if (!TryParseHex(value, out Color4 parsed))
                        continue;

                    if (key.Equals("background", StringComparison.OrdinalIgnoreCase))
                        background = parsed;
                    else if (key.Equals("accent", StringComparison.OrdinalIgnoreCase))
                        accent = parsed;
                    else if (key.Equals("text", StringComparison.OrdinalIgnoreCase))
                        text = parsed;
                }

                ApplyTheme(background, accent, text);
            }
            catch
            {
                ResetTheme();
            }
        }

        public static void Save(Storage storage)
        {
            try
            {
                using var stream = storage.GetStream(theme_file_name, FileAccess.Write, FileMode.Create);
                using var writer = new StreamWriter(stream);
                writer.WriteLine($"background={ToHex(Background)}");
                writer.WriteLine($"accent={ToHex(Accent)}");
                writer.WriteLine($"text={ToHex(TextPrimary)}");
            }
            catch
            {
                // Ignore theme persistence failures.
            }
        }

        public static string ToHex(Color4 colour)
        {
            int r = (int)Math.Clamp(Math.Round(colour.R * 255f), 0, 255);
            int g = (int)Math.Clamp(Math.Round(colour.G * 255f), 0, 255);
            int b = (int)Math.Clamp(Math.Round(colour.B * 255f), 0, 255);
            return $"#{r:X2}{g:X2}{b:X2}";
        }

        public static bool TryParseHex(string? input, out Color4 colour)
        {
            colour = Color4.White;

            if (string.IsNullOrWhiteSpace(input))
                return false;

            string value = input.Trim();

            if (value.StartsWith("#", StringComparison.Ordinal))
                value = value.Substring(1);

            if (value.Length == 3)
                value = $"{value[0]}{value[0]}{value[1]}{value[1]}{value[2]}{value[2]}";

            if (value.Length != 6 || !int.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int parsed))
                return false;

            colour = new Color4(((parsed >> 16) & 0xFF) / 255f, ((parsed >> 8) & 0xFF) / 255f, (parsed & 0xFF) / 255f, 1f);
            return true;
        }

        private static Color4 opaque(Color4 colour) => new Color4(colour.R, colour.G, colour.B, 1);

        private static Color4 blend(Color4 from, Color4 to, float amount)
        {
            float t = Math.Clamp(amount, 0, 1);
            return new Color4(
                from.R + (to.R - from.R) * t,
                from.G + (to.G - from.G) * t,
                from.B + (to.B - from.B) * t,
                1);
        }

        private static float luminance(Color4 colour) => 0.2126f * colour.R + 0.7152f * colour.G + 0.0722f * colour.B;

        public static Color4 WithAlpha(Color4 colour, float alpha) => new Color4(colour.R, colour.G, colour.B, alpha);

        public static FontUsage Font(float size, FontWeight weight = FontWeight.Medium) =>
            OsuFont.GetFont(Typeface.Inter, size: size, weight: weight);

        public static string Num(double value, string format = "0.0") => value.ToString(format, CultureInfo.InvariantCulture);

        public static string FormatTime(double milliseconds)
        {
            int totalSeconds = (int)Math.Max(0, milliseconds / 1000);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes}:{seconds:00}";
        }

        public static string FormatRelativeDate(DateTimeOffset? date)
        {
            if (date == null)
                return "Never";

            var delta = DateTimeOffset.UtcNow - date.Value.ToUniversalTime();
            if (delta.TotalMinutes < 1)
                return "Just now";
            if (delta.TotalHours < 1)
                return $"{(int)delta.TotalMinutes}m ago";
            if (delta.TotalDays < 1)
                return $"{(int)delta.TotalHours}h ago";
            if (delta.TotalDays < 30)
                return $"{(int)delta.TotalDays}d ago";

            return date.Value.ToLocalTime().ToString("MMM d, yyyy");
        }
    }
}
