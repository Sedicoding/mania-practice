using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Practice
{
    /// <summary>
    /// Original monochrome pattern illustration generated from note rows. Used in the Guide to give
    /// each 4K/7K pattern a clear visual example without relying on external images.
    /// </summary>
    internal partial class PracticePatternDiagram : CompositeDrawable
    {
        private readonly struct DiagramNote
        {
            public readonly float Row;
            public readonly int Lane;
            public readonly int HoldRows;

            public DiagramNote(float row, int lane, int holdRows = 0)
            {
                Row = row;
                Lane = lane;
                HoldRows = holdRows;
            }
        }

        public PracticePatternDiagram(string pattern, int keyCount = 4, float width = 196, float height = 128)
        {
            Size = new Vector2(width, height);
            Masking = true;
            CornerRadius = 8;
            BorderThickness = 1;
            BorderColour = PracticeTheme.BorderSoft;

            keyCount = Math.Clamp(keyCount, 1, 10);

            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = new Color4(20, 20, 23, 255),
            });

            const float padLeft = 12;
            const float padRight = 12;
            const float topPad = 12;
            const float bottomPad = 22;

            float laneAreaWidth = width - padLeft - padRight;
            float laneWidth = laneAreaWidth / keyCount;

            for (int i = 1; i < keyCount; i++)
            {
                AddInternal(new Box
                {
                    Position = new Vector2(padLeft + i * laneWidth, 10),
                    Size = new Vector2(1, height - 20),
                    Colour = PracticeTheme.BorderSoft,
                });
            }

            // Judgement line.
            AddInternal(new Box
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                Position = new Vector2(padLeft, -20),
                Size = new Vector2(laneAreaWidth, 2),
                Colour = PracticeTheme.BorderStrong,
            });

            string normalized = pattern.Replace(" ", string.Empty).ToLowerInvariant();

            bool isKeyModeDiagram = normalized.StartsWith("key", StringComparison.Ordinal);

            if (isKeyModeDiagram)
            {
                drawKeyMode(keyCount, padLeft, laneWidth, width, height);
                return;
            }

            var notes = generateNotes(normalized, keyCount);

            if (notes.Count == 0)
                notes = generateNotes("stream", keyCount);

            float maxRow = notes.Max(n => n.Row);
            float usableHeight = height - topPad - bottomPad;
            float rowPitch = maxRow > 0 ? usableHeight / (maxRow + 1.2f) : usableHeight;
            float noteHeight = Math.Clamp(rowPitch * 0.62f, 5, 12);
            float noteWidth = Math.Max(4, laneWidth - 8);

            // Draw holds first so taps stay readable on top.
            foreach (var note in notes.Where(n => n.HoldRows > 0).OrderBy(n => n.Row))
            {
                float bottomY = topPad + (note.Row + 1) * rowPitch;
                float holdHeight = noteHeight + note.HoldRows * rowPitch;
                float topY = Math.Max(2, bottomY - holdHeight);

                float x = padLeft + note.Lane * laneWidth + (laneWidth - noteWidth) / 2;

                AddInternal(new Container
                {
                    Position = new Vector2(x, topY),
                    Size = new Vector2(noteWidth, Math.Max(noteHeight, bottomY - topY)),
                    Masking = true,
                    CornerRadius = noteWidth / 4,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = PracticeTheme.WithAlpha(PracticeTheme.TextSecondary, 0.7f),
                        },
                        new Box
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.BottomCentre,
                            RelativeSizeAxes = Axes.X,
                            Height = noteHeight,
                            Colour = PracticeTheme.TextPrimary,
                        },
                    }
                });
            }

            foreach (var note in notes.Where(n => n.HoldRows == 0))
            {
                float x = padLeft + note.Lane * laneWidth + (laneWidth - noteWidth) / 2;
                float y = topPad + note.Row * rowPitch;

                AddInternal(new Container
                {
                    Position = new Vector2(x, y),
                    Size = new Vector2(noteWidth, noteHeight),
                    Masking = true,
                    CornerRadius = Math.Min(3, noteWidth / 4),
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.TextPrimary,
                    }
                });
            }

            // Small key-mode caption.
            AddInternal(PracticeText.Create($"{keyCount}K", 9, PracticeTheme.TextMuted, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(8, 5);
            }));
        }

        private void drawKeyMode(int keyCount, float padLeft, float laneWidth, float width, float height)
        {
            string[] labels = keyCount switch
            {
                4 => new[] { "D", "F", "J", "K" },
                5 => new[] { "D", "F", "SP", "J", "K" },
                6 => new[] { "S", "D", "F", "J", "K", "L" },
                7 => new[] { "S", "D", "F", "SP", "J", "K", "L" },
                8 => new[] { "A", "S", "D", "F", "J", "K", "L", ";" },
                9 => new[] { "A", "S", "D", "F", "SP", "J", "K", "L", ";" },
                10 => new[] { "A", "S", "D", "F", "V", "N", "J", "K", "L", ";" },
                _ => Enumerable.Range(1, keyCount).Select(i => i.ToString()).ToArray(),
            };

            float noteWidth = Math.Max(4, laneWidth - 8);
            float noteHeight = 12;

            for (int i = 0; i < keyCount; i++)
            {
                float x = padLeft + i * laneWidth + (laneWidth - noteWidth) / 2;

                AddInternal(new Container
                {
                    Position = new Vector2(x, height - 44),
                    Size = new Vector2(noteWidth, noteHeight),
                    Masking = true,
                    CornerRadius = 3,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = PracticeTheme.TextPrimary,
                    }
                });

                AddInternal(PracticeText.Create(labels[i], labels[i].Length > 2 ? 7 : 10, PracticeTheme.TextSecondary, FontWeight.Bold).With(t =>
                {
                    t.Anchor = Anchor.TopLeft;
                    t.Origin = Anchor.TopCentre;
                    t.Position = new Vector2(padLeft + (i + 0.5f) * laneWidth, height - 21);
                }));
            }

            AddInternal(PracticeText.Create($"{keyCount}K", 9, PracticeTheme.TextMuted, FontWeight.SemiBold).With(t =>
            {
                t.Anchor = Anchor.TopLeft;
                t.Origin = Anchor.TopLeft;
                t.Position = new Vector2(8, 5);
            }));
        }

        private static List<DiagramNote> generateNotes(string pattern, int keyCount)
        {
            var notes = new List<DiagramNote>();

            int last = keyCount - 1;

            void row(float r, params int[] lanes)
            {
                foreach (int lane in lanes)
                    notes.Add(new DiagramNote(r, Math.Clamp(lane, 0, last)));
            }

            void hold(float r, int lane, int holdRows) => notes.Add(new DiagramNote(r, Math.Clamp(lane, 0, last), holdRows));

            switch (pattern)
            {
                case "jack":
                    for (int i = 0; i < 5; i++) row(i, 1);
                    break;

                case "longjack":
                    for (int i = 0; i < 7; i++) row(i, 1);
                    break;

                case "minijack":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 1); row(4, 1); row(5, 2); row(6, 3);
                    break;

                case "chordjack":
                case "speedjack":
                    for (int i = 0; i < 5; i++) row(i, 0, last);
                    break;

                case "handjack":
                    for (int i = 0; i < 4; i++) row(i, 0, 1, last);
                    break;

                case "jumpjack":
                    row(0, 0, last); row(1, 1, last - 1); row(2, 0, last); row(3, 1, last - 1); row(4, 0, last);
                    break;

                case "technical":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 1); row(4, 1); row(5, 2); row(6, 3); row(7, 2);
                    break;

                case "dumpstream":
                    row(0, 0); row(1, 2); row(2.4f, 1); row(3.2f, 3); row(4, 2); row(5.3f, 0); row(6, 3);
                    break;

                case "jumpstream":
                    row(0, 1); row(1, 0, last); row(2, 2); row(3, 1, last - 1); row(4, 0); row(5, 1, last); row(6, 2); row(7, 0, 2);
                    break;

                case "handstream":
                    row(0, 1); row(1, 0, 1, last); row(2, 2); row(3, 0, 2, last); row(4, 0); row(5, 1, 2, last); row(6, 2);
                    break;

                case "quadstream":
                    row(0, 1); row(1, 0, 1, 2, last); row(2, 2); row(3, 0, 1, 2, last); row(4, 0); row(5, 0, 1, 2, last);
                    break;

                case "brokenstream":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 3); row(5, 0); row(6, 1); row(7, 2);
                    break;

                case "trill":
                    for (int i = 0; i < 8; i++) row(i, i % 2 == 0 ? 1 : 2);
                    break;

                case "jumptrill":
                    for (int i = 0; i < 6; i++)
                    {
                        if (i % 2 == 0) row(i, 0, last); else row(i, 1, last - 1);
                    }
                    break;

                case "staircase":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 3); row(4, 2); row(5, 1); row(6, 0); row(7, 1);
                    break;

                case "roll":
                case "rolls":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 3); row(4, 0); row(5, 1); row(6, 2); row(7, 3);
                    break;

                case "splitroll":
                case "splitrolls":
                    row(0, 0); row(1, 2); row(2, 1); row(3, 3); row(4, 0); row(5, 2); row(6, 1); row(7, 3);
                    break;

                case "runningman":
                    row(0, 1); row(1, 0); row(2, 2); row(3, 0); row(4, 1); row(5, 0); row(6, 2); row(7, 0);
                    break;

                case "pedaling":
                    row(0, 0); row(1, 2); row(2, 0); row(3, 3); row(4, 0); row(5, 1); row(6, 0); row(7, 2);
                    break;

                case "ladder":
                    row(0, 0, 1); row(1, 1, 2); row(2, 2, 3); row(3, 1, 2); row(4, 0, 1);
                    break;

                case "flams":
                case "flam":
                    row(0, 1); row(0.4f, 2); row(1.4f, 3); row(2.4f, 1); row(2.8f, 2); row(3.8f, 3);
                    break;

                case "anchors":
                case "anchor":
                    row(0, 0); row(1, 2); row(2, 0); row(3, 1); row(4, 0); row(5, 3); row(6, 0); row(7, 2);
                    break;

                case "hybridln":
                case "hybrid":
                    hold(0, 0, 3);
                    hold(1, last, 2);
                    row(0, 2); row(1, 1); row(2, 2); row(3, 1);
                    break;

                case "shield":
                case "longnotes":
                case "ln":
                    hold(0, 0, 3);
                    hold(1, last, 3);
                    row(2, 1); row(3, 2); row(0, 1); row(4, 2);
                    break;

                case "reverseshield":
                    hold(0, 1, 3);
                    hold(1, 2, 3);
                    row(0, 0); row(1, last); row(2, 0); row(3, last);
                    break;

                case "inverse":
                    hold(0, 0, 2);
                    hold(1, 2, 2);
                    hold(2, 1, 2);
                    hold(3, last, 2);
                    break;

                case "bracket":
                    row(0, 1, 5); row(1, 2, 4); row(2, 3); row(3, 2, 4); row(4, 1, 5); row(5, 2, 4);
                    break;

                case "delay":
                    row(0, 0); row(1, 1); row(2, 2); row(3, 3); row(4, 4); row(5, 5); row(6, 6); row(7, 5); row(8, 4); row(9, 3);
                    break;

                case "chordstream":
                    row(0, 3); row(1, 1, 5); row(2, 2); row(3, 0, 2, 4); row(4, 3); row(5, 1, 3, 5); row(6, 2); row(7, 0, 2, 4);
                    break;

                case "quintuple":
                    row(0, 0, 1, 2, 3, 4); row(1, 1, 2, 3, 4, 5); row(2, 2, 3, 4, 5, 6);
                    break;

                case "sextuple":
                    row(0, 0, 1, 2, 3, 4, 5); row(1, 1, 2, 3, 4, 5, 6); row(2, 0, 1, 2, 3, 4, 5);
                    break;

                case "doublestair":
                    row(0, 0, 4); row(1, 1, 5); row(2, 2, 6); row(3, 1, 5); row(4, 0, 4);
                    break;

                case "symmetricalstair":
                    row(0, 0, 6); row(1, 1, 5); row(2, 2, 4); row(3, 3); row(4, 2, 4);
                    break;

                default:
                    for (int i = 0; i < 8; i++)
                        row(i, i % 4);
                    break;
            }

            return notes;
        }
    }
}
