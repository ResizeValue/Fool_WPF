using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace CardGen
{
    /// <summary>
    /// Draws the 36 card faces and the card back in the Endfield / Blacksmith Forge style:
    /// black ground, amber accent, chamfered frames, tech grid, no rounded corners.
    ///
    /// Suit indices follow the original art so old save files keep meaning the same cards:
    ///   0 = diamonds, 1 = clubs, 2 = hearts, 3 = spades, 4 = joker
    /// Rank indices are 0..12 = 2,3,4,5,6,7,8,9,10,J,Q,K,A, plus 13 for the joker.
    /// A 36 card deck uses ranks 4..12; a 54 card deck uses everything plus two jokers.
    /// </summary>
    static class Program
    {
        const int W = 300;
        const int H = 450;
        const double Chamfer = 24;

        static readonly string[] Ranks =
            { "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A" };

        static readonly Color Amber = Color.FromRgb(0xFF, 0x8C, 0x00);
        static readonly Color AmberDeep = Color.FromRgb(0xFF, 0x6B, 0x00);
        static readonly Color Pale = Color.FromRgb(0xEC, 0xEC, 0xF0);
        static readonly Color Cyan = Color.FromRgb(0x00, 0xE5, 0xFF);
        static readonly Color Ink = Color.FromRgb(0x0B, 0x0B, 0x0D);

        // One hue per suit. Two colours across four suits made a hand read as a wall of
        // orange; suit matters constantly in this game, so each gets its own.
        static readonly Color Diamonds = Color.FromRgb(0xFF, 0x9E, 0x1F);   // amber, the house accent
        static readonly Color Hearts = Color.FromRgb(0xFF, 0x45, 0x60);   // rose
        static readonly Color Clubs = Color.FromRgb(0x35, 0xE0, 0x8F);   // mint
        static readonly Color Spades = Color.FromRgb(0x4F, 0xC3, 0xFF);   // ice
        static readonly Color JokerHue = Color.FromRgb(0xC7, 0x7D, 0xFF);   // violet

        [STAThread]
        static int Main()
        {
            string outDir = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Fool_WPF", "Resources", "Cards"));

            string fontDir = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Fool_WPF", "Fonts"));

            if (!Directory.Exists(fontDir))
            {
                Console.Error.WriteLine("Font folder not found: " + fontDir);
                return 1;
            }

            FontFamily head = new FontFamily(new Uri(fontDir + Path.DirectorySeparatorChar), "./#Orbitron");
            FontFamily sub = new FontFamily(new Uri(fontDir + Path.DirectorySeparatorChar), "./#Rajdhani");

            Directory.CreateDirectory(outDir);
            for (int suit = 0; suit <= 4; suit++)
                Directory.CreateDirectory(Path.Combine(outDir, suit.ToString()));

            int n = 0;
            for (int suit = 0; suit < 4; suit++)
            {
                for (int rank = 0; rank < 13; rank++)
                {
                    Save(DrawFace(rank, suit, head), Path.Combine(outDir, suit.ToString(), rank + ".png"));
                    n++;
                }
            }

            // joker lives at suit 4, rank 13
            Save(DrawJoker(head, sub), Path.Combine(outDir, "4", "13.png"));
            n++;

            Save(DrawBack(head, sub), Path.Combine(outDir, "Back.png"));
            Console.WriteLine("wrote {0} faces + Back.png to {1}", n, outDir);
            return 0;
        }

        // ---------- shared bits ----------

        static Color SuitColor(int suit)
        {
            switch (suit)
            {
                case 0: return Diamonds;
                case 1: return Clubs;
                case 2: return Hearts;
                case 3: return Spades;
                default: return JokerHue;
            }
        }

        /// <summary>Chamfered rectangle: top-right and bottom-left cut, like the site's cards.</summary>
        static StreamGeometry ChamferRect(double x, double y, double w, double h, double cut)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(x, y), true, true);
                c.LineTo(new Point(x + w - cut, y), true, false);
                c.LineTo(new Point(x + w, y + cut), true, false);
                c.LineTo(new Point(x + w, y + h), true, false);
                c.LineTo(new Point(x + cut, y + h), true, false);
                c.LineTo(new Point(x, y + h - cut), true, false);
            }
            g.Freeze();
            return g;
        }

        static Geometry Suit(int suit)
        {
            // All drawn inside a nominal 100 x 100 box so callers can scale freely.
            switch (suit)
            {
                case 0: // diamond
                    return Geometry.Parse("M50,4 L92,50 L50,96 L8,50 Z");

                case 2: // heart
                    return Geometry.Parse(
                        "M50,94 C6,58 2,34 19,20 C34,8 47,17 50,31 C53,17 66,8 81,20 C98,34 94,58 50,94 Z");

                case 3: // spade
                    return Geometry.Parse(
                        "M50,4 C50,4 94,42 94,64 C94,80 79,87 68,80 C62,76 59,70 59,70 " +
                        "C59,70 60,86 68,96 L32,96 C40,86 41,70 41,70 C41,70 38,76 32,80 " +
                        "C21,87 6,80 6,64 C6,42 50,4 50,4 Z");

                default: // club
                    GeometryGroup club = new GeometryGroup();
                    club.Children.Add(new EllipseGeometry(new Point(50, 28), 21, 21));
                    club.Children.Add(new EllipseGeometry(new Point(25, 62), 21, 21));
                    club.Children.Add(new EllipseGeometry(new Point(75, 62), 21, 21));
                    club.Children.Add(Geometry.Parse("M44,60 L56,60 L68,96 L32,96 Z"));
                    club.Freeze();
                    return club;
            }
        }

        static void DrawSuit(DrawingContext dc, int suit, double cx, double cy, double size, Brush fill,
                             double opacity = 1, Pen stroke = null)
        {
            Geometry g = Suit(suit).Clone();
            double s = size / 100.0;
            TransformGroup t = new TransformGroup();
            t.Children.Add(new ScaleTransform(s, s));
            t.Children.Add(new TranslateTransform(cx - size / 2, cy - size / 2));
            g.Transform = t;

            dc.PushOpacity(opacity);
            dc.DrawGeometry(fill, stroke, g);
            dc.Pop();
        }

        static FormattedText Text(string s, FontFamily fam, double size, Brush brush, FontWeight weight)
        {
            return new FormattedText(
                s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(fam, FontStyles.Normal, weight, FontStretches.Normal),
                size, brush, 96);
        }

        // ---------- the frame every card shares ----------

        static void DrawShell(DrawingContext dc, Color accent)
        {
            SolidColorBrush accBrush = new SolidColorBrush(accent);
            accBrush.Freeze();

            // ground
            LinearGradientBrush bg = new LinearGradientBrush(
                Color.FromRgb(0x15, 0x12, 0x0E), Ink, 55);
            bg.Freeze();
            dc.DrawRectangle(bg, null, new Rect(0, 0, W, H));

            // faint tech grid
            Pen grid = new Pen(new SolidColorBrush(Color.FromArgb(0x14, accent.R, accent.G, accent.B)), 1);
            grid.Freeze();
            for (double x = 30; x < W; x += 30) dc.DrawLine(grid, new Point(x, 0), new Point(x, H));
            for (double y = 30; y < H; y += 30) dc.DrawLine(grid, new Point(0, y), new Point(W, y));

            // corner glow behind the frame
            RadialGradientBrush glow = new RadialGradientBrush(
                Color.FromArgb(0x2E, accent.R, accent.G, accent.B), Color.FromArgb(0, 0, 0, 0));
            glow.Center = new Point(0.5, 0.42);
            glow.GradientOrigin = new Point(0.5, 0.42);
            glow.RadiusX = 0.75;
            glow.RadiusY = 0.6;
            glow.Freeze();
            dc.DrawRectangle(glow, null, new Rect(0, 0, W, H));

            // outer chamfered frame
            Pen outer = new Pen(new SolidColorBrush(Color.FromArgb(0xB0, accent.R, accent.G, accent.B)), 2.5);
            outer.Freeze();
            dc.DrawGeometry(null, outer, ChamferRect(9, 9, W - 18, H - 18, Chamfer));

            // inner hairline
            Pen inner = new Pen(new SolidColorBrush(Color.FromArgb(0x3A, accent.R, accent.G, accent.B)), 1);
            inner.Freeze();
            dc.DrawGeometry(null, inner, ChamferRect(18, 18, W - 36, H - 36, Chamfer - 7));

            // bracket ticks on the two square corners
            Pen tick = new Pen(accBrush, 3);
            tick.Freeze();
            dc.DrawLine(tick, new Point(9, 40), new Point(9, 9));
            dc.DrawLine(tick, new Point(9, 9), new Point(40, 9));
            dc.DrawLine(tick, new Point(W - 9, H - 40), new Point(W - 9, H - 9));
            dc.DrawLine(tick, new Point(W - 9, H - 9), new Point(W - 40, H - 9));
        }

        /// <summary>Rank + pip in a corner, mirrored through the centre for the opposite corner.</summary>
        static void DrawCorner(DrawingContext dc, string rank, int suit, FontFamily head, Brush ink, bool flipped)
        {
            dc.PushTransform(flipped
                ? (Transform)new RotateTransform(180, W / 2.0, H / 2.0)
                : new TranslateTransform(0, 0));

            FormattedText t = Text(rank, head, rank == "10" ? 36 : 44, ink, FontWeights.Bold);
            double x = 32;
            dc.DrawText(t, new Point(x, 28));
            DrawSuit(dc, suit, x + t.Width / 2, 28 + t.Height + 20, 26, ink);

            dc.Pop();
        }

        // ---------- faces ----------

        static DrawingVisual DrawFace(int rank, int suit, FontFamily head)
        {
            Color accent = SuitColor(suit);
            SolidColorBrush ink = new SolidColorBrush(accent);
            ink.Freeze();

            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                DrawShell(dc, accent);

                string label = Ranks[rank];
                DrawCorner(dc, label, suit, head, ink, false);
                DrawCorner(dc, label, suit, head, ink, true);

                if (rank <= Card_Rank_Ten)
                    DrawPips(dc, rank + 2, suit, ink);
                else if (rank <= Card_Rank_King)
                    DrawCourt(dc, label, suit, head, ink, accent);
                else
                    DrawAce(dc, suit, ink, accent);
            }
            return v;
        }

        const int Card_Rank_Ten = 8;    // index 8 = the ten
        const int Card_Rank_King = 11;

        /// <summary>Classic pip layout for 2 through 10.</summary>
        static void DrawPips(DrawingContext dc, int count, int suit, Brush ink)
        {
            const double left = 108, right = 192, mid = W / 2.0;
            double[] r = { 128, 189, 250, 311, 372 };   // five evenly spaced bands
            double pip = count >= 8 ? 42 : 48;

            // rows used by the two outer columns, and any extra pips down the middle
            double[] cols;
            double[] centres;
            switch (count)
            {
                case 2: cols = new double[0]; centres = new[] { r[0], r[4] }; break;
                case 3: cols = new double[0]; centres = new[] { r[0], r[2], r[4] }; break;
                case 4: cols = new[] { r[0], r[4] }; centres = new double[0]; break;
                case 5: cols = new[] { r[0], r[4] }; centres = new[] { r[2] }; break;
                case 6: cols = new[] { r[0], r[2], r[4] }; centres = new double[0]; break;
                case 7: cols = new[] { r[0], r[2], r[4] }; centres = new[] { (r[0] + r[2]) / 2 }; break;
                case 8: cols = new[] { r[0], r[1], r[3], r[4] }; centres = new double[0]; break;
                case 9: cols = new[] { r[0], r[1], r[3], r[4] }; centres = new[] { r[2] }; break;
                default: cols = r; centres = new double[0]; break;   // 10
            }

            foreach (double y in cols)
            {
                DrawSuit(dc, suit, left, y, pip, ink);
                DrawSuit(dc, suit, right, y, pip, ink);
            }
            foreach (double y in centres)
                DrawSuit(dc, suit, mid, y, pip, ink);
        }

        /// <summary>
        /// The joker: cyan rather than amber or pale, so the card that beats everything reads as
        /// something apart from the four suits at a glance.
        /// </summary>
        static DrawingVisual DrawJoker(FontFamily head, FontFamily sub)
        {
            Color Cy = JokerHue;
            SolidColorBrush ink = new SolidColorBrush(Cy);
            ink.Freeze();

            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                DrawShell(dc, Cy);

                double cx = W / 2.0, cy = H / 2.0 + 4;

                Pen ring = new Pen(new SolidColorBrush(Color.FromArgb(0x4D, Cy.R, Cy.G, Cy.B)), 1.5);
                ring.Freeze();
                dc.DrawGeometry(null, ring, ChamferRect(cx - 96, cy - 96, 192, 192, 36));

                // three-point jester crown over a diamond
                Pen thick = new Pen(ink, 3);
                thick.Freeze();
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x33, Cy.R, Cy.G, Cy.B)), thick,
                    Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                        "M{0},{1} L{2},{3} L{4},{5} L{6},{3} Z",
                        cx, cy - 74, cx + 62, cy, cx, cy + 74, cx - 62)));

                dc.DrawGeometry(null, thick, Geometry.Parse(string.Format(CultureInfo.InvariantCulture,
                    "M{0},{1} L{0},{2} L{3},{4} L{5},{6} L{7},{4} L{8},{2} L{8},{1} Z",
                    cx - 44, cy + 20,   // {0} {1}  left base
                    cy - 26,            // {2}      left peak height
                    cx - 22, cy + 2,    // {3} {4}  left valley
                    cx, cy - 32,        // {5} {6}  centre peak
                    cx + 22,            // {7}      right valley
                    cx + 44)));         // {8}      right base

                dc.DrawEllipse(ink, null, new Point(cx - 44, cy - 34), 6, 6);
                dc.DrawEllipse(ink, null, new Point(cx, cy - 40), 6, 6);
                dc.DrawEllipse(ink, null, new Point(cx + 44, cy - 34), 6, 6);

                FormattedText t = Text("JOKER", head, 26, ink, FontWeights.Bold);
                dc.DrawText(t, new Point(cx - t.Width / 2, cy + 92));

                FormattedText note = Text("BEATS ANYTHING", sub, 15,
                    new SolidColorBrush(Color.FromArgb(0x99, Cy.R, Cy.G, Cy.B)), FontWeights.Bold);
                dc.DrawText(note, new Point(cx - note.Width / 2, cy + 126));
            }
            return v;
        }

        /// <summary>J / Q / K: a chamfered portrait plate with a monogram and the suit behind it.</summary>
        static void DrawCourt(DrawingContext dc, string label, int suit, FontFamily head, Brush ink, Color accent)
        {
            Rect plate = new Rect(74, 128, 152, 214);

            LinearGradientBrush fill = new LinearGradientBrush(
                Color.FromArgb(0x30, accent.R, accent.G, accent.B),
                Color.FromArgb(0x08, accent.R, accent.G, accent.B), 90);
            fill.Freeze();
            Pen edge = new Pen(new SolidColorBrush(Color.FromArgb(0x8C, accent.R, accent.G, accent.B)), 1.5);
            edge.Freeze();

            Geometry plateGeo = ChamferRect(plate.X, plate.Y, plate.Width, plate.Height, 20);
            dc.DrawGeometry(fill, edge, plateGeo);

            // suit watermark inside the plate
            dc.PushClip(plateGeo);
            DrawSuit(dc, suit, plate.X + plate.Width / 2, plate.Y + plate.Height / 2 + 6, 190, ink, 0.16);
            dc.Pop();

            // monogram
            FormattedText t = Text(label, head, 96, ink, FontWeights.Bold);
            dc.DrawText(t, new Point(plate.X + (plate.Width - t.Width) / 2,
                                     plate.Y + (plate.Height - t.Height) / 2));

            // rank rails above and below the plate
            Pen rail = new Pen(new SolidColorBrush(Color.FromArgb(0x66, accent.R, accent.G, accent.B)), 2);
            rail.Freeze();
            dc.DrawLine(rail, new Point(plate.X + 26, plate.Y - 14), new Point(plate.Right - 26, plate.Y - 14));
            dc.DrawLine(rail, new Point(plate.X + 26, plate.Bottom + 14), new Point(plate.Right - 26, plate.Bottom + 14));
        }

        static void DrawAce(DrawingContext dc, int suit, Brush ink, Color accent)
        {
            double cx = W / 2.0, cy = H / 2.0 + 4;

            // concentric rings behind the emblem
            Pen ring = new Pen(new SolidColorBrush(Color.FromArgb(0x4D, accent.R, accent.G, accent.B)), 1.5);
            ring.Freeze();
            dc.DrawGeometry(null, ring, ChamferRect(cx - 92, cy - 92, 184, 184, 34));
            Pen ring2 = new Pen(new SolidColorBrush(Color.FromArgb(0x26, accent.R, accent.G, accent.B)), 1);
            ring2.Freeze();
            dc.DrawGeometry(null, ring2, ChamferRect(cx - 108, cy - 108, 216, 216, 42));

            DrawSuit(dc, suit, cx, cy, 132, ink);

            // ticks at the four compass points
            Pen tick = new Pen(new SolidColorBrush(accent), 2.5);
            tick.Freeze();
            dc.DrawLine(tick, new Point(cx, cy - 116), new Point(cx, cy - 100));
            dc.DrawLine(tick, new Point(cx, cy + 100), new Point(cx, cy + 116));
            dc.DrawLine(tick, new Point(cx - 116, cy), new Point(cx - 100, cy));
            dc.DrawLine(tick, new Point(cx + 100, cy), new Point(cx + 116, cy));
        }

        // ---------- back ----------

        static DrawingVisual DrawBack(FontFamily head, FontFamily sub)
        {
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                LinearGradientBrush bg = new LinearGradientBrush(
                    Color.FromRgb(0x1A, 0x0F, 0x04), Color.FromRgb(0x07, 0x06, 0x08), 55);
                bg.Freeze();
                dc.DrawRectangle(bg, null, new Rect(0, 0, W, H));

                // diagonal weave
                Pen weave = new Pen(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0x8C, 0x00)), 1);
                weave.Freeze();
                for (double d = -H; d < W + H; d += 16)
                {
                    dc.DrawLine(weave, new Point(d, 0), new Point(d + H, H));
                    dc.DrawLine(weave, new Point(d, H), new Point(d + H, 0));
                }

                RadialGradientBrush glow = new RadialGradientBrush(
                    Color.FromArgb(0x45, 0xFF, 0x8C, 0x00), Color.FromArgb(0, 0, 0, 0));
                glow.RadiusX = 0.62;
                glow.RadiusY = 0.5;
                glow.Freeze();
                dc.DrawRectangle(glow, null, new Rect(0, 0, W, H));

                Pen outer = new Pen(new SolidColorBrush(Color.FromArgb(0xC8, 0xFF, 0x8C, 0x00)), 2.5);
                outer.Freeze();
                dc.DrawGeometry(null, outer, ChamferRect(9, 9, W - 18, H - 18, Chamfer));

                Pen inner = new Pen(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0x8C, 0x00)), 1);
                inner.Freeze();
                dc.DrawGeometry(null, inner, ChamferRect(20, 20, W - 40, H - 40, Chamfer - 8));

                // central emblem: nested diamonds
                double cx = W / 2.0, cy = H / 2.0;
                SolidColorBrush amber = new SolidColorBrush(Amber);
                amber.Freeze();
                Pen p1 = new Pen(amber, 2.5); p1.Freeze();
                Pen p2 = new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0x6B, 0x00)), 1.5); p2.Freeze();

                dc.DrawGeometry(null, p1, Geometry.Parse(Diamond(cx, cy, 58)));
                dc.DrawGeometry(null, p2, Geometry.Parse(Diamond(cx, cy, 82)));
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x59, 0xFF, 0x8C, 0x00)), null,
                                Geometry.Parse(Diamond(cx, cy, 26)));

                FormattedText t = Text("FOOL", head, 22, amber, FontWeights.Bold);
                dc.DrawText(t, new Point(cx - t.Width / 2, cy + 104));
            }
            return v;
        }

        static string Diamond(double cx, double cy, double r)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "M{0},{1} L{2},{3} L{0},{4} L{5},{3} Z",
                cx, cy - r, cx + r, cy, cy + r, cx - r);
        }

        // ---------- output ----------

        static void Save(DrawingVisual v, string path)
        {
            RenderTargetBitmap rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(path))
                enc.Save(fs);
        }
    }
}
