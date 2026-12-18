using osu.Framework.Platform;

namespace osu.Game.Practice
{
    public enum PracticeGameplaySkin
    {
        Osu,
    }

    /// <summary>
    /// Renma no longer ships custom gameplay skins. Gameplay always uses the player's selected osu! skin
    /// (Argon, Classic, Triangles or imported legacy skins) with its original colors.
    /// </summary>
    public static class PracticeSkinState
    {
        public static PracticeGameplaySkin Current => PracticeGameplaySkin.Osu;

        public static bool UsesPracticeVisuals => false;

        public static string DisplayName(PracticeGameplaySkin skin) => "osu! skin";

        public static void Load(Storage storage)
        {
        }

        public static void SetStyle(PracticeGameplaySkin skin, Storage storage)
        {
        }
    }
}
