using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Platform;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal enum ProfileTab
    {
        Overview,
        Performance,
        PlayHistory,
        Collections,
    }

    internal partial class PracticeStatisticsView : CompositeDrawable
    {
        private readonly PracticeDataStore store;
        private readonly Action<string?> openLibrary;
        private readonly Action openCoach;

        private Container headerHost = null!;
        private FillFlowContainer contentHost = null!;

        private ProfileTab currentTab = ProfileTab.Overview;
        private int periodIndex; // 0 = all time, 1 = last 30 days, 2 = last 7 days
        private readonly string[] periods = { "All Time", "Last 30 Days", "Last 7 Days" };

        private int analysisRequestedCount = -1;
        private bool statsAnalysisRefreshScheduled;
        private string? aiAnswer;
        private string? aiActionMessage;
        private bool aiPending;
        private ProfileTab? aiAnswerTab;

        [Resolved]
        private Storage storage { get; set; } = null!;


        public PracticeStatisticsView(PracticeDataStore store, Action<string?> openLibrary, Action openCoach)
        {
            this.store = store;
            this.openLibrary = openLibrary;
            this.openCoach = openCoach;

            RelativeSizeAxes = Axes.Both;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            headerHost = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 76,
                Padding = new MarginPadding { Left = 32, Right = 32, Top = 18 },
            };

            AddInternal(headerHost);

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 76, Left = 32, Right = 32, Bottom = 18 },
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

            buildHeader();
            buildContent();
        }

        public void RefreshData()
        {
            if (!IsLoaded)
                return;

            buildHeader();
            buildContent();
        }

        private void buildHeader()
        {
            if (headerHost == null)
                return;

            headerHost.Clear();

            var title = PracticeText.Create("Profile", 28, PracticeTheme.TextPrimary, FontWeight.Bold);
            title.Anchor = Anchor.CentreLeft;
            title.Origin = Anchor.CentreLeft;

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
                    createTab("Overview", ProfileTab.Overview),
                    createTab("Performance", ProfileTab.Performance),
                    createTab("Play History", ProfileTab.PlayHistory),
                    createTab("Collections", ProfileTab.Collections),
                }
            };

            headerHost.AddRange(new Drawable[]
            {
                title,
                tabs,
                new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Colour = PracticeTheme.BorderSoft,
                }
            });
        }

        private Drawable createTab(string text, ProfileTab tab)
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
                    buildContent();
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

        private List<ScoreInfo> getPeriodScores()
        {
            IEnumerable<ScoreInfo> scores = store.AllScores;

            if (periodIndex == 1)
                scores = scores.Where(s => s.Date >= DateTimeOffset.UtcNow.AddDays(-30));
            else if (periodIndex == 2)
                scores = scores.Where(s => s.Date >= DateTimeOffset.UtcNow.AddDays(-7));

            return scores.ToList();
        }

        private void buildContent()
        {
            if (contentHost == null)
                return;

            contentHost.Clear();

            Drawable content = currentTab switch
            {
                ProfileTab.Overview => buildOverview(),
                ProfileTab.Performance => buildPerformance(),
                ProfileTab.PlayHistory => buildHistory(),
                ProfileTab.Collections => buildCollections(),
                _ => buildOverview(),
            };

            contentHost.Add(content);
        }

        private Drawable buildProfileAICard()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            var profile = RenmaPlayerProfile.Build(store);
            var config = PracticeAICoach.Load(storage);
            bool aiReady = config.Enabled && config.IsConfigured;

            root.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
                Children = new Drawable[]
                {
                    PracticeText.Icon(FontAwesome.Solid.Magic, 12, PracticeTheme.Accent),
                    PracticeText.Create("Renma AI", 15, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            });

            root.Add(PracticeText.Create(profile.Describe(), 11, PracticeTheme.TextSecondary, FontWeight.Medium));

            var insight = RenmaAttemptAnalyzer.AnalyzeLatest(store, out var latestEntry, storage);

            if (insight != null && latestEntry != null)
                root.Add(PracticeText.Create($"Latest attempt ({latestEntry.Title}): {insight.Summary} {insight.SuggestedAction}", 10.5f, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.MaxWidth = 900));

            var actions = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 2 },
                Children = new Drawable[]
                {
                    new PracticeButton(aiPending ? "Renma is thinking..." : (aiReady ? "Analyze this tab with AI" : "Local insight"), () => runProfileAIAnalysis(profile), 30, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                    new PracticeButton("Create AI practice folders", () =>
                    {
                        var created = RenmaRecommendationEngine.CreatePracticeFolders(store, profile);
                        aiActionMessage = created.Count == 0
                            ? "No analysed maps yet — wait for MinaCalc analysis, then try again."
                            : $"Updated {created.Count} AI folder{(created.Count == 1 ? string.Empty : "s")}: {string.Join(", ", created.Select(c => $"{c.name} ({c.count})"))}";
                        RefreshData();
                    }, 30, 8, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                    new PracticeButton("Open Coach", openCoach, 30, 8, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                }
            };

            root.Add(actions);

            if (!string.IsNullOrEmpty(aiActionMessage))
                root.Add(PracticeText.Create(aiActionMessage!, 10.5f, PracticeTheme.Accent, FontWeight.Regular));

            if (aiPending)
                root.Add(PracticeText.Create("Renma AI is analysing this tab using your local profile, MinaCalc ratings and attempt data...", 10.5f, PracticeTheme.TextMuted, FontWeight.Regular));

            if (!string.IsNullOrWhiteSpace(aiAnswer) && aiAnswerTab == currentTab)
            {
                var answerFlow = new OsuTextFlowContainer(t =>
                {
                    t.Colour = PracticeTheme.TextSecondary;
                    t.Font = OsuFont.GetFont(size: 11, weight: FontWeight.Regular);
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                };

                answerFlow.AddText(aiAnswer!);
                root.Add(answerFlow);
            }

            panel.Add(root);
            return panel;
        }

        private void runProfileAIAnalysis(RenmaPlayerProfile profile)
        {
            if (aiPending)
                return;

            var config = PracticeAICoach.Load(storage);
            var latest = RenmaAttemptAnalyzer.AnalyzeLatest(store, out var latestEntry, storage);
            string tabContext = $"Profile tab: {currentTab}. Plays: {profile.PlayCount}. Average accuracy: {profile.AverageAccuracy * 100:0.00}%. Most played: {string.Join(", ", profile.MostPlayedTypes)}. Collections: {string.Join(", ", store.Collections.Select(c => $"{c.Name} ({store.GetCollectionEntries(c).Count()})"))}.";

            if (!config.Enabled || !config.IsConfigured)
            {
                aiAnswerTab = currentTab;
                aiAnswer = $"AI provider is offline. Local Renma insight — {profile.Describe()}."
                           + (latest != null && latestEntry != null ? $" Latest attempt: {latest.Summary} {latest.SuggestedAction}" : " Play a few maps to build a stronger profile.");
                RefreshData();
                return;
            }

            aiPending = true;
            aiAnswer = null;
            aiAnswerTab = currentTab;
            RefreshData();

            string systemPrompt = "You are Renma AI Coach inside Renma, an AI-led osu!mania practice platform. Analyse the selected profile tab using only the local facts, MinaCalc/LN values and attempt telemetry supplied. Be concise (max 120 words), name a concrete weakness or trend, and give one next action. Never invent numbers. Do not guess attempt errors from weakest skillsets; only cite actual attempt section/column facts when provided.";
            string userPrompt = $"{profile.Describe()}\n{tabContext}\n"
                                + (latest != null && latestEntry != null ? $"Latest attempt on {latestEntry.Title}: {latest.Summary} Suggested: {latest.SuggestedAction}\n" : string.Empty)
                                + $"Analyse the {currentTab} tab and tell me what matters and what to do next.";

            _ = Task.Run(async () =>
            {
                string answer;

                try
                {
                    answer = await PracticeAICoach.AskAsync(config, systemPrompt, userPrompt);
                }
                catch (Exception ex)
                {
                    answer = $"AI provider unavailable: {ex.Message}";
                }

                try
                {
                    Scheduler.Add(() =>
                    {
                        aiPending = false;
                        aiAnswer = answer;
                        RefreshData();
                    });
                }
                catch
                {
                    // disposed
                }
            });
        }

        private Drawable buildOverview()
        {
            var scores = getPeriodScores();
            var playedEntries = store.Entries.Where(e => e.PlayCount > 0).ToList();

            double avgAccuracy = scores.Count > 0 ? scores.Average(s => s.Accuracy) * 100 : 0;
            double avgUr = store.Entries.Where(e => e.UnstableRate != null).Select(e => e.UnstableRate!.Value).DefaultIfEmpty(0).Average();

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
                Children = new Drawable[]
                {
                    buildProfileHeader(scores),
                    buildOverviewRow(avgAccuracy, avgUr, playedEntries),
                    buildOverviewRow2(avgAccuracy, avgUr, scores),
                    buildOverviewRow3(scores, playedEntries),
                }
            };

            return flow;
        }

        private Drawable buildProfileHeader(List<ScoreInfo> scores)
        {
            var header = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 92,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 12 },
            };

            var avatar = new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Size = new Vector2(66),
                Masking = true,
                CornerRadius = 10,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(38, 38, 42, 255),
                    },
                    PracticeText.Icon(FontAwesome.Solid.User, 24, PracticeTheme.TextMuted).With(i =>
                    {
                        i.Anchor = Anchor.Centre;
                        i.Origin = Anchor.Centre;
                    }),
                }
            };

            var nameFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(82, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
                Children = new Drawable[]
                {
                    PracticeText.Create(store.LocalUsername, 21, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create("Local profile  ·  Offline", 11, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            };

            var statsFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(330, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(36, 0),
                Children = new Drawable[]
                {
                    buildTopStat("Play Time", formatPlayTime(scores)),
                    buildTopStat("Plays", scores.Count.ToString("N0")),
                    buildTopStat("Maps", scores.Select(s => s.BeatmapHash).Where(h => !string.IsNullOrEmpty(h)).Distinct().Count().ToString("N0")),
                }
            };

            var periodButton = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 8, true)
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Width = 140,
                Height = 36,
                Action = () =>
                {
                    periodIndex = (periodIndex + 1) % periods.Length;
                    buildContent();
                }
            };
            periodButton.Content.Add(PracticeText.Create(periods[periodIndex], 11, PracticeTheme.TextPrimary, FontWeight.Medium).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Left = 12 };
            }));
            periodButton.Content.Add(PracticeText.Icon(FontAwesome.Solid.ChevronDown, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 10 };
            }));

            header.AddRange(new Drawable[]
            {
                avatar,
                nameFlow,
                statsFlow,
                periodButton,
            });

            return header;
        }

        private Drawable buildTopStat(string label, string value)
        {
            return new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    PracticeText.Create(value, 21, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };
        }

        private string formatPlayTime(List<ScoreInfo> scores)
        {
            double minutes = scores.Sum(s => s.BeatmapInfo?.Length ?? 0) / 60000.0;
            if (minutes <= 0)
                return "0m";
            if (minutes < 60)
                return $"{minutes:0}m";
            return $"{minutes / 60:0.#}h";
        }

        private Drawable buildOverviewRow(double avgAccuracy, double avgUr, List<PracticeMapEntry> playedEntries)
        {
            return createOverviewRow(buildPlaystylePanel(playedEntries), buildPatternPanel(playedEntries), 0.42f, 348);
        }

        private Drawable buildOverviewRow2(double avgAccuracy, double avgUr, List<ScoreInfo> scores)
        {
            return createOverviewRow(buildTimingPanel(avgAccuracy, avgUr, scores), buildDistributionPanel(), 0.5f, 300);
        }

        private Drawable buildOverviewRow3(List<ScoreInfo> scores, List<PracticeMapEntry> playedEntries)
        {
            return createOverviewRow(buildRecentFocusPanel(playedEntries), buildInsightsPanel(scores, playedEntries), 0.42f, 240);
        }

        private Drawable createOverviewRow(Drawable left, Drawable right, float leftWidth, float height)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = height,
            };

            const float gap = 0.02f;

            left.Anchor = Anchor.TopLeft;
            left.Origin = Anchor.TopLeft;
            left.RelativePositionAxes = Axes.X;
            left.Position = new Vector2(0, 0);
            left.RelativeSizeAxes = Axes.Both;
            left.Width = leftWidth;
            left.Height = 1;

            right.Anchor = Anchor.TopLeft;
            right.Origin = Anchor.TopLeft;
            right.RelativePositionAxes = Axes.X;
            right.Position = new Vector2(leftWidth + gap, 0);
            right.RelativeSizeAxes = Axes.Both;
            right.Width = 1 - leftWidth - gap;
            right.Height = 1;

            row.AddRange(new Drawable[] { left, right });
            return row;
        }

        private Drawable buildPlaystylePanel(List<PracticeMapEntry> playedEntries)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("Playstyle Analysis", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            };

            var analyzed = playedEntries.Where(e => e.Analysis?.MinaCalc != null).ToList();
            var skillWeights = new Dictionary<string, double>();

            foreach (var entry in analyzed)
            {
                double weight = Math.Max(1, entry.PlayCount);

                foreach (var (name, value) in entry.Analysis!.MinaCalc!.AsList())
                {
                    if (name == "Overall" || value <= 0)
                        continue;

                    skillWeights[name] = skillWeights.TryGetValue(name, out double current) ? current + value * weight : value * weight;
                }
            }

            var skills = skillWeights.OrderByDescending(p => p.Value).Select(p => p.Key).ToList();

            string description;
            if (playedEntries.Count == 0)
            {
                description = "Play a few beatmaps to build your playstyle profile. Your MinaCalc skillset preferences and strengths will appear here.";
            }
            else if (skillWeights.Count == 0)
            {
                description = "Your played maps are being analysed with MinaCalc; your playstyle profile will appear shortly.";
            }
            else
            {
                string primary = skills.Count > 0 ? skills[0] : "Stream";
                string secondary = skills.Count > 1 ? skills[1] : "Jumpstream";
                description = $"You primarily play maps led by {primary} and {secondary}. Your playstyle profile is weighted from MinaCalc skillset demand across your played maps.";
            }

            root.Add(PracticeText.Create(description, 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.92f;
            }));

            var chipFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 4 },
            };

            if (skills.Count > 0)
            {
                foreach (var skill in skills.Take(3))
                {
                    string captured = skill;
                    chipFlow.Add(new PracticeButton(skill, () => openLibrary(captured), 28, 12, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover));
                }
            }

            double avgBpm = playedEntries.Where(e => e.Bpm > 0).Select(e => e.Bpm).DefaultIfEmpty(0).Average();

            if (avgBpm >= 160)
                chipFlow.Add(new PracticeButton("High BPM", () => openLibrary(null), 28, 12, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover));

            root.Add(chipFlow);
            root.Add(PracticeText.Create(playedEntries.Count > 0
                ? $"Based on {playedEntries.Count} played map{(playedEntries.Count == 1 ? string.Empty : "s")} · MinaCalc skillsets ({analyzed.Count} analysed)."
                : "MinaCalc skillset profile appears after you play maps.", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Top = 10 }));
            panel.Add(root);
            return panel;
        }

        private Drawable buildPatternPanel(List<PracticeMapEntry> playedEntries)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create("MinaCalc Performance by Skillset", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.Margin = new MarginPadding { Bottom = 6 }),
                }
            };

            string[] labels = MinaCalcResult.SkillsetNames.Where(name => name != "Overall").ToArray();

            var weightedAccuracy = new Dictionary<string, double>();
            var weights = new Dictionary<string, double>();

            foreach (string label in labels)
            {
                weightedAccuracy[label] = 0;
                weights[label] = 0;
            }

            foreach (var entry in playedEntries)
            {
                var mina = entry.Analysis?.MinaCalc;

                if (mina == null || entry.BestAccuracy <= 0)
                    continue;

                var minaSkills = mina.AsList().ToDictionary(p => p.name, p => p.value);

                foreach (string label in labels)
                {
                    double demand = minaSkills.TryGetValue(label, out double value) ? value : 0;

                    if (demand <= 0)
                        continue;

                    double weight = Math.Max(0.1, demand) * Math.Max(1, entry.PlayCount);
                    weightedAccuracy[label] += entry.BestAccuracy * 100 * weight;
                    weights[label] += weight;
                }
            }

            foreach (string label in labels)
            {
                double weight = weights[label];
                double accuracy = weight > 0 ? weightedAccuracy[label] / weight : 0;

                root.Add(new PracticeMeterRow(label, accuracy, 100, weight > 0 ? $"{PracticeTheme.Num(accuracy, "0.00")}%" : "—"));
            }

            root.Add(PracticeText.Create("Weighted from your local scores by MinaCalc skillset demand across played maps.", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Top = 4 }));

            panel.Add(root);
            return panel;
        }

        private Drawable buildTimingPanel(double avgAccuracy, double avgUr, List<ScoreInfo> scores)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("Accuracy & Timing", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            };

            var metrics = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 56,
            };

            metrics.AddRange(new Drawable[]
            {
                createTripleMetric("Avg. Accuracy", scores.Count > 0 ? $"{PracticeTheme.Num(avgAccuracy, "0.00")}%" : "—", Anchor.TopLeft),
                createTripleMetric("Avg. UR", scores.Count > 0 && avgUr > 0 ? PracticeTheme.Num(avgUr) : "—", Anchor.TopCentre),
                createTripleMetric("Mean Offset", "—", Anchor.TopRight),
            });
            root.Add(metrics);

            const int bins = 21;
            float[] distribution = new float[bins];

            var offsets = scores.SelectMany(s => s.HitEvents)
                                 .Where(e => e.Result.IsHit() && e.TimeOffset != 0)
                                 .Select(e => e.TimeOffset)
                                 .ToList();

            if (offsets.Count > 0)
            {
                for (int i = 0; i < bins; i++)
                {
                    double min = -30 + i * (60.0 / bins);
                    double max = min + (60.0 / bins);
                    distribution[i] = offsets.Count(o => o >= min && o < max);
                }
            }
            else if (scores.Count > 0)
            {
                double center = bins / 2;
                double spread = Math.Clamp(avgUr > 0 ? avgUr / 35.0 : 2.4, 1.2, 4.5);

                for (int i = 0; i < bins; i++)
                    distribution[i] = (float)Math.Exp(-Math.Pow(i - center, 2) / (2 * spread * spread));
            }

            var graphContainer = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 84,
                Children = new Drawable[]
                {
                    new CategoryAxis
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.BorderSoft,
                    },
                    new PracticeBarGraph(distribution)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.WithAlpha(Color4.White, 0.7f),
                    }
                }
            };

            if (scores.Count == 0)
            {
                graphContainer.Add(PracticeText.Create("No timing data yet — play a map to populate this chart.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.Centre;
                    t.Origin = Anchor.Centre;
                }));
            }

            root.Add(graphContainer);

            var axisLabels = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 16,
                Children = new Drawable[]
                {
                    PracticeText.Create("Early", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t => { t.Anchor = Anchor.CentreLeft; t.Origin = Anchor.CentreLeft; }),
                    PracticeText.Create("0 ms", 9, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => { t.Anchor = Anchor.Centre; t.Origin = Anchor.Centre; }),
                    PracticeText.Create("Late", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t => { t.Anchor = Anchor.CentreRight; t.Origin = Anchor.CentreRight; }),
                }
            };
            root.Add(axisLabels);

            panel.Add(root);
            return panel;
        }

        private Drawable createTripleMetric(string label, string value, Anchor anchor)
        {
            var flow = new FillFlowContainer
            {
                Anchor = anchor,
                Origin = anchor,
                RelativeSizeAxes = Axes.X,
                Width = 0.3f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => { t.Anchor = Anchor.TopCentre; t.Origin = Anchor.TopCentre; }),
                    PracticeText.Create(value, 20, PracticeTheme.TextPrimary, FontWeight.Bold).With(t => { t.Anchor = Anchor.TopCentre; t.Origin = Anchor.TopCentre; }),
                }
            };
            return flow;
        }

        private Drawable buildDistributionPanel()
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Map Distribution", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            var entries = store.Entries;
            int total = entries.Count;
            var identifiedEntries = entries.Where(e => e.Analysis != null).ToList();
            var playedEntries = entries.Where(e => e.PlayCount > 0).ToList();

            var pendingPlayed = playedEntries.Where(e => e.Analysis == null && !e.AnalysisUnavailable)
                                             .OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue)
                                             .Take(60)
                                             .ToList();

            if (pendingPlayed.Count > 0 && !statsAnalysisRefreshScheduled)
            {
                statsAnalysisRefreshScheduled = true;

                foreach (var entry in pendingPlayed)
                {
                    var captured = entry;
                    store.RequestAnalysis(captured, _ => Scheduler.Add(() =>
                    {
                        if (!IsLoaded)
                            return;

                        Scheduler.AddDelayed(() =>
                        {
                            statsAnalysisRefreshScheduled = false;

                            if (IsLoaded)
                                buildContent();
                        }, 450);
                    }));
                }

                if (pendingPlayed.Count == 0)
                    statsAnalysisRefreshScheduled = false;
            }

            var considered = entries.Where(e => e.Analysis != null || e.PlayCount > 0).ToList();
            int consideredTotal = Math.Max(1, considered.Count);

            var groups = considered.GroupBy(e => e.Analysis?.MinaCalc?.DominantSkillset ?? e.Analysis?.DominantSkillset ?? "Analysing played maps...")
                                   .OrderByDescending(g => g.Count())
                                   .ToList();

            double playedRatio = considered.Count == 0 ? 0 : considered.Count(e => e.PlayCount > 0) / (double)considered.Count;

            var ringContainer = new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(30, 12),
                Size = new Vector2(126),
                Children = new Drawable[]
                {
                    new CircularProgress
                    {
                        RelativeSizeAxes = Axes.Both,
                        InnerRadius = 0.68f,
                        Progress = 1,
                        Colour = PracticeTheme.SurfaceHover,
                    },
                    new CircularProgress
                    {
                        RelativeSizeAxes = Axes.Both,
                        InnerRadius = 0.68f,
                        Progress = (float)Math.Clamp(playedRatio, 0, 1),
                        Colour = PracticeTheme.TextPrimary,
                    },
                }
            };

            ringContainer.Add(new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 1),
                Children = new Drawable[]
                {
                    PracticeText.Create(identifiedEntries.Count.ToString("N0"), 18, PracticeTheme.TextPrimary, FontWeight.Bold).With(t => { t.Anchor = Anchor.TopCentre; t.Origin = Anchor.TopCentre; }),
                    PracticeText.Create($"Analysed of {total:N0}", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t => { t.Anchor = Anchor.TopCentre; t.Origin = Anchor.TopCentre; }),
                }
            });

            panel.Add(ringContainer);

            var legend = new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Position = new Vector2(-8, 14),
                RelativeSizeAxes = Axes.X,
                Width = 0.52f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 7),
            };

            if (groups.Count == 0)
            {
                legend.Add(PracticeText.Create("No beatmaps in library", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                foreach (var group in groups.Take(5))
                {
                    double pct = considered.Count == 0 ? 0 : group.Count() / (double)considered.Count * 100;
                    var row = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 20,
                    };
                    row.Add(PracticeText.Create(group.Key, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => { t.Anchor = Anchor.CentreLeft; t.Origin = Anchor.CentreLeft; }));
                    row.Add(PracticeText.Create($"({PracticeTheme.Num(pct)}%)", 11, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => { t.Anchor = Anchor.CentreRight; t.Origin = Anchor.CentreRight; }));
                    legend.Add(row);
                }
            }

            panel.Add(legend);
            return panel;
        }

        private Drawable buildRecentFocusPanel(List<PracticeMapEntry> playedEntries)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(PracticeText.Create("Recent Focus", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
            }));

            var recentEntry = playedEntries.OrderByDescending(e => e.LastPlayed).FirstOrDefault();

            if (recentEntry == null)
            {
                panel.Add(PracticeText.Create("No recent activity yet.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.BottomLeft;
                    t.Origin = Anchor.BottomLeft;
                    t.Position = new Vector2(0, -22);
                }));
                return panel;
            }

            var art = new PracticeAlbumArt(50, recentEntry.Title, recentEntry.Beatmap);
            art.Anchor = Anchor.BottomLeft;
            art.Origin = Anchor.BottomLeft;
            art.Position = new Vector2(0, 0);

            panel.Add(art);

            var text = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(62, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(recentEntry.Analysis?.DominantSkillset ?? recentEntry.DifficultyName, 13, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.MaxWidth = 180),
                    PracticeText.Create($"Accuracy: {PracticeTheme.Num(recentEntry.BestAccuracy * 100, "0.00")}%   UR: {(recentEntry.UnstableRate != null ? $"±{PracticeTheme.Num(recentEntry.UnstableRate.Value)}" : "—")}", 10, PracticeTheme.TextSecondary, FontWeight.Regular),
                }
            };
            panel.Add(text);

            return panel;
        }

        private Drawable buildInsightsPanel(List<ScoreInfo> scores, List<PracticeMapEntry> playedEntries)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            root.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
                Children = new Drawable[]
                {
                    PracticeText.Icon(FontAwesome.Solid.Magic, 12, PracticeTheme.TextPrimary),
                    PracticeText.Create("Insights", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            });

            var bullets = new List<string>();

            if (scores.Count == 0)
            {
                bullets.Add("Import beatmaps in the Library to start building your profile.");
                bullets.Add("Try a first session in the Library and review your accuracy history.");
                bullets.Add("Ask Renma AI Coach to turn these statistics into a focused practice plan.");
            }
            else
            {
                double avgAcc = scores.Average(s => s.Accuracy) * 100;
                bullets.Add($"Your average accuracy is {PracticeTheme.Num(avgAcc, "0.00")}% across {scores.Count} local play{(scores.Count == 1 ? string.Empty : "s")}.");

                var topSkill = playedEntries.Where(e => e.Analysis != null)
                                            .GroupBy(e => e.Analysis!.DominantSkillset)
                                            .OrderByDescending(g => g.Count())
                                            .Select(g => g.Key)
                                            .FirstOrDefault();

                if (topSkill != null)
                    bullets.Add($"Most of your played maps are {topSkill}-focused.");

                var worstEntry = playedEntries.Where(e => e.Analysis != null && e.BestAccuracy > 0)
                                              .OrderBy(e => e.BestAccuracy)
                                              .FirstOrDefault();

                if (worstEntry != null)
                    bullets.Add($"Lowest recorded accuracy: {worstEntry.Title} ({PracticeTheme.Num(worstEntry.BestAccuracy * 100, "0.00")}%). Consider practising its dominant pattern.");

                bullets.Add("Open the AI Coach for practice recommendations based on your recent plays.");
            }

            foreach (string bullet in bullets)
            {
                root.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            Size = new Vector2(5),
                            Margin = new MarginPadding { Top = 6 },
                            Masking = true,
                            CornerRadius = 2.5f,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = PracticeTheme.TextSecondary,
                            }
                        },
                        PracticeText.Create(bullet, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                        {
                            t.RelativeSizeAxes = Axes.X;
                            t.Width = 0.9f;
                        }),
                    }
                });
            }

            var actionFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 6 },
                Children = new Drawable[]
                {
                    new PracticeButton("Open Coach", openCoach, 30, 8),
                    new PracticeButton("Ask Renma", openCoach, 30, 8),
                }
            };
            root.Add(actionFlow);

            panel.Add(root);
            return panel;
        }

        private Drawable buildPerformance()
        {
            var scores = getPeriodScores();

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            var cards = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 88,
            };

            var cardData = new (string label, string value, string hint)[]
            {
                ("PLAYS", scores.Count.ToString("N0"), periods[periodIndex]),
                ("AVG ACCURACY", scores.Count > 0 ? $"{PracticeTheme.Num(scores.Average(s => s.Accuracy) * 100, "0.00")}%" : "—", "Local scores"),
                ("BEST ACCURACY", scores.Count > 0 ? $"{PracticeTheme.Num(scores.Max(s => s.Accuracy) * 100, "0.00")}%" : "—", "Local scores"),
                ("FULL COMBOS", scores.Count(s => s.MaxCombo > 0 && s.Statistics.TryGetValue(HitResult.Miss, out int m) && m == 0).ToString(), "No misses"),
            };

            for (int i = 0; i < cardData.Length; i++)
            {
                var card = new PracticeStatCard(cardData[i].label, cardData[i].value, cardData[i].hint, 88)
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    RelativePositionAxes = Axes.X,
                    Position = new Vector2(i * 0.255f, 0),
                    Width = 0.235f,
                };
                cards.Add(card);
            }

            flow.Add(cards);

            var accProgression = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                Height = 190,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var progressionRoot = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("Accuracy Over Time", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            };

            if (scores.Count >= 2)
            {
                var ordered = scores.OrderBy(s => s.Date).TakeLast(30).ToList();
                progressionRoot.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 120,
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
                        new PracticeLineGraph(ordered.Select(s => (float)(s.Accuracy * 100)), Math.Max(0, (float)(ordered.Min(s => s.Accuracy) * 100) - 4), 100)
                        {
                            RelativeSizeAxes = Axes.Both,
                            LineColour = PracticeTheme.TextPrimary,
                        },
                    }
                });
            }
            else
            {
                progressionRoot.Add(new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = PracticeText.Create("Play at least two scores to see your accuracy trend.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    })
                });
            }

            accProgression.Add(progressionRoot);
            flow.Add(accProgression);

            flow.Add(buildPatternPanel(store.Entries.Where(e => e.PlayCount > 0).ToList()));
            return flow;
        }

        private Drawable buildHistory()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            if (store.AllScores.Count == 0)
            {
                flow.Add(new PracticePanel(12, PracticeTheme.Surface, true, new PracticeEmptyState("No play history", "Play a beatmap from the Library and your local scores will appear here.", FontAwesome.Solid.History))
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 260,
                });
                return flow;
            }

            foreach (var score in store.AllScores.OrderByDescending(s => s.Date).Take(80))
            {
                var matched = store.Entries.FirstOrDefault(e => e.Beatmap.Hash == score.BeatmapHash || e.Beatmap.MD5Hash == score.BeatmapHash);
                string title = matched?.Title ?? score.BeatmapInfo?.Metadata.Title ?? "Unknown beatmap";
                string subtitle = matched != null ? $"{matched.Artist}  ·  {matched.KeyModeLabel}  ·  {matched.DifficultyName}" : "Local score";

                var row = new PracticePanel(8, PracticeTheme.Surface, border: true)
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 62,
                    Padding = new MarginPadding { Horizontal = 14 },
                };

                row.Add(new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                    Children = new Drawable[]
                    {
                        PracticeText.Truncating(title, 13, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.MaxWidth = 380),
                        PracticeText.Create(subtitle, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    }
                });

                row.Add(PracticeText.Create($"{PracticeTheme.Num(score.Accuracy * 100, "0.00")}%", 16, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                {
                    t.Anchor = Anchor.CentreRight;
                    t.Origin = Anchor.CentreRight;
                    t.Position = new Vector2(-110, -8);
                }));

                row.Add(PracticeText.Create(score.Date.ToLocalTime().ToString("MMM d, HH:mm"), 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.CentreRight;
                    t.Origin = Anchor.CentreRight;
                    t.Position = new Vector2(-110, 12);
                }));

                row.Add(PracticeText.Create($"{score.Rank}", 16, PracticeTheme.TextSecondary, FontWeight.Bold).With(t =>
                {
                    t.Anchor = Anchor.CentreRight;
                    t.Origin = Anchor.CentreRight;
                }));

                flow.Add(row);
            }

            return flow;
        }

        private Drawable buildCollections()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
            };

            flow.Add(PracticeText.Create("Your Collections", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold));

            if (store.Collections.Count == 0)
            {
                flow.Add(new PracticePanel(12, PracticeTheme.Surface, true, new PracticeEmptyState("No collections yet", "Create collections from the Beatmap Library sidebar and they will appear here.", FontAwesome.Solid.Folder))
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 220,
                });
                return flow;
            }

            foreach (var collection in store.Collections)
            {
                var captured = collection;
                int count = store.GetCollectionEntries(captured).Count();

                var card = new PracticePanel(10, PracticeTheme.Surface, border: true)
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 70,
                    Padding = new MarginPadding { Horizontal = 16 },
                };

                card.Add(new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(12, 0),
                    Children = new Drawable[]
                    {
                        PracticeText.Icon(FontAwesome.Solid.Folder, 16, PracticeTheme.TextSecondary),
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                            Children = new Drawable[]
                            {
                                PracticeText.Create(captured.Name, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                                PracticeText.Create($"{count} beatmap{(count == 1 ? string.Empty : "s")}", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                            }
                        }
                    }
                });

                card.Add(new PracticeButton("Open", () => openLibrary(captured.Name), 32, 8).With(b =>
                {
                    b.Anchor = Anchor.CentreRight;
                    b.Origin = Anchor.CentreRight;
                }));

                flow.Add(card);
            }

            flow.Add(PracticeText.Create("To create or manage collections, use the + button in the Beatmap Library sidebar.", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Top = 6 }));
            return flow;
        }
    }

    internal partial class CategoryAxis : CompositeDrawable
    {
        public CategoryAxis()
        {
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Colour = PracticeTheme.BorderSoft,
            });
        }
    }
}
