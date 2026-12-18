using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Practice;
using osu.Game.Rulesets.Mania.Skinning;
using osu.Game.Rulesets.Mania.Skinning.Default;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Mania.Objects.Drawables
{
    /// <summary>
    /// Minimalist black-and-white note visuals for the practice client's Owl, Bar and Circle skins.
    /// </summary>
    internal partial class PracticeManiaNotePiece : CompositeDrawable
    {
        public PracticeManiaNotePiece(PracticeGameplaySkin style, ManiaSkinComponents component)
        {
            bool isTail = component == ManiaSkinComponents.HoldNoteTail;
            float height = isTail ? 9 : 14;

            RelativeSizeAxes = Axes.X;
            Height = height;

            Color4 noteColour = isTail ? new Color4(220, 220, 224, 230) : Color4.White;

            switch (style)
            {
                case PracticeGameplaySkin.Bar:
                    AddInternal(new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        Width = 0.9f,
                        Height = isTail ? 6 : 11,
                        Masking = true,
                        CornerRadius = 2,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = noteColour,
                        }
                    });
                    break;

                case PracticeGameplaySkin.Circle:
                    float diameter = isTail ? 8 : 13;

                    AddInternal(new CircularContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(diameter),
                        Masking = true,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = noteColour,
                        }
                    });
                    break;

                case PracticeGameplaySkin.Owl:
                    var body = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        Width = 0.88f,
                        Height = isTail ? 7 : 12,
                        Masking = true,
                        CornerRadius = isTail ? 3.5f : 6,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = noteColour,
                        }
                    };

                    if (!isTail)
                    {
                        body.Add(new FillFlowContainer
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(4, 0),
                            Children = new Drawable[]
                            {
                                new Circle
                                {
                                    Size = new Vector2(3.2f),
                                    Colour = Color4.Black,
                                },
                                new Circle
                                {
                                    Size = new Vector2(3.2f),
                                    Colour = Color4.Black,
                                },
                            }
                        });
                    }

                    AddInternal(body);
                    break;
            }
        }
    }

    /// <summary>
    /// Minimalist hold-note body matching the active practice skin.
    /// </summary>
    internal partial class PracticeManiaHoldBodyPiece : CompositeDrawable, IHoldNoteBody
    {
        public PracticeManiaHoldBodyPiece(PracticeGameplaySkin style)
        {
            RelativeSizeAxes = Axes.X;

            float width = style switch
            {
                PracticeGameplaySkin.Circle => 0.16f,
                PracticeGameplaySkin.Owl => 0.58f,
                _ => 0.82f,
            };

            float alpha = style switch
            {
                PracticeGameplaySkin.Circle => 0.62f,
                PracticeGameplaySkin.Owl => 0.5f,
                _ => 0.55f,
            };

            AddInternal(new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Width = width,
                Height = 1,
                Masking = true,
                CornerRadius = 3,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White.Opacity(alpha),
                }
            });
        }

        public void Recycle()
        {
        }
    }
}
