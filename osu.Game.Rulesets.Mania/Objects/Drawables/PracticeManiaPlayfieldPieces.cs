using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Practice;
using osu.Game.Rulesets.Mania.Beatmaps;
using osu.Game.Rulesets.Mania.UI;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Mania.Objects.Drawables
{
    internal partial class PracticeManiaStageBackground : CompositeDrawable
    {
        public PracticeManiaStageBackground()
        {
            RelativeSizeAxes = Axes.Both;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeManiaVisuals.PlayfieldColour,
            });
        }
    }

    internal partial class PracticeManiaKeyArea : CompositeDrawable
    {
        public PracticeManiaKeyArea()
        {
            RelativeSizeAxes = Axes.Both;
        }
    }

    internal partial class PracticeManiaColumnBackground : CompositeDrawable, IKeyBindingHandler<ManiaAction>
    {
        private readonly PracticeGameplaySkin style;
        private readonly Box pressOverlay;

        [Resolved]
        private Column column { get; set; } = null!;

        public PracticeManiaColumnBackground(PracticeGameplaySkin style)
        {
            this.style = style;
            RelativeSizeAxes = Axes.Both;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeManiaVisuals.LaneColour(style),
            });

            AddInternal(pressOverlay = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeManiaVisuals.PressColour(style),
                Alpha = 0,
            });
        }

        public bool OnPressed(KeyBindingPressEvent<ManiaAction> e)
        {
            if (e.Action == column.Action.Value)
                pressOverlay.FadeTo(style == PracticeGameplaySkin.Arrow ? 0.12f : 0.07f, 60, Easing.OutQuint);

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<ManiaAction> e)
        {
            if (e.Action == column.Action.Value)
                pressOverlay.FadeTo(0, 140, Easing.OutQuint);
        }
    }

    internal partial class PracticeManiaHitTarget : CompositeDrawable, IKeyBindingHandler<ManiaAction>
    {
        private readonly PracticeGameplaySkin style;

        private PracticeManiaArrow? arrow;
        private CircularContainer? circle;
        private Box? circleFill;
        private Container? bar;
        private Box? barFill;

        [Resolved]
        private Column column { get; set; } = null!;

        [Resolved]
        private StageDefinition definition { get; set; } = null!;

        public PracticeManiaHitTarget(PracticeGameplaySkin style)
        {
            this.style = style;
            RelativeSizeAxes = Axes.X;
            Height = PracticeManiaVisuals.NoteHeight(style);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            int localColumn = column.Index % definition.Columns;

            switch (style)
            {
                case PracticeGameplaySkin.Arrow:
                    AddInternal(arrow = new PracticeManiaArrow(PracticeManiaVisuals.ArrowPieceSize, PracticeManiaVisuals.ReceptorColour, Color4.Black, false)
                    {
                        Rotation = PracticeManiaVisuals.ArrowRotation(localColumn, definition.Columns),
                    });
                    break;

                case PracticeGameplaySkin.Circle:
                    AddInternal(circle = new CircularContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(PracticeManiaVisuals.CirclePieceSize),
                        Masking = true,
                        BorderThickness = 3,
                        BorderColour = PracticeManiaVisuals.ReceptorColour,
                        Child = circleFill = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Black,
                        }
                    });
                    break;

                case PracticeGameplaySkin.Bar:
                    AddInternal(bar = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        Width = 0.9f,
                        Height = 11,
                        Masking = true,
                        CornerRadius = 2,
                        BorderThickness = 1.5f,
                        BorderColour = PracticeManiaVisuals.ReceptorColour,
                        Child = barFill = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Black,
                        }
                    });
                    break;

                case PracticeGameplaySkin.Owl:
                    AddInternal(bar = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        Width = 0.88f,
                        Height = 12,
                        Masking = true,
                        CornerRadius = 6,
                        BorderThickness = 1.5f,
                        BorderColour = PracticeManiaVisuals.ReceptorColour,
                        Child = barFill = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Black,
                        }
                    });
                    break;
            }
        }

        public bool OnPressed(KeyBindingPressEvent<ManiaAction> e)
        {
            if (e.Action == column.Action.Value)
                setPressed(true);

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<ManiaAction> e)
        {
            if (e.Action == column.Action.Value)
                setPressed(false);
        }

        private void setPressed(bool pressed)
        {
            switch (style)
            {
                case PracticeGameplaySkin.Arrow:
                    arrow?.SetColours(pressed ? Color4.White : PracticeManiaVisuals.ReceptorColour,
                        pressed ? PracticeManiaVisuals.ArrowFill : Color4.Black);
                    break;

                case PracticeGameplaySkin.Circle:
                    if (circle != null)
                        circle.BorderColour = pressed ? Color4.White : PracticeManiaVisuals.ReceptorColour;
                    if (circleFill != null)
                        circleFill.Colour = pressed ? PracticeManiaVisuals.ReceptorPressedFill : Color4.Black;
                    break;

                default:
                    if (bar != null)
                        bar.BorderColour = pressed ? Color4.White : PracticeManiaVisuals.ReceptorColour;
                    if (barFill != null)
                        barFill.Colour = pressed ? new Color4(255, 255, 255, 90) : Color4.Black;
                    break;
            }
        }
    }
}
