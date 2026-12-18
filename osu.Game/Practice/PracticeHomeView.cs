using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Practice
{
    internal partial class PracticeHomeView : CompositeDrawable
    {
        public PracticeHomeView(Action onPlay, Action onStatistics, Action onGuide, Action onCoach, Action onSettings, Action onExit)
        {
            RelativeSizeAxes = Axes.Both;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.Background,
            });

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new CircleGlow
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Position = new Vector2(-240, -280),
                    },
                }
            });

            var brandHeader = new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(42, 34),
                AutoSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new PracticeBrand()
                }
            };
            AddInternal(brandHeader);

            AddInternal(new OsuSpriteText
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Position = new Vector2(-42, 38),
                Text = $"VERSION {PracticeTheme.VERSION}  /  OFFLINE CLIENT",
                Font = PracticeTheme.Font(11, FontWeight.SemiBold),
                Colour = PracticeTheme.TextMuted,
                Shadow = false,
                Spacing = new Vector2(1f, 0),
            });

            AddInternal(new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    new PracticeMark(10, 58).With(m =>
                    {
                        m.Anchor = Anchor.TopCentre;
                        m.Origin = Anchor.TopCentre;
                        m.Margin = new MarginPadding { Bottom = 10 };
                    }),
                    PracticeText.Create("mania.practice", 44, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                    PracticeText.Create("A technical VSRG practice client", 14, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                        t.Margin = new MarginPadding { Top = 2, Bottom = 26 };
                    }),
                    new FillFlowContainer
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Width = 620,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 10),
                        Children = new Drawable[]
                        {
                            new PracticeHomeButton("PLAY", "Open the beatmap library and start a session", FontAwesome.Solid.Play, onPlay, primary: true),
                            new PracticeHomeButton("STATISTICS", "Track accuracy, consistency, and progress", FontAwesome.Solid.ChartBar, onStatistics),
                            new PracticeHomeButton("GUIDE TO VSRGs", "Learn patterns, timing, and practice methods", FontAwesome.Solid.BookOpen, onGuide),
                            new PracticeHomeButton("AI COACH", "Get personalized practice recommendations", FontAwesome.Solid.Magic, onCoach),
                            new PracticeHomeButton("SETTINGS", "Configure the practice client", FontAwesome.Solid.Cog, onSettings),
                            new PracticeHomeButton("EXIT", "Close mania.practice", FontAwesome.Solid.SignOutAlt, onExit),
                        }
                    }
                }
            });

            AddInternal(new FillFlowContainer
            {
                Anchor = Anchor.BottomCentre,
                Origin = Anchor.BottomCentre,
                Position = new Vector2(0, -22),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    PracticeText.Create("H Home   L Library   P Profile   G Guide   C Coach   O Settings", 10, PracticeTheme.TextSecondary, FontWeight.Medium).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                    PracticeText.Create($"{PracticeTheme.VERSION}  /  Local profile  /  No account required", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                }
            });
        }
    }
}
