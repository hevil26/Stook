// Stook: works out what is on a page. Lines, paragraphs, tables and pictures, in reading order.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Stook
{
    static class PdfiumLayout
    {
        const string L = "pdfium";
        [StructLayout(LayoutKind.Sequential)] public struct Matrix { public float A, B, C, D, E, F; }
        [DllImport(L)] public static extern double FPDFText_GetFontSize(IntPtr text, int i);
        [DllImport(L)] public static extern int FPDFText_GetFontWeight(IntPtr text, int i);
        [DllImport(L)] public static extern uint FPDFText_GetFontInfo(IntPtr text, int i, byte[] name, uint size, out int flags);
        [DllImport(L)] public static extern int FPDFText_GetFillColor(IntPtr text, int i, out uint r, out uint g, out uint b, out uint a);
        [DllImport(L)] public static extern int FPDFText_GetMatrix(IntPtr text, int i, out Matrix m);
        [DllImport(L)] public static extern int FPDFPage_GetRotation(IntPtr page);
        [DllImport(L)] public static extern int FPDFPageObj_GetMatrix(IntPtr o, out Matrix m);
        [DllImport(L)] public static extern int FPDFFormObj_CountObjects(IntPtr o);
        [DllImport(L)] public static extern IntPtr FPDFFormObj_GetObject(IntPtr o, uint i);
        [DllImport(L)] public static extern int FPDFPath_GetDrawMode(IntPtr o, out int fill, out int stroke);
        [DllImport(L)] public static extern int FPDFPath_CountSegments(IntPtr o);
        [DllImport(L)] public static extern IntPtr FPDFPath_GetPathSegment(IntPtr o, int i);
        [DllImport(L)] public static extern int FPDFPathSegment_GetPoint(IntPtr s, out float x, out float y);
        [DllImport(L)] public static extern int FPDFPathSegment_GetType(IntPtr s);
        [DllImport(L)] public static extern int FPDFPathSegment_GetClose(IntPtr s);
    }

    // Everything is in points from the top left corner of the page.
    class Box { public double X, Y, R, B; public double W { get { return R - X; } } public double H { get { return B - Y; } } public void Add(Box o) { X = Math.Min(X, o.X); Y = Math.Min(Y, o.Y); R = Math.Max(R, o.R); B = Math.Max(B, o.B); } }
    class Word : Box { public string T; public double Size; public bool Bold, Italic, Glued; public string Font; public int Colour; } // Glued: no space before it
    class Line : Box
    {
        public List<Word> Words = new List<Word>();
        public Line(IEnumerable<Word> w) { X = Y = 1e9; R = B = -1e9; foreach (var x in w) { Words.Add(x); Add(x); } }
        public double Size { get { return Words.OrderByDescending(w => w.T.Length).First().Size; } }
        public bool Bold { get { return Words.All(w => w.Bold); } }
        public string Text { get { var s = new StringBuilder(); foreach (var w in Words) { if (s.Length > 0 && !w.Glued) s.Append(' '); s.Append(w.T); } return s.ToString().Replace("\u0002", "-"); } }
    }
    class Block : Box { }
    class Para : Block { public List<Line> Lines = new List<Line>(); public double Left, Right; } // Left and Right: the column it stands in
    class Grid : Block { public double[] Xs, Ys; public List<Line>[,] Cells; public string Text(int r, int c) { return Cells[r, c] == null ? "" : string.Concat(Cells[r, c].Select((l, i) => (i == 0 || l.Words[0].Glued ? "" : " ") + l.Text)); } public int Rows { get { return Cells.GetLength(0); } } public int Cols { get { return Cells.GetLength(1); } } }
    class Figure : Block { }

    public partial class Engine
    {
        internal List<Block> Layout(Doc d, int page)
        {
            var words = new List<Word>(); var odd = new List<Word>(); var lines = new List<Box>(); var figures = new List<Box>(); double pw = d.Sizes[page * 2], ph = d.Sizes[page * 2 + 1];
            lock (gate)
            {
                if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed");
                IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page); if (p == IntPtr.Zero) return new List<Block>();
                IntPtr t = Pdfium.FPDFText_LoadPage(p);
                try
                {
                    if (t != IntPtr.Zero) ReadWords(p, t, pw, ph, words, odd);
                    var one = new PdfiumLayout.Matrix { A = 1, D = 1 };
                    for (int i = 0, n = PdfiumMore.FPDFPage_CountObjects(p); i < n; i++) Shapes(p, PdfiumMore.FPDFPage_GetObject(p, i), one, pw, ph, lines, figures, 0);
                }
                finally { if (t != IntPtr.Zero) Pdfium.FPDFText_ClosePage(t); Pdfium.FPDF_ClosePage(p); }
            }
            var blocks = new List<Block>(); foreach (var g in Ruled(lines, words)) blocks.Add(g);
            foreach (var b in blocks.Cast<Grid>()) words.RemoveAll(w => Inside(b, w));
            Flow(Lines(words), blocks); if (odd.Count > 0) blocks.Add(One(new Line(odd)));
            // A picture behind the words is a background: it stays out, or the words would come twice.
            foreach (var f in figures.Where(f => f.W > 8 && f.H > 8)) if (f.W * f.H < pw * ph * .6 || words.Count(w => Inside(f, w)) < 5) blocks.Add(new Figure { X = f.X, Y = f.Y, R = f.R, B = f.B });
            return Sorted(blocks);
        }
        static bool Inside(Box o, Box w) { double x = (w.X + w.R) / 2, y = (w.Y + w.B) / 2; return x >= o.X - 1 && x <= o.R + 1 && y >= o.Y - 1 && y <= o.B + 1; }
        static Para One(Line l) { var p = new Para { X = l.X, Y = l.Y, R = l.R, B = l.B, Left = l.X, Right = l.R }; p.Lines.Add(l); return p; }

        // Text blocks are already in reading order. Tables and pictures go in front of the first text that starts below them.
        static List<Block> Sorted(List<Block> all)
        {
            var r = all.Where(b => b is Para || b is Grid && ((Grid)b).Xs == null).ToList();
            foreach (var b in all.Where(b => !r.Contains(b)).OrderBy(b => b.Y).ToList())
            {
                int at = r.FindIndex(o => o.Y >= b.Y - 1 && o.X < b.R && o.R > b.X); if (at < 0) at = r.FindLastIndex(o => o.X < b.R && o.R > b.X) + 1; if (at == 0 && r.Count > 0 && r[0].Y < b.Y && !r.Any(o => o.X < b.R && o.R > b.X)) at = r.Count;
                r.Insert(at, b);
            }
            return r;
        }

        static Box Spot(IntPtr p, double pw, double ph, double l, double t, double r, double b) { var q = Box(p, l, t, r, b); return new Box { X = q[0] * pw, Y = q[1] * ph, R = (q[0] + q[2]) * pw, B = (q[1] + q[3]) * ph }; }

        static void ReadWords(IntPtr p, IntPtr t, double pw, double ph, List<Word> words, List<Word> odd)
        {
            int n = Pdfium.FPDFText_CountChars(t), turn = PdfiumLayout.FPDFPage_GetRotation(p); Word w = null; bool space = true; var name = new byte[200];
            for (int i = 0; i < n; i++)
            {
                uint c = Pdfium.FPDFText_GetUnicode(t, i); if (c == 0xFFFE) c = 2; // a word cut in two at the end of a line
                if (c >= 0xDC00 && c < 0xE000 && i > 0) { uint a = Pdfium.FPDFText_GetUnicode(t, i - 1); if (a >= 0xD800 && a < 0xDC00) c = 0x10000 + (a - 0xD800 << 10) + (c - 0xDC00); } // maths letters and emoji come in two halves
                if (c == ' ' || c == '\t' || c == 0xA0 || c == '\r' || c == '\n' || c == 0) { w = null; space = true; continue; }
                if (c < 32 && c != 2 || c > 0x10FFFF || c >= 0xD800 && c < 0xE000) continue;
                Pdfium.RectF q; if (Pdfium.FPDFText_GetLooseCharBox(t, i, out q) == 0) continue;
                var b = Spot(p, pw, ph, q.Left, q.Top, q.Right, q.Bottom); if (b.W <= 0 && b.H <= 0) continue;
                PdfiumLayout.Matrix m; PdfiumLayout.FPDFText_GetMatrix(t, i, out m);
                // the size a letter is given is not the size it is seen at: that takes the matrix's height, which is its area over its width
                double size = Math.Round(PdfiumLayout.FPDFText_GetFontSize(t, i) * Math.Abs(m.A * m.D - m.B * m.C) / Math.Sqrt(m.A * m.A + m.B * m.B), 1); if (!(size >= 1.5)) size = Math.Round(b.H / 1.17, 1); int flags; uint len = PdfiumLayout.FPDFText_GetFontInfo(t, i, name, 200, out flags);
                string font = len > 1 && len <= 200 ? Encoding.UTF8.GetString(name, 0, (int)len - 1) : ""; uint cr, cg, cb, ca; PdfiumLayout.FPDFText_GetFillColor(t, i, out cr, out cg, out cb, out ca);
                bool bold = PdfiumLayout.FPDFText_GetFontWeight(t, i) >= 600 || (flags & 0x40000) != 0 || font.IndexOf("bold", StringComparison.OrdinalIgnoreCase) >= 0 || font.IndexOf("black", StringComparison.OrdinalIgnoreCase) >= 0;
                bool italic = (flags & 64) != 0 || font.IndexOf("italic", StringComparison.OrdinalIgnoreCase) >= 0 || font.IndexOf("oblique", StringComparison.OrdinalIgnoreCase) >= 0; int colour = (int)(cr << 16 | cg << 8 | cb);
                bool aside = Math.Abs(Math.IEEERemainder(Math.Atan2(m.B, m.A) - turn * Math.PI / 2, 2 * Math.PI)) > .1;
                string ch = char.ConvertFromUtf32((int)c);
                if (w != null && (b.X - w.R > size * .28 || (aside ? w.X - b.R > size * .28 || b.Y - w.B > size * .28 || w.Y - b.B > size * .28 : Math.Abs(b.B - w.B) > size * .6 || (Right.IsMatch(ch) ? w.X - b.R > size * .28 : b.X < w.X - size)))) { w = null; space = true; }
                if (w != null && w.Bold == bold && w.Italic == italic && w.Font == font && w.Colour == colour && Math.Abs(w.Size - size) < .3 && w.T.Length < 400) { w.T += ch; w.Add(b); continue; }
                bool glued = w != null && !space; w = new Word { T = ch, X = b.X, Y = b.Y, R = b.R, B = b.B, Size = size, Bold = bold, Italic = italic, Font = font, Colour = colour, Glued = glued }; space = false; (aside ? odd : words).Add(w);
            }
        }

        static PdfiumLayout.Matrix Times(PdfiumLayout.Matrix m, PdfiumLayout.Matrix n) { return new PdfiumLayout.Matrix { A = m.A * n.A + m.B * n.C, B = m.A * n.B + m.B * n.D, C = m.C * n.A + m.D * n.C, D = m.C * n.B + m.D * n.D, E = m.E * n.A + m.F * n.C + n.E, F = m.E * n.B + m.F * n.D + n.F }; }

        // Straight lines, and where the pictures are.
        static void Shapes(IntPtr page, IntPtr o, PdfiumLayout.Matrix outer, double pw, double ph, List<Box> lines, List<Box> figures, int depth)
        {
            int type = o == IntPtr.Zero ? 0 : PdfiumMore.FPDFPageObj_GetType(o); if (type != 2 && type != 3 && type != 5 || depth > 5 || lines.Count > 20000) return;
            PdfiumLayout.Matrix own; if (PdfiumLayout.FPDFPageObj_GetMatrix(o, out own) == 0) return; var m = Times(own, outer);
            if (type == 5) { for (int i = 0, n = PdfiumLayout.FPDFFormObj_CountObjects(o); i < n; i++) Shapes(page, PdfiumLayout.FPDFFormObj_GetObject(o, (uint)i), m, pw, ph, lines, figures, depth + 1); return; }
            if (type == 3)
            {
                double[] xs = { m.E, m.E + m.A, m.E + m.C, m.E + m.A + m.C }, ys = { m.F, m.F + m.B, m.F + m.D, m.F + m.B + m.D }; var b = Spot(page, pw, ph, xs.Min(), ys.Max(), xs.Max(), ys.Min());
                b.X = Math.Max(0, b.X); b.Y = Math.Max(0, b.Y); b.R = Math.Min(pw, b.R); b.B = Math.Min(ph, b.B); if (b.W > 0 && b.H > 0) figures.Add(b); return;
            }
            int fill, stroke; if (PdfiumLayout.FPDFPath_GetDrawMode(o, out fill, out stroke) == 0 || fill == 0 && stroke == 0) return;
            double sx = 0, sy = 0, ax = 0, ay = 0;
            for (int i = 0, n = PdfiumLayout.FPDFPath_CountSegments(o); i < n; i++)
            {
                IntPtr s = PdfiumLayout.FPDFPath_GetPathSegment(o, i); float fx, fy; if (s == IntPtr.Zero || PdfiumLayout.FPDFPathSegment_GetPoint(s, out fx, out fy) == 0) continue;
                double x = fx * m.A + fy * m.C + m.E, y = fx * m.B + fy * m.D + m.F; int kind = PdfiumLayout.FPDFPathSegment_GetType(s);
                if (kind == 2) { sx = x; sy = y; } else if (kind == 0) Straight(page, pw, ph, ax, ay, x, y, lines);
                if (PdfiumLayout.FPDFPathSegment_GetClose(s) != 0) Straight(page, pw, ph, x, y, sx, sy, lines); ax = x; ay = y;
            }
        }
        static void Straight(IntPtr page, double pw, double ph, double x1, double y1, double x2, double y2, List<Box> lines)
        {
            if (Math.Abs(x1 - x2) > .7 && Math.Abs(y1 - y2) > .7) return; var b = Spot(page, pw, ph, Math.Min(x1, x2), Math.Max(y1, y2), Math.Max(x1, x2), Math.Min(y1, y2)); if (Math.Max(b.W, b.H) >= 5) lines.Add(b);
        }

        // ---- tables drawn with lines

        static List<double> Steps(IEnumerable<double> v) { var r = new List<double>(); foreach (double x in v.OrderBy(x => x)) if (r.Count == 0 || x - r[r.Count - 1] > 3) r.Add(x); return r; }

        static List<Grid> Ruled(List<Box> lines, List<Word> words)
        {
            var found = new List<Grid>(); var left = new List<Box>(lines);
            while (left.Count > 0)
            {
                var part = new List<Box> { left[left.Count - 1] }; left.RemoveAt(left.Count - 1); // every line that touches, directly or through others
                for (int i = 0; i < part.Count; i++) { var a = part[i]; for (int k = left.Count - 1; k >= 0; k--) { var b = left[k]; if (b.X <= a.R + 2 && b.R >= a.X - 2 && b.Y <= a.B + 2 && b.B >= a.Y - 2) { part.Add(b); left.RemoveAt(k); } } }
                var v = part.Where(b => b.H > b.W).ToList(); var h = part.Where(b => b.W >= b.H).ToList(); var xs = Steps(v.Select(b => b.X)); var ys = Steps(h.Select(b => b.Y)); if (xs.Count < 3 || ys.Count < 3 || xs.Count > 100 || ys.Count > 1000) continue;
                foreach (double y in Unruled(words, xs, ys)) { ys.Add(y); h.Add(new Box { X = xs[0], R = xs[xs.Count - 1], Y = y, B = y }); } ys.Sort();
                int rows = ys.Count - 1, cols = xs.Count - 1; var cells = new List<Word>[rows, cols]; int used = 0; var g = new Grid { X = xs[0], R = xs[cols], Y = ys[0], B = ys[rows], Xs = xs.ToArray(), Ys = ys.ToArray(), Cells = new List<Line>[rows, cols] };
                foreach (var w in words.Where(w => Inside(g, w)))
                {
                    double cx = (w.X + w.R) / 2, cy = (w.Y + w.B) / 2; int c = Math.Max(0, Math.Min(cols - 1, xs.FindLastIndex(x => x <= cx))), r = Math.Max(0, Math.Min(rows - 1, ys.FindLastIndex(y => y <= cy)));
                    // no line on the left or above means it is one bigger cell
                    while (c > 0 && !v.Any(b => Math.Abs(b.X - xs[c]) <= 3 && b.Y <= cy && b.B >= cy)) c--; while (r > 0 && !h.Any(b => Math.Abs(b.Y - ys[r]) <= 3 && b.X <= cx && b.R >= cx)) r--;
                    if (cells[r, c] == null) { cells[r, c] = new List<Word>(); used++; } cells[r, c].Add(w);
                }
                if (used < Math.Max(3, rows * cols / 5)) continue; // a chart, not a table
                for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) if (cells[r, c] != null) g.Cells[r, c] = Mend(Lines(cells[r, c]).Select(l => new Line(Order(l.SelectMany(s => s.Words)))).ToList(), xs[c + 1] - xs[c]);
                if (!found.Any(o => o.X <= g.X + 1 && o.R >= g.R - 1 && o.Y <= g.Y + 1 && o.B >= g.B - 1)) found.Add(g);
            }
            return found;
        }

        // An amount, a count or a date. A year alone is not one: it is often the second half of a date.
        const string Month = @"(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*";
        static readonly Regex Value = new Regex(@"^([-−+(]?(₹|rs\.?|inr|[$€£])? ?[-−+]?(?!(19|20)\d\d$)(\d+|\d{1,3}(,\d{2,3})*,\d{3})(\.\d{1,3})?\)?( ?([cd]r\.?|%))?|(\d{1,2}[-/. ](\d{1,2}|" + Month + @")([-/., ]+\d{2,4})?|" + Month + @" \d{1,2}(, ?\d{4})?|\d{4}-\d\d-\d\d)( \d\d:\d\d.*)?)$", RegexOptions.IgnoreCase);

        // Where rows part that have no line between them, as in a bank statement.
        static List<double> Unruled(List<Word> words, List<double> xs, List<double> ys)
        {
            var cuts = new List<double>(); int drawn = 0, seen = 0, cols = xs.Count - 1; var box = new Box { X = xs[0], R = xs[cols] };
            for (int b = 0; b + 1 < ys.Count; b++)
            {
                box.Y = ys[b]; box.B = ys[b + 1]; var rows = Lines(words.Where(w => Inside(box, w) && (w.Y + w.B) / 2 >= box.Y && (w.Y + w.B) / 2 < box.B).ToList()).Select(r => new Line(r.SelectMany(s => s.Words))).ToList();
                var text = rows.Select(r => { var t = new string[cols]; foreach (var c in r.Words.GroupBy(w => Math.Max(0, Math.Min(cols - 1, xs.FindLastIndex(x => x <= (w.X + w.R) / 2))))) t[c.Key] = new Line(c).Text; return t; }).ToList();
                int end = Enumerable.Range(0, cols).LastOrDefault(c => text.Any(t => t[c] != null && Value.IsMatch(t[c]))), last = -1, starts = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    // A row has a figure in the last column of figures, or two figures and a first cell. The second line of a cell has neither. An amount alone starts a row too, but is no proof that lines are missing.
                    var t = text[i]; var v = t.Where(s => s != null && Value.IsMatch(s)).ToList(); bool sure = t[end] != null && Value.IsMatch(t[end]) || t[0] != null && v.Count > 1; if (v.Count == 0 || t.Count(s => s != null) < 2 || !sure && !v.Any(s => Regex.IsMatch(s, @"\.\d\d\D*$"))) continue;
                    if (last >= 0)
                    {
                        // the widest gap parts them, or the last one when they are all alike
                        double wide = 0; int at = i; for (int k = last + 1; k <= i; k++) { double gap = (rows[k].Y + rows[k].B - rows[k - 1].Y - rows[k - 1].B) / 2; if (gap >= wide - 1) { wide = Math.Max(wide, gap); at = k; } }
                        cuts.Add((rows[at].Y + rows[at].B + rows[at - 1].Y + rows[at - 1].B) / 4);
                    }
                    last = i; if (sure) starts++;
                }
                seen += starts; if (starts > 0) drawn++;
            }
            return seen >= drawn * 1.5 ? cuts : new List<double>(); // when nearly every row has its lines, a cell with two amounts is one cell
        }

        // A long number that ran over to the next line of its cell is still one number, but two amounts are not.
        static List<Line> Mend(List<Line> cell, double width)
        {
            for (int i = 1; cell != null && i < cell.Count; i++) { var a = cell[i - 1]; var w = cell[i].Words[0]; if (a.Words.Count == 1 && a.W > width * .7 && char.IsDigit(a.Words[0].T[a.Words[0].T.Length - 1]) && char.IsDigit(w.T[0]) && !(Value.IsMatch(a.Words[0].T) && !Value.IsMatch(a.Words[0].T + w.T))) w.Glued = true; }
            return cell;
        }

        // ---- lines of text, each split where there is a wide gap

        static List<List<Line>> Lines(List<Word> words)
        {
            var rows = new List<List<Word>>(); List<Word> row = null; double mid = 0, high = 0;
            foreach (var w in words.OrderBy(w => (w.Y + w.B) / 2)) { double m = (w.Y + w.B) / 2; if (row == null || m - mid > Math.Min(high, w.H) * .5) { row = new List<Word>(); rows.Add(row); mid = m; high = w.H; } row.Add(w); high = Math.Max(high, w.H); }
            return rows.Select(r =>
            {
                var segs = new List<Line>(); List<Word> s = null; Word last = null;
                foreach (var w in r.OrderBy(w => w.X)) { if (s == null || w.X - last.R > Math.Max(w.Size, last.Size) * 1.4) { if (s != null) segs.Add(new Line(Order(s))); s = new List<Word>(); } s.Add(w); last = w; }
                segs.Add(new Line(Order(s))); return segs;
            }).ToList();
        }

        // Arabic, Hebrew and Urdu are read from the right. PDFium has the letters of each word in order, but the words are placed by where they stand.
        const string R2L = @"\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFC"; static readonly Regex Right = new Regex("[" + R2L + "]"), Left = new Regex(@"[\p{L}-[" + R2L + "]]");
        static bool Rtl(IEnumerable<Word> words) { int n = 0; foreach (var w in words) n += Right.Matches(w.T).Count - Left.Matches(w.T).Count; return n > 0; }
        static IEnumerable<Word> Order(IEnumerable<Word> words)
        {
            if (!Rtl(words)) return words; var v = words.OrderBy(w => w.X).ToList(); var r = new List<Word>();
            for (int i = v.Count - 1; i >= 0; i--)
            {
                int k = i; if (char.IsLetterOrDigit(v[i].T[0])) for (int j = i; j >= 0 && !Right.IsMatch(v[j].T); j--) if (Left.IsMatch(v[j].T)) k = j; // Latin words, and the numbers after them, are read from the left
                r.AddRange(v.GetRange(k, i - k + 1)); i = k;
            }
            return r;
        }

        static readonly Regex Bullet = new Regex(@"^([•▪●○◦■□–—*§·\-]|\(?([0-9]{1,3}|[a-zA-Z]|[ivxIVX]{1,4})[.)])$");

        // Goes down the page. Where text stands side by side it is either a table or columns of prose.
        static void Flow(List<List<Line>> rows, List<Block> blocks)
        {
            var plain = new List<Line>();
            for (int k = 0; k < rows.Count; )
            {
                var cols = new List<double[]>(); int m = k, most = 0;
                for (; m < rows.Count; m++)
                {
                    if (m > k && rows[m].Min(s => s.Y) - rows[m - 1].Max(s => s.B) > rows[m].Max(s => s.H) * 2.2) break;
                    var next = Merge(cols, rows[m]); if (next.Count < most || m > k && next.Count == 1) break; cols = next; most = Math.Max(most, cols.Count);
                }
                int end = m; if (cols.Count >= 2)
                {
                    var side = rows.GetRange(k, end - k); if (end - k >= 4 && Prose(side, cols)) { Break(plain, blocks); foreach (var c in cols) { var one = side.SelectMany(r => r).Where(s => s.X >= c[0] - 1 && s.R <= c[1] + 1).ToList(); Break(one, blocks); } k = end; continue; }
                    int a = k; while (a < end && rows[a].Count < 2) a++; while (end > a && rows[end - 1].Count < 2) end--;
                    if (a == k && end - a >= (cols.Count > 2 ? 2 : 3) && !(cols.Count == 2 && rows.GetRange(a, end - a).All(r => r.Count < 2 || Bullet.IsMatch(r[0].Text)))) { Break(plain, blocks); blocks.Add(Aligned(rows.GetRange(a, end - a), cols)); k = end; continue; }
                }
                plain.Add(new Line(Order(rows[k].SelectMany(s => s.Words)))); k++;
            }
            Break(plain, blocks);
        }
        static List<double[]> Merge(List<double[]> cols, List<Line> row)
        {
            var all = cols.Select(c => new[] { c[0], c[1] }).Concat(row.Select(s => new[] { s.X, s.R })).OrderBy(c => c[0]).ToList(); var r = new List<double[]>();
            foreach (var c in all) if (r.Count > 0 && c[0] - r[r.Count - 1][1] < 4) r[r.Count - 1][1] = Math.Max(r[r.Count - 1][1], c[1]); else r.Add(c); return r;
        }
        // Columns of prose are filled with long lines. In a table at most one column is.
        static bool Prose(List<List<Line>> rows, List<double[]> cols)
        {
            int full = 0; foreach (var c in cols) { var s = rows.SelectMany(r => r).Where(x => x.X >= c[0] - 1 && x.R <= c[1] + 1).ToList(); if (s.Count >= 4 && s.Average(x => x.Text.Length) > 18 && s.Count(x => x.W > (c[1] - c[0]) * .7) >= s.Count * .6) full++; }
            return full == cols.Count;
        }
        static Grid Aligned(List<List<Line>> rows, List<double[]> cols)
        {
            var kept = new List<List<Line>[]>(); var ys = new List<double>(); double bottom = 0;
            foreach (var row in rows)
            {
                // a line that only carries on in one column belongs to the row above
                bool more = kept.Count > 0 && row.Count == 1 && row[0].X >= cols[1][0] - 1 && row[0].Y - bottom < row[0].H * .5; if (!more) { kept.Add(new List<Line>[cols.Count]); ys.Add(row.Min(s => s.Y)); } var to = kept[kept.Count - 1];
                foreach (var s in row) { int c = Math.Max(0, cols.FindLastIndex(x => x[0] <= s.X + 1)); if (to[c] == null) to[c] = new List<Line>(); to[c].Add(s); } bottom = row.Max(s => s.B);
            }
            ys.Add(bottom); var g = new Grid { X = cols[0][0], R = cols[cols.Count - 1][1], Y = ys[0], B = bottom, Ys = ys.ToArray(), Cells = new List<Line>[kept.Count, cols.Count] }; g.Xs = new[] { g.X }.Concat(Enumerable.Range(1, cols.Count - 1).Select(c => (cols[c - 1][1] + cols[c][0]) / 2)).Concat(new[] { g.R }).ToArray();
            for (int r = 0; r < kept.Count; r++) for (int c = 0; c < cols.Count; c++) g.Cells[r, c] = Mend(kept[r][c], g.Xs[c + 1] - g.Xs[c]); return g;
        }

        // ---- lines to paragraphs

        static void Break(List<Line> lines, List<Block> blocks)
        {
            if (lines.Count == 0) return; double left = lines.Min(l => l.X), right = lines.Max(l => l.R); Para p = null; double step = 0;
            foreach (var l in lines)
            {
                var last = p == null ? null : p.Lines[p.Lines.Count - 1]; double gap = last == null ? 0 : l.Y - last.Y; string first = l.Words[0].T; bool rtl = Rtl(l.Words); Func<Line, double> from = o => rtl ? -o.R : o.X;
                bool on = last != null && Math.Abs(l.Size - last.Size) < .7 && l.Bold == last.Bold && gap > 0 && gap < (step > 0 ? step * 1.25 : l.Size * 1.9) && Rtl(last.Words) == rtl && (rtl ? last.X < left + (right - left) * .2 : last.R > right - (right - left) * .2)
                    && Math.Abs(from(l) - from(p.Lines.Count > 1 ? p.Lines[1] : last)) < (p.Lines.Count > 1 ? 3 : l.Size * 3.5) && !(Bullet.IsMatch(first) && l.Words.Count > 1);
                if (!on) { p = One(l); p.Left = left; p.Right = right; blocks.Add(p); step = 0; } else { p.Lines.Add(l); p.Add(l); step = step == 0 ? gap : (step + gap) / 2; }
            }
            lines.Clear();
        }
    }
}
