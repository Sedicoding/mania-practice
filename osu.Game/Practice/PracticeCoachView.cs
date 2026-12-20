using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    /// <summary>
    /// Renma AI Coach landing screen: greets the player with their MinaCalc level, deterministic
    /// beatmap recommendations, latest attempt debrief, AI practice folders and the grounded Ask Renma chat.
    /// </summary>
    internal partial class PracticeCoachView : CompositeDrawable
    {
        private readonly PracticeDataStore store;
        private readonly Action<string?> openLibraryFiltered;
        private readonly Action openLibrary;
        private readonly Action openProfile;
        private readonly Action<BeatmapInfo> playBeatmap;

        [Resolved]
        private Storage storage { get; set; } = null!;

        private FillFlowContainer contentHost = null!;
        private FillFlowContainer? answerFlow;
        private string lastAnswer = string.Empty;
        private string? folderMessage;
        private string? aiDebriefAnswer;
        private bool aiDebriefPending;
        private bool refreshScheduled;
        private int pendingAnalyses;

        public PracticeCoachView(PracticeDataStore store, Action<string?> openLibraryFiltered, Action openLibrary, Action openProfile, Action<BeatmapInfo> playBeatmap)
        {
            this.store = store;
            this.openLibraryFiltered = openLibraryFiltered;
            this.openLibrary = openLibrary;
            this.openProfile = openProfile;
            this.playBeatmap = playBeatmap;

            RelativeSizeAxes = Axes.Both;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            buildHeader();

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 84, Left = 32, Right = 32, Bottom = 18 },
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

            buildContent();
        }

        private void buildHeader()
        {
            var header = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 84,
                Padding = new MarginPadding { Left = 32, Right = 32, Top = 18 },
            };

            header.AddRange(new Drawable[]
            {
                PracticeText.Create("Renma AI Coach", 28, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                {
                    t.Anchor = Anchor.TopLeft;
                    t.Origin = Anchor.TopLeft;
                }),
                PracticeText.Create("Recommendations, attempt debriefs and practice folders driven by MinaCalc, LN analysis and your local play history", 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.BottomLeft;
                    t.Origin = Anchor.BottomLeft;
                    t.Position = new Vector2(0, -4);
                }),
                new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Colour = PracticeTheme.BorderSoft,
                }
            });

            AddInternal(header);
        }

        public void RefreshData()
        {
            if (!IsLoaded)
                return;

            buildContent();
        }

        private void requestRefresh()
        {
            if (refreshScheduled)
                return;

            refreshScheduled = true;

            Scheduler.AddDelayed(() =>
            {
                refreshScheduled = false;
                RefreshData();
            }, 350);
        }

        private void buildContent()
        {
            if (contentHost == null)
                return;

            contentHost.Clear();

            pendingAnalyses = 0;

            foreach (var entry in store.Entries
                                      .Where(e => e.Analysis == null && !e.AnalysisUnavailable)
                                      .OrderByDescending(e => e.PlayCount)
                                      .ThenByDescending(e => e.Stars)
                                      .Take(60))
            {
                pendingAnalyses++;
                var captured = entry;
                store.RequestAnalysis(captured, _ => Scheduler.Add(requestRefresh));
            }

            var profile = RenmaPlayerProfile.Build(store);
            var recommendations = RenmaRecommendationEngine.Recommend(store, profile, 5);

            contentHost.Add(buildGreetingCard(profile));

            if (!profile.IsRanked)
                contentHost.Add(buildUnrankedCard(profile, recommendations));
            else
                contentHost.Add(buildSuggestedMapsCard(profile, recommendations));

            contentHost.Add(buildDebriefCard(profile));
            contentHost.Add(buildPracticeFoldersCard(profile));
            contentHost.Add(buildAskCoachCard(profile, recommendations));
        }

        private Drawable buildGreetingCard(RenmaPlayerProfile profile)
        {
            var config = PracticeAICoach.Load(storage);
            bool aiReady = config.Enabled && config.IsConfigured;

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
            };

            flow.Add(PracticeText.Icon(FontAwesome.Solid.Magic, 16, PracticeTheme.Accent));
            flow.Add(PracticeText.Create(profile.PlayCount == 0 ? "Welcome to Renma" : "Welcome back to Renma", 20, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create(profile.Describe(), 12, profile.IsRanked ? PracticeTheme.TextSecondary : PracticeTheme.Accent, FontWeight.Medium));
            flow.Add(PracticeText.Create(aiReady
                ? $"AI provider ready · {config.Model} · {PracticeAICoach.NormalizeEndpoint(config.Endpoint)}"
                : "AI provider offline · configure OpenRouter or a local model in Settings → AI Coach. Deterministic Renma analysis still works offline.", 10, aiReady ? PracticeTheme.Accent : PracticeTheme.TextMuted, FontWeight.Regular));

            if (profile.IsRanked)
            {
                var skillChips = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(6, 6),
                    Margin = new MarginPadding { Top = 4 },
                };

                foreach (var skill in profile.SkillsetRatings.Where(p => p.Key != "Overall" && p.Value > 0).OrderByDescending(p => p.Value))
                    skillChips.Add(createPill($"{skill.Key} {skill.Value:0.0}"));

                flow.Add(skillChips);
                flow.Add(PracticeText.Create($"Most played: {string.Join(" · ", profile.MostPlayedTypes)}", 10, PracticeTheme.TextMuted, FontWeight.Regular));
            }

            var actions = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 4 },
                Children = new Drawable[]
                {
                    new PracticeButton("Open Library", openLibrary, 30, 10, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                    new PracticeButton("Open Profile", openProfile, 30, 10, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                }
            };

            flow.Add(actions);
            panel.Add(flow);
            return panel;
        }

        private Drawable buildUnrankedCard(RenmaPlayerProfile profile, List<RenmaRecommendation> starterRecommendations)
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
                Spacing = new Vector2(0, 10),
            };

            flow.Add(PracticeText.Create("Play a few beatmaps first", 18, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create($"Renma has {profile.PlayCount} local play{(profile.PlayCount == 1 ? string.Empty : "s")}. Play at least 3 maps so MinaCalc can rank your skillsets and recommend maps that actually fit your level.", 11, PracticeTheme.TextSecondary, FontWeight.Regular));

            if (starterRecommendations.Count > 0)
            {
                flow.Add(PracticeText.SectionLabel("Starter picks while unranked"));

                foreach (var rec in starterRecommendations.Take(3))
                    flow.Add(buildRecommendationRow(rec));
            }
            else if (pendingAnalyses > 0)
            {
                flow.Add(PracticeText.Create($"Analysing {pendingAnalyses} beatmap{(pendingAnalyses == 1 ? string.Empty : "s")} with MinaCalc...", 10, PracticeTheme.TextMuted, FontWeight.Regular));
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildSuggestedMapsCard(RenmaPlayerProfile profile, List<RenmaRecommendation> recommendations)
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
                Spacing = new Vector2(0, 10),
            };

            flow.Add(PracticeText.Create("Suggested Beatmaps", 18, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create($"Selected from your MinaCalc level ({profile.OverallRating:0.##} overall) and most played: {string.Join(", ", profile.MostPlayedTypes)}. Focus: {profile.WeakestSkillset}.", 10, PracticeTheme.TextMuted, FontWeight.Regular));

            if (recommendations.Count == 0)
            {
                flow.Add(PracticeText.Create(pendingAnalyses > 0
                    ? $"Analysing {pendingAnalyses} beatmap{(pendingAnalyses == 1 ? string.Empty : "s")} with MinaCalc... recommendations will appear shortly."
                    : "No analysed maps available yet. Open the Library to import or select beatmaps.", 11, PracticeTheme.TextSecondary, FontWeight.Regular));
            }
            else
            {
                foreach (var rec in recommendations)
                    flow.Add(buildRecommendationRow(rec));
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildRecommendationRow(RenmaRecommendation rec)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 78,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.SurfaceRaised,
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(12, 0),
                        RelativeSizeAxes = Axes.X,
                        Width = 0.78f,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 2),
                        Children = new Drawable[]
                        {
                            PracticeText.Truncating($"{rec.Entry.Title}  [{rec.Entry.DifficultyName}]", 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.MaxWidth = 520),
                            PracticeText.Create($"{rec.Entry.KeyCount}K · {rec.Entry.Bpm:0} BPM · {rec.Entry.Length / 1000.0:0}:{rec.Entry.Length / 1000 % 60:00} · MSD {rec.MapOverall:0.##} · {rec.DominantSkillset}", 10, PracticeTheme.TextSecondary, FontWeight.Regular),
                            PracticeText.Truncating(rec.Reason, 9.5f, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.MaxWidth = 520),
                        }
                    },
                    new PracticeButton("Play", () => playBeatmap(rec.Entry.Beatmap), 32, 9, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText).With(b =>
                    {
                        b.Anchor = Anchor.CentreRight;
                        b.Origin = Anchor.CentreRight;
                        b.Position = new Vector2(-12, 0);
                    }),
                }
            };

            row.Masking = true;
            row.CornerRadius = 8;
            return row;
        }

        private Drawable buildDebriefCard(RenmaPlayerProfile profile)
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
            };

            flow.Add(PracticeText.Create("Latest Attempt Debrief", 18, PracticeTheme.TextPrimary, FontWeight.Bold));

            var insight = RenmaAttemptAnalyzer.AnalyzeLatest(store, out var entry, storage);

            if (insight == null || entry == null)
            {
                flow.Add(PracticeText.Create("Play a beatmap and Renma will analyse your accuracy, timing, misses and weak sections here.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                flow.Add(PracticeText.Create($"{entry.Title} [{entry.DifficultyName}]", 13, PracticeTheme.TextPrimary, FontWeight.SemiBold));
                flow.Add(PracticeText.Create(insight.Summary, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => t.MaxWidth = 900));

                var next = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Margin = new MarginPadding { Top = 2 },
                };

                next.Add(PracticeText.Create("Suggested action", 10, PracticeTheme.Accent, FontWeight.SemiBold));
                next.Add(PracticeText.Create(insight.SuggestedAction, 11, PracticeTheme.TextSecondary, FontWeight.Regular));
                flow.Add(next);

                var actions = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Margin = new MarginPadding { Top = 4 },
                    Children = new Drawable[]
                    {
                        new PracticeButton("Play Again", () => playBeatmap(entry.Beatmap), 30, 10, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                        new PracticeButton("Open in Library", () => openLibraryFiltered(entry.Title), 30, 10, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                    }
                };

                flow.Add(actions);

                var config = PracticeAICoach.Load(storage);
                bool aiReady = config.Enabled && config.IsConfigured;

                if (aiReady)
                {
                    flow.Add(new PracticeButton(aiDebriefPending ? "Renma is thinking..." : "Ask AI to explain this attempt", () =>
                    {
                        if (aiDebriefPending)
                            return;

                        aiDebriefPending = true;
                        Scheduler.Add(RefreshData);

                        string systemPrompt = "You are Renma AI Coach reviewing a completed osu!mania attempt. Use ONLY the supplied attempt facts (section accuracies, section patterns/NPS, column spread, misses, timing offsets, LN release errors). "
                                              + "Never infer that misses happened in a skillset because it is the player's weakest skillset, and never invent events. If section telemetry is absent, say it was not recorded. "
                                              + "Be concise (3-4 sentences): name the exact section that dropped notes, what was in that section, which columns/note types failed, and one concrete next action.";

                        string sectionFacts = insight.Sections.Count > 0
                            ? string.Join(Environment.NewLine, insight.Sections.Select(section =>
                                $"- {PracticeTheme.FormatTime(section.StartTimeMs)}–{PracticeTheme.FormatTime(section.EndTimeMs)} {section.DominantPattern} {section.AverageNps:0.0} NPS: {section.Accuracy * 100:0}% accuracy, {section.Misses} miss / {section.Total}" +
                                (section.TopColumn >= 0 ? $", top missed column {section.TopColumn + 1} ({section.TopColumnMisses})" : string.Empty) +
                                (section.LnReleaseErrors > 0 ? $", {section.LnReleaseErrors} LN release errors" : string.Empty)))
                            : "No section-level hit telemetry recorded for this attempt.";

                        string userPrompt = $"Map: {entry.Title} [{entry.DifficultyName}], {entry.KeyCount}K, {entry.Bpm:0} BPM." + Environment.NewLine
                                            + $"Attempt: accuracy {insight.Accuracy * 100:0.00}%, {insight.Misses} misses, mean offset {insight.MeanOffset:+0.0;-0.0;0.0} ms, UR {insight.UnstableRate:0}." + Environment.NewLine
                                            + $"Column spread: {insight.SpreadSummary}" + Environment.NewLine
                                            + "Sections (actual hit telemetry):" + Environment.NewLine + sectionFacts + Environment.NewLine
                                            + $"Debrief summary: {insight.Summary}" + Environment.NewLine
                                            + $"Deterministic next action: {insight.SuggestedAction}" + Environment.NewLine
                                            + "Explain what went wrong using only these facts. Do not guess from the player's weakest skillset or profile.";

                        _ = Task.Run(async () =>
                        {
                            string result;

                            try
                            {
                                result = await PracticeAICoach.AskAsync(config, systemPrompt, userPrompt);
                            }
                            catch (Exception ex)
                            {
                                result = $"AI provider unavailable: {ex.Message}";
                            }

                            try
                            {
                                Scheduler.Add(() =>
                                {
                                    aiDebriefPending = false;
                                    aiDebriefAnswer = result;
                                    RefreshData();
                                });
                            }
                            catch
                            {
                                // disposed
                            }
                        });
                    }, 28, 8, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover));
                }

                if (aiDebriefPending)
                    flow.Add(PracticeText.Create("Renma AI is analysing the attempt...", 10, PracticeTheme.TextMuted, FontWeight.Regular));
                else if (!string.IsNullOrWhiteSpace(aiDebriefAnswer))
                    flow.Add(PracticeText.Create(aiDebriefAnswer!, 10.5f, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => t.MaxWidth = 900));
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildPracticeFoldersCard(RenmaPlayerProfile profile)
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
            };

            flow.Add(PracticeText.Create("AI Practice Folders", 18, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create("Renma can create and refresh practice collections in your Library from your MinaCalc weaknesses and play history. Your own collections are never modified.", 10, PracticeTheme.TextMuted, FontWeight.Regular));

            var renmaCollections = store.Collections.Where(c => c.Name.StartsWith("Renma", StringComparison.OrdinalIgnoreCase)).ToList();

            if (renmaCollections.Count > 0)
            {
                var folderChips = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(6, 6),
                };

                foreach (var collection in renmaCollections)
                {
                    var captured = collection;
                    int count = store.GetCollectionEntries(captured).Count();
                    var chip = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 8, true)
                    {
                        Height = 30,
                        Width = 28 + captured.Name.Length * 6.5f,
                        Action = () => openLibraryFiltered(captured.Name)
                    };

                    var text = PracticeText.Create($"{captured.Name} ({count})", 10, PracticeTheme.TextSecondary, FontWeight.SemiBold);
                    text.Anchor = Anchor.Centre;
                    text.Origin = Anchor.Centre;
                    chip.Content.Add(text);
                    folderChips.Add(chip);
                }

                flow.Add(folderChips);
            }

            flow.Add(new PracticeButton("Create / refresh practice folders", () =>
            {
                if (profile.IsRanked)
                {
                    foreach (var entry in store.Entries.Where(e => e.Analysis == null && !e.AnalysisUnavailable))
                    {
                        var captured = entry;
                        store.RequestAnalysis(captured, _ => { });
                    }
                }

                var created = RenmaRecommendationEngine.CreatePracticeFolders(store, profile);

                folderMessage = created.Count == 0
                    ? "No analysed maps available yet — wait for MinaCalc analysis to finish, then try again."
                    : $"Updated {created.Count} practice folder{(created.Count == 1 ? string.Empty : "s")}: {string.Join(", ", created.Select(c => $"{c.name} ({c.count})"))}";

                RefreshData();
            }, 32, 10, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText));

            if (!string.IsNullOrEmpty(folderMessage))
                flow.Add(PracticeText.Create(folderMessage!, 10.5f, PracticeTheme.Accent, FontWeight.Regular));

            panel.Add(flow);
            return panel;
        }

        private Drawable buildAskCoachCard(RenmaPlayerProfile profile, List<RenmaRecommendation> recommendations)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var config = PracticeAICoach.Load(storage);
            bool aiReady = config.Enabled && config.IsConfigured;

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 9),
                Children = new Drawable[]
                {
                    PracticeText.Create("Ask Renma", 18, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create("Ask for map recommendations, an explanation of your last attempt, or say \"create a jumpstream practice folder\". Renma uses your local profile, MinaCalc ratings and attempt data.", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            };

            var askBox = new PracticeSearchBox("Ask Renma... e.g. create an LN practice folder")
            {
                RelativeSizeAxes = Axes.X,
                Width = 0.74f,
                Height = 40,
            };

            answerFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Margin = new MarginPadding { Top = 4 },
            };

            void setAnswer(string text)
            {
                lastAnswer = text;

                if (answerFlow == null)
                    return;

                answerFlow.Clear();
                var textFlow = new OsuTextFlowContainer(t =>
                {
                    t.Colour = PracticeTheme.TextSecondary;
                    t.Font = OsuFont.GetFont(size: 11, weight: FontWeight.Regular);
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                };

                textFlow.AddText(text);
                answerFlow.Add(textFlow);
            }

            if (!string.IsNullOrEmpty(lastAnswer))
                setAnswer(lastAnswer);
            else
                setAnswer(aiReady ? "Ask a question, request map recommendations, or ask Renma to build a practice folder." : "AI provider offline — local Renma commands and deterministic recommendations still work. Configure AI in Settings → AI Coach.");

            void ask()
            {
                string q = (askBox.Current.Value ?? string.Empty).Trim();

                if (string.IsNullOrEmpty(q))
                    return;

                if (TryHandleLocalCommand(q, profile, out string localResult))
                {
                    setAnswer(localResult);
                    RefreshData();
                    return;
                }

                var activeConfig = PracticeAICoach.Load(storage);

                if (!activeConfig.Enabled || !activeConfig.IsConfigured)
                {
                    setAnswer(buildLocalFallbackAnswer(profile, recommendations));
                    return;
                }

                setAnswer("Renma AI is thinking...");

                string systemPrompt = "You are Renma AI Coach inside Renma, an AI-led osu!mania practice platform. "
                                      + "Use only supplied local facts and MinaCalc/LN values. Be concise (max 120 words). "
                                      + "Never guess what went wrong in an attempt from the player's weakest skillset or general profile; only cite supplied section/column facts. "
                                      + "If the user asks to create or update a practice collection/folder, you may append one action tag in the exact form: "
                                      + "<action>{\"type\":\"create_collection\",\"name\":\"Renma · Jumpstream Practice\",\"focus\":\"Jumpstream\"}</action> "
                                      + "Allowed focus values: Stream, Jumpstream, Handstream, Stamina, Jackspeed, Chordjack, Technical, LN. "
                                      + "Only create collections whose name starts with 'Renma'. Never claim to edit user-created collections.";

                var latest = RenmaAttemptAnalyzer.AnalyzeLatest(store, out var latestEntry, storage);
                string recsText = recommendations.Count > 0
                    ? string.Join("; ", recommendations.Select(r => $"{r.Entry.Title} [{r.Entry.DifficultyName}] MSD {r.MapOverall:0.##} {r.DominantSkillset}, target {r.TargetRate:0.00}x — {r.Reason}"))
                    : "none yet";

                string latestFacts = latest != null
                    ? $"Latest attempt: {latest.Summary} Column spread: {latest.SpreadSummary} Suggested: {latest.SuggestedAction}"
                    : "No attempt telemetry available.";

                string userPrompt = $"Player question: {q}" + Environment.NewLine
                                    + $"Profile: {profile.Describe()} Most played: {string.Join(", ", profile.MostPlayedTypes)}" + Environment.NewLine
                                    + $"Recommended maps: {recsText}" + Environment.NewLine
                                    + latestFacts + Environment.NewLine
                                    + "When explaining attempts, use only the supplied attempt facts. Do not guess that errors occurred in the weakest skillset or invent sections.";

                _ = Task.Run(async () =>
                {
                    string answer;

                    try
                    {
                        answer = await PracticeAICoach.AskAsync(activeConfig, systemPrompt, userPrompt);
                    }
                    catch (Exception ex)
                    {
                        answer = localFallback(profile, recommendations) + $"\n\n(AI provider unavailable: {ex.Message})";
                    }

                    string cleaned = executeActionTags(answer, profile, out string? actionMessage);

                    if (!string.IsNullOrEmpty(actionMessage))
                        cleaned += $"\n\n{actionMessage}";

                    try
                    {
                        Scheduler.Add(() =>
                        {
                            if (IsLoaded)
                            {
                                setAnswer(cleaned);
                                RefreshData();
                            }
                        });
                    }
                    catch
                    {
                        // disposed
                    }
                });
            }

            askBox.OnCommit += (_, _) => ask();

            var askButton = new PracticeButton("Ask Renma", ask, 40, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText)
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
            };

            var inputRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                Children = new Drawable[] { askBox, askButton }
            };

            flow.Add(inputRow);
            flow.Add(answerFlow);
            panel.Add(flow);
            return panel;
        }

        private bool TryHandleLocalCommand(string query, RenmaPlayerProfile profile, out string result)
        {
            result = string.Empty;
            string lower = query.ToLowerInvariant();

            bool wantsFolder = (lower.Contains("create") || lower.Contains("make") || lower.Contains("build") || lower.Contains("new") || lower.Contains("refresh"))
                               && (lower.Contains("folder") || lower.Contains("collection") || lower.Contains("practice pack"));

            if (wantsFolder)
            {
                string? focus = detectFocus(lower);

                if (focus == null)
                {
                    result = $"Tell me which pattern to build a folder for. Available focus skills: {string.Join(", ", RenmaRecommendationEngine.FocusSkillsets)}. Example: \"create an LN practice folder\".";
                    return true;
                }

                var recs = RenmaRecommendationEngine.Recommend(store, profile, 8, focus);

                if (recs.Count == 0)
                {
                    result = "No analysed maps are ready yet. Give MinaCalc a moment to finish analysing the library and try again.";
                    return true;
                }

                string name = $"Renma · {focus} Focus";
                bool ok = store.UpsertCollection(name, recs.Select(r => r.Entry));
                result = ok
                    ? $"Created practice folder \"{name}\" with {recs.Count} maps: {string.Join(", ", recs.Select(r => $"{r.Entry.Title} [{r.Entry.DifficultyName}]"))}. It is now available in Library → My Collections."
                    : "Could not save the practice folder.";
                return true;
            }

            if (lower.Contains("recommend") || lower.Contains("what should i play") || lower.Contains("suggest"))
            {
                var recs = RenmaRecommendationEngine.Recommend(store, profile, 5);

                if (recs.Count == 0)
                {
                    result = "No analysed maps yet. Open the Library and wait a moment for MinaCalc to analyse beatmaps.";
                    return true;
                }

                result = "Suggested maps:\n" + string.Join("\n", recs.Select((r, i) => $"{i + 1}. {r.Entry.Title} [{r.Entry.DifficultyName}] — {r.Reason}"));
                return true;
            }

            return false;
        }

        private static string? detectFocus(string lower)
        {
            if (lower.Contains("long note") || lower.Contains("longnote") || lower.Contains("hold") || lower.Contains(" ln") || lower.Contains("ln "))
                return "LN";

            if (lower.Contains("jumpstream") || lower.Contains("jump stream"))
                return "Jumpstream";

            if (lower.Contains("handstream") || lower.Contains("hand stream"))
                return "Handstream";

            if (lower.Contains("chordjack") || lower.Contains("chord jack"))
                return "Chordjack";

            if (lower.Contains("jack"))
                return "Jackspeed";

            if (lower.Contains("stamina") || lower.Contains("endurance"))
                return "Stamina";

            if (lower.Contains("technical") || lower.Contains("tech"))
                return "Technical";

            if (lower.Contains("stream"))
                return "Stream";

            return null;
        }

        private string buildLocalFallbackAnswer(RenmaPlayerProfile profile, List<RenmaRecommendation> recommendations)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Renma AI provider is offline — deterministic coach answer:");
            sb.AppendLine(profile.Describe());

            if (recommendations.Count > 0)
            {
                sb.AppendLine("Recommended maps:");
                foreach (var rec in recommendations.Take(3))
                    sb.AppendLine($"- {rec.Entry.Title} [{rec.Entry.DifficultyName}]: {rec.Reason}");
            }

            sb.Append("Ask me to \"create a handstream practice folder\" or another pattern focus to build a Library collection.");
            return sb.ToString();
        }

        private static string localFallback(RenmaPlayerProfile profile, List<RenmaRecommendation> recommendations)
        {
            string top = recommendations.Count > 0
                ? $"Try {recommendations[0].Entry.Title} [{recommendations[0].Entry.DifficultyName}] ({recommendations[0].Reason})"
                : "Open the Library and play a map to generate recommendations.";
            return $"{profile.Describe()}\n{top}";
        }

        private string executeActionTags(string answer, RenmaPlayerProfile profile, out string? message)
        {
            message = null;

            if (string.IsNullOrEmpty(answer))
                return answer;

            var matches = Regex.Matches(answer, "<action>(.*?)</action>", RegexOptions.Singleline);

            foreach (Match match in matches)
            {
                try
                {
                    using var doc = JsonDocument.Parse(match.Groups[1].Value.Trim());
                    var root = doc.RootElement;

                    if (!root.TryGetProperty("type", out var type) || type.GetString() != "create_collection")
                        continue;

                    string name = root.TryGetProperty("name", out var nameEl) ? nameEl.GetString() ?? string.Empty : string.Empty;
                    string focus = root.TryGetProperty("focus", out var focusEl) ? focusEl.GetString() ?? "Stream" : "Stream";

                    if (!name.StartsWith("Renma", StringComparison.OrdinalIgnoreCase))
                        name = "Renma · " + name;

                    var recs = RenmaRecommendationEngine.Recommend(store, profile, 8, focus);

                    if (recs.Count > 0 && store.UpsertCollection(name, recs.Select(r => r.Entry)))
                        message = $"Created practice folder \"{name}\" with {recs.Count} maps. Open it from Library → My Collections.";
                    else
                        message = "Could not create the requested practice folder.";
                }
                catch
                {
                    // Ignore malformed action tags.
                }
            }

            return Regex.Replace(answer, "<action>.*?</action>", string.Empty, RegexOptions.Singleline).Trim();
        }

        private static Drawable createPill(string text)
        {
            return new Container
            {
                Width = 20 + text.Length * 6.4f,
                Height = 26,
                Masking = true,
                CornerRadius = 10,
                Padding = new MarginPadding { Horizontal = 9 },
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = PracticeTheme.SurfaceRaised },
                    PracticeText.Create(text, 10, PracticeTheme.TextSecondary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                }
            };
        }
    }
}
