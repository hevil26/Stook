// Stook: puts things on top of pages. Text, shapes, pictures, signatures, page numbers, watermarks, and black boxes.
// Words are drawn as outlines, so every language looks right and no font has to be packed into the PDF.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Stook
{
    // One thing on a page. Everything is in points from the top left corner of the page as it is seen.
    public class Item
    {
        public int Page; public string Kind, Text, Font = "Arial", Photo; public double X, Y, W, H, Size = 12, Width = 1.5, Turn, Strength = 1; public bool Bold, Italic, Fill, Up, Clear, Middle; public Color Colour = Color.Black; public List<double[]> Points;
    }

    // Turns items into drawing commands.
    static class Sheets
    {
        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static string Rgb(Color c, string op) { return N(c.R / 255.0) + " " + N(c.G / 255.0) + " " + N(c.B / 255.0) + " " + op + "\n"; }

        static FontFamily Family(string name) { try { return new FontFamily(name); } catch (ArgumentException) { return new FontFamily("Arial"); } }
        // The outlines of some text. Its lines are 1.2 times the letter size apart, as on the screen.
        public static GraphicsPath Outline(Item i)
        {
            var p = new GraphicsPath(FillMode.Winding); bool indian = i.Text.Any(c => c >= 0x900 && c <= 0xDFF);
            using (var f = Family(indian ? "Nirmala UI" : i.Font)) using (var s = new StringFormat(StringFormat.GenericTypographic))
            {
                var style = (i.Bold ? FontStyle.Bold : 0) | (i.Italic ? FontStyle.Italic : 0); if (!f.IsStyleAvailable(style)) style = f.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold; s.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
                double high = (f.GetCellAscent(style) + f.GetCellDescent(style)) / (double)f.GetEmHeight(style), y = i.Y + (1.2 - high) / 2 * i.Size;
                foreach (string line in i.Text.Replace("\r", "").Split('\n')) { if (line.Trim() != "") p.AddString(line, f, (int)style, (float)i.Size, new PointF((float)i.X, (float)y), s); y += i.Size * 1.2; }
            }
            return p;
        }
        internal static void Trace(GraphicsPath p, StringBuilder o)
        {
            if (p.PointCount == 0) return; var d = p.PathData; for (int i = 0; i < d.Points.Length; i++)
            {
                int t = d.Types[i] & 7; if (t == 0) o.Append(N(d.Points[i].X) + " " + N(d.Points[i].Y) + " m\n"); else if (t == 1) o.Append(N(d.Points[i].X) + " " + N(d.Points[i].Y) + " l\n");
                else { o.Append(string.Join(" ", Enumerable.Range(i, 3).Select(k => N(d.Points[k].X) + " " + N(d.Points[k].Y))) + " c\n"); i += 2; } if ((d.Types[i] & 0x80) != 0) o.Append("h\n");
            }
            o.Append("f\n");
        }

        // m: where the top left corner of the seen page is, and which way is right and down. picture and level give the names to use.
        public static string Commands(double[] corner, IEnumerable<Item> items, Func<Item, string> picture, Func<double, string> level)
        {
            var o = new StringBuilder(string.Join(" ", corner.Select(v => v.ToString("0.######", CultureInfo.InvariantCulture))) + " cm\n"); const double K = .5523;
            foreach (var i in items)
            {
                o.Append("q\n"); if (i.Strength < 1) o.Append(level(i.Strength) + " gs\n"); o.Append(Rgb(i.Colour, "rg") + Rgb(i.Colour, "RG") + N(i.Width) + " w 1 J 1 j\n"); double r = i.X + i.W, b = i.Y + i.H;
                if (i.Kind == "text")
                    using (var p = Outline(i))
                    {
                        if (i.Middle || i.Turn != 0) { var z = p.GetBounds(); using (var m = new Matrix()) { m.Translate((float)(i.X + i.W / 2), (float)(i.Y + i.H / 2)); m.Rotate((float)i.Turn); m.Translate(-z.X - z.Width / 2, -z.Y - z.Height / 2); p.Transform(m); } }
                        Trace(p, o);
                    }
                else if (i.Kind == "line") o.Append(i.Up ? N(i.X) + " " + N(b) + " m " + N(r) + " " + N(i.Y) + " l S\n" : N(i.X) + " " + N(i.Y) + " m " + N(r) + " " + N(b) + " l S\n");
                else if (i.Kind == "box") o.Append("0 j " + N(i.X) + " " + N(i.Y) + " " + N(i.W) + " " + N(i.H) + " re " + (i.Fill ? "f" : "S") + "\n");
                else if (i.Kind == "oval") { double x = i.X + i.W / 2, y = i.Y + i.H / 2, a = i.W / 2, c = i.H / 2; o.Append(N(r) + " " + N(y) + " m " + string.Join(" ", new[] { r, y + c * K, x + a * K, b, x, b }.Select(N)) + " c " + string.Join(" ", new[] { x - a * K, b, i.X, y + c * K, i.X, y }.Select(N)) + " c " + string.Join(" ", new[] { i.X, y - c * K, x - a * K, i.Y, x, i.Y }.Select(N)) + " c " + string.Join(" ", new[] { x + a * K, i.Y, r, y - c * K, r, y }.Select(N)) + " c h " + (i.Fill ? "f" : "S") + "\n"); }
                else if (i.Kind == "ink" && i.Points != null) foreach (var l in i.Points.Where(l => l.Length >= 2)) { o.Append(N(i.X + l[0]) + " " + N(i.Y + l[1]) + " m\n"); if (l.Length < 4) o.Append(N(i.X + l[0] + .1) + " " + N(i.Y + l[1]) + " l\n"); for (int k = 2; k + 1 < l.Length; k += 2) o.Append(N(i.X + l[k]) + " " + N(i.Y + l[k + 1]) + " l\n"); o.Append("S\n"); }
                else if (i.Kind == "photo") o.Append(N(i.W) + " 0 0 " + N(-i.H) + " " + N(i.X) + " " + N(b) + " cm " + picture(i) + " Do\n");
                o.Append("Q\n");
            }
            return o.ToString();
        }

        // A picture with its see-through parts. clear: white paper becomes see-through, for a signature that was photographed.
        public static void See(Photo p, bool clear, out int w, out int h, out byte[] rgb, out byte[] mask)
        {
            using (var b = Engine.Upright(p, 1800))
            {
                w = b.Width; h = b.Height; rgb = new byte[w * h * 3]; mask = new byte[w * h]; var l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var row = new byte[w * 4];
                try { for (int y = 0; y < h; y++) { Marshal.Copy(new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), row, 0, row.Length); for (int x = 0; x < w; x++) { int at = (y * w + x) * 3, s = x * 4, light = (row[s] + row[s + 1] + row[s + 2]) / 3; rgb[at] = row[s + 2]; rgb[at + 1] = row[s + 1]; rgb[at + 2] = row[s]; mask[y * w + x] = clear ? (byte)(row[s + 3] * Math.Max(0, Math.Min(1, (205 - light) / 60.0))) : row[s + 3]; } } }
                finally { b.UnlockBits(l); }
            }
        }
    }

    public partial class Engine
    {
        internal static Bitmap Upright(Photo p, int most)
        {
            return WithPhoto(p.Path, delegate(Image i)
            {
                double k = Math.Min(1, most / (double)Math.Max(i.Width, i.Height)); var o = new Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)), PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(o)) using (var a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, o.Width, o.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a); }
                o.RotateFlip(Turns[p.Turn]); return o;
            });
        }

        // The picture as it will look on the page, see-through parts and all.
        public byte[] Cutout(string id, bool clear)
        {
            int w, h; byte[] rgb, mask; Sheets.See(GetPhoto(id), clear, out w, out h, out rgb, out mask); using (var b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) using (var m = new MemoryStream())
            {
                var l = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); var row = new byte[w * 4];
                try { for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) { int at = (y * w + x) * 3; row[x * 4] = rgb[at + 2]; row[x * 4 + 1] = rgb[at + 1]; row[x * 4 + 2] = rgb[at]; row[x * 4 + 3] = mask[y * w + x]; } Marshal.Copy(row, 0, new IntPtr(l.Scan0.ToInt64() + (long)y * l.Stride), row.Length); } } finally { b.UnlockBits(l); }
                b.Save(m, ImageFormat.Png); return m.ToArray();
            }
        }
        static uint Stream(IntPtr q, byte[] data) { uint s = QEdit.qpdf_oh_new_stream(q), n = QObj.qpdf_oh_new_null(q); QObj.qpdf_oh_replace_stream_data(q, s, data, new UIntPtr((uint)data.Length), n, n); return s; }
        static uint Sub(IntPtr q, uint o, string key) { uint v = Key(q, o, key); if (Type(q, v) != QObj.Dict) { v = QEdit.qpdf_oh_new_dictionary(q); Set(q, o, key, v); } return v; }

        // For each page: where the top left corner of what is seen lies in the PDF's own measure, and which way is right and down.
        Dictionary<int, double[]> Corners(Doc d, IEnumerable<int> pages)
        {
            var where = new Dictionary<int, double[]>(); foreach (int n in pages) lock (gate)
                {
                    if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed"); IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, n - 1); if (p == IntPtr.Zero) throw new UserError("Page " + n + " can’t be read."); double x, y, rx, ry, dx, dy, w = d.Sizes[n * 2 - 2], h = d.Sizes[n * 2 - 1];
                    QEdit.FPDF_DeviceToPage(p, 0, 0, Grid, Grid, 0, 0, 0, out x, out y); QEdit.FPDF_DeviceToPage(p, 0, 0, Grid, Grid, 0, Grid, 0, out rx, out ry); QEdit.FPDF_DeviceToPage(p, 0, 0, Grid, Grid, 0, 0, Grid, out dx, out dy); Pdfium.FPDF_ClosePage(p); where[n] = new[] { (rx - x) / w, (ry - y) / w, (dx - x) / h, (dy - y) / h, x, y };
                }
            return where;
        }
        // Adds drawing commands after everything that is on the page already.
        static void Append(IntPtr q, uint page, string draw)
        {
            uint old = Key(q, page, "/Contents"), all = QEdit.qpdf_oh_new_array(q); int open = 0, extra = 0; var was = Content(q, page); if (was != null) Tokens(was, out open, out extra); // some pages leave a changed measure behind, so every state they opened is closed first
            QEdit.qpdf_oh_append_item(q, all, Stream(q, Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("q\n", extra + 1)))));
            if (Type(q, old) == QObj.Array) for (int i = 0, m = QObj.qpdf_oh_get_array_n_items(q, old); i < m; i++) QEdit.qpdf_oh_append_item(q, all, QObj.qpdf_oh_get_array_item(q, old, i)); else if (Type(q, old) == QObj.Stream) QEdit.qpdf_oh_append_item(q, all, old);
            QEdit.qpdf_oh_append_item(q, all, Stream(q, Encoding.ASCII.GetBytes("\n" + string.Concat(Enumerable.Repeat("Q\n", open + 1)) + "q\n" + draw + "Q\n"))); Set(q, page, "/Contents", all);
        }

        // Writes the items at the end of their pages and leaves everything else in the PDF as it was.
        void Stamp(Doc d, List<Item> items, string side)
        {
            var pages = items.Select(i => i.Page).Distinct().OrderBy(p => p).ToArray(); if (pages.Length == 0) throw new UserError("There is nothing to add yet."); Check(d, pages); var where = Corners(d, pages);
            Change(d, side, delegate(IntPtr q)
            {
                QObj.qpdf_push_inherited_attributes_to_page(q); var photos = new Dictionary<string, uint>(); string tag = "/Stk" + Guid.NewGuid().ToString("N").Substring(0, 6);
                foreach (int n in pages)
                {
                    uint page = QObj.qpdf_get_page_n(q, new UIntPtr((uint)(n - 1))), res = Sub(q, page, "/Resources"); var levels = new List<double>();
                    string draw = Sheets.Commands(where[n], items.Where(i => i.Page == n), delegate(Item i)
                    {
                        string key = i.Photo + (i.Clear ? "c" : ""); uint s; if (!photos.TryGetValue(key, out s))
                        {
                            int w, h; byte[] rgb, mask; Sheets.See(GetPhoto(i.Photo), i.Clear, out w, out h, out rgb, out mask); uint m = Stream(q, mask); s = Stream(q, rgb);
                            foreach (uint o in new[] { m, s }) { uint k = QObj.qpdf_oh_get_dict(q, o); Set(q, k, "/Type", Name8(q, "/XObject")); Set(q, k, "/Subtype", Name8(q, "/Image")); Set(q, k, "/Width", QObj.qpdf_oh_new_integer(q, w)); Set(q, k, "/Height", QObj.qpdf_oh_new_integer(q, h)); Set(q, k, "/BitsPerComponent", QObj.qpdf_oh_new_integer(q, 8)); Set(q, k, "/ColorSpace", Name8(q, o == m ? "/DeviceGray" : "/DeviceRGB")); }
                            Set(q, QObj.qpdf_oh_get_dict(q, s), "/SMask", m); photos[key] = s;
                        }
                        string name = tag + "P" + photos.Keys.ToList().IndexOf(key); Set(q, Sub(q, res, "/XObject"), name, s); return name;
                    }, delegate(double v)
                    {
                        string name = tag + "G" + (int)Math.Round(v * 1000); if (!levels.Contains(v)) { levels.Add(v); uint g = QEdit.qpdf_oh_new_dictionary(q); Set(q, g, "/ca", QEdit.qpdf_oh_new_real_from_double(q, v, 3)); Set(q, g, "/CA", QEdit.qpdf_oh_new_real_from_double(q, v, 3)); Set(q, Sub(q, res, "/ExtGState"), name, g); } return name;
                    });
                    Append(q, page, draw);
                }
            });
        }
        public void Add(Doc d, List<Item> items, string target, bool over) { CheckAll(d); Finish(delegate(string side) { Stamp(d, items, side); }, target, d.Pages, d.Password, new[] { d.Path }, over); }

        // The same, held in memory so it can be looked at first.
        public Doc Try(Doc d, List<Item> items) { CheckAll(d); string t = Temp(); try { Stamp(d, items, t); return Hold(t, d.Password, d.Path); } finally { Wipe(t); } }

        public List<Item> Numbers(Doc d, string style, string own, string place, double size, int first, int start, string font, Color colour)
        {
            var r = new List<Item>(); int last = start + d.Pages - first; if (first < 1 || first > d.Pages) throw new UserError("There is no page " + first + " in this PDF."); size = Math.Max(5, Math.Min(60, size));
            for (int p = first; p <= d.Pages; p++)
            {
                int n = start + p - first; string t = style == "page" ? "Page " + n : style == "of" ? n + " of " + last : style == "own" ? (own ?? "").Replace("{n}", n.ToString()).Replace("{all}", last.ToString()) : n.ToString(); if (t.Trim() == "") throw new UserError("Type the words first.");
                var i = new Item { Page = p, Kind = "text", Text = t, Size = size, Font = font, Colour = colour }; double w = d.Sizes[p * 2 - 2], h = d.Sizes[p * 2 - 1]; RectangleF b; using (var o = Sheets.Outline(i)) b = o.GetBounds();
                i.X = place.EndsWith("l") ? 34 : place.EndsWith("r") ? w - 34 - b.Width : (w - b.Width) / 2; i.Y = place.StartsWith("t") ? 22 : h - 22 - size * 1.2; i.X -= b.X; r.Add(i);
            }
            return r;
        }
        public List<Item> Mark(Doc d, string text, string photo, double strength, double size, bool slant, Color colour)
        {
            var r = new List<Item>(); if (photo == null && string.IsNullOrWhiteSpace(text)) throw new UserError("Type the words first."); strength = Math.Max(.03, Math.Min(1, strength / 100)); size = Math.Max(5, Math.Min(100, size)) / 100;
            for (int p = 1; p <= d.Pages; p++)
            {
                double w = d.Sizes[p * 2 - 2], h = d.Sizes[p * 2 - 1];
                if (photo != null) { var f = GetPhoto(photo); double k = Math.Min(w * size / f.W, h * size / f.H); r.Add(new Item { Page = p, Kind = "photo", Photo = photo, W = f.W * k, H = f.H * k, X = (w - f.W * k) / 2, Y = (h - f.H * k) / 2, Strength = strength }); continue; }
                var i = new Item { Page = p, Kind = "text", Text = text.Trim(), Size = 100, Bold = true, Colour = colour, Strength = strength, Middle = true, W = w, H = h, Turn = slant ? -Math.Atan2(h, w) * 180 / Math.PI : 0 }; RectangleF b; using (var o = Sheets.Outline(i)) b = o.GetBounds(); if (b.Width < 1) throw new UserError("Type the words first.");
                double room = (slant ? Math.Sqrt(w * w + h * h) * .85 : w) * size; i.Size = Math.Min(100 * room / b.Width, 100 * h * .8 / Math.Max(1, b.Height)); r.Add(i);
            }
            return r;
        }

        // ---- black out

        // The page is made into a picture with the boxes already on it, so nothing that was under them is in the new file.
        public void Black(Doc d, List<Item> boxes, string target)
        {
            CheckAll(d); if (boxes.Count == 0) throw new UserError("Drag over the parts to black out first."); var hit = boxes.Select(b => b.Page).Distinct().OrderBy(p => p).ToArray(); Check(d, hit); string pics = Temp(), rest = Temp();
            try
            {
                using (var w = new PhotoPdf(pics))
                {
                    foreach (int p in hit)
                        using (var b = Shot(d, p, 200))
                        {
                            using (var g = Graphics.FromImage(b)) foreach (var x in boxes.Where(x => x.Page == p)) { int l = (int)Math.Floor(x.X * b.Width), t = (int)Math.Floor(x.Y * b.Height); g.FillRectangle(Brushes.Black, l, t, (int)Math.Ceiling((x.X + x.W) * b.Width) - l, (int)Math.Ceiling((x.Y + x.H) * b.Height) - t); }
                            double pw = d.Sizes[p * 2 - 2], ph = d.Sizes[p * 2 - 1]; w.Page(w.Picture(Jpeg(b, 92), b.Width, b.Height, "/DeviceRGB", "/DCTDecode"), pw, ph, new[] { pw, 0, 0, ph, 0, 0 });
                        }
                    w.End();
                }
                var a = new List<string> { "--empty", "--pages" }; var keep = Enumerable.Range(1, d.Pages).Except(hit).ToArray(); bool layers = false; string from = keep.Length > 0 && Alone(d, keep, rest, false, out layers) ? rest : d.Path;
                for (int p = 1, n = 0; p <= d.Pages; )
                {
                    if (hit.Contains(p)) { a.Add(pics); a.Add((++n).ToString()); p++; continue; }
                    int e = p; while (e < d.Pages && !hit.Contains(e + 1)) e++; a.Add(from); if (d.Password != null) a.Add("--password=" + d.Password); a.Add(p + "-" + e); p = e + 1;
                }
                a.Add("--"); a.Add("--remove-unreferenced-resources=yes"); Finish(delegate(string side) { Build(a, side, layers); }, target, d.Pages, null, new[] { d.Path }, false);
            }
            finally { Wipe(pics); Wipe(rest); }
        }
    }
}
