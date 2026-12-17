using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal static class PracticeTheme
    {
        public const string VERSION = "0.1.0";

        public static readonly Color4 Background = new Color4(14, 14, 16, 255);
        public static readonly Color4 BackgroundDeep = new Color4(8, 8, 10, 255);
        public static readonly Color4 Sidebar = new Color4(17, 17, 19, 255);
        public static readonly Color4 Surface = new Color4(22, 22, 24, 255);
        public static readonly Color4 SurfaceRaised = new Color4(29, 29, 32, 255);
        public static readonly Color4 SurfaceHover = new Color4(38, 38, 42, 255);
        public static readonly Color4 Border = new Color4(42, 42, 46, 255);
        public static readonly Color4 BorderSoft = new Color4(32, 32, 36, 255);
        public static readonly Color4 BorderStrong = new Color4(64, 64, 70, 255);

        public static readonly Color4 TextPrimary = new Color4(245, 245, 247, 255);
        public static readonly Color4 TextSecondary = new Color4(165, 165, 175, 255);
        public static readonly Color4 TextMuted = new Color4(108, 108, 118, 255);

        public static readonly Color4 Accent = new Color4(245, 245, 247, 255);
        public static readonly Color4 AccentText = new Color4(13, 13, 15, 255);

        public static Color4 WithAlpha(Color4 colour, float alpha) => new Color4(colour.R, colour.G, colour.B, alpha);

        public static FontUsage Font(float size, FontWeight weight = FontWeight.Medium) =>
            OsuFont.GetFont(Typeface.Inter, size: size, weight: weight);

        public static string FormatTime(double milliseconds)
        {
            int totalSeconds = (int)System.Math.Max(0, milliseconds / 1000);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes}:{seconds:00}";
        }

        public static string FormatRelativeDate(System.DateTimeOffset? date)
        {
            if (date == null)
                return "Never";

            var delta = System.DateTimeOffset.UtcNow - date.Value.ToUniversalTime();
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
