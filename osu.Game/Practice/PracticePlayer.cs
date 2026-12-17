using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Play;

namespace osu.Game.Practice
{
    internal partial class PracticePlayer : SoloPlayer
    {
        protected override IOsuScreen CreateResults(ScoreInfo score)
        {
            return new PracticeResultsScreen(score);
        }
    }
}
