using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    internal enum LibrarySection
    {
        AllMaps,
        Favorites,
        RecentPlays,
        Practice,
        Skillset,
        CustomCollection,
    }

    internal enum LibraryDetailTab
    {
        Overview,
        MapPreview,
        Accuracy,
        Details,
    }

    internal enum LibrarySortMode
    {
        MinaDescending,
        MinaAscending,
        StarsDescending,
        StarsAscending,
        Title,
        BpmDescending,
        Recent,
    }

    internal partial class PracticeLibraryView : CompositeDrawable
    {
        private readonly PracticeDataStore store;
        private readonly Action openSongSelect;
        private readonly Action<BeatmapInfo> playBeatmap;
        private readonly Action<string?> openWithFilter;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private AudioManager audioManager { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        private Track? previewTrack;
        private PracticeMapEntry? previewEntry;
        private readonly Dictionary<Guid, string> aiPatternExplanations = new Dictionary<Guid, string>();
        private readonly HashSet<Guid> aiPatternPending = new HashSet<Guid>();

        private Container sidebar = null!;
        private Container listColumn = null!;
        private Container detailColumn = null!;
        private FillFlowContainer sidebarFlow = null!;
        private FillFlowContainer listContent = null!;
        private Container detailHost = null!;
        private Container overlayLayer = null!;

        private PracticeSearchBox searchBox = null!;
        private PracticeChip skillsetChip = null!;
        private PracticeChip dominantChip = null!;
        private PracticeChip starsChip = null!;
        private PracticeChip moreChip = null!;
        private PracticeChip keymodeButton = null!;
        private PracticeLinkButton sortButton = null!;
        private OsuSpriteText resultCount = null!;

        private LibrarySection section = LibrarySection.AllMaps;
        private PracticeCollectionInfo? selectedCollection;
        private string? selectedSkillset;
        private bool dominantOnly;
        private bool? playedOnly;
        private double? minStars;
        private double? maxStars;
        private int? keyFilter;
        private string searchQuery = string.Empty;

        private LibrarySortMode sortMode = LibrarySortMode.MinaDescending;
        private LibraryDetailTab detailTab = LibraryDetailTab.Overview;

        private PracticeMapEntry? selectedEntry;
        private readonly Dictionary<PracticeMapEntry, PracticeMapRow> visibleRows = new Dictionary<PracticeMapEntry, PracticeMapRow>();

        private List<PracticeMapEntry> filtered = new List<PracticeMapEntry>();
        private bool skillsetsExpanded = true;
        private bool myCollectionsExpanded = true;

        private int starRangeIndex;
        private int keyModeIndex;
        private int lastSkillRefreshCount = -1;
        private bool sidebarRefreshScheduled;
        private bool preloadStarted;

        private static readonly string[] skillsets = VSRGPatternProfile.PatternOrder;

        private static readonly (string label, double? min, double? max)[] starRanges =
        {
            ("MinaCalc: Any", null, null),
            ("MinaCalc: < 10", null, 10.0),
            ("MinaCalc: 10 – 15", 10.0, 15.0),
            ("MinaCalc: 15 – 20", 15.0, 20.0),
            ("MinaCalc: 20 – 25", 20.0, 25.0),
            ("MinaCalc: 25+", 25.0, null),
        };

        private readonly int[] keyModes = { -1, 4, 5, 6, 7, 8 };

        public PracticeLibraryView(PracticeDataStore store, Action openSongSelect, Action<BeatmapInfo> playBeatmap, Action<string?> openWithFilter)
        {
            this.store = store;
            this.openSongSelect = openSongSelect;
            this.playBeatmap = playBeatmap;
            this.openWithFilter = openWithFilter;

            RelativeSizeAxes = Axes.Both;
        }

        protected override void Dispose(bool isDisposing)
        {
            StopPreview();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// Stops any beatmap preview currently playing in the library.
        /// </summary>
        public void StopPreview()
        {
            previewEntry = null;

            var track = previewTrack;
            previewTrack = null;

            if (track == null)
                return;

            try
            {
                track.Stop();
                track.Dispose();
            }
            catch
            {
                // Ignore audio teardown failures on track switch or shutdown.
            }
        }

        private bool isPreviewPlaying(PracticeMapEntry entry) => previewEntry == entry && previewTrack != null && previewTrack.IsRunning;

        private void togglePreview(PracticeMapEntry entry)
        {
            if (isPreviewPlaying(entry))
                StopPreview();
            else
                startPreview(entry, force: true);
        }

        private void startPreview(PracticeMapEntry entry, bool force = false)
        {
            if (!IsLoaded)
                return;

            // The interactive chart preview owns playback while its tab is open.
            if (detailTab == LibraryDetailTab.MapPreview)
                return;

            if (!force && previewEntry == entry && previewTrack != null && previewTrack.IsRunning)
                return;

            StopPreview();

            try
            {
                var workingBeatmap = beatmaps.GetWorkingBeatmap(entry.Beatmap, refetch: true);

                Track? track = workingBeatmap.LoadTrack();

                if (track == null || track.IsDummyDevice)
                    return;

                // PrepareTrackForPreview reads WorkingBeatmap.Track, so it has to happen after LoadTrack().
                workingBeatmap.PrepareTrackForPreview(true);

                track.Volume.Value = Math.Clamp(audioManager.VolumeTrack.Value, 0, 1);
                previewTrack = track;
                previewEntry = entry;
                track.Restart();
            }
            catch
            {
                previewTrack = null;
                previewEntry = null;
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            buildLayout();
            rebuildSidebar();
            refreshList();
            preloadAnalyses();
        }

        private void preloadAnalyses()
        {
            if (preloadStarted)
                return;

            preloadStarted = true;

            foreach (var entry in store.Entries.Take(64))
            {
                if (entry.Analysis != null || entry.AnalysisUnavailable)
                    continue;

                var captured = entry;
                store.RequestAnalysis(captured, _ => Scheduler.Add(() =>
                {
                    if (!IsLoaded)
                        return;

                    if (visibleRows.TryGetValue(captured, out var row))
                        row.UpdateTags();

                    scheduleSidebarRefresh();
                }));
            }
        }

        private void scheduleSidebarRefresh()
        {
            if (sidebarRefreshScheduled)
                return;

            sidebarRefreshScheduled = true;

            Scheduler.AddDelayed(() =>
            {
                sidebarRefreshScheduled = false;

                if (IsLoaded)
                    rebuildSidebar();
            }, 250);
        }

        public void RefreshData()
        {
            if (!IsLoaded || listContent == null)
                return;

            rebuildSidebar();
            refreshList();
        }

        private void buildLayout()
        {
            AddInternal(sidebar = new Container
            {
                RelativeSizeAxes = Axes.Y,
                Width = 238,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.Sidebar,
                    },
                    new Box
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        RelativeSizeAxes = Axes.Y,
                        Width = 1,
                        Colour = PracticeTheme.BorderSoft,
                    },
                    new OsuScrollContainer(Direction.Vertical)
                    {
                        RelativeSizeAxes = Axes.Both,
                        ScrollbarVisible = false,
                        Padding = new MarginPadding { Top = 16, Bottom = 18, Horizontal = 12 },
                        Child = sidebarFlow = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                        },
                    },
                }
            });

            listColumn = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Width = 0.32f,
                Padding = new MarginPadding { Left = 16, Top = 14, Bottom = 12 },
            };

            detailColumn = new Container
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.Both,
                Position = new Vector2(0.32f, 0),
                Width = 0.68f,
                Padding = new MarginPadding { Left = 16, Right = 20, Top = 14, Bottom = 12 },
            };

            AddInternal(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = 238 },
                Children = new Drawable[]
                {
                    listColumn,
                    detailColumn,
                }
            });

            buildListColumn();
            buildDetailPanel();

            overlayLayer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Depth = 1,
                Alpha = 0,
            };
            AddInternal(overlayLayer);
        }

        private void buildListColumn()
        {
            keymodeButton = new PracticeChip("Keymode", () => cycleKeyMode(), FontAwesome.Solid.ChevronDown);
            skillsetChip = new PracticeChip("Pattern", () => cycleSkillset(), FontAwesome.Solid.ChevronDown);
            dominantChip = new PracticeChip("Dominant", () => toggleDominant(), FontAwesome.Solid.ChevronDown);
            starsChip = new PracticeChip("MinaCalc: Any", () => cycleStars(), FontAwesome.Solid.ChevronDown);
            moreChip = new PracticeChip("More Filters", () => cyclePlayedFilter(), FontAwesome.Solid.SlidersH);

            searchBox = new PracticeSearchBox
            {
                RelativeSizeAxes = Axes.X,
                Width = 0.74f,
            };
            searchBox.Current.BindValueChanged(e =>
            {
                searchQuery = e.NewValue ?? string.Empty;
                refreshList();
            });

            var searchRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 42,
                Children = new Drawable[]
                {
                    searchBox,
                    keymodeButton.With(k =>
                    {
                        k.Anchor = Anchor.CentreRight;
                        k.Origin = Anchor.CentreRight;
                    }),
                }
            };

            var filterRow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Children = new Drawable[]
                {
                    skillsetChip,
                    dominantChip,
                    starsChip,
                    moreChip,
                }
            };

            sortButton = new PracticeLinkButton("Sort by: MinaCalc", () => cycleSort(), 11, PracticeTheme.TextSecondary, PracticeTheme.TextPrimary, FontAwesome.Solid.ChevronDown);

            var headerRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 24,
                Children = new Drawable[]
                {
                    resultCount = PracticeText.Create("0 results", 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    sortButton.With(b =>
                    {
                        b.Anchor = Anchor.CentreRight;
                        b.Origin = Anchor.CentreRight;
                    }),
                }
            };

            var controls = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    searchRow,
                    filterRow,
                    headerRow,
                }
            };

            var controlsHost = new Container
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Child = controls,
            };

            var scrollHost = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 132 },
                Child = new OsuScrollContainer(Direction.Vertical)
                {
                    RelativeSizeAxes = Axes.Both,
                    ScrollbarVisible = false,
                    Child = listContent = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 8),
                        Padding = new MarginPadding { Bottom = 6 },
                    }
                }
            };

            listColumn.AddRange(new Drawable[] { controlsHost, scrollHost });
        }

        private void buildDetailPanel()
        {
            detailHost = new Container
            {
                RelativeSizeAxes = Axes.Both,
            };
            detailColumn.Add(detailHost);
        }

        private void rebuildSidebar()
        {
            if (sidebarFlow == null)
                return;

            sidebarFlow.Clear();

            sidebarFlow.Add(new PracticeSidebarButton("Library", () =>
            {
                section = LibrarySection.AllMaps;
                selectedCollection = null;
                selectedSkillset = null;
                rebuildSidebar();
                refreshList();
            }, FontAwesome.Solid.LayerGroup, active: section == LibrarySection.AllMaps && selectedSkillset == null, height: 42));

            sidebarFlow.Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 34,
                Padding = new MarginPadding { Left = 12, Top = 16, Bottom = 4 },
                Child = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(7, 0),
                    Children = new Drawable[]
                    {
                        PracticeText.Icon(FontAwesome.Solid.Magic, 11, PracticeTheme.TextMuted),
                        PracticeText.SectionLabel("SMART COLLECTIONS"),
                    }
                }
            });

            sidebarFlow.Add(new PracticeSidebarButton("Favorites", () =>
            {
                section = LibrarySection.Favorites;
                selectedCollection = null;
                selectedSkillset = null;
                rebuildSidebar();
                refreshList();
            }, FontAwesome.Solid.Star, count: store.GetFavourites().Count().ToString(), active: section == LibrarySection.Favorites && selectedSkillset == null));

            sidebarFlow.Add(new PracticeSidebarButton("Recent Plays", () =>
            {
                section = LibrarySection.RecentPlays;
                selectedCollection = null;
                selectedSkillset = null;
                rebuildSidebar();
                refreshList();
            }, FontAwesome.Solid.Clock, count: store.GetRecentPlays().Count().ToString(), active: section == LibrarySection.RecentPlays && selectedSkillset == null));

            sidebarFlow.Add(new Box
            {
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Margin = new MarginPadding { Vertical = 10 },
                Colour = PracticeTheme.BorderSoft,
            });

            var collectionsHeader = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 26,
                Padding = new MarginPadding { Left = 12, Right = 2 },
                Children = new Drawable[]
                {
                    PracticeText.SectionLabel("COLLECTIONS").With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    new PracticeIconButton(FontAwesome.Solid.Plus, showNewCollectionDialog, 22, Color4.Transparent, PracticeTheme.SurfaceHover, bordered: false).With(b =>
                    {
                        b.Anchor = Anchor.CentreRight;
                        b.Origin = Anchor.CentreRight;
                    }),
                }
            };

            sidebarFlow.Add(collectionsHeader);

            sidebarFlow.Add(new PracticeSidebarButton("All Maps", () =>
            {
                section = LibrarySection.AllMaps;
                selectedCollection = null;
                selectedSkillset = null;
                rebuildSidebar();
                refreshList();
            }, count: store.Entries.Count.ToString(), active: section == LibrarySection.AllMaps && selectedSkillset == null, indent: true));

            sidebarFlow.Add(new PracticeSidebarButton("Practice", () =>
            {
                section = LibrarySection.Practice;
                selectedCollection = null;
                selectedSkillset = null;
                rebuildSidebar();
                refreshList();
            }, count: store.Entries.Count(e => e.PlayCount > 0).ToString(), active: section == LibrarySection.Practice && selectedSkillset == null, indent: true));

            sidebarFlow.Add(createCollapsibleHeader("VSRG Patterns", skillsetsExpanded, () =>
            {
                skillsetsExpanded = !skillsetsExpanded;
                rebuildSidebar();
            }));

            if (skillsetsExpanded)
            {
                foreach (string skillset in skillsets)
                {
                    string captured = skillset;
                    int count = store.Entries.Count(e => e.Analysis?.DominantPattern == captured);
                    bool isActive = selectedSkillset == captured;

                    sidebarFlow.Add(new PracticeSidebarButton(isActive ? $"{captured}  ✓" : captured, () =>
                    {
                        selectedSkillset = selectedSkillset == captured ? null : captured;
                        section = selectedSkillset == null ? LibrarySection.AllMaps : LibrarySection.Skillset;
                        selectedCollection = null;
                        rebuildSidebar();
                        refreshList();
                    }, count: count > 0 ? count.ToString() : "—", active: isActive, indent: true, height: 32));
                }
            }

            sidebarFlow.Add(new Box
            {
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Margin = new MarginPadding { Vertical = 10 },
                Colour = PracticeTheme.BorderSoft,
            });

            sidebarFlow.Add(createCollapsibleHeader("My Collections", myCollectionsExpanded, () =>
            {
                myCollectionsExpanded = !myCollectionsExpanded;
                rebuildSidebar();
            }, FontAwesome.Solid.Folder));

            if (myCollectionsExpanded)
            {
                if (store.Collections.Count == 0)
                {
                    sidebarFlow.Add(PracticeText.Create("No collections yet", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Left = 28, Top = 4, Bottom = 6 }));
                }
                else
                {
                    foreach (var collection in store.Collections)
                    {
                        var capturedCollection = collection;
                        sidebarFlow.Add(new PracticeSidebarButton(capturedCollection.Name, () =>
                        {
                            section = LibrarySection.CustomCollection;
                            selectedCollection = capturedCollection;
                            selectedSkillset = null;
                            rebuildSidebar();
                            refreshList();
                        }, icon: FontAwesome.Solid.Folder, count: store.GetCollectionEntries(capturedCollection).Count().ToString(), active: section == LibrarySection.CustomCollection && selectedCollection?.ID == capturedCollection.ID, indent: true, height: 32));
                    }
                }
            }
        }

        private Drawable createCollapsibleHeader(string title, bool expanded, Action toggle, IconUsage? icon = null)
        {
            var header = new PracticeHoverContainer(Color4.Transparent, PracticeTheme.SurfaceRaised, 6)
            {
                RelativeSizeAxes = Axes.X,
                Height = 30,
                Action = toggle,
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Padding = new MarginPadding { Horizontal = 12 },
                Spacing = new Vector2(7, 0),
            };

            flow.Add(PracticeText.Icon(expanded ? FontAwesome.Solid.ChevronDown : FontAwesome.Solid.ChevronRight, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreLeft;
                i.Origin = Anchor.CentreLeft;
            }));

            if (icon != null)
            {
                flow.Add(PracticeText.Icon(icon.Value, 11, PracticeTheme.TextMuted).With(i =>
                {
                    i.Anchor = Anchor.CentreLeft;
                    i.Origin = Anchor.CentreLeft;
                }));
            }

            flow.Add(PracticeText.Create(title, 12, PracticeTheme.TextSecondary, FontWeight.Medium).With(t =>
            {
                t.Anchor = Anchor.CentreLeft;
                t.Origin = Anchor.CentreLeft;
            }));

            header.Content.Add(flow);
            return header;
        }

        private void closeOverlay()
        {
            overlayLayer.Clear();
            overlayLayer.Alpha = 0;
        }

        private void showNewCollectionDialog()
        {
            overlayLayer.Clear();
            overlayLayer.Alpha = 1;

            var dim = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(0, 0, 0, 170),
            };

            var nameBox = new PracticeSearchBox("Collection name")
            {
                RelativeSizeAxes = Axes.X,
                Height = 38,
            };

            var dialog = new PracticePanel(14, PracticeTheme.Surface, border: true)
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Width = 380,
                Height = 180,
            };

            dialog.Add(new FillFlowContainer
            {
                Anchor = Anchor.TopLeft,
                Origin = Anchor.TopLeft,
                Position = new Vector2(20, 18),
                Width = 340,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("New collection", 17, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                    PracticeText.Create("Group beatmaps into your own practice sets.", 11, PracticeTheme.TextMuted, FontWeight.Regular),
                    nameBox,
                }
            });

            dialog.Add(new FillFlowContainer
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Position = new Vector2(-20, -16),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    new PracticeButton("Cancel", closeOverlay, 34, 8),
                    new PracticeButton("Create", () =>
                    {
                        store.CreateCollection(nameBox.Current.Value);
                        closeOverlay();
                        rebuildSidebar();
                        refreshList();
                    }, 34, 8, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, PracticeTheme.Accent, null, PracticeTheme.AccentText),
                }
            });

            overlayLayer.AddRange(new Drawable[] { dim, dialog });
        }

        private void cycleKeyMode()
        {
            keyModeIndex = (keyModeIndex + 1) % keyModes.Length;
            keyFilter = keyModes[keyModeIndex] < 0 ? null : keyModes[keyModeIndex];
            updateChipLabels();
            refreshList();
        }

        private void cycleSkillset()
        {
            if (selectedSkillset == null)
            {
                selectedSkillset = skillsets[0];
            }
            else
            {
                int idx = Array.IndexOf(skillsets, selectedSkillset);
                selectedSkillset = idx + 1 < skillsets.Length ? skillsets[idx + 1] : null;
            }

            if (selectedSkillset != null)
                section = LibrarySection.Skillset;
            else if (section == LibrarySection.Skillset)
                section = LibrarySection.AllMaps;

            rebuildSidebar();
            refreshList();
        }

        private void toggleDominant()
        {
            dominantOnly = !dominantOnly;
            updateChipLabels();
            refreshList();
        }

        private void cycleStars()
        {
            starRangeIndex = (starRangeIndex + 1) % starRanges.Length;
            minStars = starRanges[starRangeIndex].min;
            maxStars = starRanges[starRangeIndex].max;
            updateChipLabels();
            refreshList();
        }

        private void cyclePlayedFilter()
        {
            playedOnly = playedOnly == null ? true : playedOnly == true ? false : null;
            updateChipLabels();
            refreshList();
        }

        private void cycleSort()
        {
            int next = ((int)sortMode + 1) % Enum.GetValues<LibrarySortMode>().Length;
            sortMode = (LibrarySortMode)next;

            string label = sortMode switch
            {
                LibrarySortMode.MinaDescending => "MinaCalc",
                LibrarySortMode.MinaAscending => "MinaCalc (Low)",
                LibrarySortMode.StarsDescending => "Star Rating",
                LibrarySortMode.StarsAscending => "Star Rating (Low)",
                LibrarySortMode.Title => "Title",
                LibrarySortMode.BpmDescending => "BPM",
                LibrarySortMode.Recent => "Recently Played",
                _ => "Star Rating",
            };

            sortButton.Text = $"Sort by: {label}";
            refreshList();
        }

        public void ApplyExternalFilter(string filter)
        {
            section = LibrarySection.AllMaps;
            selectedCollection = null;
            selectedSkillset = null;

            if (skillsets.Contains(filter))
            {
                selectedSkillset = filter;
                section = LibrarySection.Skillset;
            }
            else if (filter.EndsWith("K", StringComparison.OrdinalIgnoreCase) && int.TryParse(filter.TrimEnd('K', 'k'), out int keyMode))
            {
                keyFilter = keyMode;
                for (int i = 0; i < keyModes.Length; i++)
                {
                    if (keyModes[i] == keyMode)
                        keyModeIndex = i;
                }
            }
            else if (filter == "Recent")
            {
                section = LibrarySection.RecentPlays;
            }
            else if (filter == "Favorites" || filter == "Favourites")
            {
                section = LibrarySection.Favorites;
            }
            else if (filter == "Practice")
            {
                section = LibrarySection.Practice;
            }
            else
            {
                var collection = store.Collections.FirstOrDefault(c => string.Equals(c.Name, filter, StringComparison.OrdinalIgnoreCase));

                if (collection != null)
                {
                    section = LibrarySection.CustomCollection;
                    selectedCollection = collection;
                }
                else
                {
                    searchQuery = filter;
                    if (searchBox != null)
                        searchBox.Current.Value = filter;
                }
            }

            updateChipLabels();
            rebuildSidebar();
            refreshList();
        }

        private IEnumerable<PracticeMapEntry> baseSectionEntries()
        {
            switch (section)
            {
                case LibrarySection.Favorites:
                    return store.GetFavourites();
                case LibrarySection.RecentPlays:
                    return store.GetRecentPlays();
                case LibrarySection.Practice:
                    return store.Entries.Where(e => e.PlayCount > 0);
                case LibrarySection.CustomCollection:
                    return selectedCollection == null ? Enumerable.Empty<PracticeMapEntry>() : store.GetCollectionEntries(selectedCollection);
                default:
                    return store.Entries;
            }
        }

        private List<PracticeMapEntry> computeFiltered(bool filterBySkillset)
        {
            IEnumerable<PracticeMapEntry> entries = baseSectionEntries();

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string query = searchQuery.Trim().ToLowerInvariant();
                entries = entries.Where(e => e.SearchText.Contains(query));
            }

            if (keyFilter != null)
                entries = entries.Where(e => e.KeyCount == keyFilter);
            if (minStars != null)
                entries = entries.Where(e => minaOverall(e) >= minStars.Value);
            if (maxStars != null)
                entries = entries.Where(e => minaOverall(e) >= 0 && minaOverall(e) < maxStars.Value);
            if (playedOnly != null)
                entries = playedOnly == true ? entries.Where(e => e.PlayCount > 0) : entries.Where(e => e.PlayCount == 0);

            if (filterBySkillset && (!string.IsNullOrEmpty(selectedSkillset) || dominantOnly))
            {
                if (!string.IsNullOrEmpty(selectedSkillset))
                {
                    string target = selectedSkillset;
                    entries = entries.Where(e =>
                    {
                        if (e.Analysis == null)
                            return false;

                        if (dominantOnly)
                            return e.Analysis.DominantPattern == target;

                        return e.Analysis.DominantPattern == target
                               || (e.Analysis.PatternScores.TryGetValue(target, out double score) && score >= 18);
                    });
                }
                else
                {
                    entries = entries.Where(e => e.Analysis != null);
                }
            }

            List<PracticeMapEntry> list = entries.ToList();
            sortEntries(list);
            return list;
        }

        private void refreshList()
        {
            if (!IsLoaded || listContent == null)
                return;

            filtered = computeFiltered(true);
            renderList();
            updateChipLabels();

            if (!string.IsNullOrEmpty(selectedSkillset) || dominantOnly || sortMode == LibrarySortMode.MinaDescending || sortMode == LibrarySortMode.MinaAscending)
                ensureSkillAnalyses();
        }

        private bool analysisRefreshScheduled;

        private void ensureSkillAnalyses()
        {
            // Large osu!lazer libraries can contain thousands of maps. Prioritise played and highly-rated maps
            // and analyse a bounded batch so the library stays responsive while MinaCalc runs in the background.
            var candidates = baseSectionEntries()
                             .OrderByDescending(e => e.PlayCount)
                             .ThenByDescending(e => e.Stars)
                             .Take(40)
                             .ToList();

            foreach (var entry in candidates)
            {
                if (entry.Analysis == null && !entry.AnalysisUnavailable)
                {
                    var captured = entry;
                    store.RequestAnalysis(captured, _ => Scheduler.Add(() =>
                    {
                        if (!IsLoaded || analysisRefreshScheduled)
                            return;

                        analysisRefreshScheduled = true;
                        Scheduler.AddDelayed(() =>
                        {
                            analysisRefreshScheduled = false;

                            if (!IsLoaded)
                                return;

                            int analyzed = store.Entries.Count(e => e.Analysis != null);

                            if (analyzed != lastSkillRefreshCount && (sortMode == LibrarySortMode.MinaDescending || sortMode == LibrarySortMode.MinaAscending || !string.IsNullOrEmpty(selectedSkillset) || dominantOnly))
                            {
                                lastSkillRefreshCount = analyzed;
                                filtered = computeFiltered(true);
                                renderList();
                                updateChipLabels();
                            }
                        }, 350);
                    }));
                }
            }
        }

        private static double minaOverall(PracticeMapEntry entry) => entry.Analysis?.MinaCalc?.Overall ?? -1;

        private void sortEntries(List<PracticeMapEntry> list)
        {
            switch (sortMode)
            {
                case LibrarySortMode.MinaDescending:
                    list.Sort((a, b) => minaOverall(b).CompareTo(minaOverall(a)));
                    break;
                case LibrarySortMode.MinaAscending:
                    list.Sort((a, b) =>
                    {
                        double ma = minaOverall(a);
                        double mb = minaOverall(b);
                        return (ma < 0 ? double.MaxValue : ma).CompareTo(mb < 0 ? double.MaxValue : mb);
                    });
                    break;
                case LibrarySortMode.StarsDescending:
                    list.Sort((a, b) => b.Stars.CompareTo(a.Stars));
                    break;
                case LibrarySortMode.StarsAscending:
                    list.Sort((a, b) =>
                    {
                        double sa = a.Stars < 0 ? double.MaxValue : a.Stars;
                        double sb = b.Stars < 0 ? double.MaxValue : b.Stars;
                        return sa.CompareTo(sb);
                    });
                    break;
                case LibrarySortMode.Title:
                    list.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
                    break;
                case LibrarySortMode.BpmDescending:
                    list.Sort((a, b) => b.Bpm.CompareTo(a.Bpm));
                    break;
                case LibrarySortMode.Recent:
                    list.Sort((a, b) => (b.LastPlayed ?? DateTimeOffset.MinValue).CompareTo(a.LastPlayed ?? DateTimeOffset.MinValue));
                    break;
            }
        }

        private void updateChipLabels()
        {
            if (resultCount != null)
                resultCount.Text = $"{filtered.Count} result{(filtered.Count == 1 ? string.Empty : "s")}";
            if (skillsetChip != null)
                skillsetChip.Text = selectedSkillset == null ? "Pattern" : selectedSkillset;
            if (dominantChip != null)
                dominantChip.Text = dominantOnly ? "Dominant ✓" : "Dominant";
            if (starsChip != null)
                starsChip.Text = starRanges[starRangeIndex].label;
            if (moreChip != null)
                moreChip.Text = playedOnly == null ? "More Filters" : playedOnly == true ? "Played only" : "Unplayed only";
            if (keymodeButton != null)
                keymodeButton.Text = keyFilter == null ? "Keymode" : $"{keyFilter}K";
        }

        private void renderList()
        {
            if (listContent == null)
                return;

            listContent.Clear();
            visibleRows.Clear();

            if (filtered.Count == 0)
            {
                var empty = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 260,
                };
                empty.Add(new PracticeEmptyState(
                    store.Entries.Count == 0 ? "No beatmaps found" : "No beatmaps match",
                    store.Entries.Count == 0 ? "Import osu!mania beatmaps to begin practising." : "Try adjusting your search or filters.",
                    FontAwesome.Solid.Music));
                listContent.Add(empty);

                if (selectedEntry != null && !store.Entries.Contains(selectedEntry))
                    selectedEntry = null;

                StopPreview();
                buildDetail();
                return;
            }

            if (selectedEntry == null || !filtered.Contains(selectedEntry))
                selectedEntry = filtered.First();

            const int max_rendered_rows = 120;
            var displayedEntries = filtered.Take(max_rendered_rows).ToList();

            foreach (var entry in displayedEntries)
            {
                var captured = entry;
                var row = new PracticeMapRow(captured, () => selectEntry(captured));
                row.SetSelected(captured == selectedEntry);
                visibleRows[captured] = row;
                listContent.Add(row);

                if (entry.Stars <= 0)
                {
                    store.RequestDifficulty(entry, stars =>
                    {
                        if (visibleRows.TryGetValue(entry, out var target))
                            target.UpdateStars(stars);
                        if (selectedEntry == entry)
                            buildDetail();
                    });
                }
            }

            if (filtered.Count > max_rendered_rows)
            {
                listContent.Add(PracticeText.Create($"Showing the first {max_rendered_rows} of {filtered.Count} results. Use search and filters to narrow the list.", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                {
                    t.Anchor = Anchor.TopCentre;
                    t.Origin = Anchor.TopCentre;
                    t.Margin = new MarginPadding { Vertical = 10 };
                }));
            }

            startPreview(selectedEntry);
            buildDetail();
        }

        private void selectEntry(PracticeMapEntry entry)
        {
            if (selectedEntry == entry)
            {
                // Tapping the already selected song restarts its preview.
                startPreview(entry, force: true);
                buildDetail();
                return;
            }

            selectedEntry = entry;
            foreach (var pair in visibleRows)
                pair.Value.SetSelected(pair.Key == entry);

            detailTab = LibraryDetailTab.Overview;
            startPreview(entry);
            buildDetail();
        }

        private void buildDetail()
        {
            if (detailHost == null)
                return;

            detailHost.Clear();

            if (detailTab == LibraryDetailTab.MapPreview)
                StopPreview();

            if (selectedEntry == null)
            {
                detailHost.Add(new PracticeEmptyState("Select a beatmap", "Choose a map from the library to inspect its technical breakdown.", FontAwesome.Solid.Music));
                return;
            }

            var entry = selectedEntry;

            if (entry.Analysis == null && !entry.AnalysisUnavailable)
            {
                store.RequestAnalysis(entry, _ =>
                {
                    if (selectedEntry == entry)
                    {
                        buildDetail();
                        if (visibleRows.TryGetValue(entry, out var row))
                            row.UpdateTags();
                    }
                });
            }

            var root = new Container
            {
                RelativeSizeAxes = Axes.Both,
            };

            var header = buildDetailHeader(entry);
            header.Anchor = Anchor.TopLeft;
            header.Origin = Anchor.TopLeft;

            var tabs = buildDetailTabs(entry);
            tabs.Anchor = Anchor.TopLeft;
            tabs.Origin = Anchor.TopLeft;
            tabs.Position = new Vector2(0, 164);

            var bodyHost = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = 214 },
            };

            bodyHost.Add(buildDetailBody(entry));
            root.AddRange(new Drawable[] { header, tabs, bodyHost });

            detailHost.Add(root);
        }

        private Drawable buildDetailHeader(PracticeMapEntry entry)
        {
            var header = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 152,
                Masking = true,
                CornerRadius = 12,
                BorderThickness = 1,
                BorderColour = PracticeTheme.Border,
            };

            // Full-width cover banner using the beatmap's own background image.
            header.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = PracticeTheme.SurfaceRaised,
            });

            header.Add(new DelayedLoadWrapper(new PracticeBeatmapBackgroundSprite(entry.Beatmap)
            {
                RelativeSizeAxes = Axes.Both,
                FillMode = FillMode.Fill,
            }, 0)
            {
                RelativeSizeAxes = Axes.Both,
            });

            header.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(0, 0, 0, 0.52f),
            });

            var titleFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(24, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(entry.Title, 25, Color4.White, FontWeight.Bold).With(t => t.MaxWidth = 430),
                    PracticeText.Truncating($"{entry.Artist}  /  {entry.Creator}", 12, new Color4(235, 235, 240, 235), FontWeight.Regular).With(t => t.MaxWidth = 440),
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Margin = new MarginPadding { Top = 5 },
                        Children = new Drawable[]
                        {
                            createHeroPill(entry.KeyModeLabel),
                            createHeroPill(entry.Analysis?.MinaCalc != null
                                ? $"MSD {entry.Analysis.MinaCalc.Overall:0.##}{(entry.Analysis.MinaCalc.Ln > 0 ? $" · LN {entry.Analysis.MinaCalc.Ln:0.##}" : string.Empty)}"
                                : $"{entry.StarsText} ★"),
                        }
                    }
                }
            };

            bool previewPlaying = isPreviewPlaying(entry);
            var previewToggle = new PracticeHoverContainer(new Color4(0, 0, 0, 0.42f), new Color4(0, 0, 0, 0.65f), 8, true)
            {
                Width = 40,
                Height = 40,
                Action = () =>
                {
                    if (detailTab == LibraryDetailTab.MapPreview)
                        return;

                    togglePreview(entry);
                    buildDetail();
                }
            };
            previewToggle.Content.Add(PracticeText.Icon(previewPlaying ? FontAwesome.Solid.Pause : FontAwesome.Solid.Play, 13, Color4.White).With(i =>
            {
                i.Anchor = Anchor.Centre;
                i.Origin = Anchor.Centre;
            }));

            bool isFavourite = store.IsFavourite(entry);
            var favourite = new PracticeHoverContainer(new Color4(0, 0, 0, 0.42f), new Color4(0, 0, 0, 0.65f), 8, true)
            {
                Width = 40,
                Height = 40,
                Action = () =>
                {
                    store.ToggleFavourite(entry);
                    rebuildSidebar();
                    buildDetail();
                }
            };
            favourite.Content.Add(PracticeText.Icon(isFavourite ? FontAwesome.Solid.Star : FontAwesome.Solid.StarHalf, 14, Color4.White).With(i =>
            {
                i.Anchor = Anchor.Centre;
                i.Origin = Anchor.Centre;
            }));

            var play = new PracticeHoverContainer(PracticeTheme.Accent, new Color4(255, 255, 255, 255), 8)
            {
                Width = 118,
                Height = 42,
                Action = () =>
                {
                    StopPreview();
                    playBeatmap(entry.Beatmap);
                },
            };
            play.Content.Add(PracticeText.Icon(FontAwesome.Solid.Play, 11, PracticeTheme.AccentText).With(i =>
            {
                i.Anchor = Anchor.CentreLeft;
                i.Origin = Anchor.CentreLeft;
                i.Margin = new MarginPadding { Left = 18 };
            }));
            play.Content.Add(PracticeText.Create("Play", 13, PracticeTheme.AccentText, FontWeight.Bold).With(t =>
            {
                t.Anchor = Anchor.Centre;
                t.Origin = Anchor.Centre;
                t.Margin = new MarginPadding { Left = 14 };
            }));

            previewToggle.Anchor = Anchor.CentreRight;
            previewToggle.Origin = Anchor.CentreRight;
            previewToggle.Position = new Vector2(-182, 0);
            favourite.Anchor = Anchor.CentreRight;
            favourite.Origin = Anchor.CentreRight;
            favourite.Position = new Vector2(-130, 0);
            play.Anchor = Anchor.CentreRight;
            play.Origin = Anchor.CentreRight;

            header.AddRange(new Drawable[]
            {
                titleFlow,
                previewToggle,
                favourite,
                play,
            });

            return header;
        }

        private static Container createHeroPill(string text)
        {
            return new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 7,
                BorderThickness = 1,
                BorderColour = new Color4(255, 255, 255, 60),
                Padding = new MarginPadding { Horizontal = 9, Vertical = 5 },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = new Color4(0, 0, 0, 110),
                    },
                    PracticeText.Create(text, 10, Color4.White, FontWeight.Medium),
                }
            };
        }

        private Drawable buildDetailTabs(PracticeMapEntry entry)
        {
            var tabs = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 38,
            };

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(28, 0),
                Children = new Drawable[]
                {
                    createDetailTab("Overview", LibraryDetailTab.Overview),
                    createDetailTab("Chart Preview", LibraryDetailTab.MapPreview),
                    createDetailTab("Accuracy", LibraryDetailTab.Accuracy),
                    createDetailTab("Details", LibraryDetailTab.Details),
                }
            };

            var line = new Box
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Colour = PracticeTheme.BorderSoft,
            };

            tabs.AddRange(new Drawable[] { flow, line });
            return tabs;
        }

        private Drawable createDetailTab(string label, LibraryDetailTab tab)
        {
            bool active = detailTab == tab;

            var container = new OsuClickableContainer
            {
                AutoSizeAxes = Axes.X,
                Height = 38,
                Action = () =>
                {
                    if (tab == LibraryDetailTab.MapPreview)
                        StopPreview();
                    else if (selectedEntry != null && !isPreviewPlaying(selectedEntry))
                        startPreview(selectedEntry);

                    detailTab = tab;
                    buildDetail();
                },
            };

            container.Add(PracticeText.Create(label, 12, active ? PracticeTheme.TextPrimary : PracticeTheme.TextSecondary, active ? FontWeight.SemiBold : FontWeight.Medium).With(t =>
            {
                t.Anchor = Anchor.Centre;
                t.Origin = Anchor.Centre;
            }));

            if (active)
            {
                container.Add(new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Colour = PracticeTheme.Accent,
                });
            }

            return container;
        }

        private Drawable buildDetailBody(PracticeMapEntry entry)
        {
            var scroll = new OsuScrollContainer(Direction.Vertical)
            {
                RelativeSizeAxes = Axes.Both,
                ScrollbarVisible = false,
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 18),
                    Padding = new MarginPadding { Bottom = 14 },
                }
            };

            var content = (FillFlowContainer)scroll.Child;

            switch (detailTab)
            {
                case LibraryDetailTab.Overview:
                    content.Add(buildTechnicalPanel(entry));
                    content.Add(buildPatternCountsPanel(entry));
                    content.Add(buildMapPreviewPanel(entry, compact: false));
                    content.Add(buildAccuracyPanel(entry));
                    break;

                case LibraryDetailTab.MapPreview:
                    content.Add(new PracticeChartPreview(entry)
                    {
                        RelativeSizeAxes = Axes.X,
                    });
                    content.Add(buildPatternCountsPanel(entry));
                    content.Add(buildMapPreviewPanel(entry, compact: true));
                    break;

                case LibraryDetailTab.Accuracy:
                    content.Add(buildAccuracyPanel(entry));
                    content.Add(buildScoreHistoryPanel(entry));
                    break;

                case LibraryDetailTab.Details:
                    content.Add(buildDetailsPanel(entry));
                    break;
            }

            return scroll;
        }

        private Drawable buildTechnicalPanel(PracticeMapEntry entry)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var analysis = entry.Analysis;

            var titleRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 22,
                Children = new Drawable[]
                {
                    PracticeText.Create("MinaCalc Difficulty", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Create($"Etterna MinaCalc v{MinaCalcInterop.Version} · 93% score goal", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
                    }),
                }
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = new Drawable[] { titleRow },
            };

            if (analysis == null)
            {
                root.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 120,
                    Children = new Drawable[]
                    {
                        PracticeText.Icon(entry.AnalysisUnavailable ? FontAwesome.Solid.InfoCircle : FontAwesome.Solid.Spinner, 20, PracticeTheme.TextMuted).With(i =>
                        {
                            i.Anchor = Anchor.Centre;
                            i.Origin = Anchor.Centre;
                        }),
                        PracticeText.Create(entry.AnalysisUnavailable ? "This beatmap has no playable notes to analyse." : "Running MinaCalc...", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                        {
                            t.Anchor = Anchor.Centre;
                            t.Origin = Anchor.Centre;
                            t.Position = new Vector2(0, 30);
                        }),
                    }
                });
            }
            else if (analysis.MinaCalc == null)
            {
                root.Add(PracticeText.Create("MinaCalc native library unavailable or this chart could not be calculated.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                var mina = analysis.MinaCalc;
                double maxValue = Math.Max(1, mina.Values.Max());

                var left = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.5f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                };

                foreach (var (name, value) in mina.AsList())
                    left.Add(new PracticeMeterRow(name, value, maxValue, PracticeTheme.Num(value, "0.##")));

                var right = new FillFlowContainer
                {
                    RelativePositionAxes = Axes.X,
                    RelativeSizeAxes = Axes.X,
                    Position = new Vector2(0.54f, 0),
                    Width = 0.46f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                };

                right.Add(createMetricPair("BPM", PracticeTheme.Num(entry.Bpm, "0.##"), "NPS (Avg)", PracticeTheme.Num(analysis.AverageNps)));
                right.Add(createMetricPair("NPS (Peak)", PracticeTheme.Num(analysis.PeakNps), "NPS (Sustained)", PracticeTheme.Num(analysis.SustainedNps)));
                right.Add(createMetricPair("Chord Ratio", $"{analysis.ChordRatio * 100:0}%", "LN Coverage", $"{analysis.LnCoverageRatio * 100:0}%"));
                right.Add(createMetricPair("Max Jack", $"{analysis.MaxJackRun}x", "Hand Balance", $"{analysis.HandBalance * 100:0}%"));
                right.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 5),
                    Margin = new MarginPadding { Top = 6 },
                    Children = new Drawable[]
                    {
                        PracticeText.SectionLabel("Dominant MinaCalc Skillset"),
                        createPill($"{mina.DominantSkillset} ({mina.Overall:0.##} overall)", true),
                    }
                });

                var body = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 356,
                    Children = new Drawable[]
                    {
                        left,
                        right,
                    }
                };

                root.Add(body);
            }

            panel.Add(root);
            return panel;
        }

        private Container createMetricPair(string label1, string value1, string label2, string value2)
        {
            var row = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 56,
            };

            var first = createMetric(label1, value1);
            first.Anchor = Anchor.TopLeft;
            first.Origin = Anchor.TopLeft;
            first.Width = 0.48f;

            var second = createMetric(label2, value2);
            second.Anchor = Anchor.TopRight;
            second.Origin = Anchor.TopRight;
            second.Width = 0.48f;

            row.AddRange(new Drawable[] { first, second });
            return row;
        }

        private Container createMetric(string label, string value)
        {
            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 54,
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.TopLeft;
                        t.Origin = Anchor.TopLeft;
                    }),
                    PracticeText.Create(value, 19, PracticeTheme.TextPrimary, FontWeight.Bold).With(t =>
                    {
                        t.Anchor = Anchor.BottomLeft;
                        t.Origin = Anchor.BottomLeft;
                    }),
                }
            };
        }

        private Drawable buildPatternCountsPanel(PracticeMapEntry entry)
        {
            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
            };

            var titleRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 22,
                Children = new Drawable[]
                {
                    PracticeText.Create("Pattern Counts", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Create("Runs = continuous pattern occurrences · % = note share of family", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
                    }),
                }
            };

            root.Add(titleRow);

            var analysis = entry.Analysis;

            if (analysis == null)
            {
                root.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 58,
                    Child = PracticeText.Create(entry.AnalysisUnavailable ? "This beatmap has no playable notes to count." : "Counting notes and patterns...", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    })
                });

                panel.Add(root);
                return panel;
            }

            var tiles = new (string title, int value, string subtitle)[]
            {
                ("Rice", analysis.TapNoteCount, "tap notes"),
                ("Hands", analysis.HandChordCount, "3-note chords"),
                ("Holds", analysis.HoldNoteCount, "hold notes (LN)"),
                ("Long Notes", analysis.LongHoldNoteCount, "holds ≥ 500 ms"),
                ("Streams", analysis.StreamFamilyRunCount, "stream pattern runs"),
                ("Jumps", analysis.JumpChordCount, "2-note chords"),
                ("Quads", analysis.QuadChordCount, "4+ note chords"),
            };

            var tileRows = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
            };

            for (int row = 0; row < 2; row++)
            {
                var rowContainer = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 68,
                };

                for (int col = 0; col < 4; col++)
                {
                    var tile = tiles[row * 4 + col];

                    var tilePanel = new PracticePanel(8, PracticeTheme.SurfaceRaised, border: false)
                    {
                        RelativePositionAxes = Axes.X,
                        RelativeSizeAxes = Axes.X,
                        Position = new Vector2(col * 0.253f, 0),
                        Width = 0.241f,
                        Height = 68,
                        Padding = new MarginPadding { Horizontal = 10, Vertical = 7 },
                    };

                    tilePanel.Add(new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 0),
                        Children = new Drawable[]
                        {
                            PracticeText.Create(tile.value.ToString("N0"), 21, PracticeTheme.TextPrimary, FontWeight.Bold),
                            PracticeText.Create(tile.title, 10, PracticeTheme.TextSecondary, FontWeight.SemiBold),
                            PracticeText.Create(tile.subtitle, 9, PracticeTheme.TextMuted, FontWeight.Regular),
                        }
                    });

                    rowContainer.Add(tilePanel);
                }

                tileRows.Add(rowContainer);
            }

            root.Add(tileRows);

            string scoreText(string name)
            {
                return analysis.PatternScores.TryGetValue(name, out double score) ? $"{score:0}%" : "0%";
            }

            static string runText(int runs, string score) => $"{runs} run{(runs == 1 ? string.Empty : "s")} · {score}";

            var breakdownItems = new (string label, string value)[]
            {
                ("Pure Streams", runText(analysis.PureStreamRunCount, scoreText("Streams"))),
                ("Jumpstreams (stream + jumps)", runText(analysis.JumpstreamRunCount, scoreText("Jumpstreams"))),
                ("Handstreams (stream + hands)", runText(analysis.HandstreamRunCount, scoreText("Handstreams"))),
                ("Jump Patterns (isolated jumps)", runText(analysis.JumpPatternRunCount, scoreText("Jumps"))),
                ("Hand Patterns (isolated hands)", runText(analysis.HandPatternRunCount, scoreText("Hands"))),
                ("Chordjacks", runText(analysis.ChordjackRunCount, scoreText("Chordjacks"))),
                ("Trills", runText(analysis.TrillRunCount, scoreText("Trills"))),
                ("Rolls / Staircases", runText(analysis.RollRunCount, scoreText("Rolls"))),
                ("Jacks / Minijacks", runText(analysis.JackRunCount, scoreText("Jacks"))),
                ("Technical / Dumpstream", runText(analysis.TechnicalRunCount, scoreText("Technical"))),
                ("Hold Rows", $"{analysis.HoldRowCount} row{(analysis.HoldRowCount == 1 ? string.Empty : "s")}"),
            };

            var breakdownLabel = PracticeText.SectionLabel("Pattern Breakdown");
            root.Add(breakdownLabel);

            int rowCount = (breakdownItems.Length + 1) / 2;
            var breakdown = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = rowCount * 27,
            };

            var leftColumn = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                Width = 0.48f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };

            var rightColumn = new FillFlowContainer
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.X,
                Position = new Vector2(0.52f, 0),
                Width = 0.48f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
            };

            for (int i = 0; i < breakdownItems.Length; i++)
            {
                var item = breakdownItems[i];

                var row = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 23,
                    Children = new Drawable[]
                    {
                        PracticeText.Create(item.label, 10.5f, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                        {
                            t.Anchor = Anchor.CentreLeft;
                            t.Origin = Anchor.CentreLeft;
                        }),
                        PracticeText.Create(item.value, 10.5f, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                        {
                            t.Anchor = Anchor.CentreRight;
                            t.Origin = Anchor.CentreRight;
                        }),
                    }
                };

                if (i < rowCount)
                    leftColumn.Add(row);
                else
                    rightColumn.Add(row);
            }

            breakdown.AddRange(new Drawable[] { leftColumn, rightColumn });
            root.Add(breakdown);

            var whyPanel = new PracticePanel(8, PracticeTheme.SurfaceRaised, border: false)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 10, Vertical = 8 },
            };

            var whyFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    PracticeText.Create("MinaCalc summary", 10.5f, PracticeTheme.Accent, FontWeight.SemiBold),
                }
            };

            var whyText = new OsuTextFlowContainer(t =>
            {
                t.Colour = PracticeTheme.TextSecondary;
                t.Font = OsuFont.GetFont(size: 10, weight: FontWeight.Regular);
            })
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            };

            whyText.AddText(buildMinaSummary(analysis));
            whyFlow.Add(whyText);

            Guid entryId = entry.Beatmap.ID;
            var aiConfig = PracticeAICoach.Load(storage);
            bool aiReady = aiConfig.Enabled && aiConfig.IsConfigured;
            bool aiPending = aiPatternPending.Contains(entryId);
            aiPatternExplanations.TryGetValue(entryId, out string? aiExplanation);

            var aiRow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Margin = new MarginPadding { Top = 2 },
                Children = new Drawable[]
                {
                    new PracticeButton(aiPending ? "AI thinking..." : (aiReady ? "Explain with AI" : "Set up AI Coach"), () =>
                    {
                        if (aiPending)
                            return;

                        var activeConfig = PracticeAICoach.Load(storage);

                        if (!activeConfig.Enabled || !activeConfig.IsConfigured)
                        {
                            aiPatternExplanations[entryId] = "AI Coach is not enabled. Open Settings → AI Coach, enable it and enter an OpenAI-compatible endpoint (for example Ollama at http://localhost:11434/v1/chat/completions or OpenAI at https://api.openai.com/v1/chat/completions).";
                            Scheduler.Add(buildDetail);
                            return;
                        }

                        aiPatternPending.Add(entryId);
                        Scheduler.Add(buildDetail);

                        string systemPrompt = "You are the AI pattern analyst inside Renma, an osu!mania/VSRG practice client. "
                                              + "Explain pattern breakdowns conservatively, concisely (2-4 short sentences), and only use the supplied statistics. "
                                              + "Remember: a run is one continuous occurrence of a pattern in consecutive rows; stream-family runs are not the same as note counts; "
                                              + "jumpstreams = stream + jumps, handstreams = stream + hands, isolated jumps/hands are separate chord patterns; rice = tap notes; long notes = hold notes.";

                        string userPrompt = $"Map: {entry.Title} [{entry.DifficultyName}] by {entry.Creator}, {entry.KeyCount}K, {entry.Bpm:0} BPM.\n"
                                            + $"MinaCalc: {buildMinaSummary(analysis)}\n"
                                            + $"Pattern scores: {string.Join(", ", analysis.PatternScores.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value:0}%"))}.\n"
                                            + $"Counts: rice {analysis.TapNoteCount}; jumps {analysis.JumpChordCount}; hands {analysis.HandChordCount}; quads {analysis.QuadChordCount}; holds {analysis.HoldNoteCount}; long notes >=500ms {analysis.LongHoldNoteCount}; hold rows {analysis.HoldRowCount}.\n"
                                            + $"Runs: pure streams {analysis.PureStreamRunCount}; jumpstreams {analysis.JumpstreamRunCount}; handstreams {analysis.HandstreamRunCount}; jump patterns {analysis.JumpPatternRunCount}; hand patterns {analysis.HandPatternRunCount}; chordjacks {analysis.ChordjackRunCount}; trills {analysis.TrillRunCount}; rolls {analysis.RollRunCount}; jacks {analysis.JackRunCount}; technical {analysis.TechnicalRunCount}.\n"
                                            + $"Metrics: avg NPS {analysis.AverageNps:0.0}; peak {analysis.PeakNps:0.0}; sustained {analysis.SustainedNps:0.0}; chord ratio {analysis.ChordRatio * 100:0}%; LN coverage {analysis.LnCoverageRatio * 100:0}%; technical share {analysis.TechnicalRatio * 100:0}%; snap complexity {analysis.SnapComplexity * 100:0}%; irregular snap intervals {analysis.IrregularSnapRatio * 100:0}%; hybrid LN {analysis.HybridRatio * 100:0}%.\n"
                                            + $"Tags: {string.Join(", ", analysis.PatternTags)}.\n"
                                            + "Use MinaCalc values and counts as the authoritative difficulty breakdown; avoid claiming heuristic pattern percentages are exact.\n\n"
                                            + "Question: explain why this map is classified this way, especially whether it has jump gameplay, technical rhythm, or long notes. Do not invent data.";

                        _ = Task.Run(async () =>
                        {
                            string answer;

                            try
                            {
                                answer = await PracticeAICoach.AskAsync(activeConfig, systemPrompt, userPrompt);
                            }
                            catch (Exception ex)
                            {
                                answer = $"AI provider unavailable: {ex.Message} The local rule-based explanation above is still valid.";
                            }

                            try
                            {
                                Scheduler.Add(() =>
                                {
                                    aiPatternPending.Remove(entryId);
                                    aiPatternExplanations[entryId] = answer;

                                    if (IsLoaded && selectedEntry == entry)
                                        buildDetail();
                                });
                            }
                            catch
                            {
                                // Library view was disposed while waiting for the AI response.
                            }
                        });
                    }, 28, 8),
                }
            };

            whyFlow.Add(aiRow);

            if (aiPending)
            {
                whyFlow.Add(PracticeText.Create("AI Coach is analysing this pattern breakdown...", 10, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else if (!string.IsNullOrWhiteSpace(aiExplanation))
            {
                whyFlow.Add(PracticeText.Create("AI Coach", 10, PracticeTheme.Accent, FontWeight.SemiBold));

                var aiTextFlow = new OsuTextFlowContainer(t =>
                {
                    t.Colour = PracticeTheme.TextSecondary;
                    t.Font = OsuFont.GetFont(size: 10, weight: FontWeight.Regular);
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                };

                aiTextFlow.AddText(aiExplanation!);
                whyFlow.Add(aiTextFlow);
            }

            whyPanel.Add(whyFlow);
            root.Add(whyPanel);

            root.Add(PracticeText.Create("A run is one continuous occurrence of a pattern in consecutive rows (e.g. 12 stream rows = 1 run). Holds = all LN objects; Long Notes = holds ≥ 500 ms; Streams sums stream-family runs.", 9, PracticeTheme.TextMuted, FontWeight.Regular));

            panel.Add(root);
            return panel;
        }

        private static string buildMinaSummary(MapAnalysis a)
        {
            var mina = a.MinaCalc;

            if (mina == null)
                return $"MinaCalc is unavailable. Counts: {a.TapNoteCount} rice, {a.HoldNoteCount} holds, {a.HandChordCount} hands, {a.JumpChordCount} jumps.";

            var scores = mina.AsList()
                             .Where(p => p.name != "Overall")
                             .OrderByDescending(p => p.value)
                             .Take(3)
                             .Select(p => $"{p.name} {p.value:0.##}");

            return $"MinaCalc overall {mina.Overall:0.##} at 93% score goal. Top skillsets: {string.Join(", ", scores)}. "
                   + $"Counts: {a.TapNoteCount} rice, {a.HoldNoteCount} holds ({a.LongHoldNoteCount} long notes >=500 ms), {a.HandChordCount} hands, {a.JumpChordCount} jumps, {a.StreamFamilyRunCount} stream runs.";
        }

        private static string buildPatternExplanation(MapAnalysis a)
        {
            string dominant = a.DominantSkillset;
            double score = a.PatternScores.TryGetValue(dominant, out double value) ? value : 0;

            switch (dominant)
            {
                case "Technical":
                    string technical = $"Technical is dominant ({score:0}% of the profile). {a.TechnicalRatio * 100:0}% of notes were in dense single-note rows with irregular timing or mixed snaps; snap complexity is {a.SnapComplexity * 100:0}% with {a.IrregularSnapRatio * 100:0}% off-grid intervals.";
                    if (a.TechnicalRunCount == 0 && a.TechnicalRatio > 0)
                        technical += " The technical share comes mostly from rhythm complexity rather than long technical runs.";
                    if (a.JumpChordCount > 0)
                        technical += $" {a.JumpChordCount} jump chords exist, but they are counted in Jump Patterns/Jumpstreams instead of Technical when they are regular chords.";

                    return technical;

                case "Jumps":
                    return $"Jumps is dominant ({score:0}%): {a.JumpChordCount} two-note jump chords ({a.JumpPatternRunCount} jump runs) act as standalone or syncopated chords outside continuous stream-speed rows. Jumps embedded in a continuous stream cadence are counted as Jumpstreams instead.";

                case "Hands":
                    return $"Hands is dominant ({score:0}%): {a.HandChordCount} three-note hand chords ({a.HandPatternRunCount} hand runs) appear outside continuous handstream rhythm. Dense continuous hands + streams are counted as Handstreams.";

                case "Jumpstreams":
                    return $"Jumpstreams is dominant ({score:0}%): {a.JumpstreamRunCount} continuous jumpstream runs combine single-note stream cadence with {a.JumpChordCount} jump chords; {a.JumpstreamRatio * 100:0}% of notes are in jumpstream rows.";

                case "Handstreams":
                    return $"Handstreams is dominant ({score:0}%): {a.HandstreamRunCount} continuous handstream runs mix hands and streams; {a.HandstreamRatio * 100:0}% of notes are in handstream rows.";

                case "Streams":
                    return $"Streams is dominant ({score:0}%): {a.PureStreamRunCount} pure single-note stream runs drive the chart at consistent row spacing; trills, rolls and jacks inside streams are counted separately.";

                case "Trills":
                    return $"Trills is dominant ({score:0}%): {a.TrillRunCount} alternating two-column trill runs; {a.TrillRatio * 100:0}% of notes belong to trill patterns.";

                case "Rolls":
                    return $"Rolls is dominant ({score:0}%): {a.RollRunCount} roll/staircase runs move consistently through consecutive columns.";

                case "Jacks":
                    return $"Jacks is dominant ({score:0}%): {a.JackRunCount} repeated-column jack runs, longest streak {a.MaxJackRun}x.";

                case "Chordjacks":
                    return $"Chordjacks is dominant ({score:0}%): {a.ChordjackRunCount} repeated-chord runs with heavy column overlap between consecutive chords.";

                case "Long Notes":
                    string ln = $"Long Notes is dominant ({score:0}%): {a.HoldNoteCount} hold notes cover {a.LnCoverageRatio * 100:0}% of the chart; {a.LongHoldNoteCount} last at least 500 ms and {a.HybridRatio * 100:0}% of taps occur while holding an LN.";
                    if (a.JumpChordCount + a.HandChordCount > 0)
                        ln += $" {a.JumpChordCount + a.HandChordCount} chord rows (jumps/hands) are also present in the pattern mix.";

                    return ln;

                default:
                    return $"{dominant} is the largest pattern family in this chart ({score:0}% of the profile). Use the counts and run breakdown above to see how notes were classified.";
            }
        }

        private Drawable buildMapPreviewPanel(PracticeMapEntry entry, bool compact)
        {
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
            };

            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };
            panel.Add(content);

            var analysis = entry.Analysis;

            var titleRow = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 20,
                Children = new Drawable[]
                {
                    PracticeText.Create("Note Density", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Icon(FontAwesome.Solid.InfoCircle, 11, PracticeTheme.TextMuted).With(i =>
                    {
                        i.Anchor = Anchor.CentreLeft;
                        i.Origin = Anchor.CentreLeft;
                        i.Position = new Vector2(102, 0);
                    }),
                }
            };
            content.Add(titleRow);

            var timeline = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = compact ? 86 : 64,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.SurfaceRaised,
                    },
                }
            };

            if (analysis != null && analysis.Timeline.Length > 0)
            {
                timeline.Add(new PracticeBarGraph(analysis.Timeline.Select(v => (float)v))
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = PracticeTheme.WithAlpha(Color4.White, 0.55f),
                    MaxValue = 1,
                });
            }

            content.Add(timeline);

            content.Add(PracticeText.Create("Density overview", 10, PracticeTheme.TextMuted, FontWeight.Regular));

            return panel;
        }

        private Drawable buildAccuracyPanel(PracticeMapEntry entry)
        {
            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    PracticeText.Create("Accuracy History", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            };

            if (entry.Scores.Count == 0)
            {
                root.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 96,
                    Child = PracticeText.Create("No local scores yet. Play this map to start tracking accuracy.", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    })
                });
            }
            else
            {
                var ordered = entry.Scores.OrderBy(s => s.Date).ToList();
                var recent = ordered.TakeLast(12).ToList();

                var chartContainer = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.58f,
                    Height = 116,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.X,
                            Height = 1,
                            Colour = PracticeTheme.BorderSoft,
                        },
                        new PracticeLineGraph(recent.Select(s => (float)(s.Accuracy * 100)), Math.Max(0, (float)(ordered.Min(s => s.Accuracy) * 100) - 4), 100)
                        {
                            RelativeSizeAxes = Axes.Both,
                            LineColour = PracticeTheme.TextPrimary,
                        },
                        PracticeText.Create("100%", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                        {
                            t.Anchor = Anchor.TopLeft;
                            t.Origin = Anchor.TopLeft;
                            t.Position = new Vector2(4, 0);
                        }),
                    }
                };

                var stats = new FillFlowContainer
                {
                    RelativePositionAxes = Axes.X,
                    RelativeSizeAxes = Axes.X,
                    Position = new Vector2(0.62f, 0),
                    Width = 0.38f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                    Children = new Drawable[]
                    {
                        createMiniStat("Best Acc", $"{PracticeTheme.Num(entry.BestAccuracy * 100, "0.00")}%"),
                        createMiniStat("Last Play", $"{PracticeTheme.Num(entry.Scores.OrderByDescending(s => s.Date).First().Accuracy * 100, "0.00")}%"),
                        createMiniStat("UR", entry.UnstableRate != null ? $"±{PracticeTheme.Num(entry.UnstableRate.Value)}" : "—"),
                        createMiniStat("Plays", entry.PlayCount.ToString()),
                    }
                };

                root.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 122,
                    Children = new Drawable[] { chartContainer, stats }
                });
            }

            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };
            panel.Add(root);
            return panel;
        }

        private Drawable createMiniStat(string label, string value)
        {
            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 24,
                Children = new Drawable[]
                {
                    PracticeText.Create(label, 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Create(value, 13, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
                    }),
                }
            };
        }

        private Drawable buildScoreHistoryPanel(PracticeMapEntry entry)
        {
            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    PracticeText.Create("Recent local scores", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold),
                }
            };

            if (entry.Scores.Count == 0)
            {
                root.Add(PracticeText.Create("Nothing here yet.", 11, PracticeTheme.TextMuted, FontWeight.Regular));
            }
            else
            {
                foreach (var score in entry.Scores.OrderByDescending(s => s.Date).Take(8))
                {
                    root.Add(new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 30,
                        Children = new Drawable[]
                        {
                            PracticeText.Create(score.Date.ToLocalTime().ToString("MMM d, HH:mm"), 11, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                            {
                                t.Anchor = Anchor.CentreLeft;
                                t.Origin = Anchor.CentreLeft;
                            }),
                            PracticeText.Create($"{PracticeTheme.Num(score.Accuracy * 100, "0.00")}%  ·  {score.MaxCombo}x  ·  {score.Rank}", 11, PracticeTheme.TextPrimary, FontWeight.Medium).With(t =>
                            {
                                t.Anchor = Anchor.CentreRight;
                                t.Origin = Anchor.CentreRight;
                            }),
                        }
                    });
                }
            }

            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };
            panel.Add(root);
            return panel;
        }

        private Drawable buildDetailsPanel(PracticeMapEntry entry)
        {
            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
                Children = new Drawable[]
                {
                    PracticeText.Create("Beatmap Details", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.Margin = new MarginPadding { Bottom = 6 }),
                    new PracticeInfoRow("Title", entry.Title),
                    new PracticeInfoRow("Artist", entry.Artist),
                    new PracticeInfoRow("Mapper", entry.Creator),
                    new PracticeInfoRow("Difficulty", entry.DifficultyName),
                    new PracticeInfoRow("Key Mode", entry.KeyModeLabel),
                    new PracticeInfoRow("MinaCalc Overall", entry.Analysis?.MinaCalc != null ? $"{entry.Analysis.MinaCalc.Overall:0.##} MSD" : "Analysing..."),
                new PracticeInfoRow("LN (Renma MinaCalc)", entry.Analysis?.MinaCalc != null && entry.Analysis.MinaCalc.Ln > 0 ? $"{entry.Analysis.MinaCalc.Ln:0.##} LN" : "—"),
                new PracticeInfoRow("Star Rating (legacy)", entry.StarsText),
                    new PracticeInfoRow("BPM", entry.BpmText),
                    new PracticeInfoRow("Length", entry.LengthText),
                    new PracticeInfoRow("Beatmap ID", entry.Beatmap.OnlineID > 0 ? entry.Beatmap.OnlineID.ToString() : "Local"),
                    new PracticeInfoRow("BeatmapSet ID", entry.Set.OnlineID > 0 ? entry.Set.OnlineID.ToString() : "Local"),
                    new PracticeInfoRow("Source", string.IsNullOrWhiteSpace(entry.Beatmap.Metadata.Source) ? "—" : entry.Beatmap.Metadata.Source),
                }
            };

            if (!string.IsNullOrWhiteSpace(entry.Beatmap.Metadata.Tags))
            {
                root.Add(PracticeText.Create("Tags", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t => t.Margin = new MarginPadding { Top = 10, Bottom = 2 }));
                root.Add(PracticeText.Create(entry.Beatmap.Metadata.Tags, 11, PracticeTheme.TextSecondary, FontWeight.Regular));
            }

            var panel = new PracticePanel(10, PracticeTheme.Surface)
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 14 },
            };
            panel.Add(root);
            return panel;
        }

        private static Container createPill(string text, bool filled = false)
        {
            return new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 7,
                BorderThickness = filled ? 0 : 1,
                BorderColour = PracticeTheme.Border,
                Padding = new MarginPadding { Horizontal = 9, Vertical = 5 },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = filled ? PracticeTheme.SurfaceRaised : PracticeTheme.Surface,
                    },
                    PracticeText.Create(text, 10, filled ? PracticeTheme.TextPrimary : PracticeTheme.TextSecondary, FontWeight.Medium),
                }
            };
        }
    }

    internal partial class PracticeMapRow : OsuClickableContainer
    {
        private readonly Box background;
        private readonly PracticeMapEntry entry;
        private readonly OsuSpriteText starText;
        private readonly FillFlowContainer tagsFlow;
        private bool selected;

        public PracticeMapRow(PracticeMapEntry entry, Action onClick)
        {
            this.entry = entry;

            RelativeSizeAxes = Axes.X;
            Height = 78;
            Action = onClick;

            Masking = true;
            CornerRadius = 9;
            BorderThickness = 1;
            BorderColour = PracticeTheme.BorderSoft;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = Color4.Transparent,
            });

            var textFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(14, 0),
                RelativeSizeAxes = Axes.X,
                Width = 0.66f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(entry.Title, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.MaxWidth = 200),
                    PracticeText.Truncating($"{entry.Artist}  /  {entry.Creator}", 10, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => t.MaxWidth = 220),
                    tagsFlow = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(5, 0),
                        Margin = new MarginPadding { Top = 3 },
                    }
                }
            };

            starText = PracticeText.Create(entry.Analysis?.MinaCalc != null ? $"{entry.Analysis.MinaCalc.Overall:0.##}" : entry.StarsText, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold);

            starText.Anchor = Anchor.TopRight;
            starText.Origin = Anchor.TopRight;
            starText.Position = new Vector2(-34, 14);

            var starIcon = PracticeText.Icon(FontAwesome.Solid.Magic, 10, PracticeTheme.TextPrimary);
            starIcon.Anchor = Anchor.TopRight;
            starIcon.Origin = Anchor.TopRight;
            starIcon.Position = new Vector2(-12, 18);

            var meta = PracticeText.Create($"{entry.KeyModeLabel}  ·  {entry.BpmText} BPM  ·  {entry.LengthText}", 10, PracticeTheme.TextSecondary, FontWeight.Regular);
            meta.Anchor = Anchor.BottomRight;
            meta.Origin = Anchor.BottomRight;
            meta.Position = new Vector2(-12, -14);

            AddRange(new Drawable[] { textFlow, starText, starIcon, meta });

            updateTags();
        }

        public void UpdateStars(double stars)
        {
            starText.Text = entry.Analysis?.MinaCalc != null ? $"{entry.Analysis.MinaCalc.Overall:0.##}" : $"{stars:0.##}";
        }

        public void UpdateMina()
        {
            if (entry.Analysis?.MinaCalc != null)
                starText.Text = $"{entry.Analysis.MinaCalc.Overall:0.##}";
            updateTags();
        }

        public void UpdateTags()
        {
            updateTags();
        }

        private void updateTags()
        {
            tagsFlow.Clear();

            if (entry.Analysis != null)
            {
                if (entry.Analysis.MinaCalc != null)
                    tagsFlow.Add(createTag($"MSD {entry.Analysis.MinaCalc.Overall:0.##}"));

                tagsFlow.Add(createTag(entry.Analysis.DominantPattern));

                string? secondary = entry.Analysis.PatternTags.FirstOrDefault(t => t != entry.Analysis.DominantPattern);

                if (secondary == null)
                {
                    secondary = entry.Analysis.PatternScores
                                     .Where(pair => pair.Key != entry.Analysis.DominantPattern && pair.Value >= 10)
                                     .OrderByDescending(pair => pair.Value)
                                     .Select(pair => pair.Key)
                                     .FirstOrDefault();
                }

                if (secondary != null)
                    tagsFlow.Add(createTag(secondary));
            }
            else
            {
                tagsFlow.Add(createTag(entry.DifficultyName));
                tagsFlow.Add(createTag(entry.KeyModeLabel));
            }
        }

        private static Container createTag(string text)
        {
            return new Container
            {
                AutoSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.SurfaceRaised,
                    },
                    PracticeText.Create(text, 9, PracticeTheme.TextSecondary, FontWeight.Medium).With(t =>
                    {
                        t.Margin = new MarginPadding { Horizontal = 8, Vertical = 4 };
                    })
                }
            };
        }

        public void SetSelected(bool value)
        {
            if (selected == value)
                return;

            selected = value;
            background.FadeColour(selected ? PracticeTheme.SurfaceRaised : Color4.Transparent, 120, Easing.OutQuint);
            BorderColour = selected ? PracticeTheme.Accent : PracticeTheme.BorderSoft;
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (!selected)
                background.FadeColour(PracticeTheme.Surface, 100, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            if (!selected)
                background.FadeColour(Color4.Transparent, 100, Easing.OutQuint);
            base.OnHoverLost(e);
        }
    }
}
