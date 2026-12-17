using osu.Framework.Platform;
using osu.Game.Online;
using osu.Game.Screens;
using osu.Game.Screens.Menu;

namespace osu.Game.Practice
{
    public partial class PracticeGame : OsuGame
    {
        internal const string ruleset_name = "mania";

        protected override string FixedRulesetName => ruleset_name;

        public PracticeGame(string[] imports)
            : base(imports)
        {
            Name = "mania.practice";
            API = new OfflinePracticeAPI();
        }

        protected override Loader CreateLoader() => new PracticeLoader();

        // Use the dedicated host storage directly, so custom storage settings cannot redirect the practice database.
        protected override Storage CreateStorage(GameHost host, Storage defaultStorage) => defaultStorage;

        public override EndpointConfiguration CreateEndpoints() => ((OfflinePracticeAPI)API).Endpoints;

        private partial class PracticeLoader : Loader
        {
            protected override OsuScreen CreateLoadableScreen() => new MainMenu();
        }
    }
}
