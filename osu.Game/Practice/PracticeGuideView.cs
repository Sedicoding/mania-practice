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
        Patterns4K,
        Patterns7K,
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
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.Y,
                Height = 0.895f,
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
                (GuideCategory.Patterns4K, "Patterns (4K)", FontAwesome.Solid.ThLarge),
                (GuideCategory.Patterns7K, "Patterns (7K)", FontAwesome.Solid.Th),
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
            progressText.Text = $"{completed.Count} / {items.Length} sections read";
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
                            "Pick a map, review its detected VSRG patterns and press Play to start a session.",
                            "After each play, review your accuracy, timing and pattern profile on the Results screen.",
                            "Use Profile to track progress and Collections to organise focused practice sets.",
                        },
                        ("Open Library", openLibrary),
                        ("Open AI Coach", openCoach)));

                    flow.Add(buildInfoCard("What each part of the client does", "Home is your main menu. Play opens the Beatmap Library with search, key-mode filters, collections and per-map VSRG pattern analysis. Profile shows accuracy, timing, pattern performance and play history built from local scores. Guide (this screen) explains key modes, patterns, timing and practice methods. AI Coach turns your recent local plays into focused suggestions. Settings controls scroll speed, scroll direction, key binds, audio, skin defaults and local data."));
                    flow.Add(buildInfoCard("How pattern detection works", "When a beatmap is selected, mania.practice reads its playable mania notes locally and estimates pattern weights for Jumpstreams, Streams, Handstreams, Jacks, Chordjacks, Technical, Bracket and Long Notes, along with subtype tags such as Speedjack, Handjack, Hybrid LN, Staircase, Trills and Delay. Lower percentages mean the pattern is barely present; higher percentages mean it dominates the chart."));
                    flow.Add(buildInfoCard("A good first session", "Start with a map around 2–3 stars. Read the pattern tags and watch the map preview timeline so you know how dense the chart gets. Play the full map once, then open Results and check your accuracy, timing and pattern profile before choosing what to practise next."));
                    flow.Add(buildInfoCard("Your data stays local", "Scores, collections, key binds and settings are stored on this machine. No account is required and no online services are contacted for gameplay."));
                    break;

                case GuideCategory.KeyModes:
                    flow.Add(buildPatternCard("4K — Four Keys", "The most common mania key mode. Notes are played across four lanes with two fingers per hand (default D F J K). A great starting point for reading chords and streams because each hand covers a small, symmetrical area.", "4K"));
                    flow.Add(buildPatternCard("5K — Five Keys", "Adds a centre lane (default D F Space J K). Common in older charts and provides more room for one-handed trills and stair patterns, but adds extra reading load for the middle finger.", "5K"));
                    flow.Add(buildPatternCard("6K — Six Keys", "Three lanes per hand (default S D F J K L). Often used for technical and jump-heavy charts. Hand balance becomes important because either hand can play denser bursts.", "6K"));
                    flow.Add(buildPatternCard("7K — Seven Keys", "Seven lanes give you more keys to coordinate (default S D F Space J K L). It is the standard full 7K layout for streams (Delay), chordstreams, brackets, technical bursts and chordjacks.", "7K"));
                    flow.Add(buildInfoCard("Choosing a key mode", "Key mode changes how patterns read. 4K favours compact hand motions and jumpstream/jack patterns; 7K spreads notes across more lanes, allowing chordstreams, brackets and long trills. You can filter the Library by key mode, and bind every lane separately in Settings > Key Binds."));
                    flow.Add(buildInfoCard("Finger placement", "Keep your wrists relaxed and your fingers resting lightly over the home keys. Use the default layouts as a guide: 4K splits two keys per hand, 5K and 7K add Space in the centre, and 6K uses three keys per hand. If a lane feels awkward, rebind it in Settings > Key Binds and give yourself a short adjustment period."));
                    break;

                case GuideCategory.Patterns4K:
                    flow.Add(buildPatternCard("Jack", "The repetition of notes along a single lane. Three or more repeated notes are commonly called Longjacks, while short two-to-three note bursts are Minijacks.", "Jacks"));
                    flow.Add(buildPatternCard("Chordjack", "The repetition of chords. Speedjack (light chordjack) keeps chords mostly at two notes with few three-note chords; Handjack (dense chordjack) regularly uses three-note chords with occasional quads.", "Chordjacks"));
                    flow.Add(buildPatternCard("Technical", "Charts that blend streams or jumpstreams with minijacks. Tech rewards reading accuracy and finger independence rather than raw speed.", "Technical"));
                    flow.Add(buildPatternCard("Stream", "Single notes with little to no chords in a continuous stream. Focus on even timing and staying relaxed at a comfortable BPM.", "Streams"));
                    flow.Add(buildPatternCard("Dumpstream", "Similar to streams but with a less consistent structure. Dumpstreams often chart vocals and feel less rigid than regular streams.", "Streams"));
                    flow.Add(buildPatternCard("Jumpstream", "Streams with a consistent presence of two-note chords (jumps). Read each chord as one motion between the single-note runs.", "Jumpstreams"));
                    flow.Add(buildPatternCard("Handstream", "Streams with a consistent presence of three-note chords (hands). Keep both hands balanced and relaxed through the denser chords.", "Handstreams"));
                    flow.Add(buildPatternCard("Quadstream", "A rare form of stream with four-note chords present. Not commonly trainable; treat it as a novelty when it appears.", "Handstreams"));
                    flow.Add(buildPatternCard("Hybrid LN", "Long notes mixed with rice (tap) patterns. The LN family also covers Release LN, Inverse LN and Speed LN styles.", "Long Notes"));
                    flow.Add(buildPatternCard("Shield / Reverse Shield / Inverse", "Shield stacks a chord of long notes with tap notes beneath it; Reverse Shield flips that layout. Inverse alternates long-note structures across lanes for release control.", "Long Notes"));
                    flow.Add(buildPatternCard("Staircase", "Single notes that step steadily from one lane to the next, like a staircase. Keep each finger light and read one step ahead.", "Streams"));
                    flow.Add(buildPatternCard("Rolls / Split Rolls", "Rolls cycle rapidly through columns in one direction. Split Rolls divide that motion between both hands; focus on smooth, even spacing.", "Streams"));
                    flow.Add(buildPatternCard("Two Hand Trills / One Hand Trill / Split Trills", "Trills alternate two lanes. Two Hand Trills cross both hands, One Hand Trills stay in one hand, and Split Trills divide alternating lanes between each hand.", "Technical"));
                    flow.Add(buildPatternCard("Jumptrill", "A trill built from alternating jumps or jump-to-note pairs. Treat each jump as one shape and keep the alternating rhythm steady.", "Jumpstreams"));
                    flow.Add(buildPatternCard("Running Man", "A stream where one hand keeps a running motion while the other repeats an anchor-like shape. Balance both hands and avoid letting the anchor drag.", "Technical"));
                    flow.Add(buildPatternCard("Pedaling", "A moving pattern built around a repeating pedal-like anchor note. Keep the anchored finger relaxed while the other fingers travel.", "Technical"));
                    flow.Add(buildPatternCard("Ladder", "Chord shapes that step up and down like ladder rungs. Read the chord pairings together and keep both hands evenly weighted.", "Handstreams"));
                    flow.Add(buildPatternCard("Flams (Graces)", "Very fast extra notes placed just before a main hit. Play them as a quick light lead-in rather than two full-speed notes.", "Technical"));
                    flow.Add(buildPatternCard("Anchors", "An anchor repeatedly returns to one lane while notes move around it. Stay relaxed on the anchored finger and watch for late hits.", "Jacks"));
                    flow.Add(buildPatternCard("Brokenstream", "A stream that breaks its regular shape with rests, chord hits or gaps. Focus on re-entering cleanly after each break.", "Streams"));
                    flow.Add(buildInfoCard("VSRG Profiles — other terms",
                        "Rice: maps that use mostly normal tap notes. Noodles: maps that use mostly long notes. Dump: notes mapped to sounds that do not exist. PR: pitch relevancy. Vibro: patterns too fast to jack. PolyRhythm: following different snaps at the same time. O2Jam / BMS: mapping styles; BMS commonly uses brackets and dense chordstreams."));
                    flow.Add(buildInfoCard("Speed Variations (SV)",
                        "Patterns built around changing note speed: Bumps (speed up then slow down), Reverse Bumps, Normalized SV, Slowjam, Fastjam (speed up) and Teleports (short fast speed-ups)."));
                    flow.Add(buildInfoCard("Source",
                        "Pattern definitions adapted from the VSRG Profiles Wiki “Patterns” article (CC-BY-SA) and the osu!mania Pattern Repository community reference."));
                    break;

                case GuideCategory.Patterns7K:
                    flow.Add(buildPatternCard("Delay", "Essentially streams in 7K, with the term coming from the lagging sound effect produced by BMS charts. Each 12th or 16th note echoes the chordjack rhythm of the song.", "Streams", 7));
                    flow.Add(buildPatternCard("Chordjack", "Same idea as 4K chordjacks. With three extra lanes, density varies so much that prefixes like speedjack and handjack are less commonly used.", "Chordjacks", 7));
                    flow.Add(buildPatternCard("Tech", "Similar to 4K tech, but the extra lanes allow more than minijacks — such as short trill bursts mixed into full chordstreams.", "Technical", 7));
                    flow.Add(buildPatternCard("Bracket", "The foundation of dense chordstreams: notes placed in an X-like pattern that primarily challenges middle-ring finger control.", "Bracket", 7));
                    flow.Add(buildPatternCard("Chordstream", "A blanket term for stream charts with chords thrown in. In 7K this often overlaps with brackets and tech patterns.", "Jumpstreams", 7));
                    flow.Add(buildPatternCard("Quintuple / Sextuple", "Chords with five (Quintuple) or six (Sextuple) notes in the other keymodes. Read the full chord shape before pressing and keep every finger relaxed.", "Handstreams", 7));
                    flow.Add(buildPatternCard("Double Stair / Symmetrical Stair", "Double Stair rises or falls through paired notes across lanes. Symmetrical Stair mirrors the shape around the centre column.", "Streams", 7));
                    flow.Add(buildInfoCard("Density labels",
                        "Jump (Double): a two-note chord. Hand (Triple): a three-note chord. Quad: a four-note chord. These labels apply across 4K and 7K maps in the Pattern Repository."));
                    flow.Add(buildInfoCard("Note types",
                        "Single Note (tap) • Long note (LN) • Chord. These three building blocks combine into every pattern in this guide."));
                    flow.Add(buildInfoCard("Source",
                        "Pattern definitions adapted from the VSRG Profiles Wiki “Patterns” article (CC-BY-SA) and the osu!mania Pattern Repository community reference."));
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
                    flow.Add(buildInfoCard("Judgements in osu!mania", "Each note is graded by how close your hit lands to the timing window: Perfect (300g), Great (300), Good (200), Ok (100), Meh (50) and Miss. A map's accuracy is weighted by these judgements, so a small number of early or late hits costs far more than one clean miss-free section. Consistency across the whole map matters more than a single fast burst."));
                    flow.Add(buildInfoCard("Unstable Rate (UR) and offset", "Unstable Rate (UR) measures how spread out your hit errors are: lower is steadier. Mean offset shows whether your hits are consistently early (negative) or late (positive). If your UR is good but your offset is consistently one-sided, change Audio Offset in Settings. If your UR is high, slow down and practise short sections until your spacing evens out."));
                    break;

                case GuideCategory.PracticeMethods:
                    flow.Add(buildSectionCard(
                        "Structured Practice",
                        "Short, focused sessions work better than non-stop grinding. Choose one pattern you want to improve and isolate it.",
                        new[]
                        {
                            "Warm up with a comfortable map you can read cleanly.",
                            "Pick a map whose dominant pattern matches your focus area.",
                            "Practise at a comfortable difficulty before attempting more demanding maps.",
                            "Alternate between comfort maps and challenge maps to avoid fatigue.",
                            "Finish a session with one full play and review the Results recommendations.",
                        },
                        ("Open AI Coach", openCoach),
                        ("Browse Patterns", () => openLibraryFiltered("Streams"))));
                    flow.Add(buildInfoCard("Building a focused session", "A simple 30-minute structure: 5 minutes warm-up on an easy map, 10 minutes on your focus pattern at a comfortable BPM, 10 minutes applying it in a slightly harder chart, and 5 minutes reviewing accuracy and UR. Stop a block when your hits become sloppy instead of pushing through tension."));
                    flow.Add(buildInfoCard("Common practice mistakes", "Grinding the same map without checking accuracy hides bad habits. Chasing speed before you can hit every note evenly makes timing worse. Practise one thing at a time: if you are working on jacks, do not also try to fix stream speed in the same run. Keep breaks short and regular."));
                    break;

                case GuideCategory.ProgressTracking:
                    flow.Add(buildSectionCard(
                        "Tracking Progress",
                        "Your profile is built entirely from local scores. Over time it shows how your accuracy, consistency and pattern coverage change.",
                        new[]
                        {
                            "Profile > Overview summarises your available local performance data.",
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

        private Drawable buildPatternCard(string title, string description, string filter, int? keyModeOverride = null)
        {
            var (diagramKey, diagramKeys) = getDiagramInfo(title, keyModeOverride ?? 4);

            var panel = new PracticePanel(10, PracticeTheme.Surface, border: true)
            {
                RelativeSizeAxes = Axes.X,
                Height = 158,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            panel.Add(new PracticePatternDiagram(diagramKey, diagramKeys, 200, 128).With(d =>
            {
                d.Anchor = Anchor.CentreLeft;
                d.Origin = Anchor.CentreLeft;
            }));

            var textFlow = new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(218, 8),
                RelativeSizeAxes = Axes.X,
                Width = 0.62f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 15, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create(description, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 1;
                    }),
                }
            };

            panel.Add(textFlow);
            panel.Add(new PracticeButton("Find maps", () => openLibraryFiltered(filter), 32, 8).With(b =>
            {
                b.Anchor = Anchor.CentreRight;
                b.Origin = Anchor.CentreRight;
            }));

            return panel;
        }

        private static (string key, int keyCount) getDiagramInfo(string title, int keyMode)
        {
            string normalized = title.ToLowerInvariant();

            if (normalized.StartsWith("4k")) return ("Key", 4);
            if (normalized.StartsWith("5k")) return ("Key", 5);
            if (normalized.StartsWith("6k")) return ("Key", 6);
            if (normalized.StartsWith("7k")) return ("Key", 7);

            int k = keyMode;

            if (normalized.Contains("handjack")) return ("Handjack", k);
            if (normalized.Contains("speedjack")) return ("Speedjack", k);
            if (normalized.Contains("chordjack")) return ("Chordjack", k);
            if (normalized.Contains("jumpjack")) return ("Jumpjack", k);
            if (normalized.Contains("minijack")) return ("Minijack", k);
            if (normalized.Contains("longjack")) return ("Longjack", k);
            if (normalized.Contains("chordstream")) return ("Chordstream", 7);
            if (normalized.Contains("quadstream")) return ("Quadstream", k);
            if (normalized.Contains("jumpstream")) return ("Jumpstream", k);
            if (normalized.Contains("handstream")) return ("Handstream", k);
            if (normalized.Contains("dumpstream")) return ("Dumpstream", k);
            if (normalized.Contains("brokenstream")) return ("Brokenstream", k);
            if (normalized.Contains("jumptrill")) return ("Jumptrill", k);
            if (normalized.Contains("trill")) return ("Trill", k);
            if (normalized.Contains("staircase")) return ("Staircase", k);
            if (normalized.Contains("split rolls") || normalized.Contains("splitroll")) return ("Splitrolls", k);
            if (normalized.Contains("roll")) return ("Rolls", k);
            if (normalized.Contains("running man")) return ("Runningman", k);
            if (normalized.Contains("pedaling")) return ("Pedaling", k);
            if (normalized.Contains("ladder")) return ("Ladder", k);
            if (normalized.Contains("flam")) return ("Flams", k);
            if (normalized.Contains("anchor")) return ("Anchors", k);
            if (normalized.Contains("bracket")) return ("Bracket", 7);
            if (normalized.Contains("delay")) return ("Delay", 7);
            if (normalized.Contains("hybrid ln")) return ("Hybridln", k);
            if (normalized.Contains("reverse shield")) return ("Reverseshield", k);
            if (normalized.Contains("shield")) return ("Shield", k);
            if (normalized.Contains("inverse")) return ("Inverse", k);
            if (normalized.Contains("quintuple")) return ("Quintuple", 7);
            if (normalized.Contains("sextuple")) return ("Sextuple", 7);
            if (normalized.Contains("double stair")) return ("Doublestair", 7);
            if (normalized.Contains("symmetrical stair")) return ("Symmetricalstair", 7);
            if (normalized.Contains("tech")) return ("Technical", k);
            if (normalized.Contains("jack")) return ("Jack", k);
            if (normalized.Contains("stream")) return ("Stream", k);
            if (normalized.Contains("long") && normalized.Contains("note")) return ("Longnotes", k);

            return ("Stream", k);
        }
    }
}
