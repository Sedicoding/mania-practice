using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal partial class CircleGlow : CompositeDrawable
    {
        public CircleGlow(float size = 720, float alpha = 0.045f)
        {
            Size = new Vector2(size);
            AddInternal(new Circle
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.WithAlpha(Color4.White, alpha),
            });
        }
    }

    internal partial class PracticeSearchBox : OsuTextBox
    {
        private readonly string placeholderText;

        protected override float LeftRightPadding => 34;

        public PracticeSearchBox(string placeholder = "Search beatmaps...")
        {
            placeholderText = placeholder;
            Height = 42;
            CornerRadius = 8;

            Add(PracticeText.Icon(FontAwesome.Solid.Search, 13, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreLeft;
                i.Origin = Anchor.CentreLeft;
                i.Margin = new MarginPadding { Left = 12 };
            }));
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            BackgroundUnfocused = PracticeTheme.Surface;
            BackgroundFocused = PracticeTheme.SurfaceRaised;
            BackgroundCommit = PracticeTheme.SurfaceRaised;
            BorderColour = PracticeTheme.Border;
            Placeholder.Colour = PracticeTheme.TextMuted;
            Placeholder.Text = placeholderText;
        }
    }

    internal partial class PracticeChip : OsuClickableContainer
    {
        private readonly Box background;
        private readonly OsuSpriteText label;
        private readonly Color4 normal = PracticeTheme.Surface;
        private readonly Color4 hover = PracticeTheme.SurfaceRaised;

        public PracticeChip(string text, Action action, IconUsage? trailingIcon = null)
        {
            AutoSizeAxes = Axes.Both;
            Action = action;
            Masking = true;
            CornerRadius = 8;
            BorderThickness = 1;
            BorderColour = PracticeTheme.Border;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = normal,
            });

            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Padding = new MarginPadding { Horizontal = 9, Vertical = 6 },
                Children = new Drawable[]
                {
                    label = PracticeText.Create(text, 10, PracticeTheme.TextSecondary, FontWeight.Medium),
                }
            };

            if (trailingIcon != null)
            {
                flow.Add(PracticeText.Icon(trailingIcon.Value, 9, PracticeTheme.TextMuted));
            }

            Add(flow);
        }

        public string Text
        {
            get => label.Text.ToString();
            set => label.Text = value;
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(hover, 100, Easing.OutQuint);
            label.FadeColour(PracticeTheme.TextPrimary, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(normal, 100, Easing.OutQuint);
            label.FadeColour(PracticeTheme.TextSecondary, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeLinkButton : OsuClickableContainer
    {
        private readonly OsuSpriteText label;
        private readonly Color4 normalColour;
        private readonly Color4 hoverColour;

        public PracticeLinkButton(string text, Action action, float fontSize = 11, Color4? normal = null, Color4? hover = null, IconUsage? icon = null)
        {
            AutoSizeAxes = Axes.Both;
            Action = action;
            normalColour = normal ?? PracticeTheme.TextSecondary;
            hoverColour = hover ?? PracticeTheme.TextPrimary;

            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
            };

            if (icon != null)
            {
                flow.Add(PracticeText.Icon(icon.Value, fontSize, normalColour));
            }

            flow.Add(label = PracticeText.Create(text, fontSize, normalColour, FontWeight.SemiBold));

            Add(flow);
        }

        public string Text
        {
            get => label.Text.ToString();
            set => label.Text = value;
        }

        protected override bool OnHover(HoverEvent e)
        {
            label.FadeColour(hoverColour, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            label.FadeColour(normalColour, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeAlbumArt : Container
    {
        public PracticeAlbumArt(float size, string seedText = "", BeatmapInfo? beatmap = null)
        {
            Size = new Vector2(size);
            Masking = true;
            CornerRadius = 8;
            BorderThickness = 1;
            BorderColour = PracticeTheme.BorderSoft;

            int palette = Math.Abs(seedText.GetHashCode()) % 4;
            float shade = 0.10f + palette * 0.035f;

            // Placeholder artwork is always present so maps without a usable background still look complete.
            AddRange(new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = new Color4(shade, shade, shade + 0.008f, 255),
                },
                new CircleGlow(size * 0.75f, 0.06f).With(c =>
                {
                    c.Anchor = Anchor.Centre;
                    c.Origin = Anchor.BottomRight;
                    c.Position = new Vector2(size * 0.45f, size * 0.55f);
                }),
                new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(size * 0.06f, 0),
                    Children = new Drawable[]
                    {
                        createBar(size * 0.2f, size * 0.09f),
                        createBar(size * 0.38f, size * 0.09f),
                        createBar(size * 0.28f, size * 0.09f),
                        createBar(size * 0.5f, size * 0.09f),
                    }
                },
                PracticeText.Icon(FontAwesome.Solid.Music, size * 0.18f, PracticeTheme.WithAlpha(Color4.White, 0.35f)).With(i =>
                {
                    i.Anchor = Anchor.BottomRight;
                    i.Origin = Anchor.BottomRight;
                    i.Margin = new MarginPadding { Right = size * 0.06f, Bottom = size * 0.05f };
                }),
            });

            if (beatmap != null)
            {
                // Actual beatmap background, loaded asynchronously and cropped for panel use.
                Add(new DelayedLoadWrapper(new PracticeBeatmapBackgroundSprite(beatmap)
                {
                    RelativeSizeAxes = Axes.Both,
                    FillMode = FillMode.Fill,
                }, 0)
                {
                    RelativeSizeAxes = Axes.Both,
                });

                Add(new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = new Color4(0, 0, 0, 0.22f),
                });
            }
        }

        private static Drawable createBar(float height, float width) => new Container
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            Width = width,
            Height = height,
            Masking = true,
            CornerRadius = width / 2,
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.WithAlpha(Color4.White, 0.16f),
            }
        };
    }

    internal partial class PracticeBeatmapBackgroundSprite : Sprite
    {
        private readonly BeatmapInfo beatmapInfo;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        public PracticeBeatmapBackgroundSprite(BeatmapInfo beatmapInfo)
        {
            this.beatmapInfo = beatmapInfo;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            try
            {
                // BeatmapInfo objects coming from detached sets may not carry their file list.
                // Refetch from Realm so background lookup has the beatmap's files available.
                var working = beatmaps.GetWorkingBeatmap(beatmapInfo, refetch: true);
                var background = working.GetBackground();
                Texture = background ?? working.GetPanelBackground();
            }
            catch
            {
                Texture = null;
            }
        }
    }

    internal partial class PracticeBarGraph : BarGraph
    {
        private readonly float[] values;

        public PracticeBarGraph(IEnumerable<float> values)
        {
            this.values = values.ToArray();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Values = values;
        }
    }

    internal partial class PracticeLineGraph : LineGraph
    {
        private readonly float[] values;

        public PracticeLineGraph(IEnumerable<float> values, float? min = null, float? max = null)
        {
            this.values = values.ToArray();
            MinValue = min;
            MaxValue = max;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (values.Length > 0)
                Values = values;
        }
    }

    internal partial class PracticePanel : Container
    {
        private readonly Container inner;

        protected override Container<Drawable> Content => inner;

        public new MarginPadding Padding
        {
            get => inner.Padding;
            set => inner.Padding = value;
        }

        public new Axes AutoSizeAxes
        {
            get => base.AutoSizeAxes;
            set
            {
                base.AutoSizeAxes = value;
                inner.RelativeSizeAxes = Axes.Both & ~value;
                inner.AutoSizeAxes = value;
            }
        }

        public PracticePanel(float radius = 12, Color4? background = null, bool border = true, params Drawable[] children)
        {
            Masking = true;
            CornerRadius = radius;

            if (border)
            {
                BorderThickness = 1;
                BorderColour = PracticeTheme.Border;
            }

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = background ?? PracticeTheme.Surface,
            });

            AddInternal(inner = new Container
            {
                RelativeSizeAxes = Axes.Both,
            });

            AddRange(children);
        }
    }

    internal static class PracticeText
    {
        public static OsuSpriteText Create(string text, float size, Color4? colour = null, FontWeight weight = FontWeight.Medium)
        {
            return new OsuSpriteText
            {
                Text = text,
                Font = PracticeTheme.Font(size, weight),
                Colour = colour ?? PracticeTheme.TextPrimary,
                Shadow = false,
            };
        }

        public static TruncatingSpriteText Truncating(string text, float size, Color4? colour = null, FontWeight weight = FontWeight.Medium)
        {
            return new TruncatingSpriteText
            {
                Text = text,
                Font = PracticeTheme.Font(size, weight),
                Colour = colour ?? PracticeTheme.TextPrimary,
                Shadow = false,
                ShowTooltip = false,
            };
        }

        public static SpriteIcon Icon(IconUsage icon, float size, Color4? colour = null)
        {
            return new SpriteIcon
            {
                Icon = icon,
                Size = new Vector2(size),
                Colour = colour ?? PracticeTheme.TextSecondary,
            };
        }

        public static Container TinyLabel(string text, out OsuSpriteText label)
        {
            label = Create(text, 11, PracticeTheme.TextMuted, FontWeight.SemiBold);
            label.Spacing = new Vector2(0.8f, 0);

            return new Container
            {
                AutoSizeAxes = Axes.Both,
                Child = label,
            };
        }

        public static OsuSpriteText SectionLabel(string text) => Create(text, 11, PracticeTheme.TextMuted, FontWeight.SemiBold).With(t => t.Spacing = new Vector2(1.2f, 0));
    }

    internal partial class PracticeMark : CompositeDrawable
    {
        public PracticeMark(float barWidth = 4, float maxHeight = 22, Color4? colour = null)
        {
            AutoSizeAxes = Axes.Both;

            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(barWidth * 0.75f, 0),
                Children = new Drawable[]
                {
                    createBar(maxHeight * 0.48f, barWidth, colour),
                    createBar(maxHeight * 0.68f, barWidth, colour),
                    createBar(maxHeight * 0.86f, barWidth, colour),
                    createBar(maxHeight, barWidth, colour),
                }
            };

            AddInternal(flow);
        }

        private static Drawable createBar(float height, float width, Color4? colour) => new Container
        {
            Anchor = Anchor.BottomLeft,
            Origin = Anchor.BottomLeft,
            Width = width,
            Height = height,
            Masking = true,
            CornerRadius = width / 2,
            Child = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = colour ?? PracticeTheme.TextPrimary,
            }
        };
    }

    internal partial class PracticeBrand : OsuClickableContainer
    {
        public PracticeBrand(Action? onHome = null, bool showVersion = false)
        {
            AutoSizeAxes = Axes.Both;
            Action = onHome;
            Enabled.Value = onHome != null;

            var textFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, -1),
                Children = new Drawable[]
                {
                    PracticeText.Create("mania.practice", 17, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            };

            if (showVersion)
            {
                textFlow.Add(PracticeText.Create($"v{PracticeTheme.VERSION}", 10, PracticeTheme.TextMuted, FontWeight.Regular));
            }

            Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Children = new Drawable[]
                {
                    new PracticeMark(3.5f, 18),
                    textFlow,
                }
            });
        }
    }

    internal partial class PracticeHoverContainer : OsuClickableContainer
    {
        private readonly Box background;
        private readonly Color4 normalColour;
        private readonly Color4 hoverColour;
        private readonly Container body;

        public PracticeHoverContainer(Color4? normal = null, Color4? hover = null, float radius = 8, bool border = false)
        {
            normalColour = normal ?? PracticeTheme.Surface;
            hoverColour = hover ?? PracticeTheme.SurfaceHover;

            Masking = true;
            CornerRadius = radius;

            if (border)
            {
                BorderThickness = 1;
                BorderColour = PracticeTheme.Border;
            }

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = normalColour,
            });

            Add(body = new Container
            {
                RelativeSizeAxes = Axes.Both,
            });
        }

        public new Container Content => body;

        public Color4 BackgroundColour
        {
            get => background.Colour;
            set => background.FadeColour(value);
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(hoverColour, 120, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(normalColour, 120, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeButton : OsuClickableContainer
    {
        private readonly Box background;
        private readonly OsuSpriteText label;
        private readonly Action<bool>? onActiveChanged;
        private readonly Color4 labelColour;
        private bool active;
        private readonly Color4 normal;
        private readonly Color4 hover;
        private readonly Color4 activeColour;
        private readonly Color4 activeHover;

        public PracticeButton(string text, Action? action = null, float height = 34, float radius = 8, Color4? normal = null, Color4? hover = null, Color4? activeColour = null, Color4? activeHover = null, Action<bool>? onActiveChanged = null, Color4? textColour = null)
        {
            this.onActiveChanged = onActiveChanged;
            this.normal = normal ?? PracticeTheme.SurfaceRaised;
            this.hover = hover ?? PracticeTheme.SurfaceHover;
            this.activeColour = activeColour ?? PracticeTheme.Accent;
            this.activeHover = activeHover ?? PracticeTheme.Accent;
            labelColour = textColour ?? PracticeTheme.TextPrimary;

            AutoSizeAxes = Axes.X;
            Height = height;
            Action = action;
            Masking = true;
            CornerRadius = radius;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = this.normal,
            });

            Add(label = PracticeText.Create(text, 12, labelColour, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Horizontal = 14 };
            }));
        }

        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;
                background.FadeColour(active ? activeColour : normal, 120, Easing.OutQuint);
                label.FadeColour(active ? PracticeTheme.AccentText : labelColour, 120, Easing.OutQuint);
            }
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(active ? activeHover : hover, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(active ? activeColour : normal, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeNavButton : OsuClickableContainer
    {
        private readonly Box background;
        private readonly OsuSpriteText label;
        private readonly Color4 normal = Color4.Transparent;
        private readonly Color4 hover = PracticeTheme.SurfaceRaised;
        private readonly Color4 activeColour = PracticeTheme.Accent;
        private bool active;

        public PracticeNavButton(string text, Action action, bool active = false)
        {
            AutoSizeAxes = Axes.X;
            Height = 34;
            Action = action;
            Masking = true;
            CornerRadius = 8;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = active ? activeColour : normal,
            });

            Add(label = PracticeText.Create(text, 12, active ? PracticeTheme.AccentText : PracticeTheme.TextSecondary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Horizontal = 14 };
            }));

            this.active = active;
        }

        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;
                background.FadeColour(active ? activeColour : normal, 150, Easing.OutQuint);
                label.FadeColour(active ? PracticeTheme.AccentText : PracticeTheme.TextSecondary, 150, Easing.OutQuint);
            }
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (!active)
                background.FadeColour(hover, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            if (!active)
                background.FadeColour(normal, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeIconButton : OsuClickableContainer
    {
        private readonly Box background;
        private readonly Color4 normal;
        private readonly Color4 hover;

        public PracticeIconButton(IconUsage icon, Action action, float size = 32, Color4? normal = null, Color4? hover = null, bool bordered = true)
        {
            Size = new Vector2(size);
            Action = action;
            this.normal = normal ?? PracticeTheme.Surface;
            this.hover = hover ?? PracticeTheme.SurfaceHover;

            Masking = true;
            CornerRadius = size / 2;
            if (bordered)
            {
                BorderThickness = 1;
                BorderColour = PracticeTheme.Border;
            }

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = this.normal,
            });

            Add(PracticeText.Icon(icon, size * 0.42f, PracticeTheme.TextSecondary).With(i =>
            {
                i.Anchor = Anchor.Centre;
                i.Origin = Anchor.Centre;
            }));
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(hover, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(normal, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeHomeButton : OsuClickableContainer
    {
        private readonly Box background;
        private readonly Color4 normal;
        private readonly Color4 hover;
        private readonly bool primary;

        public PracticeHomeButton(string title, string description, IconUsage icon, Action action, bool primary = false)
        {
            RelativeSizeAxes = Axes.X;
            Height = 70;
            Action = action;
            this.primary = primary;
            normal = primary ? PracticeTheme.Accent : PracticeTheme.Surface;
            hover = primary ? new Color4(255, 255, 255, 255) : PracticeTheme.SurfaceRaised;

            Masking = true;
            CornerRadius = 10;
            BorderThickness = 1;
            BorderColour = primary ? PracticeTheme.Accent : PracticeTheme.Border;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = normal,
            });

            Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(18, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(14, 0),
                Children = new Drawable[]
                {
                    new Container
                    {
                        Width = 34,
                        Height = 34,
                        Masking = true,
                        CornerRadius = 17,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = primary ? PracticeTheme.AccentText.Opacity(0.08f) : PracticeTheme.SurfaceHover,
                            },
                            PracticeText.Icon(icon, 15, primary ? PracticeTheme.AccentText : PracticeTheme.TextSecondary).With(i =>
                            {
                                i.Anchor = Anchor.Centre;
                                i.Origin = Anchor.Centre;
                            }),
                        }
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 3),
                        Children = new Drawable[]
                        {
                            PracticeText.Create(title, 14, primary ? PracticeTheme.AccentText : PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                                t.Spacing = new Vector2(1f, 0)),
                            PracticeText.Create(description, 11, primary ? PracticeTheme.AccentText.Opacity(0.65f) : PracticeTheme.TextMuted, FontWeight.Regular),
                        }
                    },
                }
            });

            Add(PracticeText.Icon(FontAwesome.Solid.ChevronRight, 11, primary ? PracticeTheme.AccentText : PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 18 };
            }));
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(hover, 120, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(normal, 120, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeSidebarButton : OsuClickableContainer
    {
        private readonly Box background;
        private readonly Box indicator;
        private readonly Color4 normal = Color4.Transparent;
        private readonly Color4 hover = PracticeTheme.SurfaceRaised;
        private readonly Color4 activeColour = PracticeTheme.SurfaceRaised;
        private bool active;

        public PracticeSidebarButton(string text, Action action, IconUsage? icon = null, string? count = null, bool active = false, bool indent = false, float height = 34, bool relativeX = true, float width = 214)
        {
            RelativeSizeAxes = relativeX ? Axes.X : Axes.None;
            Width = relativeX ? 1 : width;
            Height = height;
            Action = action;
            Masking = true;
            CornerRadius = 8;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = active ? activeColour : normal,
            });

            Add(indicator = new Box
            {
                RelativeSizeAxes = Axes.Y,
                Width = 3,
                Colour = PracticeTheme.Accent,
                Alpha = active ? 1 : 0,
            });

            var flow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(9, 0),
                Margin = new MarginPadding { Left = indent ? 28 : 12 },
            };

            if (icon != null)
            {
                flow.Add(PracticeText.Icon(icon.Value, 12, active ? PracticeTheme.TextPrimary : PracticeTheme.TextMuted).With(i =>
                {
                    i.Anchor = Anchor.CentreLeft;
                    i.Origin = Anchor.CentreLeft;
                }));
            }

            flow.Add(PracticeText.Truncating(text, 12, active ? PracticeTheme.TextPrimary : PracticeTheme.TextSecondary, active ? FontWeight.SemiBold : FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.MaxWidth = 140;
            }));

            Add(flow);

            if (count != null)
            {
                Add(PracticeText.Create(count, 11, PracticeTheme.TextMuted, FontWeight.Medium).With(t =>
                {
                    t.Anchor = Anchor.CentreRight;
                    t.Origin = Anchor.CentreRight;
                    t.Margin = new MarginPadding { Right = 12 };
                }));
            }

            this.active = active;
        }

        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;
                background.FadeColour(active ? activeColour : normal, 100, Easing.OutQuint);
                indicator.FadeTo(active ? 1 : 0, 100, Easing.OutQuint);
            }
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (!active)
                background.FadeColour(hover, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            if (!active)
                background.FadeColour(normal, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeSectionHeader : CompositeDrawable
    {
        public PracticeSectionHeader(string title, string? subtitle = null, Drawable? right = null)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        PracticeText.SectionLabel(title),
                    }
                }
            };

            if (subtitle != null)
            {
                ((FillFlowContainer)flow.Child).Add(PracticeText.Create(subtitle, 18, PracticeTheme.TextPrimary, FontWeight.SemiBold));
            }

            AddInternal(flow);

            if (right != null)
            {
                right.Anchor = Anchor.TopRight;
                right.Origin = Anchor.TopRight;
                AddInternal(right);
            }
        }
    }

    internal partial class PracticeInfoRow : CompositeDrawable
    {
        public PracticeInfoRow(string label, string value, IconUsage? icon = null)
        {
            RelativeSizeAxes = Axes.X;
            Height = 30;

            float leftOffset = 0;

            if (icon != null)
            {
                AddInternal(PracticeText.Icon(icon.Value, 11, PracticeTheme.TextMuted).With(i =>
                {
                    i.Anchor = Anchor.CentreLeft;
                    i.Origin = Anchor.CentreLeft;
                }));
                leftOffset = 18;
            }

            AddInternal(PracticeText.Create(label, 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Position = new Vector2(leftOffset, 0);
            }));

            AddInternal(PracticeText.Create(value, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreRight;
                t.Origin = Anchor.CentreRight;
            }));
        }
    }

    internal partial class PracticeStatCard : PracticePanel
    {
        private readonly OsuSpriteText valueText;

        public PracticeStatCard(string label, string value, string? hint = null, float height = 82)
            : base(10, PracticeTheme.Surface)
        {
            RelativeSizeAxes = Axes.X;
            Height = height;

            Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Horizontal = 14, Vertical = 12 },
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    PracticeText.SectionLabel(label),
                    valueText = PracticeText.Create(value, 22, PracticeTheme.TextPrimary, FontWeight.Bold),
                    PracticeText.Create(hint ?? string.Empty, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });
        }

        public string Value
        {
            get => valueText.Text.ToString();
            set => valueText.Text = value;
        }
    }

    internal partial class PracticeMeterRow : CompositeDrawable
    {
        private readonly Box fill;

        public PracticeMeterRow(string label, double value, double max = 1, string? valueText = null)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Padding = new MarginPadding { Bottom = 10 },
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 16,
                        Children = new Drawable[]
                        {
                            PracticeText.Create(label, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                            {
                                t.Anchor = Anchor.CentreLeft;
                                t.Origin = Anchor.CentreLeft;
                            }),
                            PracticeText.Create(valueText ?? $"{value:0%}", 11, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                            {
                                t.Anchor = Anchor.CentreRight;
                                t.Origin = Anchor.CentreRight;
                            }),
                        }
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 5,
                        Masking = true,
                        CornerRadius = 2.5f,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = PracticeTheme.SurfaceHover,
                            },
                            fill = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Width = (float)Math.Clamp(value / max, 0, 1),
                                Colour = PracticeTheme.TextPrimary,
                            }
                        }
                    }
                }
            };

            AddInternal(flow);
        }

        public void SetValue(double value, double max = 1)
        {
            fill.Width = (float)Math.Clamp(value / max, 0, 1);
        }
    }

    internal partial class PracticeEmptyState : CompositeDrawable
    {
        public PracticeEmptyState(string title, string description, IconUsage icon, Drawable? action = null)
        {
            RelativeSizeAxes = Axes.Both;

            var flow = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    new Container
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(52),
                        Masking = true,
                        CornerRadius = 26,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = PracticeTheme.SurfaceRaised,
                            },
                            PracticeText.Icon(icon, 20, PracticeTheme.TextMuted).With(i =>
                            {
                                i.Anchor = Anchor.Centre;
                                i.Origin = Anchor.Centre;
                            }),
                        }
                    },
                    PracticeText.Create(title, 16, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                    PracticeText.Create(description, 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                }
            };

            if (action != null)
            {
                action.Anchor = Anchor.TopCentre;
                action.Origin = Anchor.TopCentre;
                flow.Add(action);
            }

            AddInternal(flow);
        }
    }
}
