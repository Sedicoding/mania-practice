using System.IO;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Overlays;
using osu.Game.Screens;
using osu.Game.Screens.Play;

namespace osu.Game.Practice
{
    /// <summary>
    /// Root screen for the mania.practice client. This is a real osu! screen, not an overlay on the
    /// upstream main menu, so upstream overlays, toolbar hotkeys and background controls stay out of the way.
    /// </summary>
    internal partial class PracticeMainScreen : OsuScreen
    {
        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        public PracticeMenu Menu { get; private set; } = null!;

        private PracticePage returnPage = PracticePage.Home;

        public override bool HideOverlaysOnEnter => true;

        public override bool AllowUserExit => false;

        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.Disabled;

        [BackgroundDependencyLoader]
        private void load()
        {
            PracticeTheme.Load(storage);
            PracticeSkinState.Load(storage);
            enableAutoOffsetOnce();

            AddInternal(Menu = new PracticeMenu(playBeatmap, () => this.Exit())
            {
                RelativeSizeAxes = Axes.Both,
            });
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            this.FadeInFromZero(200, Easing.OutQuint);
            base.OnEntering(e);
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            this.FadeIn(180, Easing.OutQuint);
            Menu.RefreshData();
            Menu.Navigate(returnPage);
            returnPage = PracticePage.Home;
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            this.FadeOut(150, Easing.OutQuint);
            return base.OnExiting(e);
        }

        private void enableAutoOffsetOnce()
        {
            const string migration_file = "practice-auto-offset.flag";

            try
            {
                if (storage.Exists(migration_file))
                    return;

                config.GetBindable<bool>(OsuSetting.AutomaticallyAdjustBeatmapOffset).Value = true;
                config.Save();

                using var stream = storage.GetStream(migration_file, FileAccess.Write, FileMode.Create);
                stream.WriteByte(1);
            }
            catch
            {
                // Ignore migration failures.
            }
        }

        public void NavigatePracticePage(PracticePage page)
        {
            Menu.Navigate(page);
        }

        private void playBeatmap(BeatmapInfo beatmap)
        {
            if (beatmap == null)
                return;

            returnPage = Menu.CurrentPage;
            Beatmap.Value = beatmaps.GetWorkingBeatmap(beatmap, refetch: true);
            this.Push(new PracticePlayerLoader(() => new PracticePlayer()));
        }
    }
}
