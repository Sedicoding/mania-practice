using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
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

        private LibrarySortMode sortMode = LibrarySortMode.StarsDescending;
        private LibraryDetailTab detailTab = LibraryDetailTab.Overview;

        private PracticeMapEntry? selectedEntry;
        private readonly Dictionary<PracticeMapEntry, PracticeMapRow> visibleRows = new Dictionary<PracticeMapEntry, PracticeMapRow>();

        private List<PracticeMapEntry> filtered = new List<PracticeMapEntry>();
        private bool skillsetsExpanded = true;
        private bool myCollectionsExpanded = true;

        private int starRangeIndex;
        private int keyModeIndex;
        private int lastSkillRefreshCount = -1;

        private static readonly string[] skillsets =
        {
            "Jumpstreams",
            "Streams",
            "Jacks",
            "Trills",
            "Handstreams",
            "Long Notes",
        };

        private static readonly (string label, double? min, double? max)[] starRanges =
        {
            ("Stars: Any", null, null),
            ("Stars: 2.0 – 3.0", 2.0, 3.0),
            ("Stars: 3.0 – 4.0", 3.0, 4.0),
            ("Stars: 4.0 – 5.0", 4.0, 5.0),
            ("Stars: 5.0+", 5.0, null),
            ("Stars: < 2.0", null, 2.0),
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

        protected override void LoadComplete()
        {
            base.LoadComplete();
            buildLayout();
            rebuildSidebar();
            refreshList();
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
                Width = 0.36f,
                Padding = new MarginPadding { Left = 16, Top = 14, Bottom = 12 },
            };

            detailColumn = new Container
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.Both,
                Position = new Vector2(0.36f, 0),
                Width = 0.64f,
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
            };
            AddInternal(overlayLayer);
        }

        private void buildListColumn()
        {
            keymodeButton = new PracticeChip("Keymode", () => cycleKeyMode(), FontAwesome.Solid.ChevronDown);
            skillsetChip = new PracticeChip("Skillset", () => cycleSkillset(), FontAwesome.Solid.ChevronDown);
            dominantChip = new PracticeChip("Dominant", () => toggleDominant(), FontAwesome.Solid.ChevronDown);
            starsChip = new PracticeChip("Stars: Any", () => cycleStars(), FontAwesome.Solid.ChevronDown);
            moreChip = new PracticeChip("More Filters", () => cyclePlayedFilter(), FontAwesome.Solid.SlidersH);

            searchBox = new PracticeSearchBox
            {
                RelativeSizeAxes = Axes.X,
                Width = 0.76f,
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
                Spacing = new Vector2(6, 0),
                Children = new Drawable[]
                {
                    skillsetChip,
                    dominantChip,
                    starsChip,
                    moreChip,
                }
            };

            sortButton = new PracticeLinkButton("Sort by: Star Rating", () => cycleSort(), 11, PracticeTheme.TextSecondary, PracticeTheme.TextPrimary, FontAwesome.Solid.ChevronDown);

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

            var scroll = new OsuScrollContainer(Direction.Vertical)
            {
                RelativeSizeAxes = Axes.Both,
                ScrollbarVisible = false,
                Padding = new MarginPadding { Top = 152, Bottom = 4 },
                Child = listContent = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                }
            };

            listColumn.AddRange(new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 142,
                    Child = controls,
                },
                scroll,
            });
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

            sidebarFlow.Add(createCollapsibleHeader("Skillsets", skillsetsExpanded, () =>
            {
                skillsetsExpanded = !skillsetsExpanded;
                rebuildSidebar();
            }));

            if (skillsetsExpanded)
            {
                foreach (string skillset in skillsets)
                {
                    string captured = skillset;
                    int count = store.Entries.Count(e => e.Analysis?.DominantSkillset == captured);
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

        private void showNewCollectionDialog()
        {
            overlayLayer.Clear();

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
                    new PracticeButton("Cancel", () => overlayLayer.Clear(), 34, 8),
                    new PracticeButton("Create", () =>
                    {
                        store.CreateCollection(nameBox.Current.Value);
                        overlayLayer.Clear();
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
                entries = entries.Where(e => e.Stars >= minStars.Value);
            if (maxStars != null)
                entries = entries.Where(e => e.Stars >= 0 && e.Stars < maxStars.Value);
            if (playedOnly != null)
                entries = playedOnly == true ? entries.Where(e => e.PlayCount > 0) : entries.Where(e => e.PlayCount == 0);

            if (filterBySkillset && (!string.IsNullOrEmpty(selectedSkillset) || dominantOnly))
            {
                string target = selectedSkillset ?? "Balanced";
                entries = entries.Where(e => e.Analysis != null && e.Analysis.DominantSkillset == target);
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

            if (!string.IsNullOrEmpty(selectedSkillset) || dominantOnly)
                ensureSkillAnalyses();
        }

        private void ensureSkillAnalyses()
        {
            var candidates = baseSectionEntries().ToList();

            int missing = 0;
            foreach (var entry in candidates)
            {
                if (entry.Analysis == null && !entry.AnalysisUnavailable)
                {
                    missing++;
                    var captured = entry;
                    store.RequestAnalysis(captured, _ => Scheduler.Add(() =>
                    {
                        if (!IsLoaded)
                            return;

                        int analyzed = store.Entries.Count(e => e.Analysis != null);
                        if (analyzed != lastSkillRefreshCount && (!string.IsNullOrEmpty(selectedSkillset) || dominantOnly))
                        {
                            lastSkillRefreshCount = analyzed;
                            filtered = computeFiltered(true);
                            renderList();
                            updateChipLabels();
                        }
                    }));
                }
            }
        }

        private void sortEntries(List<PracticeMapEntry> list)
        {
            switch (sortMode)
            {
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
                skillsetChip.Text = selectedSkillset == null ? "Skillset" : selectedSkillset;
            if (dominantChip != null)
                dominantChip.Text = dominantOnly ? "Dominant only" : "Dominant";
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

                buildDetail();
                return;
            }

            if (selectedEntry == null || !filtered.Contains(selectedEntry))
                selectedEntry = filtered.First();

            foreach (var entry in filtered)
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

            buildDetail();
        }

        private void selectEntry(PracticeMapEntry entry)
        {
            if (selectedEntry == entry)
                return;

            selectedEntry = entry;
            foreach (var pair in visibleRows)
                pair.Value.SetSelected(pair.Key == entry);

            detailTab = LibraryDetailTab.Overview;
            buildDetail();
        }

        private void buildDetail()
        {
            if (detailHost == null)
                return;

            detailHost.Clear();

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

            var root = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = new Drawable[]
                {
                    buildDetailHeader(entry),
                    buildDetailTabs(entry),
                    buildDetailBody(entry),
                }
            };

            detailHost.Add(root);
        }

        private Drawable buildDetailHeader(PracticeMapEntry entry)
        {
            var header = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 92,
            };

            var art = new PracticeAlbumArt(86, entry.Title);
            art.Anchor = Anchor.CentreLeft;
            art.Origin = Anchor.CentreLeft;

            var titleFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(102, 0),
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 3),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(entry.Title, 22, PracticeTheme.TextPrimary, FontWeight.Bold).With(t => t.MaxWidth = 280),
                    PracticeText.Truncating($"{entry.Artist}  /  {entry.Creator}", 12, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => t.MaxWidth = 300),
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Margin = new MarginPadding { Top = 4 },
                        Children = new Drawable[]
                        {
                            createPill(entry.KeyModeLabel),
                            createPill($"{entry.StarsText} ★"),
                        }
                    }
                }
            };

            bool isFavourite = store.IsFavourite(entry);
            var favourite = new PracticeHoverContainer(PracticeTheme.Surface, PracticeTheme.SurfaceRaised, 8, true)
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
            favourite.Content.Add(PracticeText.Icon(isFavourite ? FontAwesome.Solid.Star : FontAwesome.Solid.StarHalf, 14, PracticeTheme.TextPrimary).With(i =>
            {
                i.Anchor = Anchor.Centre;
                i.Origin = Anchor.Centre;
            }));

            var play = new PracticeHoverContainer(PracticeTheme.Accent, new Color4(255, 255, 255, 255), 8)
            {
                Width = 118,
                Height = 42,
                Action = () => playBeatmap(entry.Beatmap),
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

            favourite.Anchor = Anchor.CentreRight;
            favourite.Origin = Anchor.CentreRight;
            favourite.Position = new Vector2(-130, 0);
            play.Anchor = Anchor.CentreRight;
            play.Origin = Anchor.CentreRight;

            header.AddRange(new Drawable[]
            {
                art,
                titleFlow,
                favourite,
                play,
            });

            return header;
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
                    createDetailTab("Map Preview", LibraryDetailTab.MapPreview),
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
                    content.Add(buildMapPreviewPanel(entry, compact: false));
                    content.Add(buildAccuracyPanel(entry));
                    break;

                case LibraryDetailTab.MapPreview:
                    content.Add(buildMapPreviewPanel(entry, compact: true));
                    content.Add(buildTechnicalPanel(entry));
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
                    PracticeText.Create("Technical Breakdown", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Icon(FontAwesome.Solid.InfoCircle, 11, PracticeTheme.TextMuted).With(i =>
                    {
                        i.Anchor = Anchor.CentreLeft;
                        i.Origin = Anchor.CentreLeft;
                        i.Position = new Vector2(158, 0);
                    }),
                    PracticeText.Create("Local beatmap analysis", 10, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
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
                        PracticeText.Create(entry.AnalysisUnavailable ? "This beatmap has no playable notes to analyse." : "Analyzing beatmap...", 11, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                        {
                            t.Anchor = Anchor.Centre;
                            t.Origin = Anchor.Centre;
                            t.Position = new Vector2(0, 30);
                        }),
                    }
                });
            }
            else
            {
                var breakdown = computePatternBreakdown(analysis);

                var left = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    Width = 0.5f,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                };

                foreach (var pair in breakdown)
                    left.Add(new PracticeMeterRow(pair.Key, pair.Value, 100, $"{pair.Value:0}%"));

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

                right.Add(createMetricPair("BPM", $"{entry.Bpm:0.##}", "NPS (Avg)", $"{analysis.AverageNps:0.0}"));
                right.Add(createMetricPair("NPS (Peak)", $"{analysis.PeakNps:0.0}", "Chord Ratio", $"{analysis.ChordRatio * 100:0}%"));
                right.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 5),
                    Margin = new MarginPadding { Top = 6 },
                    Children = new Drawable[]
                    {
                        PracticeText.SectionLabel("Dominant Skillset"),
                        createPill(analysis.DominantSkillset, true),
                    }
                });

                var body = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 232,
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
                    PracticeText.Create("Map Preview", 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t =>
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

            timeline.Add(new Container
            {
                RelativePositionAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Position = new Vector2(0.35f, 0),
                Width = 2,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.Accent,
                    },
                    new Container
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(8, 8),
                        Rotation = 45,
                        Masking = true,
                        CornerRadius = 1,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = PracticeTheme.Accent,
                        }
                    }
                }
            });

            content.Add(timeline);

            var timelineInfo = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 16,
                Children = new Drawable[]
                {
                    PracticeText.Create("0:00", 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreLeft;
                        t.Origin = Anchor.CentreLeft;
                    }),
                    PracticeText.Create(PracticeTheme.FormatTime(entry.Length * 0.35), 9, PracticeTheme.TextSecondary, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.Centre;
                        t.Origin = Anchor.Centre;
                    }),
                    PracticeText.Create(entry.LengthText, 9, PracticeTheme.TextMuted, FontWeight.Regular).With(t =>
                    {
                        t.Anchor = Anchor.CentreRight;
                        t.Origin = Anchor.CentreRight;
                    }),
                }
            };
            content.Add(timelineInfo);

            int speedIndex = 1;
            string[] speeds = { "0.75×", "1.00×", "1.25×", "1.50×" };

            var playPreview = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 6, true)
            {
                Width = 64,
                Height = 32,
                Action = () => playBeatmap(entry.Beatmap),
            };
            playPreview.Content.Add(PracticeText.Icon(FontAwesome.Solid.Play, 11, PracticeTheme.TextPrimary).With(i =>
            {
                i.Anchor = Anchor.Centre;
                i.Origin = Anchor.Centre;
            }));

            var speedLabel = PracticeText.Create(speeds[speedIndex], 11, PracticeTheme.TextPrimary, FontWeight.Medium);
            speedLabel.Anchor = Anchor.Centre;
            speedLabel.Origin = Anchor.Centre;

            var speedButton = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 6, true)
            {
                Width = 84,
                Height = 32,
                Action = () =>
                {
                    speedIndex = (speedIndex + 1) % speeds.Length;
                    speedLabel.Text = speeds[speedIndex];
                },
            };
            speedButton.Content.Add(speedLabel);
            speedButton.Content.Add(PracticeText.Icon(FontAwesome.Solid.ChevronDown, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 8 };
            }));

            PracticeHoverContainer loopButton = null!;
            bool sectionLoop = false;
            var loopText = PracticeText.Create("Section Loop", 11, PracticeTheme.TextPrimary, FontWeight.Medium);
            loopText.Anchor = Anchor.Centre;
            loopText.Origin = Anchor.Centre;

            loopButton = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 6, true)
            {
                Width = 142,
                Height = 32,
                Action = () =>
                {
                    sectionLoop = !sectionLoop;
                    loopButton.BackgroundColour = sectionLoop ? PracticeTheme.Accent : PracticeTheme.SurfaceRaised;
                    loopText.Colour = sectionLoop ? PracticeTheme.AccentText : PracticeTheme.TextPrimary;
                },
            };
            loopButton.Content.Add(loopText);
            loopButton.Content.Add(PracticeText.Icon(FontAwesome.Solid.FastBackward, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreLeft;
                i.Origin = Anchor.CentreLeft;
                i.Margin = new MarginPadding { Left = 10 };
            }));
            loopButton.Content.Add(PracticeText.Icon(FontAwesome.Solid.FastForward, 9, PracticeTheme.TextMuted).With(i =>
            {
                i.Anchor = Anchor.CentreRight;
                i.Origin = Anchor.CentreRight;
                i.Margin = new MarginPadding { Right = 10 };
            }));

            bool bracketActive = false;
            var bracketLabel = PracticeText.Create("[ ]", 11, PracticeTheme.TextPrimary, FontWeight.SemiBold);
            bracketLabel.Anchor = Anchor.Centre;
            bracketLabel.Origin = Anchor.Centre;

            PracticeHoverContainer bracketButton = null!;
            bracketButton = new PracticeHoverContainer(PracticeTheme.SurfaceRaised, PracticeTheme.SurfaceHover, 6, true)
            {
                Width = 42,
                Height = 32,
                Action = () =>
                {
                    bracketActive = !bracketActive;
                    bracketButton.BackgroundColour = bracketActive ? PracticeTheme.Accent : PracticeTheme.SurfaceRaised;
                    bracketLabel.Colour = bracketActive ? PracticeTheme.AccentText : PracticeTheme.TextPrimary;
                },
            };
            bracketButton.Content.Add(bracketLabel);

            content.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    playPreview,
                    speedButton,
                    loopButton,
                    bracketButton,
                }
            });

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
                        createMiniStat("Best Acc", $"{entry.BestAccuracy * 100:0.00}%"),
                        createMiniStat("Last Play", $"{entry.Scores.OrderByDescending(s => s.Date).First().Accuracy * 100:0.00}%"),
                        createMiniStat("UR", entry.UnstableRate != null ? $"±{entry.UnstableRate:0.0}" : "—"),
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
                            PracticeText.Create($"{score.Accuracy * 100:0.00}%  ·  {score.MaxCombo}x  ·  {score.Rank}", 11, PracticeTheme.TextPrimary, FontWeight.Medium).With(t =>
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
                    new PracticeInfoRow("Star Rating", entry.StarsText),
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

        private static Dictionary<string, double> computePatternBreakdown(MapAnalysis analysis)
        {
            double hold = analysis.HoldRatio;
            double chord = analysis.ChordRatio;
            double density = Math.Clamp(analysis.AverageNps / 14.0, 0, 1);
            double jack = Math.Clamp(analysis.PeakNps / Math.Max(1, analysis.AverageNps * 1.8) - 0.45, 0, 1) * 0.4;
            double trill = Math.Clamp(0.08 + (1 - chord) * density * 0.16, 0, 0.22);
            double streams = Math.Clamp(density * (1 - chord * 0.5), 0, 1);
            double jumpstreams = Math.Clamp(chord * (0.4 + density * 0.6), 0, 1);
            double hands = Math.Clamp(Math.Max(0, chord - 0.25) * 1.5, 0, 1);
            double longNotes = Math.Clamp(hold * 1.6, 0, 1);

            var raw = new (string name, double value)[]
            {
                ("Jumpstreams", jumpstreams),
                ("Streams", streams),
                ("Jacks", jack),
                ("Trills", trill),
                ("Hands", hands),
                ("Long Notes", longNotes),
            };

            double total = raw.Sum(r => r.value);
            var result = new Dictionary<string, double>();
            foreach (var entry in raw)
                result[entry.name] = total <= 0 ? 0 : entry.value / total * 100;
            return result;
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
            Height = 88;
            Action = onClick;

            Masking = true;
            CornerRadius = 10;
            BorderThickness = 1;
            BorderColour = PracticeTheme.BorderSoft;

            Add(background = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = Color4.Transparent,
            });

            var art = new PracticeAlbumArt(58, entry.Title);
            art.Anchor = Anchor.CentreLeft;
            art.Origin = Anchor.CentreLeft;
            art.Position = new Vector2(10, 0);

            var textFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Position = new Vector2(80, 0),
                RelativeSizeAxes = Axes.X,
                Width = 0.56f,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    PracticeText.Truncating(entry.Title, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold).With(t => t.MaxWidth = 210),
                    PracticeText.Truncating($"{entry.Artist}  /  {entry.Creator}", 10, PracticeTheme.TextSecondary, FontWeight.Regular).With(t => t.MaxWidth = 230),
                    tagsFlow = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Margin = new MarginPadding { Top = 4 },
                    }
                }
            };

            starText = PracticeText.Create(entry.StarsText, 14, PracticeTheme.TextPrimary, FontWeight.SemiBold);
            starText.Anchor = Anchor.TopRight;
            starText.Origin = Anchor.TopRight;
            starText.Position = new Vector2(-34, 17);

            var starIcon = PracticeText.Icon(FontAwesome.Solid.Star, 10, PracticeTheme.TextPrimary);
            starIcon.Anchor = Anchor.TopRight;
            starIcon.Origin = Anchor.TopRight;
            starIcon.Position = new Vector2(-12, 21);

            var meta = PracticeText.Create($"{entry.KeyModeLabel}  ·  {entry.BpmText} BPM  ·  {entry.LengthText}", 10, PracticeTheme.TextSecondary, FontWeight.Regular);
            meta.Anchor = Anchor.BottomRight;
            meta.Origin = Anchor.BottomRight;
            meta.Position = new Vector2(-12, -16);

            AddRange(new Drawable[] { art, textFlow, starText, starIcon, meta });

            updateTags();
        }

        public void UpdateStars(double stars)
        {
            starText.Text = $"{stars:0.##}";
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
                tagsFlow.Add(createTag(entry.Analysis.DominantSkillset));
                string secondary = entry.Analysis.ChordRatio >= 0.2 ? "Jumpstreams" : entry.Analysis.AverageNps >= 4 ? "Streams" : entry.KeyModeLabel;
                if (secondary != entry.Analysis.DominantSkillset)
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
