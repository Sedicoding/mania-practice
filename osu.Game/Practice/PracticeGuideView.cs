using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal enum GuideCategory
    {
        GettingStarted,
        KeyModes,
        Patterns,
        Timing,
        PracticeMethods,
        ProgressTracking,
    }

    internal partial class PracticeGuideView : CompositeDrawable
    {
        private readonly PracticeDataStore store;
        private readonly Action<string?> openLibraryFiltered;
        private readonly Action openLibrary;
        private readonly Action openCoach;
        private readonly Action openProfile;

        private readonly HashSet<GuideCategory> completed = new HashSet<GuideCategory>();
        private GuideCategory category = GuideCategory.GettingStarted;

        private Container categoryHost = null!;
        private FillFlowContainer contentHost = null!;
        private OsuSpriteText progressText = null!;

        public PracticeGuideView(PracticeDataStore store, Action<string?> openLibraryFiltered, Action openLibrary, Action openCoach, Action openProfile)
        {
            this.store = store;
            this.openLibraryFiltered = openLibraryFiltered;
            this.openLibrary = openLibrary;
            this.openCoach = openCoach;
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
                    PracticeText.Create("Guide to VSRGs", 28, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopLeft;
                        t.Origin = Anchor.TopLeft;
                    }),
                    PracticeText.Create("Patterns, timing and practice methods for vertical scrolling rhythm games", 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.BottomLeft;
                        t.Origin = Anchor.BottomLeft;
                        t.Position = new Vector2(0, -4);
                    }),
                    progressText = PracticeText.Create(string.Empty, 11, PracticeTheme.TextSecondary, FontWeight.Medium).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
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

            categoryHost = new Container
            {
                RelativeSizeAxes = Axes.Y,
                Width = 238,
                Padding = new MarginPadding { Top = 80, Bottom = 16, Left = 28 },
            };
            AddInternal(categoryHost);
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Y,
                Width = 1,
                Position = new Vector2(238, 0),
                Colour = PracticeTheme.BorderSoft,
            });

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 80, Left = 262, Right = 32, Bottom = 18 },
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

            rebuildCategoryNav();
            rebuildContent();
        }

        private void rebuildCategoryNav()
        {
            categoryHost.Clear();

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };

            var items = new (GuideCategory category, string title, IconUsage icon)[]
            {
                (GuideCategory.GettingStarted, "Getting Started", FontAwesome.Solid.Play),
                (GuideCategory.KeyModes, "Key Modes", FontAwesome.Solid.Keyboard),
                (GuideCategory.Patterns, "Patterns", FontAwesome.Solid.ThLarge),
                (GuideCategory.Timing, "Timing", FontAwesome.Solid.Clock),
                (GuideCategory.PracticeMethods, "Practice Methods", FontAwesome.Solid.Bullseye),
                (GuideCategory.ProgressTracking, "Progress Tracking", FontAwesome.Solid.ChartLine),
            };

            foreach (var item in items)
            {
                bool isActive = category == item.category;
                bool isCompleted = completed.Contains(item.category);
                var button = new PracticeSidebarButton(isCompleted ? $"{item.title}  ✓" : item.title, () =>
                {
                    category = item.category;
                    rebuildCategoryNav();
                    rebuildContent();
                }, item.icon, active: isActive, height: 40, relativeX: true);

                flow.Add(button);
            }

            categoryHost.Add(flow);
            progressText.Text = $"{completed.Count} / 6 sections read";
        }

        private void rebuildContent()
        {
            contentHost.Clear();
            var flow = contentHost;

            switch (category)
            {
                case GuideCategory.GettingStarted:
                    contentHost.Add(buildSectionCard(
                        "Getting Started",
                        "mania.practice is an offline, monochrome practice client built on osu!lazer. It focuses on mania (vertical scrolling) maps and removes network and account requirements.",
                        new[]
                        {
                            "Open Play to browse your local mania beatmaps in the Library.",
                            "Pick a map, inspect its pattern breakdown and press Play to start a session.",
                            "After each play, review the Results screen for accuracy, timing and practice suggestions.",
                            "Use Profile to track progress and Collections to organise focused practice sets.",
                        },
                        ("Open Library", openLibrary),
                        ("Open AI Coach", openCoach)));

                    flow.Add(buildInfoCard("Your data stays local", "Scores, collections and settings are stored on this machine. No account is required and no online services are contacted for gameplay."));
                    break;

                case GuideCategory.KeyModes:
                    flow.Add(buildPatternCard("4K — Four Keys", "The most common mania key mode. Notes are played across four lanes with two fingers per hand. A great starting point for reading chords and streams.", "4K"));
                    flow.Add(buildPatternCard("5K — Five Keys", "Adds a centre lane. Common in older charts and provides more room for one-handed trills and stair patterns.", "5K"));
                    flow.Add(buildPatternCard("6K — Six Keys", "Three lanes per hand. Often used for technical and jump-heavy charts. Hand balance becomes important.", "6K"));
                    flow.Add(buildPatternCard("7K — Seven Keys", "Four lanes plus a centre lane on each side. The classic full mania layout, common in competitive play for streams, jacks and handstreams.", "7K"));
                    break;

                case GuideCategory.Patterns:
                    flow.Add(buildPatternCard("Jumpstreams", "Alternating chords and single notes at high speed. The core skill is keeping both hands relaxed while moving between jumps and streams.", "Jumpstreams"));
                    flow.Add(buildPatternCard("Streams", "Dense runs of single notes. Practice at a comfortable BPM and focus on even finger timing rather than speed.", "Streams"));
                    flow.Add(buildPatternCard("Jacks", "Repeated notes in the same lane. Keep the wrist loose and aim for consistent timing instead of tensing up.", "Jacks"));
                    flow.Add(buildPatternCard("Trills", "Alternating two-lane patterns. Practise slowly and listen for even spacing between each note.", "Trills"));
                    flow.Add(buildPatternCard("Handstreams", "Frequent chords distributed between both hands. Reading both hands as one motion helps maintain control.", "Handstreams"));
                    flow.Add(buildPatternCard("Long Notes", "Hold notes that require sustained presses. Release timing matters just as much as the initial hit.", "Long Notes"));
                    break;

                case GuideCategory.Timing:
                    flow.Add(buildSectionCard(
                        "Timing Fundamentals",
                        "Accuracy is driven by how close your key presses land to each note's hit window. Small, consistent offsets are easier to fix than random error.",
                        new[]
                        {
                            "Use the accuracy history and UR values on the Results screen to identify whether your hits are early, late or scattered.",
                            "A stable Unstable Rate (UR) usually matters more than a single high-accuracy run.",
                            "If you are consistently early or late, adjust your audio offset in Settings rather than forcing your timing.",
                            "Practise short sections at lower speed to build even timing before returning to full speed.",
                        },
                        ("Browse Library", openLibrary),
                        ("Review Profile Stats", openProfile)));
                    break;

                case GuideCategory.PracticeMethods:
                    flow.Add(buildSectionCard(
                        "Structured Practice",
                        "Short, focused sessions work better than non-stop grinding. Choose one pattern you want to improve and isolate it.",
                        new[]
                        {
                            "Pick a map whose dominant pattern matches your focus area.",
                            "Work in short sections with the Section Loop control before attempting full runs.",
                            "Alternate between comfort maps and challenge maps to avoid fatigue.",
                            "Finish a session with one full play and review the Results recommendations.",
                        },
                        ("Open AI Coach", openCoach),
                        ("Browse Skillsets", () => openLibraryFiltered("Streams"))));
                    break;

                case GuideCategory.ProgressTracking:
                    flow.Add(buildSectionCard(
                        "Tracking Progress",
                        "Your profile is built entirely from local scores. Over time it shows how your accuracy, consistency and pattern coverage change.",
                        new[]
                        {
                            "Profile > Overview summarises playstyle, pattern performance and map distribution.",
                            "Play History lists every local score for quick review.",
                            "Favourites and custom Collections in the Library keep maps you want to revisit close by.",
                            "Accuracy History in the Library details panel shows your trend on each map.",
                        },
                        ("Open Profile", openProfile),
                        ("Open Collections", openLibrary)));
                    break;
            }

            var footer = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                Height = 64,
                Padding = new MarginPadding { Horizontal = 16 },
            };
            footer.Add(PracticeText.Create(completed.Contains(category) ? "Section marked as read." : "Finished this section? Mark it to track your progress.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
            }));
            footer.Add(new PracticeButton(completed.Contains(category) ? "Completed" : "Mark as read", () =>
            {
                if (!completed.Add(category))
                    completed.Remove(category);
                rebuildCategoryNav();
                rebuildContent();
            }, 32, 8).With(b =>
            {
                b.Anchor = Anchor.CentreRight;
                b.Origin = Anchor.CentreRight;
            }));
            flow.Add(footer);
        }

        private Drawable buildSectionCard(string title, string intro, string[] bullets, params (string label, Action action)[] actions)
        {
            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
            };

            root.Add(PracticeText.Create(title, 20, PracticeTheme.TextPrimary, FontWeight.Bold));
            root.Add(PracticeText.Create(intro, 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.86f;
            }));

            foreach (string bullet in bullets)
            {
                var row = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(10, 0),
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
                        PracticeText.Create(bullet, 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                        {
                            t.RelativeSizeAxes = Axes.X;
                            t.Width = 0.86f;
                        }),
                    }
                };
                root.Add(row);
            }

            if (actions.Length > 0)
            {
                var actionFlow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Margin = new MarginPadding { Top = 6 },
                };

                foreach (var action in actions)
                    actionFlow.Add(new PracticeButton(action.label, action.action, 34, 8));

                root.Add(actionFlow);
            }

            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 16 },
            };
            panel.Add(root);
            return panel;
        }

        private Drawable buildInfoCard(string title, string text)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 14 },
            };

            panel.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(text, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 0.92f;
                    }),
                }
            });

            return panel;
        }

        private Drawable buildPatternCard(string title, string description, string filter)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 18, Vertical = 14 },
            };

            var textFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 0.78f;
                    }),
                }
            };

            panel.Add(textFlow);
            panel.Add(new PracticeButton("Find maps", () => openLibraryFiltered(filter), 30, 8).With(b =>
            {
                b.Anchor = Anchor.CentreRight;
                b.Origin = Anchor.CentreRight;
            }));

            return panel;
        }
    }
}
