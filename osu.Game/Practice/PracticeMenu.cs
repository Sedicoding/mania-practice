using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osuTK;
using osuTK.Input;

namespace osu.Game.Practice
{
    internal enum PracticePage
    {
        Home,
        Library,
        Statistics,
        Guide,
        Coach,
        Settings,
    }

    internal partial class PracticeMenu : CompositeDrawable
    {
        private readonly Action<BeatmapInfo> playBeatmap;
        private readonly Action exitAction;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private PracticeDataStore store = null!;

        private Box backgroundBox = null!;
        private PracticeHomeView homeView = null!;
        private Container libraryRoot = null!;
        private Container sidebarRoot = null!;
        private SettingsSection? pendingSettingsSection;
        private Container libraryContent = null!;
        private Container sidebarContent = null!;

        private PracticePage currentPage = PracticePage.Home;

        public PracticePage CurrentPage => currentPage;

        private readonly List<PracticeNavButton> topNavButtons = new List<PracticeNavButton>();
        private readonly List<PracticePage> topNavPages = new List<PracticePage>();
        private readonly List<PracticeSidebarButton> sidebarNavButtons = new List<PracticeSidebarButton>();
        private readonly List<PracticePage> sidebarNavPages = new List<PracticePage>();

        private PracticeLibraryView? libraryView;
        private PracticeStatisticsView? statisticsView;
        private PracticeGuideView? guideView;
        private PracticeCoachView? coachView;
        private PracticeSettingsView? settingsView;

        public PracticeMenu(Action<BeatmapInfo> playBeatmap, Action exitAction)
        {
            this.playBeatmap = playBeatmap;
            this.exitAction = exitAction;

            RelativeSizeAxes = Axes.Both;
        }

        public override bool HandleNonPositionalInput => true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            switch (e.Key)
            {
                case Key.H:
                    Navigate(PracticePage.Home);
                    return true;

                case Key.L:
                    Navigate(PracticePage.Library);
                    return true;

                case Key.P:
                    Navigate(PracticePage.Statistics);
                    return true;

                case Key.G:
                    Navigate(PracticePage.Guide);
                    return true;

                case Key.C:
                    Navigate(PracticePage.Coach);
                    return true;

                case Key.O:
                    Navigate(PracticePage.Settings);
                    return true;

                case Key.Escape:
                    if (currentPage != PracticePage.Home)
                    {
                        Navigate(PracticePage.Home);
                        return true;
                    }
                    break;
            }

            return base.OnKeyDown(e);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            store = new PracticeDataStore(beatmaps, realm, rulesets, difficultyCache, api);
            AddInternal(store);
            store.Load();

            buildUi();
        }

        private void buildUi()
        {
            AddInternal(backgroundBox = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.Background,
            });

            homeView = new PracticeHomeView(
                onPlay: () => Navigate(PracticePage.Library),
                onStatistics: () => Navigate(PracticePage.Statistics),
                onGuide: () => Navigate(PracticePage.Guide),
                onCoach: () => Navigate(PracticePage.Coach),
                onSettings: () => Navigate(PracticePage.Settings),
                onExit: exitAction);

            AddInternal(homeView);

            buildLibraryRoot();
            buildSidebarRoot();
        }

        private void rebuildForTheme(PracticePage page, SettingsSection section)
        {
            RemoveInternal(backgroundBox, true);
            RemoveInternal(homeView, true);
            RemoveInternal(libraryRoot, true);
            RemoveInternal(sidebarRoot, true);

            topNavButtons.Clear();
            topNavPages.Clear();
            sidebarNavButtons.Clear();
            sidebarNavPages.Clear();

            libraryView = null;
            statisticsView = null;
            guideView = null;
            coachView = null;
            settingsView = null;
            pendingSettingsSection = section;

            buildUi();
            Navigate(page);
        }

        private void queueThemeRebuild()
        {
            var page = currentPage;
            Scheduler.Add(() => rebuildForTheme(page, SettingsSection.Theme));
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            string? startPage = Environment.GetEnvironmentVariable("PRACTICE_START_PAGE");
            if (!string.IsNullOrWhiteSpace(startPage) && Enum.TryParse(startPage, true, out PracticePage parsed))
                Navigate(parsed);
            else
                Navigate(PracticePage.Home);
        }

        private void buildLibraryRoot()
        {
            topNavButtons.Clear();
            topNavPages.Clear();

            libraryRoot = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
            };

            var topBar = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 62,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.Background,
                    },
                    new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Colour = PracticeTheme.BorderSoft,
                    },
                    new PracticeBrand(() => Navigate(PracticePage.Home), showVersion: true).With(b =>
                    {
                        b.Anchor = Anchor.CentreLeft;
                        b.Origin = Anchor.CentreLeft;
                        b.Position = new Vector2(26, 0);
                    }),
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(250, 0),
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(10, 0),
                        Children = new Drawable[]
                        {
                            createTopNav("Home", PracticePage.Home),
                            createTopNav("Play", PracticePage.Library),
                            createTopNav("Statistics", PracticePage.Statistics),
                            createTopNav("Guide to VSRGs", PracticePage.Guide),
                            createTopNav("AI Coach", PracticePage.Coach),
                            createTopNav("Settings", PracticePage.Settings),
                        }
                    },
                }
            };

            libraryContent = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 62 },
            };

            libraryView = new PracticeLibraryView(store, () => { }, playBeatmap, filter => openLibraryWithFilter(filter));
            libraryView.RelativeSizeAxes = Axes.Both;
            libraryContent.Add(libraryView);

            libraryRoot.AddRange(new Drawable[] { topBar, libraryContent });
            AddInternal(libraryRoot);
        }

        private PracticeNavButton createTopNav(string text, PracticePage page)
        {
            var button = new PracticeNavButton(text, () => Navigate(page));
            topNavButtons.Add(button);
            topNavPages.Add(page);
            return button;
        }

        private void buildSidebarRoot()
        {
            sidebarNavButtons.Clear();
            sidebarNavPages.Clear();

            sidebarRoot = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
            };

            var sidebar = new Container
            {
                RelativeSizeAxes = Axes.Y,
                Width = 238,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.Sidebar,
                    },
                    new Box
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        RelativeSizeAxes = Axes.Y,
                        Width = 1,
                        Colour = PracticeTheme.BorderSoft,
                    },
                    new PracticeBrand(() => Navigate(PracticePage.Home), showVersion: true).With(b =>
                    {
                        b.Anchor = Anchor.TopLeft;
                        b.Origin = Anchor.TopLeft;
                        b.Position = new Vector2(24, 22);
                    }),
                    new FillFlowContainer
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Position = new Vector2(12, 108),
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 5),
                        Padding = new MarginPadding { Horizontal = 0 },
                        Children = new Drawable[]
                        {
                            createSidebarNav("Main Menu", FontAwesome.Solid.Home, PracticePage.Home),
                            createSidebarNav("Play", FontAwesome.Solid.Play, PracticePage.Library),
                            createSidebarNav("Profile", FontAwesome.Solid.ChartBar, PracticePage.Statistics),
                            createSidebarNav("Guide", FontAwesome.Solid.BookOpen, PracticePage.Guide),
                            createSidebarNav("AI Coach", FontAwesome.Solid.Magic, PracticePage.Coach),
                            createSidebarNav("Settings", FontAwesome.Solid.Cog, PracticePage.Settings),
                        }
                    },
                    new PracticeSidebarButton("Exit", exitAction, FontAwesome.Solid.SignOutAlt, height: 42, relativeX: false, width: 214).With(b =>
                    {
                        b.Anchor = Anchor.BottomLeft;
                        b.Origin = Anchor.BottomLeft;
                        b.Position = new Vector2(12, -18);
                    }),
                }
            };

            sidebarContent = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = 238 },
            };

            sidebarRoot.AddRange(new Drawable[] { sidebar, sidebarContent });
            AddInternal(sidebarRoot);
        }

        private PracticeSidebarButton createSidebarNav(string text, IconUsage icon, PracticePage page)
        {
            var button = new PracticeSidebarButton(text, () => Navigate(page), icon, height: 42, relativeX: false, width: 214)
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
            };
            sidebarNavButtons.Add(button);
            sidebarNavPages.Add(page);
            return button;
        }

        public void Navigate(PracticePage page)
        {
            currentPage = page;
            bool isHome = page == PracticePage.Home;
            bool isLibrary = page == PracticePage.Library;
            bool isSidebarPage = page == PracticePage.Statistics || page == PracticePage.Guide || page == PracticePage.Coach || page == PracticePage.Settings;

            homeView.Alpha = isHome ? 1 : 0;
            libraryRoot.Alpha = isLibrary ? 1 : 0;
            sidebarRoot.Alpha = isSidebarPage ? 1 : 0;

            if (!isLibrary)
                libraryView?.StopPreview();

            updateNavState();

            if (isLibrary)
            {
                store.Load();
                libraryView?.RefreshData();
            }
            else if (isSidebarPage)
            {
                if (page != PracticePage.Settings)
                    store.Load();

                var view = getOrCreateSidebarPage(page);
                sidebarContent.Clear();
                sidebarContent.Add(view);
                view.RelativeSizeAxes = Axes.Both;

                if (view is PracticeStatisticsView stats)
                    stats.RefreshData();
                else if (view is PracticeCoachView coach)
                    coach.RefreshData();
                else if (view is PracticeSettingsView settings)
                    settings.Refresh();
            }
        }

        private Drawable getOrCreateSidebarPage(PracticePage page)
        {
            statisticsView = null;
            guideView = null;
            coachView = null;
            settingsView = null;

            SettingsSection settingsSection = pendingSettingsSection ?? SettingsSection.Appearance;
            pendingSettingsSection = null;

            return page switch
            {
                PracticePage.Statistics => statisticsView = new PracticeStatisticsView(store, filter => openLibraryWithFilter(filter), () => Navigate(PracticePage.Guide), () => Navigate(PracticePage.Coach)),
                PracticePage.Guide => guideView = new PracticeGuideView(store, filter => openLibraryWithFilter(filter), () => Navigate(PracticePage.Library), () => Navigate(PracticePage.Coach), () => Navigate(PracticePage.Statistics)),
                PracticePage.Coach => coachView = new PracticeCoachView(store, filter => openLibraryWithFilter(filter), () => Navigate(PracticePage.Guide), () => Navigate(PracticePage.Library), () => Navigate(PracticePage.Statistics)),
                PracticePage.Settings => settingsView = new PracticeSettingsView(config, () => Navigate(PracticePage.Library), queueThemeRebuild, settingsSection),
                _ => throw new ArgumentOutOfRangeException(nameof(page)),
            };
        }

        private string? pendingLibraryFilter;

        private void openLibraryWithFilter(string? filter)
        {
            pendingLibraryFilter = filter;
            Navigate(PracticePage.Library);
            if (pendingLibraryFilter != null && libraryView != null)
            {
                libraryView.ApplyExternalFilter(pendingLibraryFilter);
                pendingLibraryFilter = null;
            }
        }

        private void updateNavState()
        {
            for (int i = 0; i < topNavButtons.Count && i < topNavPages.Count; i++)
                topNavButtons[i].Active = currentPage == topNavPages[i];

            for (int i = 0; i < sidebarNavButtons.Count && i < sidebarNavPages.Count; i++)
                sidebarNavButtons[i].Active = currentPage == sidebarNavPages[i];
        }

        public void RefreshData()
        {
            store.Load();
            libraryView?.RefreshData();
            statisticsView?.RefreshData();
            coachView?.RefreshData();
        }
    }
}
