using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal partial class PracticeCoachView : CompositeDrawable
    {
        private readonly PracticeDataStore store;
        private readonly Action<string?> openLibraryFiltered;
        private readonly Action openGuide;
        private readonly Action openLibrary;
        private readonly Action openProfile;

        [Resolved]
        private Storage storage { get; set; } = null!;

        private FillFlowContainer contentHost = null!;
        private FillFlowContainer? answerFlow;
        private string lastAnswer = string.Empty;

        public PracticeCoachView(PracticeDataStore store, Action<string?> openLibraryFiltered, Action openGuide, Action openLibrary, Action openProfile)
        {
            this.store = store;
            this.openLibraryFiltered = openLibraryFiltered;
            this.openGuide = openGuide;
            this.openLibrary = openLibrary;
            this.openProfile = openProfile;

            RelativeSizeAxes = Axes.Both;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 78,
                Padding = new MarginPadding { Left = 32, Right = 32, Top = 18 },
                Children = new Drawable[]
                {
                    PracticeText.Create("AI Coach", 28, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopLeft;
                        t.Origin = Anchor.TopLeft;
                    }),
                    PracticeText.Create("Local, rule-based practice recommendations with optional AI provider (OpenAI-compatible endpoint)", 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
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
                }
            });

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

        public void RefreshData()
        {
            if (!IsLoaded)
                return;

            buildContent();
        }

        private void buildContent()
        {
            if (contentHost == null)
                return;

            contentHost.Clear();

            var scores = store.AllScores;
            var playedEntries = store.Entries.Where(e => e.PlayCount > 0).ToList();
            var analysed = playedEntries.Where(e => e.Analysis != null).ToList();

            // trigger analysis for played maps so recommendations improve over time
            foreach (var entry in playedEntries)
            {
                if (entry.Analysis == null && !entry.AnalysisUnavailable)
                {
                    store.RequestAnalysis(entry, _ =>
                    {
                        if (IsLoaded)
                            Scheduler.Add(RefreshData);
                    });
                }
            }

            var flow = contentHost;

            double avgAcc = scores.Count > 0 ? scores.Average(s => s.Accuracy) * 100 : 0;
            var skillCounts = analysed.GroupBy(e => e.Analysis!.DominantSkillset)
                                      .OrderByDescending(g => g.Count())
                                      .ToDictionary(g => g.Key, g => g.Count());

            string topSkill = skillCounts.Keys.FirstOrDefault() ?? "Balanced";
            string? weakSkill = skillCounts.Keys.LastOrDefault();

            flow.Add(buildSummaryCard(scores, avgAcc, topSkill, weakSkill));

            flow.Add(buildFocusAreasCard(avgAcc, topSkill, weakSkill, playedEntries));

            flow.Add(buildSuggestedSessionsCard(topSkill, weakSkill, avgAcc));

            flow.Add(buildAskCoachCard());
        }

        private Drawable buildSummaryCard(List<Scoring.ScoreInfo> scores, double avgAcc, string topSkill, string? weakSkill)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 172,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };

            var header = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Children = new Drawable[]
                {
                    PracticeText.Icon(FontAwesome.Solid.Magic, 16, PracticeTheme.TextPrimary),
                    PracticeText.Create("Coach Summary", 17, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };
            panel.Add(header);

            string summary;
            if (scores.Count == 0)
            {
                summary = "Welcome! You have not played any maps in this local profile yet. Start with a comfortable map from the Library, then come back here for personalized recommendations based on your runs.";
            }
            else
            {
                summary = $"You have recorded {scores.Count} local play{(scores.Count == 1 ? string.Empty : "s")} with an average accuracy of {PracticeTheme.Num(avgAcc, "0.00")}%. Your most played pattern type is {topSkill}.";
                if (weakSkill != null && weakSkill != topSkill)
                    summary += $" Your least covered pattern among played maps is {weakSkill}.";
            }

            panel.Add(PracticeText.Create(summary, 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(0, 38);
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.86f;
            }));

            var chips = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    new PracticeButton("Open Library", openLibrary, 30, 10, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                    new PracticeButton("Open Profile", openProfile, 30, 10, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                }
            };
            panel.Add(chips);

            return panel;
        }

        private Drawable buildFocusAreasCard(double avgAcc, string topSkill, string? weakSkill, List<PracticeMapEntry> playedEntries)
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
                Children = new Drawable[]
                {
                    PracticeText.Create("Focus Areas", 17, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };

            var items = new List<(string title, string description, string filter, string actionLabel)>();

            if (playedEntries.Count == 0)
            {
                items.Add(("Explore the library", "Find a few 4K maps around your comfort level and play a full run to seed the coach.", "4K", "Browse maps"));
                items.Add(("Learn the patterns", "Read the Patterns section in the VSRG guide to recognise jumps, streams and jacks.", "Jumpstreams", "Open guide"));
                items.Add(("Set up your timing", "Check audio offset and background preferences in Settings before long sessions.", "Streams", "View guide"));
            }
            else
            {
                if (weakSkill != null)
                {
                    items.Add(($"Build {weakSkill} consistency", $"Your current profile has the fewest recorded plays on {weakSkill} maps. Start with lower star ratings and focus on clean hits.", weakSkill, "Find maps"));
                }

                items.Add(($"Strengthen your {topSkill}", $"You enjoy {topSkill}-focused maps. Push into slightly higher star ratings and review accuracy after each session.", topSkill, "Browse maps"));

                if (avgAcc < 95 && avgAcc > 0)
                    items.Add(("Accuracy recovery", "Your average accuracy has room to grow. Focus on reading first; speed will follow as patterns become familiar.", "Streams", "Open guide"));
                else
                    items.Add(("Timing polish", "Use short repeated sections and check UR after each run to keep your timing stable.", "Trills", "Open guide"));
            }

            foreach (var item in items)
            {
                var row = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 62,
                };

                row.Add(new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 3),
                    Children = new Drawable[]
                    {
                        PracticeText.Create(item.title, 13, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                        PracticeText.Create(item.description, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.MaxWidth = 620),
                    }
                });

                string filter = item.filter;
                string actionLabel = item.actionLabel;
                row.Add(new PracticeButton(item.actionLabel, () =>
                {
                    if (actionLabel.Contains("guide", StringComparison.OrdinalIgnoreCase))
                        openGuide();
                    else
                        openLibraryFiltered(filter);
                }, 30, 8).With(b =>
                {
                    b.Anchor = Anchor.CentreRight;
                    b.Origin = Anchor.CentreRight;
                }));

                flow.Add(row);
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildSuggestedSessionsCard(string topSkill, string? weakSkill, double avgAcc)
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
                Children = new Drawable[]
                {
                    PracticeText.Create("Suggested Sessions", 17, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };

            var sessions = new List<(string title, string description, string filter)>
            {
                ("Pattern Warm-up", $"15 minutes of {topSkill} maps at a comfortable star rating.", topSkill),
                ("Weakness Focus", $"20 minutes on {(weakSkill ?? "Streams")} maps with an emphasis on clean hits.", weakSkill ?? "Streams"),
                ("Timing Calibration", "10 minutes on a favourite map, comparing accuracy and UR across repeated runs.", "Streams"),
            };

            foreach (var session in sessions)
            {
                var row = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 62,
                };

                row.Add(new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 3),
                    Children = new Drawable[]
                    {
                        PracticeText.Create(session.title, 13, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                        PracticeText.Create(session.description, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    }
                });

                string filter = session.filter;
                row.Add(new PracticeButton("Start", () => openLibraryFiltered(filter), 30, 8).With(b =>
                {
                    b.Anchor = Anchor.CentreRight;
                    b.Origin = Anchor.CentreRight;
                }));

                flow.Add(row);
            }

            panel.Add(flow);
            return panel;
        }

        private Drawable buildAskCoachCard()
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
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("Ask the Coach", 17, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create("Ask about patterns, your recent maps or \"explain my last map\". The coach uses your local profile data only.", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    PracticeText.Create(aiReady
                        ? $"AI Coach ready · {config.Model} · {PracticeAICoach.NormalizeEndpoint(config.Endpoint)}"
                        : "Local rule-based coach · Configure an AI provider in Settings → AI Coach", 10, aiReady ? PracticeTheme.Accent : PracticeTheme.TextMuted, FontWeight.Regular),
                }
            };

            var askBox = new PracticeSearchBox("Ask about a pattern or practice topic...")
            {
                RelativeSizeAxes = Axes.X,
                Width = 0.72f,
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
                setAnswer(aiReady ? "Ask a question and the AI Coach will answer using your local profile and pattern data." : "Ask a question to get a local tip.");

            void ask()
            {
                string q = (askBox.Current.Value ?? string.Empty).Trim();

                if (string.IsNullOrEmpty(q))
                {
                    setAnswer(localCoachAnswer(q));
                    return;
                }

                var activeConfig = PracticeAICoach.Load(storage);

                if (!activeConfig.Enabled || !activeConfig.IsConfigured)
                {
                    setAnswer(localCoachAnswer(q));
                    return;
                }

                setAnswer("AI Coach is thinking...");

                string systemPrompt = "You are the AI Coach inside mania.practice, an offline osu!mania/VSRG practice client. "
                                      + "Answer in at most 120 words, be concrete and practical, and only use the supplied player/map statistics. "
                                      + "Explain pattern breakdowns clearly: a run is one continuous occurrence of a pattern in consecutive rows; "
                                      + "jumpstreams = stream + jumps, handstreams = stream + hands, isolated jumps/hands are separate chord patterns, "
                                      + "long notes are hold notes and rice are tap notes.";

                string userPrompt = $"Player question: {q}\n\nLocal player context:\n{buildCoachContext()}\n\nMost recent analysed map:\n{buildLatestMapContext()}";

                _ = Task.Run(async () =>
                {
                    string answer;

                    try
                    {
                        answer = await PracticeAICoach.AskAsync(activeConfig, systemPrompt, userPrompt);
                    }
                    catch (Exception ex)
                    {
                        answer = localCoachAnswer(q) + $"\n\n(AI provider unavailable: {ex.Message})";
                    }

                    try
                    {
                        Scheduler.Add(() =>
                        {
                            if (IsLoaded)
                                setAnswer(answer);
                        });
                    }
                    catch
                    {
                        // View was disposed while waiting for the AI response.
                    }
                });
            }

            askBox.OnCommit += (_, _) => ask();

            var askButton = new PracticeButton("Ask", ask, 40, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText)
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
            };
            askButton.Add(PracticeText.Icon(FontAwesome.Solid.ArrowRight, 10, PracticeTheme.AccentText).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 10 };
            }));

            var inputRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                Children = new Drawable[]
                {
                    askBox,
                    askButton,
                }
            };

            flow.Add(inputRow);
            flow.Add(answerFlow);
            panel.Add(flow);
            return panel;
        }

        private string buildCoachContext()
        {
            var scores = store.AllScores;
            var played = store.Entries.Where(e => e.PlayCount > 0).OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue).Take(6).ToList();
            var sb = new StringBuilder();

            double avgAcc = scores.Count > 0 ? scores.Average(s => s.Accuracy) * 100 : 0;
            sb.AppendLine($"Recorded plays: {scores.Count}; average accuracy: {PracticeTheme.Num(avgAcc, "0.00")}%.");

            if (played.Count == 0)
                sb.AppendLine("No played maps yet.");
            else
            {
                sb.AppendLine("Recent/practised maps:");

                foreach (var entry in played)
                {
                    var analysis = entry.Analysis;
                    sb.Append($"- {entry.Title} [{entry.DifficultyName}] {entry.KeyCount}K {entry.Bpm:0} BPM, best acc {entry.BestAccuracy * 100:0.00}%");

                    if (analysis != null)
                    {
                        string topPatterns = string.Join(", ", analysis.PatternScores.OrderByDescending(p => p.Value).Take(4).Select(p => $"{p.Key} {p.Value:0}%"));
                        sb.Append($". Dominant: {analysis.DominantSkillset}; profile: {topPatterns}. Counts: rice {analysis.TapNoteCount}, jumps {analysis.JumpChordCount}, hands {analysis.HandChordCount}, holds {analysis.HoldNoteCount}, long notes {analysis.LongHoldNoteCount}, streams {analysis.StreamFamilyRunCount} runs. Tags: {string.Join(", ", analysis.PatternTags)}");
                    }

                    sb.AppendLine(".");
                }
            }

            return sb.ToString();
        }

        private string buildLatestMapContext()
        {
            var entry = store.Entries.Where(e => e.PlayCount > 0 && e.Analysis != null).OrderByDescending(e => e.LastPlayed ?? DateTimeOffset.MinValue).FirstOrDefault()
                        ?? store.Entries.FirstOrDefault(e => e.Analysis != null);

            if (entry?.Analysis == null)
                return "No analysed map available yet.";

            var a = entry.Analysis;
            var sb = new StringBuilder();
            sb.AppendLine($"{entry.Title} [{entry.DifficultyName}] by {entry.Creator}, {entry.KeyCount}K, {entry.Bpm:0} BPM, {a.DominantSkillset} dominant.");

            sb.AppendLine("Pattern profile: " + string.Join(", ", a.PatternScores.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value:0}%")));
            sb.AppendLine($"Counts: rice {a.TapNoteCount}; jumps {a.JumpChordCount}; hands {a.HandChordCount}; quads {a.QuadChordCount}; holds {a.HoldNoteCount}; long notes >=500ms {a.LongHoldNoteCount}; hold rows {a.HoldRowCount}.");
            sb.AppendLine($"Runs: pure streams {a.PureStreamRunCount}; jumpstreams {a.JumpstreamRunCount}; handstreams {a.HandstreamRunCount}; isolated jump patterns {a.JumpPatternRunCount}; isolated hand patterns {a.HandPatternRunCount}; chordjacks {a.ChordjackRunCount}; trills {a.TrillRunCount}; rolls {a.RollRunCount}; jacks {a.JackRunCount}; technical {a.TechnicalRunCount}.");
            sb.AppendLine($"Metrics: avg NPS {a.AverageNps:0.0}; peak {a.PeakNps:0.0}; sustained {a.SustainedNps:0.0}; chord ratio {a.ChordRatio * 100:0}%; LN coverage {a.LnCoverageRatio * 100:0}%; technical share {a.TechnicalRatio * 100:0}%; snap complexity {a.SnapComplexity * 100:0}%; irregular snap intervals {a.IrregularSnapRatio * 100:0}%; hybrid LN {a.HybridRatio * 100:0}%; max jack {a.MaxJackRun}.");
            sb.AppendLine($"Tags: {string.Join(", ", a.PatternTags)}.");

            return sb.ToString();
        }

        private static string localCoachAnswer(string question)
        {
            string q = question.ToLowerInvariant();

            if (q.Contains("chordjack") || q.Contains("chord jack") || q.Contains("speedjack") || q.Contains("handjack"))
                return "Chordjacks repeat chords rather than single notes. Light chordjacks (speedjacks) stay mostly at 2-note chords; dense chordjacks (handjacks) use 3-note chords and occasional quads. Start slow, keep your hands loose, and release every chord cleanly before the next one.";
            if (q.Contains("dump"))
                return "A dumpstream is a stream with less consistent structure, often used to chart vocals. Treat it as reading practice: keep the beat steady even when the note spacing feels irregular.";
            if (q.Contains("quad"))
                return "Quadstreams use 4-note chords inside streams. They are rare and not especially trainable; focus on reading the chord shape calmly instead of forcing speed.";
            if (q.Contains("bracket"))
                return "Brackets are X-like 7K patterns that challenge middle-ring finger control. Practise slowly, keep your wrists relaxed, and focus on clean alternation through the middle columns.";
            if (q.Contains("delay"))
                return "In 7K, Delay is essentially a stream pattern named after the lagging sound effect from BMS charts. Keep the stream even and let the hitsounds guide your timing.";
            if (q.Contains("tech"))
                return "Technical (Tech) charts blend streams or jumpstreams with minijacks and short trill bursts. Slow down and read the transitions between patterns carefully instead of relying on muscle memory.";
            if (q.Contains("jack"))
                return "Jacks repeat notes in a single lane. Short 2-3 note bursts are minijacks; 3+ repeated notes are longjacks. Keep your wrist loose, use light presses, and build speed gradually.";
            if (q.Contains("trill"))
                return "For trills, alternate between two lanes deliberately and listen for equal spacing. Try Two Hand Trills, One Hand Trills and Jumptrills at a comfortable BPM before speeding up.";
            if (q.Contains("stair") || q.Contains("roll") || q.Contains("running") || q.Contains("ladder"))
                return "Staircases, rolls and ladders move across lanes in a steady order. Focus on reading the direction early and keeping each finger's timing even through the sequence.";
            if (q.Contains("anchor"))
                return "Anchors keep returning to one column while other notes move around them. Stay relaxed on the anchored finger and avoid letting it tense up or drift late.";
            if (q.Contains("vibro"))
                return "Vibro patterns are too fast to jack cleanly. Instead of muscling through, try relaxed alternating taps and build up gradually at a comfortable BPM.";
            if (q.Contains("stream") && !q.Contains("jump"))
                return "Streams are continuous single-note runs with little or no chord use. Start at a BPM where every note is even, then raise it gradually while checking accuracy and UR.";
            if (q.Contains("jump"))
                return "Jumpstreams are streams with consistent 2-note chords (jumps). Read each chord as one motion, stay relaxed, and keep the single-note runs even between chords.";
            if (q.Contains("hand"))
                return "Handstreams are streams with consistent 3-note chords (hands). Keep both hands balanced and relax through the denser chord rows rather than hitting harder.";
            if (q.Contains("long note") || q.Contains("ln") || q.Contains("noodle") || q.Contains("shield") || q.Contains("inverse"))
                return "Long notes test release timing as well as presses. Hybrid LN mixes long notes with rice (tap) patterns; Shield and Reverse Shield stack LNs with taps, while Release LN rewards clean releases. Lift right at the end of the hold.";
            if (q.Contains("rice"))
                return "Rice is a term for maps that use mostly normal tap notes rather than long notes. Practise reading the taps cleanly and keep your key presses light.";
            if (q.Contains("timing") || q.Contains("ur") || q.Contains("offset"))
                return "Check your mean offset on the Profile and Results screens. If hits are consistently early or late, adjust audio offset in Settings; if they are scattered, slow down and practise short sections.";
            if (q.Contains("ring") || q.Contains("finger"))
                return "Ring and middle finger control matter most in dense 7K brackets and chordstreams. Break the chart into short sections and check whether one hand is dragging or rushing.";
            if (string.IsNullOrEmpty(q))
                return "Ask about a VSRG pattern or topic, such as streams, jumpstreams, handstreams, chordjacks, technical, bracket, long notes or timing.";

            return "Keep sessions short and focused: choose one pattern, work on a section you can repeat cleanly, then finish with a full play and review your accuracy and UR.";
        }
    }
}
