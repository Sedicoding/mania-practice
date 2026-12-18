using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Types;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    /// <summary>
    /// Interactive, audio-synced beatmap chart preview. Shows playable mania objects scrolling in time
    /// with the song, without requiring a replay. Users can play/pause, scrub the timeline, jump
    /// backwards/forwards and jump directly to analysed pattern sections.
    /// </summary>
    internal partial class PracticeChartPreview : CompositeDrawable
    {
        private const float playfield_height = 430;
        private const float receptor_y = playfield_height - 58;
        private const float view_lead_ms = 1000;
        private const float top_margin = 8;
        private const int head_pool_size = 140;
        private const int body_pool_size = 80;

        private static readonly Color4 arrow_border = new Color4(108, 163, 91, 255);
        private static readonly Color4 arrow_fill = new Color4(93, 140, 78, 255);
        private static readonly Color4 receptor_colour = new Color4(189, 189, 189, 255);
        private static readonly Color4 hold_body_border = new Color4(140, 140, 140, 255);

        private readonly PracticeMapEntry entry;
        private readonly int keyCount;
        private readonly PracticeGameplaySkin previewSkin;

        private readonly List<ChartNote> notes = new List<ChartNote>();
        private readonly List<PracticeChartSection> sections = new List<PracticeChartSection>();
        private readonly List<PoolTile> headPool = new List<PoolTile>();
        private readonly List<PoolTile> bodyPool = new List<PoolTile>();
        private readonly List<PreviewArrow> arrowPool = new List<PreviewArrow>();
        private readonly List<ReceptorVisual> receptors = new List<ReceptorVisual>();

        private Container playfield = null!;
        private Container markersContainer = null!;
        private FillFlowContainer sectionChips = null!;
        private PracticeSliderBar scrubber = null!;
        private OsuSpriteText timeText = null!;
        private OsuSpriteText infoText = null!;
        private OsuSpriteText sectionHint = null!;
        private PracticeTransportButton playButton = null!;
        private readonly BindableDouble scrubberValue = new BindableDouble(0)
        {
            MinValue = 0,
            MaxValue = 1000,
        };

        private Track? track;
        private bool loaded;
        private bool playing;
        private bool updatingScrubber;
        private double positionMs;
        private double durationMs;
        private int currentSectionIndex = -1;
        private int lastSectionTextIndex = -1;

        public PracticeChartPreview(PracticeMapEntry entry)
        {
            this.entry = entry;
            keyCount = Math.Max(1, entry.KeyCount);
            previewSkin = PracticeSkinState.Current;

            RelativeSizeAxes = Axes.X;
            Height = 490;
            Masking = true;
            CornerRadius = 10;
            BorderThickness = 1;
            BorderColour = PracticeTheme.Border;

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.Surface,
            });

            var content = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            AddInternal(content);

            var title = PracticeText.Create("Chart Preview", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold);
            title.Anchor = Anchor.TopLeft;
            title.Origin = Anchor.TopLeft;
            content.Add(title);

            var subtitle = PracticeText.Create($"Audio-synced preview — {PracticeSkinState.DisplayName(previewSkin)} skin", 10, PracticeTheme.TextMuted, FontWeight.Regular);
            subtitle.Anchor = Anchor.TopRight;
            subtitle.Origin = Anchor.TopRight;
            content.Add(subtitle);

            playfield = new Container
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.X,
                Width = 0.31f,
                Height = playfield_height,
                Y = 30,
                Masking = true,
                CornerRadius = 6,
            };

            playfield.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(4, 4, 6, 255),
            });

            for (int i = 1; i < keyCount; i++)
            {
                playfield.Add(new Box
                {
                    RelativePositionAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Position = new Vector2(i / (float)keyCount, 0),
                    Width = 1,
                    Height = 1,
                    Colour = new Color4(255, 255, 255, 18),
                });
            }

            if (previewSkin == PracticeGameplaySkin.Osu)
            {
                playfield.Add(new Box
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Position = new Vector2(0, receptor_y - 1),
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Colour = PracticeTheme.WithAlpha(PracticeTheme.Accent, 0.85f),
                });
            }
            else
            {
                buildReceptors();
            }

            // Hold bodies are added before note heads so heads always render on top.
            for (int i = 0; i < body_pool_size; i++)
            {
                var tile = new PoolTile();
                bodyPool.Add(tile);
                playfield.Add(tile.Root);
            }

            if (previewSkin == PracticeGameplaySkin.Arrow)
            {
                for (int i = 0; i < head_pool_size; i++)
                {
                    var arrow = new PreviewArrow(70, false);
                    arrowPool.Add(arrow);
                    playfield.Add(arrow.Root);
                }
            }
            else
            {
                for (int i = 0; i < head_pool_size; i++)
                {
                    var tile = new PoolTile();
                    headPool.Add(tile);
                    playfield.Add(tile.Root);
                }
            }

            content.Add(playfield);

            var right = new FillFlowContainer
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.X,
                Position = new Vector2(0.35f, 30),
                Width = 0.65f,
                Height = playfield_height,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            content.Add(right);

            infoText = PracticeText.Create("Loading chart...", 11, PracticeTheme.Accent, FontWeight.SemiBold);
            right.Add(infoText);

            timeText = PracticeText.Create("0:00 / 0:00", 24, PracticeTheme.TextPrimary, FontWeight.Bold);
            right.Add(timeText);

            markersContainer = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 12,
            };

            right.Add(markersContainer);

            scrubber = new PracticeSliderBar
            {
                RelativeSizeAxes = Axes.X,
                Height = 24,
                Current = scrubberValue,
            };

            scrubberValue.BindValueChanged(e =>
            {
                if (!updatingScrubber && loaded)
                    seekTo(e.NewValue);
            });

            right.Add(scrubber);

            var transport = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
            };

            playButton = new PracticeTransportButton("Play", FontAwesome.Solid.Play, togglePlay, accent: true);
            transport.Add(playButton);
            transport.Add(new PracticeTransportButton("Start", FontAwesome.Solid.StepBackward, () => seekTo(0)));
            transport.Add(new PracticeTransportButton("-5s", null, () => seekTo(positionMs - 5000)));
            transport.Add(new PracticeTransportButton("+5s", null, () => seekTo(positionMs + 5000)));
            transport.Add(new PracticeTransportButton("Prev Sec", null, jumpToPreviousSection));
            transport.Add(new PracticeTransportButton("Next Sec", null, jumpToNextSection));
            right.Add(transport);

            right.Add(PracticeText.SectionLabel("Jump to a section"));

            sectionChips = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(6, 6),
            };

            right.Add(sectionChips);

            sectionHint = PracticeText.Create("Click the timeline or a section chip to preview any timestamp.", 9, PracticeTheme.TextMuted, FontWeight.Regular);
            right.Add(sectionHint);

            var legend = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(11, 0),
                Margin = new MarginPadding { Top = 2 },
            };

            if (previewSkin == PracticeGameplaySkin.Osu)
            {
                legend.Add(createLegendItem("Rice", Color4.White));
                legend.Add(createLegendItem("Jump", new Color4(111, 196, 255, 255)));
                legend.Add(createLegendItem("Hand", new Color4(126, 232, 146, 255)));
                legend.Add(createLegendItem("Quad", new Color4(255, 196, 92, 255)));
                legend.Add(createLegendItem("Hold", PracticeTheme.Accent));
            }
            else if (previewSkin == PracticeGameplaySkin.Arrow)
            {
                legend.Add(createLegendItem("Arrow notes", arrow_border));
                legend.Add(createLegendItem("Hold body", arrow_fill));
                legend.Add(createLegendItem("Receptors", receptor_colour));
            }
            else
            {
                legend.Add(createLegendItem("Rice / notes", Color4.White));
                legend.Add(createLegendItem("Hold body", PracticeTheme.Accent));
                legend.Add(createLegendItem("Receptors", receptor_colour));
            }

            right.Add(legend);
        }

        private void buildReceptors()
        {
            for (int lane = 0; lane < keyCount; lane++)
            {
                Container root;
                float baseWidth;

                switch (previewSkin)
                {
                    case PracticeGameplaySkin.Arrow:
                        var arrow = new PreviewArrow(70, true);
                        arrow.Root.Rotation = arrowRotationFor(lane, keyCount);
                        root = arrow.Root;
                        baseWidth = 70;
                        break;

                    case PracticeGameplaySkin.Circle:
                        root = new CircularContainer
                        {
                            Anchor = Anchor.TopLeft,
                            Origin = Anchor.Centre,
                            Size = new Vector2(64),
                            Masking = true,
                            BorderThickness = 3,
                            BorderColour = receptor_colour,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = new Color4(4, 4, 6, 255),
                            }
                        };
                        baseWidth = 64;
                        break;

                    case PracticeGameplaySkin.Owl:
                        root = new Container
                        {
                            Anchor = Anchor.TopLeft,
                            Origin = Anchor.Centre,
                            Size = new Vector2(80, 12),
                            Masking = true,
                            CornerRadius = 6,
                            BorderThickness = 1.5f,
                            BorderColour = receptor_colour,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = new Color4(4, 4, 6, 255),
                            }
                        };
                        baseWidth = 80;
                        break;

                    default:
                        root = new Container
                        {
                            Anchor = Anchor.TopLeft,
                            Origin = Anchor.Centre,
                            Size = new Vector2(80, 11),
                            Masking = true,
                            CornerRadius = 2,
                            BorderThickness = 1.5f,
                            BorderColour = receptor_colour,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = new Color4(4, 4, 6, 255),
                            }
                        };
                        baseWidth = 80;
                        break;
                }

                root.Alpha = 1;
                playfield.Add(root);
                receptors.Add(new ReceptorVisual(root, lane, baseWidth));
            }
        }

        private static float arrowRotationFor(int lane, int keyCount)
        {
            if (keyCount <= 1)
                return 180;

            if (lane <= 0)
                return 270;

            if (lane >= keyCount - 1)
                return 90;

            return lane % 2 == 1 ? 180 : 0;
        }

        [BackgroundDependencyLoader]
        private void load(BeatmapManager beatmaps, RulesetStore rulesets, AudioManager audioManager)
        {
            try
            {
                var maniaInfo = rulesets.GetRuleset(PracticeGame.ruleset_name);
                var maniaRuleset = maniaInfo?.CreateInstance();

                if (maniaRuleset == null)
                {
                    infoText.Text = "Mania ruleset unavailable";
                    return;
                }

                var working = beatmaps.GetWorkingBeatmap(entry.Beatmap, refetch: true);
                var playable = working.GetPlayableBeatmap(maniaInfo, Array.Empty<Mod>());

                var raw = new List<(double time, double end, int column, bool hold)>();

                foreach (var hitObject in playable.HitObjects)
                {
                    if (hitObject is not IHasColumn hasColumn)
                        continue;

                    bool isHold = hitObject is IHasDuration duration && duration.EndTime > hitObject.StartTime + 1;
                    double end = hitObject is IHasDuration d ? Math.Max(d.EndTime, hitObject.StartTime) : hitObject.StartTime;
                    raw.Add((hitObject.StartTime, end, hasColumn.Column, isHold));
                }

                raw.Sort((a, b) => a.time.CompareTo(b.time));

                double beatmapEnd = 0;

                for (int i = 0; i < raw.Count;)
                {
                    int j = i;

                    while (j + 1 < raw.Count && raw[j + 1].time - raw[i].time <= 2.5)
                        j++;

                    int chordSize = j - i + 1;

                    for (int k = i; k <= j; k++)
                    {
                        var item = raw[k];
                        notes.Add(new ChartNote(item.time, item.end, item.column, item.hold, chordSize));
                        beatmapEnd = Math.Max(beatmapEnd, item.hold ? item.end : item.time);
                    }

                    i = j + 1;
                }

                try
                {
                    Track? loadedTrack = working.LoadTrack();

                    if (loadedTrack != null && !loadedTrack.IsDummyDevice)
                    {
                        loadedTrack.Looping = false;
                        loadedTrack.RestartPoint = 0;

                        try
                        {
                            if (loadedTrack.Length <= 0)
                                loadedTrack.Seek(0);
                        }
                        catch
                        {
                            // Length may become available asynchronously; fall back to beatmap end below.
                        }

                        loadedTrack.Volume.Value = Math.Clamp(audioManager.VolumeTrack.Value, 0, 1);
                        track = loadedTrack;
                    }
                }
                catch
                {
                    track = null;
                }

                durationMs = Math.Max(1000, track != null && track.Length > 0 ? track.Length : Math.Max(beatmapEnd + 1000, 30000));

                scrubberValue.MaxValue = durationMs;
                positionMs = 0;

                if (entry.Analysis != null)
                {
                    foreach (var section in entry.Analysis.PatternSections)
                    {
                        sections.Add(new PracticeChartSection(section.StartTimeMs, section.EndTimeMs, section.DominantPattern, section.AverageNps));
                    }
                }

                if (sections.Count == 0)
                    sections.Add(new PracticeChartSection(0, durationMs, "Full Chart", notes.Count / Math.Max(1, durationMs / 1000.0)));

                rebuildSectionMarkers();
                rebuildSectionChips();

                loaded = true;
                updateTransportButton();
                updatePlaybackText();
                renderNotes();
            }
            catch
            {
                loaded = false;
                infoText.Text = "Chart preview unavailable for this beatmap";
                sectionHint.Text = "Could not load playable objects for preview.";
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            stopAndDisposeTrack();
            base.Dispose(isDisposing);
        }

        protected override void Update()
        {
            base.Update();

            if (!loaded)
                return;

            if (playing && track != null)
            {
                double current = track.CurrentTime;
                positionMs = Math.Clamp(current, 0, durationMs);

                if (current >= durationMs - 30 || (!track.IsRunning && current > 0 && current >= durationMs - 100))
                {
                    playing = false;
                    positionMs = durationMs;
                    try
                    {
                        track.Stop();
                    }
                    catch
                    {
                        // Ignore stop failures at track end.
                    }

                    updateTransportButton();
                }
            }

            updateScrubber();
            updatePlaybackText();
            renderNotes();
        }

        private void togglePlay()
        {
            if (playing)
                pause();
            else
                play();
        }

        private void play()
        {
            if (!loaded || durationMs <= 0)
                return;

            if (positionMs >= durationMs - 50)
                positionMs = 0;

            if (track != null)
            {
                try
                {
                    track.RestartPoint = Math.Clamp(positionMs, 0, Math.Max(0, track.Length - 10));
                    track.Restart();
                }
                catch
                {
                    return;
                }
            }
            else
            {
                infoText.Text = "Audio track unavailable — seeking only";
                return;
            }

            playing = true;
            updateTransportButton();
        }

        private void pause()
        {
            if (track != null)
            {
                try
                {
                    if (track.CurrentTime > 0)
                        positionMs = Math.Clamp(track.CurrentTime, 0, durationMs);

                    if (track.IsRunning)
                        track.Stop();
                }
                catch
                {
                    // Ignore stop failures while pausing.
                }
            }

            playing = false;
            updateTransportButton();
        }

        private void seekTo(double timeMs)
        {
            if (!loaded)
                return;

            positionMs = Math.Clamp(timeMs, 0, durationMs);

            if (playing && track != null)
            {
                try
                {
                    track.Seek(positionMs);
                }
                catch
                {
                    // Ignore seeking failures; next frame will resync from the track if available.
                }
            }

            updateScrubber();
            updatePlaybackText();
            renderNotes();
        }

        private void jumpToPreviousSection()
        {
            var sectionsList = entry.Analysis?.PatternSections;

            if (sectionsList == null || sectionsList.Count == 0)
            {
                seekTo(positionMs - 10000);
                return;
            }

            int index = currentSectionIndex;

            if (index <= 0)
                seekTo(sectionsList[0].StartTimeMs);
            else
                seekTo(sectionsList[index - 1].StartTimeMs);
        }

        private void jumpToNextSection()
        {
            var sectionsList = entry.Analysis?.PatternSections;

            if (sectionsList == null || sectionsList.Count == 0)
            {
                seekTo(positionMs + 10000);
                return;
            }

            int index = currentSectionIndex;

            if (index < 0)
                seekTo(sectionsList[0].StartTimeMs);
            else if (index + 1 < sectionsList.Count)
                seekTo(sectionsList[index + 1].StartTimeMs);
            else
                seekTo(sectionsList[^1].StartTimeMs);
        }

        private void updateScrubber()
        {
            updatingScrubber = true;
            scrubberValue.Value = Math.Clamp(positionMs, scrubberValue.MinValue, scrubberValue.MaxValue);
            updatingScrubber = false;
        }

        private void updatePlaybackText()
        {
            timeText.Text = $"{PracticeTheme.FormatTime(positionMs)} / {PracticeTheme.FormatTime(durationMs)}";

            var sectionsList = entry.Analysis?.PatternSections;

            if (sectionsList != null && sectionsList.Count > 0)
            {
                int index = -1;

                for (int i = 0; i < sectionsList.Count; i++)
                {
                    var section = sectionsList[i];

                    if (positionMs >= section.StartTimeMs && positionMs < section.EndTimeMs)
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                    index = positionMs >= durationMs - 1 ? sectionsList.Count - 1 : 0;

                currentSectionIndex = index;

                if (lastSectionTextIndex != index)
                {
                    lastSectionTextIndex = index;
                    var current = sectionsList[index];
                    infoText.Text = $"Section {index + 1}/{sectionsList.Count} · {current.DominantPattern} · {PracticeTheme.Num(current.AverageNps)} NPS";
                }
            }
            else
            {
                currentSectionIndex = 0;
                infoText.Text = "Full chart · preview synced to audio";
            }
        }

        private void updateTransportButton()
        {
            playButton?.SetContent(playing ? "Pause" : "Play", playing ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play);
        }

        private void rebuildSectionMarkers()
        {
            markersContainer.Clear();

            if (durationMs <= 0)
                return;

            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                float fraction = (float)Math.Clamp(section.StartTimeMs / durationMs, 0, 1);

                markersContainer.Add(new Box
                {
                    RelativePositionAxes = Axes.X,
                    Position = new Vector2(fraction, 0),
                    Size = new Vector2(i == 0 ? 1 : 2, 12),
                    Colour = i == 0 ? PracticeTheme.BorderStrong : PracticeTheme.WithAlpha(PracticeTheme.Accent, 0.75f),
                });
            }
        }

        private void rebuildSectionChips()
        {
            sectionChips.Clear();

            var sectionsList = entry.Analysis?.PatternSections;

            if (sectionsList == null || sectionsList.Count == 0)
            {
                var single = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 7, true)
                {
                    Height = 26,
                    Width = 106,
                    Action = () =>
                    {
                        seekTo(0);
                        play();
                    }
                };

                var singleText = PracticeText.Create("0:00 Full Chart", 10, PracticeTheme.TextSecondary, FontWeight.SemiBold);
                singleText.Anchor = Anchor.Centre;
                singleText.Origin = Anchor.Centre;
                single.Content.Add(singleText);
                sectionChips.Add(single);
                return;
            }

            // Cap the chip count so the preview panel stays readable; keep evenly spaced sections.
            int maxChips = 10;
            int step = Math.Max(1, (int)Math.Ceiling(sectionsList.Count / (double)maxChips));

            for (int i = 0; i < sectionsList.Count; i += step)
            {
                var section = sectionsList[i];
                var captured = section;

                string text = $"{PracticeTheme.FormatTime(section.StartTimeMs)} {shortenPattern(section.DominantPattern)}";
                var chip = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 7, true)
                {
                    Height = 26,
                    Width = 24 + text.Length * 6.1f,
                    Action = () =>
                    {
                        seekTo(captured.StartTimeMs);

                        if (!playing)
                            play();
                    }
                };

                var label = PracticeText.Create(text, 10, PracticeTheme.TextSecondary, FontWeight.SemiBold);
                label.Anchor = Anchor.Centre;
                label.Origin = Anchor.Centre;
                chip.Content.Add(label);
                sectionChips.Add(chip);
            }
        }

        private static string shortenPattern(string pattern)
        {
            return pattern switch
            {
                "Jumpstreams" => "Jump",
                "Handstreams" => "Hand",
                "Chordjacks" => "CJ",
                "Long Notes" => "LN",
                "Technical" => "Tech",
                "Streams" => "Stream",
                _ => pattern.Length > 8 ? pattern.Substring(0, 8) : pattern,
            };
        }

        private void renderNotes()
        {
            if (playfield == null)
                return;

            float width = playfield.DrawWidth;

            if (width <= 1)
                return;

            float laneWidth = width / keyCount;
            float pxPerMs = (receptor_y - top_margin) / view_lead_ms;
            double windowEnd = positionMs + view_lead_ms + 120;

            updateReceptors(laneWidth);

            int headIndex = 0;
            int bodyIndex = 0;
            int arrowIndex = 0;

            for (int i = 0; i < notes.Count; i++)
            {
                var note = notes[i];

                if (note.Start > windowEnd)
                    break;

                if (!note.IsHold)
                {
                    if (note.Start < positionMs - 220)
                        continue;
                }
                else
                {
                    if (note.End < positionMs - 240 || note.Start > windowEnd)
                        continue;
                }

                float yHead = receptor_y - (float)((note.Start - positionMs) * pxPerMs);
                float laneCenter = (note.Column + 0.5f) * laneWidth;

                if (note.IsHold)
                {
                    float yTail = receptor_y - (float)((note.End - positionMs) * pxPerMs);
                    float bodyTop = Math.Clamp(Math.Min(yHead, yTail), -4, playfield_height + 12);
                    float bodyBottom = Math.Clamp(Math.Max(yHead, yTail), -12, playfield_height + 4);
                    float bodyHeight = bodyBottom - bodyTop;

                    if (bodyHeight > 1 && bodyTop < playfield_height && bodyBottom > 0 && bodyIndex < bodyPool.Count)
                    {
                        var body = bodyPool[bodyIndex++];
                        float bodyWidth;
                        Color4 fill;
                        float corner;
                        Color4 border = Color4.Transparent;
                        float borderThickness = 0;

                        switch (previewSkin)
                        {
                            case PracticeGameplaySkin.Circle:
                                bodyWidth = laneWidth * 0.20f;
                                fill = Color4.White;
                                corner = 3;
                                border = hold_body_border;
                                borderThickness = 2.5f;
                                break;

                            case PracticeGameplaySkin.Arrow:
                                bodyWidth = laneWidth * 0.42f;
                                fill = arrow_fill;
                                corner = 3;
                                border = arrow_border;
                                borderThickness = 3;
                                break;

                            case PracticeGameplaySkin.Bar:
                                bodyWidth = laneWidth * 0.82f;
                                fill = Color4.White.Opacity(0.55f);
                                corner = 2;
                                break;

                            case PracticeGameplaySkin.Owl:
                                bodyWidth = laneWidth * 0.58f;
                                fill = Color4.White.Opacity(0.5f);
                                corner = 3;
                                break;

                            default:
                                bodyWidth = laneWidth * 0.32f;
                                fill = PracticeTheme.WithAlpha(PracticeTheme.Accent, 0.55f);
                                corner = 3;
                                break;
                        }

                        body.Set(
                            laneCenter - bodyWidth / 2f,
                            bodyTop,
                            bodyWidth,
                            bodyHeight,
                            fill,
                            corner,
                            borderThickness > 0 ? border : null,
                            borderThickness);
                    }
                }

                switch (previewSkin)
                {
                    case PracticeGameplaySkin.Arrow:
                        float arrowSize = laneWidth * 0.86f;

                        if (yHead > -arrowSize && yHead < playfield_height + arrowSize && arrowIndex < arrowPool.Count)
                            arrowPool[arrowIndex++].Set(laneCenter, yHead, arrowSize, arrowRotationFor(note.Column, keyCount));

                        break;

                    case PracticeGameplaySkin.Circle:
                        float diameter = laneWidth * 0.80f;

                        if (yHead > -diameter && yHead < playfield_height + diameter && headIndex < headPool.Count)
                            headPool[headIndex++].Set(laneCenter - diameter / 2f, yHead - diameter / 2f, diameter, diameter, Color4.White, diameter / 2f);

                        break;

                    case PracticeGameplaySkin.Bar:
                        float barWidth = laneWidth * 0.90f;
                        const float barHeight = 11;

                        if (yHead > -barHeight && yHead < playfield_height + barHeight && headIndex < headPool.Count)
                            headPool[headIndex++].Set(laneCenter - barWidth / 2f, yHead - barHeight / 2f, barWidth, barHeight, Color4.White, 2);

                        break;

                    case PracticeGameplaySkin.Owl:
                        float owlWidth = laneWidth * 0.88f;
                        const float owlHeight = 12;

                        if (yHead > -owlHeight && yHead < playfield_height + owlHeight && headIndex < headPool.Count)
                            headPool[headIndex++].Set(laneCenter - owlWidth / 2f, yHead - owlHeight / 2f, owlWidth, owlHeight, Color4.White, 6, null, 0, true);

                        break;

                    default:
                        float genericWidth = laneWidth * 0.84f;
                        float genericHeight = Math.Clamp(laneWidth * 0.34f, 9f, 20f);

                        if (yHead > -genericHeight && yHead < playfield_height + genericHeight && headIndex < headPool.Count)
                            headPool[headIndex++].Set(laneCenter - genericWidth / 2f, yHead - genericHeight / 2f, genericWidth, genericHeight, colourForNote(note), 3);

                        break;
                }
            }

            for (int i = headIndex; i < headPool.Count; i++)
                headPool[i].Hide();

            for (int i = arrowIndex; i < arrowPool.Count; i++)
                arrowPool[i].Hide();

            for (int i = bodyIndex; i < bodyPool.Count; i++)
                bodyPool[i].Hide();
        }

        private void updateReceptors(float laneWidth)
        {
            if (receptors.Count == 0)
                return;

            float widthFraction = previewSkin switch
            {
                PracticeGameplaySkin.Arrow => 0.86f,
                PracticeGameplaySkin.Circle => 0.80f,
                PracticeGameplaySkin.Bar => 0.90f,
                PracticeGameplaySkin.Owl => 0.88f,
                _ => 0.86f,
            };

            foreach (var receptor in receptors)
            {
                receptor.Root.Position = new Vector2((receptor.Lane + 0.5f) * laneWidth, receptor_y);
                float scale = laneWidth * widthFraction / receptor.BaseWidth;
                receptor.Root.Scale = new Vector2(scale);
            }
        }

        private static Color4 colourForNote(ChartNote note)
        {
            if (note.IsHold)
                return Color4.White;

            if (note.ChordSize >= 4)
                return new Color4(255, 196, 92, 255);

            if (note.ChordSize == 3)
                return new Color4(126, 232, 146, 255);

            if (note.ChordSize == 2)
                return new Color4(111, 196, 255, 255);

            return Color4.White;
        }

        private static Drawable createLegendItem(string label, Color4 colour)
        {
            return new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
                Children = new Drawable[]
                {
                    new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(8),
                        Masking = true,
                        CornerRadius = 2,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colour,
                        }
                    },
                    PracticeText.Create(label, 9, PracticeTheme.TextMuted, FontWeight.Regular),
                }
            };
        }

        private void stopAndDisposeTrack()
        {
            var t = track;
            track = null;

            if (t == null)
                return;

            try
            {
                t.Stop();
                t.Dispose();
            }
            catch
            {
                // Ignore audio teardown failures.
            }
        }

        private readonly struct ChartNote
        {
            public readonly double Start;
            public readonly double End;
            public readonly int Column;
            public readonly bool IsHold;
            public readonly int ChordSize;

            public ChartNote(double start, double end, int column, bool isHold, int chordSize)
            {
                Start = start;
                End = end;
                Column = column;
                IsHold = isHold;
                ChordSize = chordSize;
            }
        }

        private readonly struct PracticeChartSection
        {
            public readonly double StartTimeMs;
            public readonly double EndTimeMs;
            public readonly string DominantPattern;
            public readonly double AverageNps;

            public PracticeChartSection(double start, double end, string pattern, double nps)
            {
                StartTimeMs = start;
                EndTimeMs = end;
                DominantPattern = pattern;
                AverageNps = nps;
            }
        }

        private sealed class PoolTile
        {
            public readonly Container Root;
            public readonly Box Fill;
            private readonly Container dots;

            public PoolTile()
            {
                Root = new Container
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Alpha = 0,
                    Masking = true,
                    CornerRadius = 3,
                };

                Root.Add(Fill = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                });

                Root.Add(dots = new Container
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    AutoSizeAxes = Axes.Both,
                    Alpha = 0,
                    Child = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(3, 0),
                        Children = new Drawable[]
                        {
                            new Box { Size = new Vector2(3), Colour = Color4.Black },
                            new Box { Size = new Vector2(3), Colour = Color4.Black },
                        }
                    }
                });
            }

            public void Set(float x, float y, float width, float height, Color4 colour, float cornerRadius = 3, Color4? borderColour = null, float borderThickness = 0, bool showDots = false)
            {
                Root.Position = new Vector2(x, y);
                Root.Size = new Vector2(width, height);
                Root.CornerRadius = cornerRadius;
                Root.BorderThickness = borderThickness;
                Root.BorderColour = borderColour ?? Color4.Transparent;
                Fill.Colour = colour;
                dots.Alpha = showDots ? 1 : 0;
                Root.Alpha = 1;
            }

            public void Hide() => Root.Alpha = 0;
        }

        private sealed class ReceptorVisual
        {
            public readonly Container Root;
            public readonly int Lane;
            public readonly float BaseWidth;

            public ReceptorVisual(Container root, int lane, float baseWidth)
            {
                Root = root;
                Lane = lane;
                BaseWidth = baseWidth;
            }
        }

        /// <summary>
        /// Skin-accurate arrow used for the Arrow skin preview (notes and receptors).
        /// Base size is 70; caller scales/rotates it to the lane.
        /// </summary>
        private sealed class PreviewArrow
        {
            private const float base_size = 70;
            public readonly Container Root;

            public PreviewArrow(float size, bool receptor)
            {
                Color4 borderColour = receptor ? receptor_colour : arrow_border;
                Color4 fillColour = receptor ? new Color4(4, 4, 6, 255) : arrow_fill;

                Root = new Container
                {
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.Centre,
                    Size = new Vector2(base_size),
                    Alpha = 0,
                };

                Root.Add(new Triangle
                {
                    Size = new Vector2(base_size, base_size * 0.60f),
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Colour = borderColour,
                });

                Root.Add(new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = base_size * 0.52f,
                    Width = base_size * 0.42f,
                    Height = base_size * 0.46f,
                    CornerRadius = base_size * 0.05f,
                    Masking = true,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = borderColour,
                    }
                });

                Root.Add(new Triangle
                {
                    Size = new Vector2(base_size * 0.70f, base_size * 0.42f),
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = base_size * 0.10f,
                    Colour = fillColour,
                });

                Root.Add(new Container
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Y = base_size * 0.50f,
                    Width = base_size * 0.30f,
                    Height = base_size * 0.40f,
                    CornerRadius = base_size * 0.02f,
                    Masking = true,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = fillColour,
                    }
                });

                if (!receptor)
                {
                    Root.Add(new Box
                    {
                        Size = new Vector2(base_size * 0.15f),
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Position = new Vector2(0, base_size * 0.50f),
                        Colour = Color4.Black,
                    });
                }
            }

            public void Set(float centreX, float centreY, float size, float rotation)
            {
                Root.Position = new Vector2(centreX, centreY);
                Root.Scale = new Vector2(size / base_size);
                Root.Rotation = rotation;
                Root.Alpha = 1;
            }

            public void Hide() => Root.Alpha = 0;
        }
    }

    /// <summary>
    /// Small transport button used by the chart preview. Keeps icon/label references so the play
    /// button can switch between Play and Pause without rebuilding the layout.
    /// </summary>
    internal partial class PracticeTransportButton : PracticeHoverContainer
    {
        private readonly SpriteIcon? icon;
        private readonly OsuSpriteText label;

        public PracticeTransportButton(string text, IconUsage? iconUsage, Action action, bool accent = false)
            : base(accent ? PracticeTheme.Accent : PracticeTheme.SurfaceRaised,
                accent ? PracticeTheme.Accent : PracticeTheme.SurfaceHover, 7, true)
        {
            Height = 32;
            Width = Math.Max(46, 30 + text.Length * 6.4f + (iconUsage != null ? 15 : 0));
            Action = action;

            var flow = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
            };

            Color4 colour = accent ? PracticeTheme.AccentText : PracticeTheme.TextSecondary;

            if (iconUsage != null)
                flow.Add(icon = PracticeText.Icon(iconUsage.Value, 10, colour));

            flow.Add(label = PracticeText.Create(text, 10, colour, FontWeight.SemiBold));
            Content.Add(flow);
        }

        public void SetContent(string text, IconUsage? iconUsage)
        {
            label.Text = text;
            Width = Math.Max(46, 30 + text.Length * 6.4f + (icon != null ? 15 : 0));

            if (icon != null && iconUsage != null)
                icon.Icon = iconUsage.Value;
        }
    }
}
