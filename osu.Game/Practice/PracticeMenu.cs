using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal partial class PracticeMenu : CompositeDrawable
    {
        public PracticeMenu(Action play, Action settings, Action exit)
        {
            RelativeSizeAxes = Axes.Both;
            Depth = float.MinValue;
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = OsuColour.Gray(0.045f) },
                new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    Width = 0.58f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 10),
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            AutoSizeAxes = Axes.X,
                            Height = 46,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(5, 0),
                            Children = new Drawable[]
                            {
                                createMarkBar(22),
                                createMarkBar(30),
                                createMarkBar(38),
                                createMarkBar(46),
                            },
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Font = OsuFont.GetFont(size: 56, weight: FontWeight.Bold),
                            Text = "mania.practice",
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Font = OsuFont.GetFont(size: 18),
                            Colour = OsuColour.Gray(0.65f),
                            Text = "Drop a beatmap archive here to import it",
                            Margin = new MarginPadding { Bottom = 22 },
                        },
                        new MenuButton("Play", play, primary: true),
                        new MenuButton("Settings", settings),
                        new MenuButton("Exit", exit),
                    },
                },
            };
        }

        private static Drawable createMarkBar(float height) => new Container
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            Width = 7,
            Height = height,
            Masking = true,
            CornerRadius = 3.5f,
            Child = new Box { RelativeSizeAxes = Axes.Both },
        };

        private partial class MenuButton : OsuButton
        {
            public MenuButton(string text, Action action, bool primary = false)
            {
                RelativeSizeAxes = Axes.X;
                Height = 55;
                BackgroundColour = primary ? OsuColour.Gray(0.96f) : OsuColour.Gray(0.13f);
                SpriteText.Colour = primary ? Color4.Black : Color4.White;
                SpriteText.Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold);
                Text = text;
                Action = action;
            }
        }
    }
}
