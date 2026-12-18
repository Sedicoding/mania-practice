using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Practice
{
    internal enum ResultsTab
    {
        Performance,
        Analysis,
        Learning,
        History,
    }

    internal partial class PracticeResultsScreen : OsuScreen
    {
        private readonly ScoreInfo score;

        [Resolved(canBeNull: true)]
        private Player? player { get; set; }

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private AutoOffsetResult autoOffsetResult;
        private ResultsTab currentTab = ResultsTab.Performance;
        private Container headerHost = null!;
        private FillFlowContainer contentHost = null!;
        private bool historyLoaded;
        private bool patternProfileComputed;
        private VSRGPatternProfile? patternProfile;
        private MinaCalcResult? minaResult;
        private List<ScoreInfo> historyScores = new List<ScoreInfo>();

        public PracticeResultsScreen(ScoreInfo score)
        {
            this.score = score;

            RelativeSizeAxes = Axes.Both;
        }

        public override bool HideOverlaysOnEnter => true;

        public override bool AllowUserExit => false;

        protected override OverlayActivation InitialOverlayActivationMode => OverlayActivation.Disabled;

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.Background,
            });

            buildSidebar();

            AddInternal(headerHost = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 78,
                Padding = new MarginPadding { Left = 270, Right = 32, Top = 18 },
            });

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 80, Left = 270, Right = 32, Bottom = 18 },
                Child = new OsuScrollContainer(Direction.Vertical)
                {
                    RelativeSizeAxes = Axes.Both,
                    ScrollbarVisible = false,
                    Child = contentHost = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 14),
                    }
                }
            });

            autoOffsetResult = PracticeAutoOffset.RecordPlay(storage, config, score);

            buildHeader();
            buildTabContent();
        }

        public override bool HandleNonPositionalInput => true;

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            switch (e.Key)
            {
                case Key.H:
                case Key.Escape:
                    navigateTo(PracticePage.Home);
                    return true;

                case Key.L:
                    navigateTo(PracticePage.Library);
                    return true;

                case Key.P:
                    navigateTo(PracticePage.Statistics);
                    return true;

                case Key.C:
                    navigateTo(PracticePage.Coach);
                    return true;

                case Key.O:
                    navigateTo(PracticePage.Settings);
                    return true;

                case Key.R:
                    retry();
                    return true;
            }

            return base.OnKeyDown(e);
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            this.FadeInFromZero(250, Easing.OutQuint);
            base.OnEntering(e);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            this.FadeOut(180, Easing.OutQuint);
            return base.OnExiting(e);
        }

        private void buildSidebar()
        {
            var navFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Padding = new MarginPadding { Left = 12 },
            };

            navFlow.Add(new PracticeSidebarButton("Play", () => navigateTo(PracticePage.Library), FontAwesome.Solid.Home, height: 42, relativeX: false, width: 214));
            navFlow.Add(new PracticeSidebarButton("Statistics", () => navigateTo(PracticePage.Statistics), FontAwesome.Solid.ChartBar, height: 42, relativeX: false, width: 214));
            navFlow.Add(new PracticeSidebarButton("AI Coach", () => navigateTo(PracticePage.Coach), FontAwesome.Solid.Magic, height: 42, relativeX: false, width: 214));
            navFlow.Add(new PracticeSidebarButton("Settings", () => navigateTo(PracticePage.Settings), FontAwesome.Solid.Cog, height: 42, relativeX: false, width: 214));

            AddInternal(new Container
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
                    new PracticeBrand(() => navigateTo(PracticePage.Home), showVersion: true).With(b =>
                    {
                        b.Anchor = Anchor.TopLeft;
                        b.Origin = Anchor.TopLeft;
                        b.Position = new Vector2(24, 22);
                    }),
                    navFlow.With(f =>
                    {
                        f.Anchor = Anchor.TopLeft;
                        f.Origin = Anchor.TopLeft;
                        f.Position = new Vector2(0, 108);
                    }),
                    new PracticeSidebarButton("Return to Menu", () => navigateTo(PracticePage.Home), FontAwesome.Solid.StepBackward, height: 42, relativeX: false, width: 214).With(b =>
                    {
                        b.Anchor = Anchor.BottomLeft;
                        b.Origin = Anchor.BottomLeft;
                        b.Position = new Vector2(12, -18);
                    }),
                }
            });
        }

        private void navigateTo(PracticePage page)
        {
            if (Game is OsuGame osuGame)
            {
                osuGame.PerformFromScreen(screen =>
                {
                    if (screen is PracticeMainScreen main)
                        main.NavigatePracticePage(page);
                }, new[] { typeof(PracticeMainScreen) });
            }
            else
            {
                this.Exit();
            }
        }

        private void retry()
        {
            player?.Restart(false);
        }

        private void buildHeader()
        {
            headerHost.Clear();

            headerHost.Add(PracticeText.Create("Results", 28, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
            }));

            var tabs = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(160, 4),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(30, 0),
                Children = new Drawable[]
                {
                    createTab("Performance", ResultsTab.Performance),
                    createTab("Analysis", ResultsTab.Analysis),
                    createTab("Learning", ResultsTab.Learning),
                    createTab("History", ResultsTab.History),
                }
            };

            headerHost.Add(tabs);
            headerHost.Add(PracticeText.Truncating(currentSongTitle(), 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.CentreRight;
                t.Origin = Anchor.CentreRight;
                t.MaxWidth = 300;
            }));
            headerHost.Add(new Box
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Colour = PracticeTheme.BorderSoft,
            });
        }

        private string currentSongTitle()
        {
            var meta = Beatmap.Value.BeatmapInfo.Metadata;
            string title = string.IsNullOrWhiteSpace(meta.TitleUnicode) ? meta.Title : meta.TitleUnicode;
            return $"{title}  ·  {Beatmap.Value.BeatmapInfo.DifficultyName}";
        }

        private Drawable createTab(string text, ResultsTab tab)
        {
            bool active = currentTab == tab;

            var container = new OsuClickableContainer
            {
                AutoSizeAxes = Axes.X,
                Height = 36,
                Action = () =>
                {
                    currentTab = tab;
                    buildHeader();
                    buildTabContent();
                },
            };

            container.Add(PracticeText.Create(text, 13, active ? PracticeTheme.TextPrimary : PracticeTheme.TextSecondary, active ? FontWeight.SemiBold : FontWeight.Medium).With(t =>
            {
                t.Anchor = Anchor.Centre;
                t.Origin = Anchor.Centre;
            }));

            if (active)
            {
                container.Add(new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Colour = PracticeTheme.Accent,
                });
            }

            return container;
        }

        private void buildTabContent()
        {
            contentHost.Clear();

            switch (currentTab)
            {
                case ResultsTab.Performance:
                    buildPerformanceTab();
                    break;
                case ResultsTab.Analysis:
                    buildAnalysisTab();
                    break;
                case ResultsTab.Learning:
                    buildLearningTab();
                    break;
                case ResultsTab.History:
                    buildHistoryTab();
                    break;
            }
        }

        private int count(HitResult result)
        {
            return score.Statistics.TryGetValue(result, out int value) ? value : 0;
        }

        private double? unstableRate()
        {
            try
            {
                if (score.HitEvents.Count == 0)
                    return null;
                return score.HitEvents.CalculateUnstableRate()?.Result;
            }
            catch
            {
                return null;
            }
        }

        private double? averageOffset()
        {
            try
            {
                if (score.HitEvents.Count == 0)
                    return null;
                return score.HitEvents.CalculateAverageHitError();
            }
            catch
            {
                return null;
            }
        }

        private void buildPerformanceTab()
        {
            contentHost.Add(buildSummaryCard());

            var row1 = twoColumn(buildTimingCard(), buildMinaDifficultyCard(), 390);
            contentHost.Add(row1);

            var row2 = twoColumn(buildWeakSectionCard(), buildRecommendationsCard(), 190);
            contentHost.Add(row2);
            contentHost.Add(buildRelatedRow());
            contentHost.Add(buildOffsetCard());
        }

        private Drawable buildOffsetCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 86,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 12 },
            };

            panel.Add(PracticeText.Create("Offset Calibration", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            panel.Add(PracticeText.Create(autoOffsetResult.Message, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 28);
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.78f;
            }));

            panel.Add(PracticeText.Create($"Audio offset {PracticeTheme.Num(config.GetBindable<double>(OsuSetting.AudioOffset).Value, "0.0")} ms", 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreRight;
                t.Origin = Anchor.CentreRight;
            }));

            return panel;
        }

        private Drawable buildSummaryCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 142,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            panel.Add(PracticeText.Create("Performance Summary", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            var accFlow = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.SectionLabel("ACCURACY"),
                    PracticeText.Create($"{PracticeTheme.Num(score.Accuracy * 100, "0.00")}%", 40, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };
            panel.Add(accFlow);

            panel.Add(new Container
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(210, 0),
                Size = new Vector2(76, 76),
                Masking = true,
                CornerRadius = 12,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.SurfaceRaised,
                    },
                    PracticeText.Create(score.Rank.ToString(), 38, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    }),
                }
            });

            panel.Add(new Container
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                RelativeSizeAxes = Axes.X,
                Width = 0.52f,
                Height = 58,
                Children = new Drawable[]
                {
                    createResultMetric(0, "SCORE", $"{score.TotalScore:N0}"),
                    createResultMetric(1, "MAX COMBO", $"{score.MaxCombo:N0}x"),
                    createResultMetric(2, "PP", score.PP != null ? PracticeTheme.Num(score.PP.Value, "0.00") : "—"),
                    createResultMetric(3, "UR", unstableRate() != null ? PracticeTheme.Num(unstableRate()!.Value) : "—"),
                }
            });

            return panel;
        }

        private Drawable createResultMetric(int index, string label, string value)
        {
            var metric = new FillFlowContainer
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.X,
                Position = new Vector2(index * 0.25f, 0),
                Width = 0.25f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.SemiBold),
                    PracticeText.Create(value, 18, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };
            return metric;
        }

        private Drawable twoColumn(Drawable left, Drawable right, float height)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = height,
            };

            left.Anchor = Anchor.TopLeft;
            left.Origin = Anchor.TopLeft;
            left.RelativePositionAxes = Axes.X;
            left.Position = new Vector2(0, 0);
            left.RelativeSizeAxes = Axes.Both;
            left.Width = 0.49f;
            left.Height = 1;

            right.Anchor = Anchor.TopLeft;
            right.Origin = Anchor.TopLeft;
            right.RelativePositionAxes = Axes.X;
            right.Position = new Vector2(0.51f, 0);
            right.RelativeSizeAxes = Axes.Both;
            right.Width = 0.49f;
            right.Height = 1;

            row.AddRange(new Drawable[] { left, right });
            return row;
        }

        private Drawable buildTimingCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 252,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Timing Distribution", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 0);
            }));

            HitResult[] judgements = { HitResult.Perfect, HitResult.Great, HitResult.Good, HitResult.Ok, HitResult.Meh, HitResult.Miss };
            float[] values = judgements.Select(j => (float)count(j)).ToArray();
            float max = Math.Max(1, values.Max());

            var graphContainer = new Container
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(0, 34),
                RelativeSizeAxes = Axes.X,
                Width = 1,
                Height = 150,
                Children = new Drawable[]
                {
                    new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Colour = PracticeTheme.BorderSoft,
                    },
                    new PracticeBarGraph(values)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.WithAlpha(Color4.White, 0.8f),
                        MaxValue = max,
                    }
                }
            };
            panel.Add(graphContainer);

            var legend = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    PracticeText.Create($"Great  {count(HitResult.Perfect) + count(HitResult.Great):N0}    Good  {count(HitResult.Good):N0}    Ok  {count(HitResult.Ok):N0}", 10, PracticeTheme.TextSecondary, FontWeight.Regular),
                    PracticeText.Create($"Meh  {count(HitResult.Meh):N0}    Miss  {count(HitResult.Miss):N0}    Mean Offset  {(averageOffset() != null ? $"{averageOffset():+0.0;-0.0;0.0} ms" : "—")}", 10, PracticeTheme.TextSecondary, FontWeight.Regular),
                }
            };
            panel.Add(legend);

            return panel;
        }

        private VSRGPatternProfile? getPatternProfile()
        {
            if (patternProfileComputed)
                return patternProfile;

            patternProfileComputed = true;

            try
            {
                var ruleset = Ruleset.Value.CreateInstance();
                int keyCount = Math.Max(1, ruleset.GetVariantForBeatmap(Beatmap.Value.BeatmapInfo));
                var playable = Beatmap.Value.GetPlayableBeatmap(Ruleset.Value, Mods.Value);
                patternProfile = VSRGPatternClassifier.Analyze(playable.HitObjects, keyCount, Beatmap.Value.BeatmapInfo.BPM, playable.ControlPointInfo?.TimingPoints);

                if (MinaCalcInterop.TryCalculate(playable.HitObjects, keyCount, out MinaCalcResult? calculatedMina))
                    minaResult = calculatedMina;
            }
            catch
            {
                patternProfile = null;
            }

            return patternProfile;
        }

        private Drawable buildPatternCountsCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 186,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Pattern Counts", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            panel.Add(PracticeText.Create("Rice, chords, streams, holds and long notes counted from playable objects", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopRight;
                t.Origin = Anchor.TopRight;
            }));

            var profile = getPatternProfile();

            if (profile == null)
            {
                panel.Add(PracticeText.Create("Pattern analysis is unavailable for this chart.", 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.TopLeft;
                    t.Origin = Anchor.TopLeft;
                    t.Position = new Vector2(0, 36);
                }));
                return panel;
            }

            var tiles = new (string title, int value)[]
            {
                ("Rice", profile.TapNoteCount),
                ("Hands", profile.HandChordCount),
                ("Holds", profile.HoldNoteCount),
                ("Long Notes", profile.LongHoldNoteCount),
                ("Streams", profile.StreamFamilyRunCount),
                ("Jumps", profile.JumpChordCount),
                ("Quads", profile.QuadChordCount),
                ("Chordstreams", profile.ChordstreamRunCount),
            };

            var grid = new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(0, 36),
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            for (int row = 0; row < 2; row++)
            {
                var rowContainer = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 46,
                };

                for (int col = 0; col < 4; col++)
                {
                    var tile = tiles[row * 4 + col];

                    var cell = new Container
                    {
                        RelativePositionAxes = Axes.X,
                        RelativeSizeAxes = Axes.X,
                        Position = new Vector2(col * 0.253f, 0),
                        Width = 0.241f,
                        Height = 46,
                        Children = new Drawable[]
                        {
                            PracticeText.Create(tile.value.ToString("N0"), 19, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                            {
                                t.Anchor = Anchor.TopLeft;
                                t.Origin = Anchor.TopLeft;
                            }),
                            PracticeText.Create(tile.title, 10, PracticeTheme.TextSecondary, FontWeight.SemiBold).With(t =>
                            {
                                t.Anchor = Anchor.BottomLeft;
                                t.Origin = Anchor.BottomLeft;
                                t.Position = new Vector2(0, -1);
                            }),
                        }
                    };

                    rowContainer.Add(cell);
                }

                grid.Add(rowContainer);
            }

            panel.Add(grid);
            return panel;
        }

        private Drawable buildMinaDifficultyCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 390,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            flow.Add(PracticeText.Create("MinaCalc Difficulty", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold));
            flow.Add(PracticeText.Create($"Etterna MinaCalc v{MinaCalcInterop.Version} · LN-aware Renma extension · 93% goal", 9, PracticeTheme.TextMuted, FontWeight.Regular));

            getPatternProfile();
            var mina = minaResult;

            if (mina == null)
            {
                flow.Add(PracticeText.Create("MinaCalc analysis is unavailable for this play.", 10.5f, PracticeTheme.TextSecondary, FontWeight.Regular));
            }
            else
            {
                double maxValue = Math.Max(1, mina.Values.Max(x => x));
                foreach (var (name, value) in mina.AsList())
                    flow.Add(new PracticeMeterRow(name, value, maxValue, PracticeTheme.Num(value, "0.##")));
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildPatternCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 300,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Pattern Profile", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            panel.Add(PracticeText.Create("VSRG Profiles pattern detection", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopRight;
                t.Origin = Anchor.TopRight;
            }));

            var profile = getPatternProfile();

            if (profile == null)
            {
                panel.Add(PracticeText.Create("Pattern analysis is unavailable for this chart.", 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.TopLeft;
                    t.Origin = Anchor.TopLeft;
                    t.Position = new Vector2(0, 36);
                    t.RelativeSizeAxes = Axes.X;
                }));
                return panel;
            }

            var bars = new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(0, 36),
                RelativeSizeAxes = Axes.X,
                Width = 1,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 0),
            };

            var topPatterns = VSRGPatternProfile.PatternOrder
                .Select(name => (name, score: profile.Scores.TryGetValue(name, out double value) ? value : 0))
                .OrderByDescending(pair => pair.score)
                .Take(6);

            foreach (var pattern in topPatterns)
                bars.Add(new PracticeMeterRow(pattern.name, pattern.score, 100, $"{pattern.score:0}%"));

            panel.Add(bars);
            return panel;
        }

        private Drawable buildWeakSectionCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 190,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Weak Sections", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            int misses = count(HitResult.Miss) + count(HitResult.Meh);
            string text = misses == 0
                ? "No missed notes or low judgements in this run."
                : $"This run recorded {misses} miss{(misses == 1 ? string.Empty : "es")} or low judgements. Replay the map to practise.";

            panel.Add(PracticeText.Create(text, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 36);
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.92f;
            }));

            var button = new PracticeButton("Practice Again", retry, 32, 8);
            button.Anchor = Anchor.BottomLeft;
            button.Origin = Anchor.BottomLeft;
            panel.Add(button);

            return panel;
        }

        private Drawable buildRecommendationsCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 190,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Practice Recommendations", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            string rec = score.Accuracy >= 0.98
                ? "Excellent accuracy. Try a slightly higher star rating or a faster BPM to keep building consistency."
                : "Focus on clean reading and even timing before pushing speed. A short session on the weakest pattern will help the most.";

            panel.Add(PracticeText.Create(rec, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 36);
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.92f;
            }));

            var buttons = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    new PracticeButton("Open AI Coach", () => navigateTo(PracticePage.Coach), 32, 8),
                    new PracticeButton("View Guide", () => navigateTo(PracticePage.Coach), 32, 8),
                }
            };
            panel.Add(buttons);

            return panel;
        }

        private Drawable buildRelatedRow()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 104,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Keep Going", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            panel.Add(PracticeText.Create("Review your profile to see how this score changes your accuracy trends, or return to the library for another session.", 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 32);
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.86f;
            }));

            var row = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    new PracticeButton("Open Profile", () => navigateTo(PracticePage.Statistics), 30, 8),
                    new PracticeButton("Open Library", () => navigateTo(PracticePage.Library), 30, 8),
                    new PracticeButton("Retry", retry, 30, 8),
                }
            };
            panel.Add(row);

            return panel;
        }

        private void buildAnalysisTab()
        {
            contentHost.Add(buildJudgmentCard());
            contentHost.Add(buildScoreDetailsCard());
            contentHost.Add(buildAnalysisTimingCard());
            contentHost.Add(buildPatternCountsCard());
        }

        private Drawable buildJudgmentCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    PracticeText.Create("Judgment Breakdown", 16, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };

            (HitResult result, string label)[] rows =
            {
                (HitResult.Perfect, "Perfect"),
                (HitResult.Great, "Great"),
                (HitResult.Good, "Good"),
                (HitResult.Ok, "Ok"),
                (HitResult.Meh, "Meh"),
                (HitResult.Miss, "Miss"),
            };

            int total = Math.Max(1, rows.Sum(r => count(r.result)));

            foreach (var row in rows)
            {
                int value = count(row.result);
                flow.Add(new PracticeMeterRow(row.label, value / (double)total * 100, 100, $"{value:N0}  ({PracticeTheme.Num(value / (double)total * 100)}%)"));
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildScoreDetailsCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create("Score Details", 16, PracticeTheme.TextPrimary, FontWeight.Bold).With(t => t.Margin = new MarginPadding { Bottom = 8 }),
                    new PracticeInfoRow("Accuracy", $"{PracticeTheme.Num(score.Accuracy * 100, "0.00")}%"),
                    new PracticeInfoRow("Rank", score.Rank.ToString()),
                    new PracticeInfoRow("Total Score", $"{score.TotalScore:N0}"),
                    new PracticeInfoRow("Max Combo", $"{score.MaxCombo:N0}x"),
                    new PracticeInfoRow("Performance Points", score.PP != null ? PracticeTheme.Num(score.PP.Value, "0.00") : "—"),
                    new PracticeInfoRow("Played At", score.Date.ToLocalTime().ToString("MMM d, yyyy HH:mm")),
                    new PracticeInfoRow("Difficulty", Beatmap.Value.BeatmapInfo.DifficultyName),
                    new PracticeInfoRow("Key Mode", $"{Math.Round(Beatmap.Value.BeatmapInfo.Difficulty.CircleSize)}K"),
                }
            };

            panel.Add(flow);
            return panel;
        }

        private Drawable buildAnalysisTimingCard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    PracticeText.Create("Timing Metrics", 16, PracticeTheme.TextPrimary, FontWeight.Bold),
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 62,
                        Children = new Drawable[]
                        {
                            createTextMetric(0, "Unstable Rate", unstableRate() != null ? PracticeTheme.Num(unstableRate()!.Value) : "—"),
                            createTextMetric(1, "Mean Offset", averageOffset() != null ? $"{averageOffset():+0.0;-0.0;0.0} ms" : "—"),
                            createTextMetric(2, "Judged Notes", $"{score.Statistics.Values.Sum():N0}"),
                        }
                    }
                }
            };

            panel.Add(flow);
            return panel;
        }

        private Drawable createTextMetric(int index, string label, string value)
        {
            return new FillFlowContainer
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.X,
                Position = new Vector2(index * 0.34f, 0),
                Width = 0.33f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    PracticeText.Create(value, 21, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };
        }

        private void buildLearningTab()
        {
            contentHost.Add(buildLearningCard("Renma Debrief", "Ask Renma to explain this attempt and turn weak sections into focused practice.", "Open AI Coach", () => navigateTo(PracticePage.Coach)));
            contentHost.Add(buildLearningCard("Build a Practice Plan", "The AI Coach can turn your recent scores into a short, focused practice plan using local data only.", "Open AI Coach", () => navigateTo(PracticePage.Coach)));
            contentHost.Add(buildLearningCard("Track Your Progress", "Your profile tracks accuracy trends, play history and collection coverage from every local play.", "Open Profile", () => navigateTo(PracticePage.Statistics)));
        }

        private Drawable buildLearningCard(string title, string description, string buttonLabel, Action action)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            panel.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 16, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create(description, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 0.8f;
                    }),
                    new PracticeButton(buttonLabel, action, 32, 8).With(b =>
                    {
                        b.Margin = new MarginPadding { Top = 6 };
                    }),
                }
            });

            return panel;
        }

        private void loadHistory()
        {
            if (historyLoaded)
                return;

            historyLoaded = true;

            try
            {
                historyScores = realm.Run(r =>
                {
                    int userId = api.LocalUser.Value?.Id ?? 1;
                    return r.GetAllLocalScoresForUser(userId)
                            .AsEnumerable()
                            .Where(s => s.Ruleset?.ShortName == PracticeGame.ruleset_name && s.BeatmapHash == score.BeatmapHash)
                            .OrderByDescending(s => s.Date)
                            .Take(12)
                            .ToList()
                            .Detach();
                });
            }
            catch
            {
                historyScores = new List<ScoreInfo>();
            }
        }

        private void buildHistoryTab()
        {
            loadHistory();

            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    PracticeText.Create("Local History", 16, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create("Scores recorded locally for this beatmap.", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Bottom = 6 }),
                }
            };

            if (historyScores.Count == 0)
            {
                flow.Add(PracticeText.Create("No archived scores available yet.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                double best = historyScores.Max(s => s.Accuracy);
                foreach (var item in historyScores)
                {
                    bool isBest = Math.Abs(item.Accuracy - best) < 1e-7;
                    var row = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 34,
                    };

                    row.Add(PracticeText.Create(item.Date.ToLocalTime().ToString("MMM d, HH:mm"), 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }));
                    row.Add(PracticeText.Create($"{PracticeTheme.Num(item.Accuracy * 100, "0.00")}%   {item.MaxCombo}x   {item.Rank}{(isBest ? "   ·   Best" : string.Empty)}", 11, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
                    }));

                    flow.Add(row);
                }
            }

            panel.Add(flow);
            contentHost.Add(panel);
        }
    }
}
