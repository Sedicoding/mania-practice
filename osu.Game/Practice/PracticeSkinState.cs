using System;
using System.IO;
using osu.Framework.Platform;

namespace osu.Game.Practice
{
    public enum PracticeGameplaySkin
    {
        Owl,
        Bar,
        Circle,
    }

    /// <summary>
    /// Shared gameplay skin state. The mania ruleset reads this when creating note/playfield visuals.
    /// </summary>
    public static class PracticeSkinState
    {
        private const string skin_file_name = "practice-skin.ini";

        public static PracticeGameplaySkin Current { get; private set; } = PracticeGameplaySkin.Bar;

        public static string DisplayName(PracticeGameplaySkin skin) => skin switch
        {
            PracticeGameplaySkin.Owl => "Owl",
            PracticeGameplaySkin.Bar => "Bar",
            PracticeGameplaySkin.Circle => "Circle",
            _ => skin.ToString(),
        };

        public static void Load(Storage storage)
        {
            try
            {
                if (!storage.Exists(skin_file_name))
                    return;

                using var stream = storage.GetStream(skin_file_name, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);
                string? line = reader.ReadLine();

                if (Enum.TryParse(line?.Trim(), true, out PracticeGameplaySkin parsed))
                    Current = parsed;
            }
            catch
            {
                Current = PracticeGameplaySkin.Bar;
            }
        }

        public static void SetStyle(PracticeGameplaySkin skin, Storage storage)
        {
            Current = skin;

            try
            {
                using var stream = storage.GetStream(skin_file_name, FileAccess.Write, FileMode.Create);
                using var writer = new StreamWriter(stream);
                writer.Write(skin.ToString());
            }
            catch
            {
                // Ignore persistence failures.
            }
        }
    }
}
