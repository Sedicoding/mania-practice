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
    internal static class PracticeManiaVisuals
    {
        public static readonly Color4 ArrowBorder = new Color4(108, 163, 91, 255);
        public static readonly Color4 ArrowFill = new Color4(93, 140, 78, 255);
        public static readonly Color4 ReceptorColour = new Color4(189, 189, 189, 255);
        public static readonly Color4 ReceptorPressedFill = new Color4(134, 134, 134, 255);
        public static readonly Color4 HoldBodyBorder = new Color4(140, 140, 140, 255);
        public static readonly Color4 PlayfieldColour = new Color4(3, 3, 4, 255);

        public const float ArrowPieceSize = 70;
        public const float CirclePieceSize = 64;
        public const float CircleTailHeight = 14;
        public const float ArrowTailHeight = 36;

        public static float NoteHeight(PracticeGameplaySkin style) => style switch
        {
            PracticeGameplaySkin.Arrow => ArrowPieceSize,
            PracticeGameplaySkin.Circle => CirclePieceSize,
            _ => 14,
        };

        public static float TailHeight(PracticeGameplaySkin style) => style switch
        {
            PracticeGameplaySkin.Arrow => ArrowTailHeight,
            PracticeGameplaySkin.Circle => CircleTailHeight,
            PracticeGameplaySkin.Owl => 9,
            _ => 9,
        };

        public static float ArrowRotation(int columnIndex, int columnCount)
        {
            if (columnCount <= 1)
                return 180;

            if (columnIndex <= 0)
                return 270;

            if (columnIndex >= columnCount - 1)
                return 90;

            return columnIndex % 2 == 1 ? 180 : 0;
        }

        public static Color4 LaneColour(PracticeGameplaySkin style) => style switch
        {
            PracticeGameplaySkin.Arrow => Color4.Black,
            PracticeGameplaySkin.Circle => Color4.Black,
            _ => new Color4(9, 9, 12, 255),
        };

        public static Color4 PressColour(PracticeGameplaySkin style) => style switch
        {
            PracticeGameplaySkin.Arrow => ArrowFill,
            _ => Color4.White,
        };
    }

    internal partial class PracticeManiaArrow : CompositeDrawable
    {
        private readonly Triangle headOuter;
        private readonly Triangle headInner;
        private readonly Box stemOuterFill;
        private readonly Box stemInnerFill;
        private readonly Box? holeBox;

        public PracticeManiaArrow(float size, Color4 borderColour, Color4 fillColour, bool showHole, Color4? holeColour = null)
        {
            Size = new Vector2(size);
            Anchor = Anchor.Centre;
            Origin = Anchor.Centre;

            AddInternal(headOuter = new Triangle
            {
                Size = new Vector2(size, size * 0.60f),
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Colour = borderColour,
            });

            AddInternal(new Container
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.52f,
                Width = size * 0.42f,
                Height = size * 0.46f,
                CornerRadius = size * 0.05f,
                Masking = true,
                Child = stemOuterFill = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = borderColour,
                },
            });

            AddInternal(headInner = new Triangle
            {
                Size = new Vector2(size * 0.70f, size * 0.42f),
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.10f,
                Colour = fillColour,
            });

            AddInternal(new Container
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.50f,
                Width = size * 0.30f,
                Height = size * 0.40f,
                CornerRadius = size * 0.02f,
                Masking = true,
                Child = stemInnerFill = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = fillColour,
                },
            });

            if (showHole)
            {
                AddInternal(holeBox = new Box
                {
                    Size = new Vector2(size * 0.15f),
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Position = new Vector2(0, size * 0.50f),
                    Colour = holeColour ?? Color4.Black,
                });
            }
        }

        public void SetColours(Color4 borderColour, Color4 fillColour, Color4? holeColour = null)
        {
            headOuter.Colour = borderColour;
            stemOuterFill.Colour = borderColour;
            headInner.Colour = fillColour;
            stemInnerFill.Colour = fillColour;

            if (holeBox != null)
                holeBox.Colour = holeColour ?? Color4.Black;
        }
    }

    /// <summary>
    /// Practice client note visuals for the Owl, Bar, Circle and Arrow skins.
    /// </summary>
    internal partial class PracticeManiaNotePiece : CompositeDrawable
    {
        public PracticeManiaNotePiece(PracticeGameplaySkin style, ManiaSkinComponents component, float arrowRotation = 0)
        {
            bool isTail = component == ManiaSkinComponents.HoldNoteTail;
            Color4 noteColour = isTail ? new Color4(220, 220, 224, 240) : Color4.White;

            RelativeSizeAxes = Axes.X;
            Height = isTail ? PracticeManiaVisuals.TailHeight(style) : PracticeManiaVisuals.NoteHeight(style);

            switch (style)
            {
                case PracticeGameplaySkin.Arrow:
                    if (isTail)
                    {
                        AddInternal(new PracticeManiaArrow(30, PracticeManiaVisuals.ArrowBorder, PracticeManiaVisuals.ArrowFill, true)
                        {
                            Rotation = arrowRotation,
                        });
                    }
                    else
                    {
                        AddInternal(new PracticeManiaArrow(PracticeManiaVisuals.ArrowPieceSize, PracticeManiaVisuals.ArrowBorder, PracticeManiaVisuals.ArrowFill, true)
                        {
                            Rotation = arrowRotation,
                        });
                    }
                    break;

                case PracticeGameplaySkin.Circle:
                    if (isTail)
                    {
                        AddInternal(new Container
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Size = new Vector2(16, 12),
                            Masking = true,
                            CornerRadius = 3,
                            BorderThickness = 2,
                            BorderColour = PracticeManiaVisuals.HoldBodyBorder,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                            }
                        });
                    }
                    else
                    {
                        AddInternal(new CircularContainer
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Size = new Vector2(PracticeManiaVisuals.CirclePieceSize),
                            Masking = true,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                            }
                        });
                    }
                    break;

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
    /// Hold-note body matching the active practice skin.
    /// </summary>
    internal partial class PracticeManiaHoldBodyPiece : CompositeDrawable, IHoldNoteBody
    {
        public PracticeManiaHoldBodyPiece(PracticeGameplaySkin style)
        {
            RelativeSizeAxes = Axes.X;

            switch (style)
            {
                case PracticeGameplaySkin.Circle:
                    AddInternal(new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Width = 0.20f,
                        Height = 1,
                        Masking = true,
                        CornerRadius = 3,
                        BorderThickness = 3,
                        BorderColour = PracticeManiaVisuals.HoldBodyBorder,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.White,
                        }
                    });
                    break;

                case PracticeGameplaySkin.Arrow:
                    AddInternal(new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        Width = 0.42f,
                        Height = 1,
                        Masking = true,
                        CornerRadius = 3,
                        BorderThickness = 4,
                        BorderColour = PracticeManiaVisuals.ArrowBorder,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = PracticeManiaVisuals.ArrowFill,
                        }
                    });
                    break;

                default:
                    float width = style == PracticeGameplaySkin.Owl ? 0.58f : 0.82f;
                    float alpha = style == PracticeGameplaySkin.Owl ? 0.5f : 0.55f;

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
                    break;
            }
        }

        public void Recycle()
        {
        }
    }
}
