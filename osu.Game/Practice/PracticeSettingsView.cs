using System;
using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal enum SettingsSection
    {
        Appearance,
        Gameplay,
        Audio,
        LibraryData,
        About,
    }

    internal partial class PracticeSettingsView : CompositeDrawable
    {
        private readonly OsuConfigManager config;
        private readonly Action openOsuSettings;
        private readonly Action openLibrary;

        private Container categoryHost = null!;
        private FillFlowContainer contentHost = null!;
        private SettingsSection section = SettingsSection.Appearance;

        public PracticeSettingsView(OsuConfigManager config, Action openOsuSettings, Action openLibrary)
        {
            this.config = config;
            this.openOsuSettings = openOsuSettings;
            this.openLibrary = openLibrary;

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
                    PracticeText.Create("Settings", 28, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopLeft;
                        t.Origin = Anchor.TopLeft;
                    }),
                    PracticeText.Create("Configure appearance, gameplay, audio and local data preferences", 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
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

            rebuildNav();
            buildContent();
        }

        public void Refresh()
        {
            if (!IsLoaded)
                return;

            rebuildNav();
            buildContent();
        }

        private void rebuildNav()
        {
            categoryHost.Clear();

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };

            var items = new (SettingsSection section, string label, IconUsage icon)[]
            {
                (SettingsSection.Appearance, "Appearance", FontAwesome.Solid.Palette),
                (SettingsSection.Gameplay, "Gameplay", FontAwesome.Solid.Gamepad),
                (SettingsSection.Audio, "Audio", FontAwesome.Solid.VolumeUp),
                (SettingsSection.LibraryData, "Library & Data", FontAwesome.Solid.Database),
                (SettingsSection.About, "About", FontAwesome.Solid.InfoCircle),
            };

            foreach (var item in items)
            {
                bool active = section == item.section;
                flow.Add(new PracticeSidebarButton(item.label, () =>
                {
                    section = item.section;
                    rebuildNav();
                    buildContent();
                }, item.icon, active: active, height: 40, relativeX: true));
            }

            categoryHost.Add(flow);
        }

        private void buildContent()
        {
            contentHost.Clear();

            contentHost.Add(createSectionContent());
        }

        private Drawable createSectionContent()
        {
            switch (section)
            {
                case SettingsSection.Appearance:
                    return createCard("Appearance",
                        "Visual preferences shared with the underlying osu! framework.",
                        buildToggleRow("Show FPS display", "Display the current frame rate while practising.", config.GetBindable<bool>(OsuSetting.ShowFpsDisplay)),
                        buildSliderRow("Background dim", "How much the background is darkened during gameplay.", config.GetBindable<double>(OsuSetting.DimLevel), 0, 1, 0.01, true),
                        buildSliderRow("Background blur", "Blur applied to the background during gameplay.", config.GetBindable<double>(OsuSetting.BlurLevel), 0, 1, 0.01, true),
                        buildToggleRow("Hit lighting", "Flash hit targets when they are pressed.", config.GetBindable<bool>(OsuSetting.HitLighting)));

                case SettingsSection.Gameplay:
                    return createCard("Gameplay",
                        "Preferences that change how maps are presented and played.",
                        buildToggleRow("Prefer no video", "Skip storyboard videos when a beatmap includes one.", config.GetBindable<bool>(OsuSetting.PreferNoVideo)),
                        buildToggleRow("Show storyboard", "Show beatmap storyboards during gameplay.", config.GetBindable<bool>(OsuSetting.ShowStoryboard)),
                        buildToggleRow("Beatmap skins", "Allow beatmaps to supply their own skin elements.", config.GetBindable<bool>(OsuSetting.BeatmapSkins)),
                        buildToggleRow("Beatmap hitsounds", "Use hitsounds provided by the beatmap.", config.GetBindable<bool>(OsuSetting.BeatmapHitsounds)),
                        buildToggleRow("Key overlay", "Show keyboard presses on screen during gameplay.", config.GetBindable<bool>(OsuSetting.KeyOverlay)),
                        buildToggleRow("Increase first object visibility", "Extend the approach time of the first note.", config.GetBindable<bool>(OsuSetting.IncreaseFirstObjectVisibility)));

                case SettingsSection.Audio:
                    return createCard("Audio",
                        "Control music, hitsound levels and timing offset.",
                        buildToggleRow("Menu music", "Play background music in the Practice menu.", config.GetBindable<bool>(OsuSetting.MenuMusic)),
                        buildSliderRow("Hitsound volume", "Volume of hitsounds during gameplay.", config.GetBindable<double>(OsuSetting.HitsoundVolume), 0, 1, 0.01, true),
                        buildSliderRow("Inactive volume", "Music volume when the game window is inactive.", config.GetBindable<double>(OsuSetting.VolumeInactive), 0, 1, 0.01, true),
                        buildSliderRow("Audio offset", "Global audio offset in milliseconds.", config.GetBindable<double>(OsuSetting.AudioOffset), -500, 500, 1, false),
                        buildToggleRow("Automatically adjust beatmap offset", "Let osu! adjust per-beatmap offset from your hits.", config.GetBindable<bool>(OsuSetting.AutomaticallyAdjustBeatmapOffset)));

                case SettingsSection.LibraryData:
                    return createCard("Library & Data",
                        "Local beatmap library and offline practice data.",
                        buildToggleRow("Show converted beatmaps", "Include standard osu! maps that can be converted to mania.", config.GetBindable<bool>(OsuSetting.ShowConvertedBeatmaps)),
                        buildSliderRow("Minimum display stars", "Only show maps at or above this star rating in the library.", config.GetBindable<double>(OsuSetting.DisplayStarsMinimum), 0, 10, 0.1, false),
                        buildSliderRow("Maximum display stars", "Only show maps below this star rating in the library.", config.GetBindable<double>(OsuSetting.DisplayStarsMaximum), 0, 10.1, 0.1, false),
                        createActionRow("Open Library", "Browse your local beatmap collection and collections side by side.", "Open Library", openLibrary),
                        createActionRow("Reload library data", "Re-read local beatmaps, scores and collections from storage.", "Reload", openLibrary));

                case SettingsSection.About:
                    return createAboutCard();
                default:
                    return createCard("Settings", string.Empty, Array.Empty<Drawable>());
            }
        }

        private Drawable createCard(string title, string description, params Drawable[] rows)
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
                Spacing = new Vector2(0, 6),
            };

            flow.Add(PracticeText.Create(title, 16, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create(description, 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Bottom = 8 }));

            foreach (var row in rows)
                flow.Add(row);

            panel.Add(flow);
            return panel;
        }

        private Drawable buildToggleRow(string title, string description, Bindable<bool> bindable)
        {
            var row = new PracticeToggleRow(title, description, bindable);
            row.RelativeSizeAxes = Axes.X;
            return row;
        }

        private Drawable buildSliderRow(string title, string description, Bindable<double> bindable, double min, double max, double precision, bool percentage)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 66,
            };

            row.Add(new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                RelativeSizeAxes = Axes.X,
                Width = 0.58f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });

            var current = new BindableDouble(bindable.Value)
            {
                MinValue = min,
                MaxValue = max,
                Precision = precision,
            };

            current.BindValueChanged(e => bindable.Value = Math.Clamp(e.NewValue, min, max));
            bindable.BindValueChanged(e =>
            {
                double clamped = Math.Clamp(e.NewValue, min, max);
                if (Math.Abs(current.Value - clamped) > 1e-6)
                    current.Value = clamped;
            }, true);

            var slider = new PracticeSliderBar
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                RelativeSizeAxes = Axes.X,
                Width = 0.36f,
                Current = current,
                DisplayAsPercentage = percentage,
                KeyboardStep = (float)precision,
            };

            if (percentage)
            {
                current.Value = Math.Clamp(bindable.Value, min, max);
            }

            row.Add(slider);
            return row;
        }

        private Drawable createActionRow(string title, string description, string buttonLabel, Action action)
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
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });

            row.Add(new PracticeButton(buttonLabel, action, 32, 8).With(b =>
            {
                b.Anchor = Anchor.CentreRight;
                b.Origin = Anchor.CentreRight;
            }));

            return row;
        }

        private Drawable createAboutCard()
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

            flow.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Children = new Drawable[]
                {
                    new PracticeMark(4, 22),
                    PracticeText.Create("mania.practice", 18, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            });

            flow.Add(PracticeText.Create($"Version {PracticeTheme.VERSION}  ·  Offline client  ·  Built on osu!lazer", 11, PracticeTheme.TextSecondary, FontWeight.Regular));
            flow.Add(PracticeText.Create("An offline osu!mania practice client focused on pattern awareness, local progress tracking and clean monochrome menus.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.86f;
            }));

            flow.Add(new PracticeInfoRow("Ruleset", "osu!mania"));
            flow.Add(new PracticeInfoRow("Profile", "Local only"));
            flow.Add(new PracticeInfoRow("Network", "Offline"));

            flow.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 8 },
                Children = new Drawable[]
                {
                    new PracticeButton("Open full osu! settings", openOsuSettings, 34, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                }
            });

            flow.Add(PracticeText.Create("Tip: the underlying osu! settings overlay contains additional audio, skin and input options.", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Top = 4 }));

            panel.Add(flow);
            return panel;
        }
    }

    internal partial class PracticeSliderBar : RoundedSliderBar<double>
    {
        protected override void LoadComplete()
        {
            base.LoadComplete();
            AccentColour = PracticeTheme.Accent;
            BackgroundColour = PracticeTheme.SurfaceHover;
            Nub.Colour = PracticeTheme.Accent;
        }
    }

    internal partial class PracticeToggleRow : OsuClickableContainer
    {
        private readonly Bindable<bool> bindable;
        private readonly Box track;
        private readonly Container knob;
        private readonly bool initialising = true;

        public PracticeToggleRow(string title, string description, Bindable<bool> bindable)
        {
            this.bindable = bindable;
            Height = 54;
            Action = () => bindable.Value = !bindable.Value;

            Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });

            var trackContainer = new Container
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Width = 40,
                Height = 22,
                Masking = true,
                CornerRadius = 11,
                Children = new Drawable[]
                {
                    track = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.SurfaceHover,
                    },
                    knob = new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(3, 0),
                        Size = new Vector2(16),
                        Masking = true,
                        CornerRadius = 8,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = PracticeTheme.TextSecondary,
                        }
                    }
                }
            };
            Add(trackContainer);

            bindable.BindValueChanged(e => updateState(e.NewValue, animate: !initialising), true);
            initialising = false;
        }

        private void updateState(bool value, bool animate)
        {
            double duration = animate ? 120 : 0;

            track.FadeColour(value ? PracticeTheme.Accent : PracticeTheme.SurfaceHover, duration, Easing.OutQuint);
            knob.FadeTo(value ? 1 : 0.8f, duration, Easing.OutQuint);
            knob.MoveToX(value ? 21 : 3, duration, Easing.OutQuint);

            foreach (var child in knob.Children)
            {
                if (child is Box box)
                    box.FadeColour(value ? PracticeTheme.AccentText : PracticeTheme.TextSecondary, duration, Easing.OutQuint);
            }
        }
    }
}
