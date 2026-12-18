using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Configuration;
using osu.Game.Skinning;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Practice
{
    internal enum SettingsSection
    {
        Appearance,
        Theme,
        Graphics,
        Skins,
        Mania,
        KeyBinds,
        Gameplay,
        Audio,
        LibraryData,
        AICoach,
        About,
    }

    internal partial class PracticeSettingsView : CompositeDrawable
    {
        private readonly OsuConfigManager config;
        private readonly Action openLibrary;
        private readonly Action onThemeChanged;
        private readonly PracticeDataStore? store;
        private string? aiSettingsAnswer;
        private bool aiSettingsPending;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private FrameworkConfigManager frameworkConfig { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private IRulesetConfigCache rulesetConfigCache { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private ReadableKeyCombinationProvider keyCombinationProvider { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private Container categoryHost = null!;
        private FillFlowContainer contentHost = null!;
        private Container modalLayer = null!;
        private SettingsSection section = SettingsSection.Appearance;

        private Ruleset? maniaRuleset;
        private IRulesetConfigManager? maniaConfig;
        private int selectedKeyMode = 4;

        public PracticeSettingsView(OsuConfigManager config, Action openLibrary, Action onThemeChanged, PracticeDataStore? store = null, SettingsSection initialSection = SettingsSection.Appearance)
        {
            this.config = config;
            this.openLibrary = openLibrary;
            this.onThemeChanged = onThemeChanged;
            this.store = store;
            section = initialSection;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var maniaInfo = rulesets.GetRuleset(PracticeGame.ruleset_name);
            maniaRuleset = maniaInfo?.CreateInstance();
            if (maniaRuleset != null)
                maniaConfig = rulesetConfigCache.GetConfigFor(maniaRuleset);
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
                    PracticeText.Create("Configure mania gameplay, key binds, appearance, audio and local data preferences", 12, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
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

            AddInternal(modalLayer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Depth = -1,
                Alpha = 0,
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
                (SettingsSection.Theme, "Theme", FontAwesome.Solid.Tint),
                (SettingsSection.Graphics, "Graphics", FontAwesome.Solid.Desktop),
                (SettingsSection.Skins, "Skins", FontAwesome.Solid.Star),
                (SettingsSection.Mania, "osu!mania", FontAwesome.Solid.Keyboard),
                (SettingsSection.KeyBinds, "Key Binds", FontAwesome.Solid.Bolt),
                (SettingsSection.Gameplay, "Gameplay", FontAwesome.Solid.Gamepad),
                (SettingsSection.Audio, "Audio", FontAwesome.Solid.VolumeUp),
                (SettingsSection.LibraryData, "Library & Data", FontAwesome.Solid.Database),
                (SettingsSection.AICoach, "AI Coach", FontAwesome.Solid.Magic),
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

            if (section != SettingsSection.AICoach && section != SettingsSection.About)
                contentHost.Add(buildAISettingsAdvisorCard());
        }

        private Drawable buildAISettingsAdvisorCard()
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

            var config = PracticeAICoach.Load(storage);
            bool aiReady = config.Enabled && config.IsConfigured;

            flow.Add(PracticeText.Create("Renma AI Settings Advisor", 15, PracticeTheme.TextPrimary, FontWeight.Bold));
            flow.Add(PracticeText.Create(aiReady
                ? "Ask Renma to review your current settings against your profile and timing data. It can suggest or apply safe setting changes with confirmation tags."
                : "AI provider offline. Renma can still give local advice from your profile and timing data. Configure OpenRouter or a local model in Settings → AI Coach.", 10, PracticeTheme.TextMuted, FontWeight.Regular));

            var actions = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    new PracticeButton(aiSettingsPending ? "Renma is thinking..." : "Review my settings with AI", () => reviewSettingsWithAI(), 30, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                    new PracticeButton("Open AI Coach settings", () =>
                    {
                        section = SettingsSection.AICoach;
                        rebuildNav();
                        buildContent();
                    }, 30, 8, PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover),
                }
            };

            flow.Add(actions);

            if (aiSettingsPending)
                flow.Add(PracticeText.Create("Renma AI is reviewing your settings and recent attempt data...", 10.5f, PracticeTheme.TextMuted, FontWeight.Regular));

            if (!string.IsNullOrWhiteSpace(aiSettingsAnswer))
            {
                var answer = new OsuTextFlowContainer(t =>
                {
                    t.Colour = PracticeTheme.TextSecondary;
                    t.Font = OsuFont.GetFont(size: 10.5f, weight: FontWeight.Regular);
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                };

                answer.AddText(aiSettingsAnswer!);
                flow.Add(answer);
            }

            panel.Add(flow);
            return panel;
        }

        private void reviewSettingsWithAI()
        {
            if (aiSettingsPending)
                return;

            var aiConfig = PracticeAICoach.Load(storage);
            var profile = store != null ? RenmaPlayerProfile.Build(store) : null;
            PracticeMapEntry? latestEntry = null;
            var latest = store != null ? RenmaAttemptAnalyzer.AnalyzeLatest(store, out latestEntry) : null;
            string settingsSummary = $"DimLevel={config.GetBindable<double>(OsuSetting.DimLevel).Value:0.00}; BlurLevel={config.GetBindable<double>(OsuSetting.BlurLevel).Value:0.00}; HitLighting={config.GetBindable<bool>(OsuSetting.HitLighting).Value}; AudioOffset={config.GetBindable<double>(OsuSetting.AudioOffset).Value:0.0}; HitsoundVolume={config.GetBindable<double>(OsuSetting.HitsoundVolume).Value:0.00}; BeatmapSkins={config.GetBindable<bool>(OsuSetting.BeatmapSkins).Value}; BeatmapHitsounds={config.GetBindable<bool>(OsuSetting.BeatmapHitsounds).Value}; KeyOverlay={config.GetBindable<bool>(OsuSetting.KeyOverlay).Value}; MenuMusic={config.GetBindable<bool>(OsuSetting.MenuMusic).Value}.";

            if (!aiConfig.Enabled || !aiConfig.IsConfigured)
            {
                string local = $"Local Renma advice ({profile?.Describe() ?? "no profile data"}).";

                if (latest != null)
                {
                    if (Math.Abs(latest.MeanOffset) >= 8)
                        local += $" Your average hit timing is {latest.MeanOffset:+0.0;-0.0;0.0} ms — consider adjusting AudioOffset (currently {config.GetBindable<double>(OsuSetting.AudioOffset).Value:0.0} ms).";
                    else
                        local += $" Your average timing bias is {latest.MeanOffset:+0.0;-0.0;0.0} ms and audio offset {config.GetBindable<double>(OsuSetting.AudioOffset).Value:0.0} ms looks reasonable.";
                }

                aiSettingsAnswer = local;
                refreshSettingsView();
                return;
            }

            aiSettingsPending = true;
            aiSettingsAnswer = null;
            refreshSettingsView();

            string systemPrompt = "You are Renma AI Settings Advisor inside Renma, an AI-led osu!mania practice platform. Review the supplied settings and player data. Give concise practical advice (max 90 words). "
                                  + "Only if a change is clearly supported, append one action tag: <action>{\"type\":\"set_setting\",\"setting\":\"AudioOffset\",\"value\":-5}</action>. "
                                  + "Allowed settings: AudioOffset (number, ms), HitLighting (bool), BeatmapSkins (bool), BeatmapHitsounds (bool), KeyOverlay (bool), MenuMusic (bool), HitsoundVolume (number 0-1), DimLevel (number 0-1), BlurLevel (number 0-1). Never suggest unsafe or unrelated edits.";

            string userPrompt = $"Current settings: {settingsSummary}\n"
                                + (profile != null ? $"Player: {profile.Describe()}\nMost played: {string.Join(", ", profile.MostPlayedTypes)}\n" : string.Empty)
                                + (latest != null && latestEntry != null ? $"Latest attempt: {latest.Summary} Suggested: {latest.SuggestedAction}\n" : string.Empty)
                                + "What settings should I change and why?";

            _ = Task.Run(async () =>
            {
                string answer;

                try
                {
                    answer = await PracticeAICoach.AskAsync(aiConfig, systemPrompt, userPrompt);
                }
                catch (Exception ex)
                {
                    answer = $"AI provider unavailable: {ex.Message}";
                }

                answer = applySettingsActionTags(answer);

                try
                {
                    Scheduler.Add(() =>
                    {
                        aiSettingsPending = false;
                        aiSettingsAnswer = answer;
                        refreshSettingsView();
                    });
                }
                catch
                {
                    // disposed
                }
            });
        }

        private void refreshSettingsView()
        {
            buildContent();
        }

        private string applySettingsActionTags(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer))
                return answer;

            var applied = new List<string>();
            var matches = Regex.Matches(answer, "<action>(.*?)</action>", RegexOptions.Singleline);

            foreach (Match match in matches)
            {
                try
                {
                    using var doc = JsonDocument.Parse(match.Groups[1].Value.Trim());
                    var root = doc.RootElement;

                    if (!root.TryGetProperty("type", out var type) || type.GetString() != "set_setting")
                        continue;

                    if (!root.TryGetProperty("setting", out var settingEl) || !root.TryGetProperty("value", out var valueEl))
                        continue;

                    string? settingName = settingEl.GetString();

                    if (string.IsNullOrEmpty(settingName) || !Enum.TryParse<OsuSetting>(settingName, true, out var setting))
                        continue;

                    bool changed = false;

                    switch (setting)
                    {
                        case OsuSetting.AudioOffset:
                            if (valueEl.TryGetDouble(out double offset))
                            {
                                config.GetBindable<double>(setting).Value = Math.Clamp(offset, -500, 500);
                                changed = true;
                            }
                            break;

                        case OsuSetting.HitLighting:
                        case OsuSetting.BeatmapSkins:
                        case OsuSetting.BeatmapHitsounds:
                        case OsuSetting.KeyOverlay:
                        case OsuSetting.MenuMusic:
                            if (valueEl.ValueKind == JsonValueKind.True || valueEl.ValueKind == JsonValueKind.False)
                            {
                                config.GetBindable<bool>(setting).Value = valueEl.GetBoolean();
                                changed = true;
                            }
                            break;

                        case OsuSetting.HitsoundVolume:
                        case OsuSetting.DimLevel:
                        case OsuSetting.BlurLevel:
                            if (valueEl.TryGetDouble(out double unit))
                            {
                                config.GetBindable<double>(setting).Value = Math.Clamp(unit, 0, 1);
                                changed = true;
                            }
                            break;
                    }

                    if (changed)
                        applied.Add($"{setting} = {valueEl}");
                }
                catch
                {
                    // ignore malformed action
                }
            }

            string cleaned = Regex.Replace(answer, "<action>.*?</action>", string.Empty, RegexOptions.Singleline).Trim();

            if (applied.Count > 0)
                cleaned += $"\n\nApplied by Renma: {string.Join(", ", applied)}.";

            return cleaned;
        }

        private Drawable createSectionContent()
        {
            switch (section)
            {
                case SettingsSection.Appearance:
                    return createCard("Appearance",
                        "Visual preferences shared with the underlying osu! framework.",
                        buildSliderRow("Background dim", "How much the background is darkened during gameplay.", config.GetBindable<double>(OsuSetting.DimLevel), 0, 1, 0.01, true),
                        buildSliderRow("Background blur", "Blur applied to the background during gameplay.", config.GetBindable<double>(OsuSetting.BlurLevel), 0, 1, 0.01, true),
                        buildToggleRow("Hit lighting", "Flash hit targets when they are pressed.", config.GetBindable<bool>(OsuSetting.HitLighting)));

                case SettingsSection.Theme:
                    return buildThemeSection();

                case SettingsSection.Graphics:
                    return buildGraphicsSection();

                case SettingsSection.Skins:
                    return buildSkinsSection();

                case SettingsSection.Mania:
                    return buildManiaSection();

                case SettingsSection.KeyBinds:
                    return buildKeyBindsSection();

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
                        buildToggleRow("Auto-calibrate audio offset", "After a few completed plays, automatically adjust the global audio offset from your average hit timing.", config.GetBindable<bool>(OsuSetting.AutomaticallyAdjustBeatmapOffset)),
                        createActionRow("Offset calibration samples", PracticeAutoOffset.GetStatus(storage, config).Message, "Reset", () =>
                        {
                            PracticeAutoOffset.ResetSamples(storage);
                            buildContent();
                        }));

                case SettingsSection.LibraryData:
                    return createCard("Library & Data",
                        "Local beatmap library and offline practice data.",
                        buildToggleRow("Show converted beatmaps", "Include standard osu! maps that can be converted to mania.", config.GetBindable<bool>(OsuSetting.ShowConvertedBeatmaps)),
                        buildSliderRow("Minimum display stars", "Only show maps at or above this star rating in the library.", config.GetBindable<double>(OsuSetting.DisplayStarsMinimum), 0, 10, 0.1, false),
                        buildSliderRow("Maximum display stars", "Only show maps below this star rating in the library.", config.GetBindable<double>(OsuSetting.DisplayStarsMaximum), 0, 10.1, 0.1, false),
                        createActionRow("Open Library", "Browse your local beatmap collection and collections side by side.", "Open Library", openLibrary),
                        createActionRow("Reload library data", "Re-read local beatmaps, scores and collections from storage.", "Reload", openLibrary));

                case SettingsSection.AICoach:
                    return buildAICoachSection();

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

            var valueLabel = PracticeText.Create(string.Empty, 11, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopRight;
                t.Origin = Anchor.TopRight;
                t.Position = new Vector2(0, 8);
            });

            string formatValue(double value) => percentage ? $"{PracticeTheme.Num(value * 100, "0")}%" : PracticeTheme.Num(value, precision < 0.1 ? "0.00" : "0.0");

            var current = new BindableDouble(bindable.Value)
            {
                MinValue = min,
                MaxValue = max,
                Precision = precision,
            };

            current.BindValueChanged(e =>
            {
                bindable.Value = Math.Clamp(e.NewValue, min, max);
                valueLabel.Text = formatValue(e.NewValue);
            }, true);

            bindable.BindValueChanged(e =>
            {
                double clamped = Math.Clamp(e.NewValue, min, max);
                if (Math.Abs(current.Value - clamped) > 1e-6)
                    current.Value = clamped;
                else
                    valueLabel.Text = formatValue(clamped);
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

            row.Add(valueLabel);
            row.Add(slider);
            return row;
        }

        private FillFlowContainer buildSkinsSection()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            var cards = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 3 * 228 - 14,
            };

            var skins = new (PracticeGameplaySkin style, string name, string description)[]
            {
                (PracticeGameplaySkin.Owl, "Owl", "Rounded notes with owl-eye dots. Distinct shape for clear reading in dense charts."),
                (PracticeGameplaySkin.Bar, "Bar", "Clean horizontal bars. Maximum lane coverage and the simplest reading experience."),
                (PracticeGameplaySkin.Circle, "Circle", "Large white circles with outlined circular receptors and slim hold bodies on a black playfield."),
                (PracticeGameplaySkin.Arrow, "Arrow", "Green arrow notes and outlined arrow receptors. Four-key uses left, down, up and right arrows."),
                (PracticeGameplaySkin.Osu, "osu! skin", "Use the currently selected osu! skin (Argon, Classic, Triangles or an imported legacy skin) for gameplay."),
            };

            for (int i = 0; i < skins.Length; i++)
            {
                var skin = skins[i];
                bool selected = PracticeSkinState.Current == skin.style;
                int column = i % 2;
                int row = i / 2;

                var card = new PracticeHoverContainer(
                    PracticeTheme.SurfaceRaised,
                    PracticeTheme.SurfaceHover,
                    10,
                    border: false)
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    RelativePositionAxes = Axes.X,
                    RelativeSizeAxes = Axes.X,
                    Position = new Vector2(column * 0.51f, row * 228f),
                    Width = 0.49f,
                    Height = 214,
                    Action = () =>
                    {
                        PracticeSkinState.SetStyle(skin.style, storage);
                        buildContent();
                    },
                };

                card.BorderThickness = 1;
                card.BorderColour = selected ? PracticeTheme.Accent : PracticeTheme.Border;

                var preview = new PracticeSkinPreview(skin.style)
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Position = new Vector2(0, 14),
                };

                card.Content.Add(preview);

                card.Content.Add(new FillFlowContainer
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    RelativeSizeAxes = Axes.X,
                    Width = 0.9f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Margin = new MarginPadding { Bottom = 12 },
                    Children = new Drawable[]
                    {
                        PracticeText.Create(selected ? $"{skin.name}  ✓" : skin.name, 14, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                        {
                            t.Anchor = Anchor.TopCentre;
                            t.Origin = Anchor.TopCentre;
                        }),
                        PracticeText.Create(skin.description, 10, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                        {
                            t.Anchor = Anchor.TopCentre;
                            t.Origin = Anchor.TopCentre;
                            t.RelativeSizeAxes = Axes.X;
                            t.Width = 1;
                        }),
                    }
                });

                cards.Add(card);
            }
            flow.Add(createCard("Gameplay skins", "Choose the mania skin used during gameplay. Circle and Arrow match the references. Applies on next start.", cards));
            flow.Add(createCard("Current skin", $"Selected skin: {PracticeSkinState.DisplayName(PracticeSkinState.Current)}. Owl and Bar use rounded monochrome bars; Circle uses large white circular notes; Arrow uses green arrow notes with outlined arrow receptors; osu! skin uses the selected osu! skin.", Array.Empty<Drawable>()));
            flow.Add(createCard("osu! skins", "Pick any skin installed in osu! (Argon, Classic, Triangles or imported .osk skins). Drag an .osk file onto the window to import it. Choosing a skin here switches gameplay to it.", buildOsuSkinList()));

            return flow;
        }

        private Drawable buildOsuSkinList()
        {
            var list = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(6, 6),
            };

            var available = skins.GetAllUsableSkins()
                               .OrderBy(s => s.PerformRead(skin => skin.Name), StringComparer.OrdinalIgnoreCase)
                               .ToList();

            if (available.Count == 0)
            {
                list.Add(PracticeText.Create("No osu! skins found.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
                return list;
            }

            Guid currentId = skins.CurrentSkinInfo.Value.ID;

            foreach (var skin in available)
            {
                var captured = skin;
                string name = captured.PerformRead(s => s.Name);
                bool selected = captured.ID == currentId && PracticeSkinState.Current == PracticeGameplaySkin.Osu;

                var text = PracticeText.Create((selected ? "✓ " : string.Empty) + name, 11, selected ? PracticeTheme.AccentText : PracticeTheme.TextSecondary, FontWeight.SemiBold);
                var chip = new PracticeHoverContainer(selected ? PracticeTheme.Accent : PracticeTheme.SurfaceRaised, selected ? PracticeTheme.Accent : PracticeTheme.SurfaceHover, 8, true)
                {
                    Height = 30,
                    Width = 30 + Math.Min(name.Length, 36) * 7.2f,
                    Action = () =>
                    {
                        try
                        {
                            skins.CurrentSkinInfo.Value = captured;
                        }
                        catch
                        {
                            // Ignore skins that are no longer available.
                        }

                        PracticeSkinState.SetStyle(PracticeGameplaySkin.Osu, storage);
                        buildContent();
                    }
                };

                text.Anchor = Anchor.Centre;
                text.Origin = Anchor.Centre;
                chip.Content.Add(text);
                list.Add(chip);
            }

            return list;
        }

        private FillFlowContainer buildGraphicsSection()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            var rows = new List<Drawable>
            {
                buildEnumCycleRow("Frame limiter", "Controls how often the game renders a frame. VSync keeps rendering in sync with your display; Unlimited removes the cap.", frameworkConfig.GetBindable<FrameSync>(FrameworkSetting.FrameSync)),
                buildEnumCycleRow("Threading mode", "Single-threaded or multi-threaded execution. Multi-threaded usually helps performance and requires a restart.", frameworkConfig.GetBindable<ExecutionMode>(FrameworkSetting.ExecutionMode)),
            };

            var windowModes = host.Window?.SupportedWindowModes?.ToList();
            rows.Add(buildEnumCycleRow("Screen mode", "Switch between windowed and fullscreen display modes.", frameworkConfig.GetBindable<WindowMode>(FrameworkSetting.WindowMode), windowModes));

            var rendererBindable = frameworkConfig.GetBindable<RendererType>(FrameworkSetting.Renderer);
            var preferredRenderers = host.GetPreferredRenderersForCurrentPlatform()
                                         .Where(r => r != RendererType.Vulkan && r != RendererType.Deferred_Vulkan || r == rendererBindable.Value)
                                         .OrderBy(r => r.ToString(), StringComparer.OrdinalIgnoreCase)
                                         .ToList();
            rows.Add(buildEnumCycleRow("Renderer", "Graphics backend used by the client. Changing the renderer takes effect after restarting the app.", rendererBindable, preferredRenderers));

            rows.Add(buildToggleRow("Show FPS display", "Display the current frame rate while practising.", config.GetBindable<bool>(OsuSetting.ShowFpsDisplay)));
            rows.Add(buildFloatSliderRow("UI scale", "Scale the entire practice interface. Values near 1.0 are recommended.", config.GetBindable<float>(OsuSetting.UIScale), 0.5f, 2f, 0.01f));
            rows.Add(buildEnumCycleRow("Screen scaling", "How the interface scales to your display aspect ratio.", config.GetBindable<ScalingMode>(OsuSetting.Scaling)));
            rows.Add(buildToggleRow("Minimise on focus loss", "Minimise the game window when it loses focus in fullscreen.", frameworkConfig.GetBindable<bool>(FrameworkSetting.MinimiseOnFocusLossInFullscreen)));

            flow.Add(createCard("Graphics", "Display, frame rate and rendering options shared with the osu! framework.", rows.ToArray()));
            flow.Add(createCard("Graphics tips", "Use VSync or a high frame limit and keep UI scale near 1.0. Restart after changing renderer or screen mode.", Array.Empty<Drawable>()));

            return flow;
        }

        private Drawable buildEnumCycleRow<T>(string title, string description, Bindable<T> bindable, IReadOnlyList<T>? options = null)
            where T : struct, Enum
        {
            var values = (options != null && options.Count > 0 ? options.ToList() : Enum.GetValues<T>().ToList());

            if (!values.Contains(bindable.Value))
                values.Add(bindable.Value);

            return buildGenericCycleRow(title, description, bindable.Value.ToString(), () =>
            {
                int index = values.IndexOf(bindable.Value);
                bindable.Value = values[(index + 1) % values.Count];
                buildContent();
            });
        }

        private Drawable buildGenericCycleRow(string title, string description, string currentValue, Action cycle)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 58,
            };

            row.Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                Width = 0.78f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 0.96f;
                    }),
                }
            });

            var button = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 8, true)
            {
                Width = 190,
                Height = 34,
                Action = cycle,
            };
            button.Anchor = Anchor.CentreRight;
            button.Origin = Anchor.CentreRight;
            button.Content.Add(PracticeText.Create(currentValue, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Left = 12 };
            }));
            button.Content.Add(PracticeText.Icon(FontAwesome.Solid.ChevronDown, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 10 };
            }));

            row.Add(button);
            return row;
        }

        private Drawable buildFloatSliderRow(string title, string description, Bindable<float> bindable, float min, float max, float precision)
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

            var valueLabel = PracticeText.Create(string.Empty, 11, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopRight;
                t.Origin = Anchor.TopRight;
                t.Position = new Vector2(0, 8);
            });

            var current = new BindableFloat(bindable.Value)
            {
                MinValue = min,
                MaxValue = max,
                Precision = precision,
            };

            current.BindValueChanged(e =>
            {
                bindable.Value = Math.Clamp(e.NewValue, min, max);
                valueLabel.Text = $"{PracticeTheme.Num(e.NewValue, "0.00")}x";
            }, true);

            bindable.BindValueChanged(e =>
            {
                float clamped = Math.Clamp(e.NewValue, min, max);
                if (Math.Abs(current.Value - clamped) > 1e-5f)
                    current.Value = clamped;
                else
                    valueLabel.Text = $"{PracticeTheme.Num(clamped, "0.00")}x";
            }, true);

            var slider = new PracticeFloatSliderBar
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                RelativeSizeAxes = Axes.X,
                Width = 0.36f,
                Current = current,
                KeyboardStep = precision,
            };

            row.Add(valueLabel);
            row.Add(slider);
            return row;
        }

        private FillFlowContainer buildThemeSection()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            flow.Add(createCard("Theme colours",
                "Choose any colour for the accent, main text and background. Changes apply immediately and are saved to your local profile.",
                buildColorRow("Accent colour", "Used for active tabs, primary buttons, highlights and graph bars.", PracticeTheme.Accent, c => applyTheme(PracticeTheme.Background, c, PracticeTheme.TextPrimary)),
                buildColorRow("Text colour", "Used for headings, labels and primary text. Secondary and muted text are derived automatically.", PracticeTheme.TextPrimary, c => applyTheme(PracticeTheme.Background, PracticeTheme.Accent, c)),
                buildColorRow("Background colour", "Main background behind the menu, library, guide, coach and settings screens. Panels and borders adjust for light or dark backgrounds.", PracticeTheme.Background, c => applyTheme(c, PracticeTheme.Accent, PracticeTheme.TextPrimary))));

            flow.Add(createCard("Theme presets", "Quick starting points. You can still fine-tune any colour above after picking a preset.", buildPresetRows()));
            return flow;
        }

        private Drawable buildColorRow(string title, string description, Color4 current, Action<Color4> onApply)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 88,
            };

            row.Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                Width = 0.4f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.RelativeSizeAxes = Axes.X;
                        t.Width = 0.94f;
                    }),
                }
            });

            var controls = new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
            };

            // Current colour preview.
            controls.Add(new Container
            {
                Width = 28,
                Height = 28,
                Margin = new MarginPadding { Right = 4 },
                Masking = true,
                CornerRadius = 7,
                BorderThickness = 1,
                BorderColour = PracticeTheme.Border,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = current,
                }
            });

            Color4[] swatches =
            {
                new Color4(245, 245, 247, 255),
                new Color4(156, 163, 175, 255),
                new Color4(239, 68, 68, 255),
                new Color4(249, 115, 22, 255),
                new Color4(250, 204, 21, 255),
                new Color4(74, 222, 128, 255),
                new Color4(34, 211, 238, 255),
                new Color4(96, 165, 250, 255),
                new Color4(167, 139, 250, 255),
                new Color4(244, 114, 182, 255),
            };

            bool currentMatches(Color4 c) => PracticeTheme.ToHex(c) == PracticeTheme.ToHex(current);

            foreach (Color4 swatch in swatches)
            {
                Color4 captured = swatch;
                controls.Add(new PracticeColorSwatch(captured, () => onApply(captured), 20, currentMatches(captured)));
            }

            var hexBox = new PracticeHexTextBox
            {
                Width = 96,
                Margin = new MarginPadding { Left = 4 },
            };

            var apply = new PracticeButton("Apply", () =>
            {
                if (PracticeTheme.TryParseHex(hexBox.Current.Value, out Color4 parsed))
                    onApply(parsed);
            }, 32, 6);

            controls.Add(hexBox);
            controls.Add(apply);
            row.Add(controls);
            return row;
        }

        private Drawable buildPresetRows()
        {
            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            var presets = new (string name, Color4 background, Color4 accent, Color4 text)[]
            {
                ("Monochrome", PracticeTheme.DefaultBackground, PracticeTheme.DefaultAccent, PracticeTheme.DefaultText),
                ("Crimson", new Color4(20, 10, 10, 255), new Color4(255, 77, 77, 255), new Color4(255, 232, 232, 255)),
                ("Ember", new Color4(18, 14, 8, 255), new Color4(255, 159, 67, 255), new Color4(255, 243, 224, 255)),
                ("Ocean", new Color4(8, 16, 24, 255), new Color4(56, 189, 248, 255), new Color4(232, 246, 255, 255)),
                ("Violet", new Color4(16, 10, 24, 255), new Color4(167, 139, 250, 255), new Color4(241, 232, 255, 255)),
                ("Forest", new Color4(8, 18, 13, 255), new Color4(74, 222, 128, 255), new Color4(232, 255, 240, 255)),
                ("Paper", new Color4(245, 245, 242, 255), new Color4(17, 24, 39, 255), new Color4(17, 24, 39, 255)),
                ("White & Red", new Color4(250, 250, 250, 255), new Color4(220, 38, 38, 255), new Color4(220, 38, 38, 255)),
            };

            for (int rowIndex = 0; rowIndex < presets.Length; rowIndex += 4)
            {
                var row = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                };

                for (int i = rowIndex; i < Math.Min(rowIndex + 4, presets.Length); i++)
                {
                    var preset = presets[i];

                    var button = new PracticeButton(preset.name, () =>
                    {
                        PracticeTheme.ApplyTheme(preset.background, preset.accent, preset.text);
                        PracticeTheme.Save(storage);
                        onThemeChanged?.Invoke();
                    }, 32, 8);

                    row.Add(button);
                }

                root.Add(row);
            }

            root.Add(new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 4 },
                Children = new Drawable[]
                {
                    new PracticeButton("Reset to default theme", () =>
                    {
                        PracticeTheme.ApplyTheme(PracticeTheme.DefaultBackground, PracticeTheme.DefaultAccent, PracticeTheme.DefaultText);
                        PracticeTheme.Save(storage);
                        onThemeChanged?.Invoke();
                    }, 32, 8),
                }
            });

            return root;
        }

        private void applyTheme(Color4 background, Color4 accent, Color4 text)
        {
            PracticeTheme.ApplyTheme(background, accent, text);
            PracticeTheme.Save(storage);
            onThemeChanged?.Invoke();
        }

        private FillFlowContainer buildManiaSection()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            var rows = new List<Drawable>();

            var scrollSpeed = getManiaBindable<double>("ScrollSpeed");
            if (scrollSpeed != null)
                rows.Add(buildSliderRow("Scroll speed", "How fast notes fall in osu!mania (1.0–40.0). Lower values give a longer reaction time.", scrollSpeed, 1, 40, 0.1, false));

            rows.Add(buildManiaCycleRow("Scroll direction", "Choose whether notes travel down or up the playfield.", "ScrollDirection"));

            var colouring = getManiaBindable<bool>("TimingBasedNoteColouring");
            if (colouring != null)
                rows.Add(buildToggleRow("Timing-based note colouring", "Colour notes according to their timing value.", colouring));

            var touchOverlay = getManiaBindable<bool>("TouchOverlay");
            if (touchOverlay != null)
                rows.Add(buildToggleRow("Touch overlay", "Show an on-screen touch input overlay for mania.", touchOverlay));

            rows.Add(buildManiaCycleRow("Mobile layout", "Choose portrait or landscape layout for touch devices.", "MobileLayout"));

            if (rows.Count == 0)
                rows.Add(PracticeText.Create("Mania settings are unavailable because the mania ruleset could not be loaded.", 11, PracticeTheme.TextMuted, FontWeight.Regular));

            flow.Add(createCard("osu!mania", "Native mania ruleset preferences stored in your local practice profile.", rows.ToArray()));
            flow.Add(createCard("Practice tips", "Scroll speed is personal: start around 8–12 and adjust in small steps until note spacing feels comfortable to read. Scroll direction applies to every mania map you play.", Array.Empty<Drawable>()));
            return flow;
        }

        private void cycleManiaEnum(string settingName)
        {
            if (maniaConfig == null)
                return;

            var (bindable, enumType) = getManiaEnumBindable(settingName);
            if (bindable == null || enumType == null)
                return;

            var values = Enum.GetValues(enumType);
            var valueProp = bindable.GetType().GetProperty("Value");
            if (valueProp == null || values.Length == 0)
                return;

            object? current = valueProp.GetValue(bindable);
            int index = Array.IndexOf(values, current);
            object next = values.GetType().GetElementType() != null ? values.GetValue((index + 1) % values.Length)! : values;
            valueProp.SetValue(bindable, next);
            buildContent();
        }

        private Drawable buildManiaCycleRow(string title, string description, string settingName)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 58,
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

            var (bindable, _) = getManiaEnumBindable(settingName);
            string currentText = "—";

            if (bindable != null)
            {
                var valueProp = bindable.GetType().GetProperty("Value");
                currentText = valueProp?.GetValue(bindable)?.ToString() ?? "—";
            }

            var button = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 8, true)
            {
                Width = 150,
                Height = 34,
                Action = () => cycleManiaEnum(settingName),
            };
            button.Anchor = Anchor.CentreRight;
            button.Origin = Anchor.CentreRight;
            button.Content.Add(PracticeText.Create(currentText, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
                t.Margin = new MarginPadding { Left = 12 };
            }));
            button.Content.Add(PracticeText.Icon(FontAwesome.Solid.ChevronDown, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 10 };
            }));

            row.Add(button);
            return row;
        }

        private object? getManiaSettingKey(string name)
        {
            if (maniaConfig == null)
                return null;

            Type? lookupType = maniaConfig.GetType().BaseType?.GetGenericArguments().FirstOrDefault();
            if (lookupType == null || !lookupType.IsEnum)
                return null;

            try
            {
                return Enum.Parse(lookupType, name);
            }
            catch
            {
                return null;
            }
        }

        private Bindable<T>? getManiaBindable<T>(string name)
        {
            if (maniaConfig == null)
                return null;

            object? key = getManiaSettingKey(name);
            if (key == null)
                return null;

            try
            {
                MethodInfo? method = maniaConfig.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                                               .FirstOrDefault(m => m.Name == "GetBindable" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);

                return method?.MakeGenericMethod(typeof(T)).Invoke(maniaConfig, new[] { key }) as Bindable<T>;
            }
            catch
            {
                return null;
            }
        }

        private (object? bindable, Type? enumType) getManiaEnumBindable(string name)
        {
            if (maniaConfig == null)
                return (null, null);

            object? key = getManiaSettingKey(name);
            if (key == null)
                return (null, null);

            Type? enumType = name switch
            {
                "ScrollDirection" => maniaConfig.GetType().Assembly.GetTypes().FirstOrDefault(t => t.IsEnum && t.Name.Contains("ScrollingDirection", StringComparison.OrdinalIgnoreCase)),
                "MobileLayout" => maniaConfig.GetType().Assembly.GetTypes().FirstOrDefault(t => t.IsEnum && t.Name.Contains("MobileLayout", StringComparison.OrdinalIgnoreCase)),
                _ => null,
            };

            if (enumType == null)
                return (null, null);

            try
            {
                MethodInfo? method = maniaConfig.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                                               .FirstOrDefault(m => m.Name == "GetBindable" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1);

                object? bindable = method?.MakeGenericMethod(enumType).Invoke(maniaConfig, new[] { key });
                return (bindable, enumType);
            }
            catch
            {
                return (null, null);
            }
        }

        private FillFlowContainer buildKeyBindsSection()
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 14),
            };

            var keyModeFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
            };

            foreach (int keyMode in new[] { 4, 5, 6, 7, 8, 9, 10 })
            {
                int captured = keyMode;
                var chip = new PracticeButton($"{keyMode}K", () =>
                {
                    selectedKeyMode = captured;
                    buildContent();
                }, 32, 8)
                {
                    Active = selectedKeyMode == keyMode,
                };
                keyModeFlow.Add(chip);
            }

            var selectorRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 58,
            };
            selectorRow.Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create("Key mode", 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create("Choose which mania layout to edit.", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });
            selectorRow.Add(keyModeFlow.With(f =>
            {
                f.Anchor = Anchor.CentreRight;
                f.Origin = Anchor.CentreRight;
            }));

            flow.Add(createCard("Key Binds", "Rebind the keys used for each mania lane. Bindings are saved to your local profile and take effect on the next play.", selectorRow));

            var bindings = getManiaKeyBindings(selectedKeyMode);
            var bindingRows = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
            };

            if (bindings.Count == 0)
            {
                bindingRows.Add(PracticeText.Create("No mania key bindings are available for this key mode.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                foreach (var binding in bindings)
                {
                    var captured = binding;
                    var row = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 48,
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
                            PracticeText.Create($"Lane {binding.Lane}", 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                            PracticeText.Create($"Key {binding.ActionId + 1}", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                        }
                    });

                    var keyButton = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 8, true)
                    {
                        Width = 150,
                        Height = 34,
                        Action = () => beginKeyCapture(captured.ActionId, captured.Lane),
                    };
                    keyButton.Anchor = Anchor.CentreRight;
                    keyButton.Origin = Anchor.CentreRight;
                    keyButton.Content.Add(PracticeText.Create(binding.KeyLabel, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    }));

                    row.Add(keyButton);
                    bindingRows.Add(row);
                }
            }

            flow.Add(createCard($"{selectedKeyMode}K lane bindings", "Click a lane to listen for a new key. Press Escape to cancel. Assigning a key already in use clears it from the other lane.", bindingRows));
            flow.Add(createCard("Reset", "Restore the default osu!mania key layout for the selected key mode.", createActionRow("Reset defaults", $"Restore default {selectedKeyMode}K key bindings.", "Reset", () => resetManiaKeyBindings(selectedKeyMode))));

            return flow;
        }

        private List<ManiaKeyBindingInfo> getManiaKeyBindings(int variant)
        {
            var result = new List<ManiaKeyBindingInfo>();
            if (maniaRuleset == null)
                return result;

            var defaults = maniaRuleset.GetDefaultKeyBindings(variant)
                                      .GroupBy(b => Convert.ToInt32(b.Action))
                                      .OrderBy(g => g.Key)
                                      .ToList();

            List<RealmKeyBinding> stored;

            try
            {
                stored = realm.Run(r => r.All<RealmKeyBinding>()
                                         .AsEnumerable()
                                         .Where(b => b.RulesetName == PracticeGame.ruleset_name && b.Variant == variant)
                                         .ToList()
                                         .Detach());
            }
            catch
            {
                stored = new List<RealmKeyBinding>();
            }

            int lane = 1;

            foreach (var group in defaults)
            {
                int actionId = group.Key;
                var actionRows = stored.Where(b => b.ActionInt == actionId).OrderBy(b => b.ID).ToList();

                KeyCombination combination = default;
                bool hasCombination = false;

                foreach (var row in actionRows)
                {
                    if (tryParseCombination(row.KeyCombinationString, out combination))
                    {
                        hasCombination = true;
                        break;
                    }
                }

                if (!hasCombination)
                {
                    foreach (var defaultBinding in group)
                    {
                        var combo = defaultBinding.KeyCombination;
                        if (!isNone(combo))
                        {
                            combination = combo;
                            hasCombination = true;
                            break;
                        }
                    }
                }

                string label = hasCombination ? keyCombinationProvider.GetReadableString(combination) : string.Empty;
                if (string.IsNullOrEmpty(label))
                    label = "—";

                result.Add(new ManiaKeyBindingInfo(actionId, lane++, label));
            }

            return result;
        }

        private static bool isNone(KeyCombination combination)
        {
            var keys = combination.Keys;
            return keys.IsDefaultOrEmpty || keys.All(k => k == InputKey.None);
        }

        private static bool tryParseCombination(string? value, out KeyCombination combination)
        {
            combination = default;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            try
            {
                combination = new KeyCombination(value);
                return !isNone(combination);
            }
            catch
            {
                return false;
            }
        }

        private void beginKeyCapture(int actionId, int lane)
        {
            modalLayer.Clear();

            var overlay = new PracticeKeyCaptureOverlay($"Lane {lane}  ·  {selectedKeyMode}K", key =>
            {
                modalLayer.Clear();
                modalLayer.Alpha = 0;

                if (key != null)
                {
                    saveManiaKeyBinding(selectedKeyMode, actionId, key.Value);
                    buildContent();
                }
            });

            modalLayer.Add(overlay);
            modalLayer.Alpha = 1;
            Scheduler.Add(() => GetContainingFocusManager()?.ChangeFocus(overlay));
        }

        private void saveManiaKeyBinding(int variant, int actionId, InputKey key)
        {
            var newCombination = new KeyCombination(new[] { key });
            string newString = newCombination.ToString();
            string noneString = new KeyCombination(new[] { InputKey.None }).ToString();

            try
            {
                realm.Write(r =>
                {
                    var all = r.All<RealmKeyBinding>()
                               .AsEnumerable()
                               .Where(b => b.RulesetName == PracticeGame.ruleset_name && b.Variant == variant)
                               .ToList();

                    foreach (var row in all.Where(b => b.ActionInt != actionId))
                    {
                        if (tryParseCombination(row.KeyCombinationString, out var combo) && combo.Keys.Length == 1 && combo.Keys[0] == key)
                            row.KeyCombinationString = noneString;
                    }

                    var target = all.Where(b => b.ActionInt == actionId).OrderBy(b => b.ID).ToList();

                    if (target.Count == 0)
                    {
                        r.Add(new RealmKeyBinding(actionId, newCombination, PracticeGame.ruleset_name, variant));
                    }
                    else
                    {
                        target[0].KeyCombinationString = newString;

                        for (int i = 1; i < target.Count; i++)
                            target[i].KeyCombinationString = noneString;
                    }
                });
            }
            catch
            {
                // Ignore transient persistence errors; the UI refreshes from storage.
            }
        }

        private void resetManiaKeyBindings(int variant)
        {
            if (maniaRuleset == null)
                return;

            var defaults = maniaRuleset.GetDefaultKeyBindings(variant).ToList();

            try
            {
                realm.Write(r =>
                {
                    var existing = r.All<RealmKeyBinding>()
                                    .AsEnumerable()
                                    .Where(b => b.RulesetName == PracticeGame.ruleset_name && b.Variant == variant)
                                    .ToList();

                    foreach (var row in existing)
                        r.Remove(row);

                    foreach (var binding in defaults)
                        r.Add(new RealmKeyBinding(binding.Action, binding.KeyCombination, PracticeGame.ruleset_name, variant));
                });
            }
            catch
            {
                // Ignore transient persistence errors.
            }

            buildContent();
        }

        private sealed class ManiaKeyBindingInfo
        {
            public int ActionId { get; }
            public int Lane { get; }
            public string KeyLabel { get; }

            public ManiaKeyBindingInfo(int actionId, int lane, string keyLabel)
            {
                ActionId = actionId;
                Lane = lane;
                KeyLabel = keyLabel;
            }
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

        private string? aiTestStatus;
        private readonly List<PracticeAISearchBox> aiBoxes = new List<PracticeAISearchBox>();

        private Drawable buildAICoachSection()
        {
            aiBoxes.Clear();
            var config = PracticeAICoach.Load(storage);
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
                Spacing = new Vector2(0, 12),
            };

            flow.Add(PracticeText.Create("AI Coach", 15, PracticeTheme.TextPrimary, FontWeight.SemiBold));
            flow.Add(PracticeText.Create("Connect any OpenAI-compatible /chat/completions endpoint (Ollama, LM Studio, OpenAI, OpenRouter). Leave disabled or empty to use the offline rule-based coach. Settings are stored locally in ai-coach.ini.", 10, PracticeTheme.TextMuted, FontWeight.Regular));

            bool aiActive = config.Enabled && config.IsConfigured;

            flow.Add(PracticeText.Create(aiActive
                ? $"Active provider: {config.Model} @ {PracticeAICoach.NormalizeEndpoint(config.Endpoint)}"
                : "Offline coach active — enable AI and set an endpoint + model to use the AI Coach.", 10.5f, aiActive ? PracticeTheme.Accent : PracticeTheme.TextMuted, FontWeight.SemiBold));

            var enabled = new Bindable<bool>(config.Enabled);
            enabled.BindValueChanged(e =>
            {
                config.Enabled = e.NewValue;
                PracticeAICoach.Save(storage, config);
            });
            flow.Add(buildToggleRow("Enable AI Coach", "Use the configured AI provider for Coach answers and pattern explanations.", enabled));

            flow.Add(createAITextRow("Endpoint URL", "OpenAI-compatible chat completions endpoint, e.g. http://localhost:11434/v1/chat/completions", config.Endpoint, value =>
            {
                config.Endpoint = value.Trim();
                PracticeAICoach.Save(storage, config);
                aiTestStatus = null;
            }));

            flow.Add(createAITextRow("Model", "Model name served by the endpoint, e.g. llama3.2, gpt-4o-mini, or openrouter/auto for OpenRouter.", config.Model, value =>
            {
                config.Model = value.Trim();
                PracticeAICoach.Save(storage, config);
                aiTestStatus = null;
            }));

            flow.Add(createAITextRow("API key", "Optional Bearer token for cloud providers. Leave empty for local Ollama/LM Studio. Stored locally only.", config.ApiKey, value =>
            {
                config.ApiKey = value.Trim();
                PracticeAICoach.Save(storage, config);
                aiTestStatus = null;
            }));

            var presets = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    PracticeText.Create("Presets:", 10, PracticeTheme.TextMuted, FontWeight.Regular),
                    new PracticeButton("Ollama (local)", () =>
                    {
                        config.Endpoint = "http://localhost:11434/v1/chat/completions";
                        config.Model = "llama3.2";
                        PracticeAICoach.Save(storage, config);
                        aiTestStatus = null;
                        buildContent();
                    }, 28, 8),
                    new PracticeButton("OpenRouter", () =>
                    {
                        config.Endpoint = "https://openrouter.ai/api/v1/chat/completions";
                        config.Model = "openrouter/auto";
                        config.Enabled = true;
                        PracticeAICoach.Save(storage, config);
                        aiTestStatus = null;
                        buildContent();
                    }, 28, 8),
                    new PracticeButton("OpenAI", () =>
                    {
                        config.Endpoint = "https://api.openai.com/v1/chat/completions";
                        config.Model = "gpt-4o-mini";
                        PracticeAICoach.Save(storage, config);
                        aiTestStatus = null;
                        buildContent();
                    }, 28, 8),
                    new PracticeButton("LM Studio", () =>
                    {
                        config.Endpoint = "http://localhost:1234/v1/chat/completions";
                        config.Model = "local-model";
                        PracticeAICoach.Save(storage, config);
                        aiTestStatus = null;
                        buildContent();
                    }, 28, 8),
                }
            };

            flow.Add(presets);

            var status = aiTestStatus ?? (aiActive ? "Ready. Test the connection or ask the Coach anything." : "AI is not active yet.");

            flow.Add(createActionRow("Connection test", status, "Test", () =>
            {
                foreach (var inputBox in aiBoxes)
                    inputBox.ForceCommit();

                var testConfig = PracticeAICoach.Load(storage);

                if (!testConfig.IsConfigured)
                {
                    aiTestStatus = "Set an endpoint URL and model first.";
                    buildContent();
                    return;
                }

                aiTestStatus = "Testing connection...";
                buildContent();

                _ = Task.Run(async () =>
                {
                    string result;

                    try
                    {
                        await PracticeAICoach.AskAsync(testConfig, "You are a connection test. Reply with exactly: OK", "Reply OK");
                        result = "Connection successful. AI Coach is ready.";
                    }
                    catch (Exception ex)
                    {
                        result = $"Connection failed: {ex.Message}";
                    }

                    try
                    {
                        Scheduler.Add(() =>
                        {
                            aiTestStatus = result;

                            if (IsLoaded && section == SettingsSection.AICoach)
                                buildContent();
                        });
                    }
                    catch
                    {
                        // Settings view disposed while testing.
                    }
                });
            }));

            panel.Add(flow);
            return panel;
        }

        private Drawable createAITextRow(string title, string description, string value, Action<string> onCommit)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 68,
            };

            row.Add(new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                Width = 0.44f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Create(title, 12, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create(description, 9.5f, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            });

            var box = new PracticeAISearchBox(title)
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                RelativeSizeAxes = Axes.X,
                Width = 0.53f,
                Height = 38,
            };

            box.Current.Value = value;
            box.CommitOnFocusLost = true;
            box.Current.BindValueChanged(e => onCommit(e.NewValue ?? string.Empty));
            box.OnCommit += (_, _) => onCommit(box.Current.Value ?? string.Empty);
            aiBoxes.Add(box);
            row.Add(box);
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
                    PracticeText.Create("Renma", 18, PracticeTheme.TextPrimary, FontWeight.Bold),
                }
            });

            flow.Add(PracticeText.Create($"Version {PracticeTheme.VERSION}  ·  Offline client  ·  Built on osu!lazer", 11, PracticeTheme.TextSecondary, FontWeight.Regular));
            flow.Add(PracticeText.Create("Renma is an AI-led practice platform for osu!mania: MinaCalc difficulty, local attempt analysis, smart recommendations and AI-guided practice collections.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
            {
                t.RelativeSizeAxes = Axes.X;
                t.Width = 0.86f;
            }));

            flow.Add(new PracticeInfoRow("Ruleset", "osu!mania"));
            flow.Add(new PracticeInfoRow("Profile", "Local only"));
            flow.Add(new PracticeInfoRow("Network", "Offline"));

            flow.Add(new PracticeInfoRow("Settings", "Native Renma UI"));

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
            Nub.AccentColour = PracticeTheme.Accent;
            Nub.GlowingAccentColour = PracticeTheme.Accent;
            Nub.GlowColour = PracticeTheme.TextSecondary;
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

    internal partial class PracticeFloatSliderBar : RoundedSliderBar<float>
    {
        protected override void LoadComplete()
        {
            base.LoadComplete();
            AccentColour = PracticeTheme.Accent;
            BackgroundColour = PracticeTheme.SurfaceHover;
            Nub.AccentColour = PracticeTheme.Accent;
            Nub.GlowingAccentColour = PracticeTheme.Accent;
            Nub.GlowColour = PracticeTheme.TextSecondary;
        }
    }

    internal partial class PracticeSkinPreview : CompositeDrawable
    {
        public PracticeSkinPreview(PracticeGameplaySkin style)
        {
            Size = new Vector2(170, 118);
            Masking = true;
            CornerRadius = 8;
            BorderThickness = 1;
            BorderColour = PracticeTheme.BorderSoft;

            bool referenceSkin = style is PracticeGameplaySkin.Circle or PracticeGameplaySkin.Arrow;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = referenceSkin ? Color4.Black : new Color4(16, 16, 18, 255),
            });

            float laneWidth = Size.X / 4;
            float laneCentreX(int lane) => (lane + 0.5f) * laneWidth;

            if (!referenceSkin)
            {
                for (int i = 1; i < 4; i++)
                {
                    AddInternal(new Box
                    {
                        Position = new Vector2(i * laneWidth, 0),
                        Size = new Vector2(1, Size.Y),
                        Colour = new Color4(42, 42, 46, 255),
                    });
                }

                // Judgement line.
                AddInternal(new Box
                {
                    Position = new Vector2(0, 94),
                    Size = new Vector2(Size.X, 2),
                    Colour = new Color4(225, 225, 230, 255),
                });
            }

            switch (style)
            {
                case PracticeGameplaySkin.Circle:
                    drawCircleSkin(laneCentreX, laneWidth);
                    break;

                case PracticeGameplaySkin.Arrow:
                    drawArrowSkin(laneCentreX, laneWidth);
                    break;

                case PracticeGameplaySkin.Bar:
                case PracticeGameplaySkin.Owl:
                    drawLegacyPreviewNotes(style, laneWidth);
                    break;

                case PracticeGameplaySkin.Osu:
                    drawLegacyPreviewNotes(PracticeGameplaySkin.Bar, laneWidth);
                    break;
            }
        }

        private const float preview_note_size = 34;
        private const float preview_receptor_y = 80;

        private void drawCircleSkin(Func<int, float> laneCentreX, float laneWidth)
        {
            // Hold body in the rightmost lane.
            AddInternal(new Container
            {
                Position = new Vector2(laneCentreX(3) - 4.5f, 0),
                Size = new Vector2(9, 94),
                Masking = true,
                CornerRadius = 2,
                BorderThickness = 2,
                BorderColour = new Color4(140, 140, 140, 255),
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White,
                }
            });

            // Circular receptors, with the first two pressed to match the reference look.
            for (int lane = 0; lane < 4; lane++)
            {
                bool pressed = lane < 2;

                AddInternal(new CircularContainer
                {
                    Position = new Vector2(laneCentreX(lane) - preview_note_size / 2, preview_receptor_y),
                    Size = new Vector2(preview_note_size),
                    Masking = true,
                    BorderThickness = 2,
                    BorderColour = pressed ? Color4.White : new Color4(189, 189, 189, 255),
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = pressed ? new Color4(134, 134, 134, 255) : Color4.Black,
                    }
                });
            }

            (int lane, float y)[] notes =
            {
                (1, 8),
                (2, 34),
                (0, 58),
                (3, 62),
            };

            foreach (var note in notes)
            {
                AddInternal(new CircularContainer
                {
                    Position = new Vector2(laneCentreX(note.lane) - preview_note_size / 2, note.y),
                    Size = new Vector2(preview_note_size),
                    Masking = true,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                    }
                });
            }
        }

        private void drawArrowSkin(Func<int, float> laneCentreX, float laneWidth)
        {
            float[] rotations = { 270, 180, 0, 90 };

            // Outlined arrow receptors.
            for (int lane = 0; lane < 4; lane++)
            {
                AddPreviewArrow(laneCentreX(lane), preview_receptor_y + preview_note_size / 2, preview_note_size, rotations[lane],
                    new Color4(189, 189, 189, 255), Color4.Black, false);
            }

            (int lane, float y)[] notes =
            {
                (1, 8),
                (2, 30),
                (3, 12),
                (0, 56),
            };

            foreach (var note in notes)
            {
                AddPreviewArrow(laneCentreX(note.lane), note.y + preview_note_size / 2, preview_note_size, rotations[note.lane],
                    new Color4(108, 163, 91, 255), new Color4(93, 140, 78, 255), true);
            }
        }

        private void AddPreviewArrow(float centreX, float centreY, float size, float rotation, Color4 borderColour, Color4 fillColour, bool showHole)
        {
            var arrow = new Container
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.Centre,
                Position = new Vector2(centreX, centreY),
                Size = new Vector2(size),
                Rotation = rotation,
            };

            arrow.Add(new Triangle
            {
                Size = new Vector2(size, size * 0.60f),
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Colour = borderColour,
            });

            arrow.Add(new Container
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.52f,
                Width = size * 0.42f,
                Height = size * 0.46f,
                CornerRadius = size * 0.05f,
                Masking = true,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = borderColour,
                }
            });

            arrow.Add(new Triangle
            {
                Size = new Vector2(size * 0.70f, size * 0.42f),
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.10f,
                Colour = fillColour,
            });

            arrow.Add(new Container
            {
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Y = size * 0.50f,
                Width = size * 0.30f,
                Height = size * 0.40f,
                CornerRadius = size * 0.02f,
                Masking = true,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = fillColour,
                }
            });

            if (showHole)
            {
                arrow.Add(new Box
                {
                    Size = new Vector2(size * 0.15f),
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Position = new Vector2(0, size * 0.50f),
                    Colour = Color4.Black,
                });
            }

            AddInternal(arrow);
        }

        private void drawLegacyPreviewNotes(PracticeGameplaySkin style, float laneWidth)
        {
            (int lane, float y)[] notes =
            {
                (1, 12),
                (2, 40),
                (0, 64),
                (3, 28),
            };

            foreach (var note in notes)
            {
                float x = note.lane * laneWidth;

                if (style == PracticeGameplaySkin.Bar)
                {
                    AddInternal(new Container
                    {
                        Position = new Vector2(x + 5, note.y),
                        Size = new Vector2(laneWidth - 10, 10),
                        Masking = true,
                        CornerRadius = 3,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.White,
                        }
                    });
                }
                else
                {
                    var owl = new Container
                    {
                        Position = new Vector2(x + 5, note.y),
                        Size = new Vector2(laneWidth - 10, 12),
                        Masking = true,
                        CornerRadius = 6,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.White,
                        }
                    };

                    owl.Add(new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(4, 0),
                        Children = new Drawable[]
                        {
                            new Circle { Size = new Vector2(3, 3), Colour = Color4.Black },
                            new Circle { Size = new Vector2(3, 3), Colour = Color4.Black },
                        }
                    });

                    AddInternal(owl);
                }
            }
        }
    }

    internal partial class PracticeColorSwatch : OsuClickableContainer
    {
        public PracticeColorSwatch(Color4 colour, Action action, float size = 20, bool selected = false)
        {
            Size = new Vector2(size);
            Action = action;

            Masking = true;
            CornerRadius = size / 3.2f;
            BorderThickness = selected ? 2 : 1;
            BorderColour = selected ? PracticeTheme.Accent : PracticeTheme.Border;

            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = colour,
            });
        }

        protected override bool OnHover(HoverEvent e)
        {
            this.ScaleTo(1.12f, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            this.ScaleTo(1f, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }

    internal partial class PracticeAISearchBox : PracticeSearchBox
    {
        public PracticeAISearchBox(string placeholder)
            : base(placeholder)
        {
        }

        public void ForceCommit() => Commit();
    }

    internal partial class PracticeHexTextBox : OsuTextBox
    {        public PracticeHexTextBox()
        {
            Height = 32;
            CornerRadius = 6;
        }

        protected override float LeftRightPadding => 10;

        [BackgroundDependencyLoader]
        private void load()
        {
            BackgroundUnfocused = PracticeTheme.Surface;
            BackgroundFocused = PracticeTheme.SurfaceRaised;
            BackgroundCommit = PracticeTheme.SurfaceRaised;
            BorderColour = PracticeTheme.Border;
            Placeholder.Colour = PracticeTheme.TextMuted;
            Placeholder.Text = "#RRGGBB";
        }
    }

    internal partial class PracticeKeyCaptureOverlay : OsuClickableContainer
    {
        private readonly Action<InputKey?> onComplete;
        private bool completed;

        public override bool AcceptsFocus => true;

        public override bool HandleNonPositionalInput => true;

        public PracticeKeyCaptureOverlay(string caption, Action<InputKey?> onComplete)
        {
            this.onComplete = onComplete;

            RelativeSizeAxes = Axes.Both;
            Action = () => finish(null);

            Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(0, 0, 0, 190),
            });

            var panel = new PracticePanel(14, PracticeTheme.Surface, border: true)
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Width = 430,
                Height = 158,
            };

            panel.Add(new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    PracticeText.Create("Bind key", 16, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                    PracticeText.Create(caption, 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                    PracticeText.Create("Press a key...", 22, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                        t.Margin = new MarginPadding { Top = 6 };
                    }),
                    PracticeText.Create("Escape cancels", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopCentre;
                        t.Origin = Anchor.TopCentre;
                    }),
                }
            });

            Add(panel);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Schedule(() => GetContainingFocusManager()?.ChangeFocus(this));
        }

        private void finish(InputKey? key)
        {
            if (completed)
                return;

            completed = true;
            onComplete(key);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Repeat)
                return true;

            if (e.Key == Key.Escape)
            {
                finish(null);
                return true;
            }

            InputKey key = KeyCombination.FromKey(e.Key);

            if (key != InputKey.None)
                finish(key);

            return true;
        }
    }
}
