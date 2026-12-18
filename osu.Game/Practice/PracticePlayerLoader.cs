using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;
using osu.Game.Screens.Play.HUD;
using osu.Game.Screens.Play.PlayerSettings;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    /// <summary>
    /// Minimalist replacement for the upstream osu! player loader. Keeps the original loading
    /// machinery while presenting a practice-native layout with no osu! logo or toolbar.
    /// </summary>
    internal partial class PracticePlayerLoader : PlayerLoader
    {
        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        private PracticeLoaderOverlay? overlay;

        public PracticePlayerLoader(Func<Player> createPlayer)
            : base(createPlayer)
        {
            FooterContent.Value = ScreenFooterContent.None;
        }

        public override bool HideOverlaysOnEnter => true;

        protected override bool ShowDefaultContent => false;

        protected override double PlayerPushDelay => 1100;

        protected override void LogoArriving(OsuLogo logo, bool resuming)
        {
            // No osu! branding on the practice loading screen.
            logo.Hide();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            var beatmapInfo = Beatmap.Value.BeatmapInfo;
            int keyCount = getKeyCount(beatmapInfo);

            AddInternal(overlay = new PracticeLoaderOverlay(beatmapInfo, keyCount, () => this.Exit(), config)
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0,
            });

            overlay.FadeIn(250, Easing.OutQuint);
        }

        private int getKeyCount(BeatmapInfo beatmapInfo)
        {
            var maniaRuleset = rulesets.GetRuleset(PracticeGame.ruleset_name)?.CreateInstance();
            int? keyCount = maniaRuleset?.GetVariantForBeatmap(beatmapInfo);
            return keyCount ?? Math.Max(1, (int)Math.Round(beatmapInfo.Difficulty.CircleSize));
        }

        public override void OnResuming(ScreenTransitionEvent e)
        {
            base.OnResuming(e);
            overlay?.FadeIn(250, Easing.OutQuint);
        }

        public override void OnEntering(ScreenTransitionEvent e)
        {
            base.OnEntering(e);
            overlay?.FadeIn(250, Easing.OutQuint);
        }
    }

    internal partial class PracticeLoaderOverlay : CompositeDrawable
    {
        private readonly BeatmapInfo beatmapInfo;
        private readonly int keyCount;

        private OsuSpriteText? starsText;

        public PracticeLoaderOverlay(BeatmapInfo beatmapInfo, int keyCount, Action backAction, OsuConfigManager config)
        {
            this.beatmapInfo = beatmapInfo;
            this.keyCount = keyCount;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(8, 8, 10, 255),
            });

            // Small client brand rather than the osu! logo.
            AddInternal(new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(32, 26),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Children = new Drawable[]
                {
                    new PracticeMark(3.5f, 18, Color4.White),
                    PracticeText.Create("mania.practice", 16, Color4.White, FontWeight.Bold),
                }
            });

            AddInternal(buildBeatmapInfo());

            AddInternal(buildSettingsPanel(config));

            AddInternal(createBackButton(backAction));
        }

        [BackgroundDependencyLoader]
        private void load(BeatmapDifficultyCache difficultyCache)
        {
            var maniaRuleset = rulesets.GetRuleset(PracticeGame.ruleset_name);

            if (maniaRuleset == null)
                return;

            difficultyCache.GetDifficultyAsync(beatmapInfo, maniaRuleset, Array.Empty<Mod>())
                           .ContinueWith(task =>
                           {
                               if (!task.IsCompletedSuccessfully)
                                   return;

                               StarDifficulty? difficulty = task.GetResultSafely();

                               if (difficulty == null || IsDisposed)
                                   return;

                               double stars = difficulty.Value.Stars;

                               Schedule(() =>
                               {
                                   if (starsText != null && !IsDisposed)
                                       starsText.Text = $"{PracticeTheme.Num(stars, "0.##")} ★";
                               });
                           }, TaskScheduler.Default);
        }

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        private Drawable buildBeatmapInfo()
        {
            string title = !string.IsNullOrWhiteSpace(beatmapInfo.Metadata.TitleUnicode) ? beatmapInfo.Metadata.TitleUnicode : beatmapInfo.Metadata.Title;
            string artist = !string.IsNullOrWhiteSpace(beatmapInfo.Metadata.ArtistUnicode) ? beatmapInfo.Metadata.ArtistUnicode : beatmapInfo.Metadata.Artist;
            string creator = beatmapInfo.Metadata.Author.Username;
            string source = beatmapInfo.Metadata.Source;
            starsText = PracticeText.Create("— ★", 10, Color4.White, FontWeight.Medium);

            var banner = new Container
            {
                Width = 390,
                Height = 164,
                Masking = true,
                CornerRadius = 12,
                BorderThickness = 1,
                BorderColour = PracticeTheme.WithAlpha(Color4.White, 0.18f),
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(20, 20, 23, 255),
                    },
                    new DelayedLoadWrapper(new PracticeBeatmapBackgroundSprite(beatmapInfo)
                    {
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fill,
                    }, 0)
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(0, 0, 0, 0.22f),
                    }
                }
            };

            var pills = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    createLoaderPill($"{keyCount}K"),
                    createLoaderPill(starsText),
                    createLoaderPill(beatmapInfo.DifficultyName),
                }
            };

            var textFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(title, 27, Color4.White, FontWeight.Bold).With(t => t.MaxWidth = 430),
                    PracticeText.Truncating(artist, 14, new Color4(220, 220, 228, 255), FontWeight.Regular).With(t => t.MaxWidth = 430),
                    pills,
                    PracticeText.Create($"Mapped by {creator}" + (string.IsNullOrWhiteSpace(source) ? string.Empty : $"  ·  {source}"), 11, new Color4(160, 160, 170, 255), FontWeight.Regular),
                    PracticeText.Create("Preparing gameplay...", 11, new Color4(225, 225, 232, 255), FontWeight.Medium).With(t => t.Margin = new MarginPadding { Top = 4 }),
                }
            };

            return new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(64, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = new Drawable[] { banner, textFlow }
            };
        }

        private static Container createLoaderPill(string text) => createLoaderPill(PracticeText.Create(text, 10, Color4.White, FontWeight.Medium));

        private static Container createLoaderPill(Drawable content)
        {
            return new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 7,
                BorderThickness = 1,
                BorderColour = new Color4(255, 255, 255, 55),
                Padding = new MarginPadding { Horizontal = 9, Vertical = 5 },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(0, 0, 0, 90),
                    },
                    content,
                }
            };
        }

        private Drawable buildSettingsPanel(OsuConfigManager config)
        {
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
            };

            content.Add(createGroupHeader("VISUAL SETTINGS"));
            content.Add(createLoaderSliderRow("Background dim", config.GetBindable<double>(OsuSetting.DimLevel), 0, 1, 0.01, true));
            content.Add(createLoaderSliderRow("Background blur", config.GetBindable<double>(OsuSetting.BlurLevel), 0, 1, 0.01, true));
            content.Add(createLoaderToggleRow("Storyboard / video", config.GetBindable<bool>(OsuSetting.ShowStoryboard)));
            content.Add(createLoaderToggleRow("Beatmap skins", config.GetBindable<bool>(OsuSetting.BeatmapSkins)));
            content.Add(createLoaderToggleRow("Beatmap colours", config.GetBindable<bool>(OsuSetting.BeatmapColours)));
            content.Add(createLoaderFloatSliderRow("Combo colour normalisation", config.GetBindable<float>(OsuSetting.ComboColourNormalisationAmount), 0, 1, 0.01f));

            content.Add(createGroupHeader("AUDIO SETTINGS").With(t => t.Margin = new MarginPadding { Top = 10 }));
            content.Add(createLoaderToggleRow("Beatmap hitsounds", config.GetBindable<bool>(OsuSetting.BeatmapHitsounds)));
            content.Add(createLoaderSliderRow("Hitsound volume", config.GetBindable<double>(OsuSetting.HitsoundVolume), 0, 1, 0.01, true));
            content.Add(createLoaderSliderRow("Audio offset", config.GetBindable<double>(OsuSetting.AudioOffset), -500, 500, 1, false));

            content.Add(createGroupHeader("INPUT SETTINGS").With(t => t.Margin = new MarginPadding { Top = 10 }));
            content.Add(createLoaderToggleRow(RuntimeInfo.IsDesktop ? "Disable clicks during gameplay" : "Disable taps during gameplay",
                config.GetBindable<bool>(RuntimeInfo.IsDesktop ? OsuSetting.MouseDisableButtons : OsuSetting.TouchDisableGameplayTaps)));

            content.Add(createGroupHeader("GAMEPLAY SKIN").With(t => t.Margin = new MarginPadding { Top = 10 }));
            content.Add(PracticeText.Create(PracticeSkinState.DisplayName(PracticeSkinState.Current), 12, Color4.White, FontWeight.SemiBold));

            var panel = new Container
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                Width = 348,
                RelativeSizeAxes = Axes.Y,
                Padding = new MarginPadding { Top = 72, Right = 28, Bottom = 84 },
            };

            var panelBackground = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 12,
                BorderThickness = 1,
                BorderColour = new Color4(255, 255, 255, 30),
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(0, 0, 0, 105),
                    },
                    new OsuScrollContainer(Direction.Vertical)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
                        Child = content,
                    }
                }
            };

            panel.Add(panelBackground);
            return panel;
        }

        private static Drawable createGroupHeader(string text) => PracticeText.Create(text, 10, new Color4(170, 170, 180, 255), FontWeight.SemiBold).With(t => t.Spacing = new Vector2(1f, 0));

        private static Drawable createLoaderToggleRow(string title, Bindable<bool> bindable)
        {
            return new PracticeLoaderToggleRow(title, bindable);
        }

        private static Drawable createLoaderSliderRow(string title, Bindable<double> bindable, double min, double max, double precision, bool percentage)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 44,
            };

            var label = PracticeText.Create(title, 11, new Color4(230, 230, 236, 255), FontWeight.Regular);
            label.Anchor = Anchor.TopLeft;
            label.Origin = Anchor.TopLeft;

            var valueLabel = PracticeText.Create(string.Empty, 11, Color4.White, FontWeight.SemiBold);
            valueLabel.Anchor = Anchor.TopRight;
            valueLabel.Origin = Anchor.TopRight;

            string format(double value) => percentage ? $"{PracticeTheme.Num(value * 100, "0")}%" : PracticeTheme.Num(value, "0.0");

            var current = new BindableDouble(bindable.Value)
            {
                MinValue = min,
                MaxValue = max,
                Precision = precision,
            };

            current.BindValueChanged(e =>
            {
                bindable.Value = Math.Clamp(e.NewValue, min, max);
                valueLabel.Text = format(e.NewValue);
            }, true);

            bindable.BindValueChanged(e =>
            {
                double clamped = Math.Clamp(e.NewValue, min, max);
                if (Math.Abs(current.Value - clamped) > 1e-6)
                    current.Value = clamped;
                else
                    valueLabel.Text = format(clamped);
            }, true);

            var slider = new PracticeSliderBar
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                Height = 18,
                Current = current,
                DisplayAsPercentage = percentage,
                KeyboardStep = (float)precision,
            };

            row.AddRange(new Drawable[] { label, valueLabel, slider });
            return row;
        }

        private static Drawable createLoaderFloatSliderRow(string title, Bindable<float> bindable, float min, float max, float precision)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 44,
            };

            var label = PracticeText.Create(title, 11, new Color4(230, 230, 236, 255), FontWeight.Regular);
            label.Anchor = Anchor.TopLeft;
            label.Origin = Anchor.TopLeft;

            var valueLabel = PracticeText.Create(string.Empty, 11, Color4.White, FontWeight.SemiBold);
            valueLabel.Anchor = Anchor.TopRight;
            valueLabel.Origin = Anchor.TopRight;

            var current = new BindableFloat(bindable.Value)
            {
                MinValue = min,
                MaxValue = max,
                Precision = precision,
            };

            current.BindValueChanged(e =>
            {
                bindable.Value = Math.Clamp(e.NewValue, min, max);
                valueLabel.Text = $"{PracticeTheme.Num(e.NewValue * 100, "0")}%";
            }, true);

            bindable.BindValueChanged(e =>
            {
                float clamped = Math.Clamp(e.NewValue, min, max);
                if (Math.Abs(current.Value - clamped) > 1e-5f)
                    current.Value = clamped;
                else
                    valueLabel.Text = $"{PracticeTheme.Num(clamped * 100, "0")}%";
            }, true);

            var slider = new PracticeFloatSliderBar
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                Height = 18,
                Current = current,
                KeyboardStep = precision,
            };

            row.AddRange(new Drawable[] { label, valueLabel, slider });
            return row;
        }

        private static Drawable createBackButton(Action backAction)
        {
            var button = new PracticeHoverContainer(new Color4(24, 24, 28, 255), new Color4(38, 38, 44, 255), 8, true)
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(32, -26),
                Width = 112,
                Height = 38,
                Action = backAction,
            };

            button.Content.Add(PracticeText.Icon(FontAwesome.Solid.ArrowLeft, 11, Color4.White).With(i =>
            {
                i.Anchor = Anchor.CentreLeft;
                i.Origin = Anchor.CentreLeft;
                i.Margin = new MarginPadding { Left = 14 };
            }));
            button.Content.Add(PracticeText.Create("Back", 12, Color4.White, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Left = 36 };
            }));

            return button;
        }
    }

    internal partial class PracticeLoaderToggleRow : OsuClickableContainer
    {
        private readonly Bindable<bool> bindable;
        private readonly Box track;
        private readonly Container knob;

        public PracticeLoaderToggleRow(string title, Bindable<bool> bindable)
        {
            this.bindable = bindable;

            RelativeSizeAxes = Axes.X;
            Height = 32;
            Action = () => bindable.Value = !bindable.Value;

            Add(PracticeText.Create(title, 11, new Color4(230, 230, 236, 255), FontWeight.Regular).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
            }));

            Add(new Container
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Width = 34,
                Height = 18,
                Masking = true,
                CornerRadius = 9,
                Children = new Drawable[]
                {
                    track = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(48, 48, 54, 255),
                    },
                    knob = new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Position = new Vector2(3, 0),
                        Size = new Vector2(12),
                        Masking = true,
                        CornerRadius = 6,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.White,
                        }
                    }
                }
            });

            bindable.BindValueChanged(e => update(e.NewValue, false), true);
        }

        private void update(bool value, bool animate)
        {
            double duration = animate ? 120 : 0;
            track.FadeColour(value ? Color4.White : new Color4(48, 48, 54, 255), duration, Easing.OutQuint);
            knob.FadeColour(value ? new Color4(16, 16, 18, 255) : Color4.White, duration, Easing.OutQuint);
            knob.MoveToX(value ? 19 : 3, duration, Easing.OutQuint);
        }
    }
}
