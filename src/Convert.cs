// Stook: PDF to Word, Excel, PowerPoint and plain text. Stook writes these files itself, so nobody needs Office for them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Stook
{
    public partial class Engine
    {
        static string N(double v) { return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture); }
        static string X(string s)
        {
            var b = new StringBuilder(); foreach (char c in s) if (c == '&') b.Append("&amp;"); else if (c == '<') b.Append("&lt;"); else if (c == '>') b.Append("&gt;"); else if (c == '"') b.Append("&quot;"); else if (c >= ' ' && c < 0xFFFE || c == '\t') b.Append(c); return b.ToString();
        }
        const string Xml = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n", Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", Opc = "http://schemas.openxmlformats.org/package/2006/";
        static void Put(ZipArchive z, string name, string text) { Put(z, name, new UTF8Encoding(false).GetBytes(Xml + text)); }
        static void Put(ZipArchive z, string name, byte[] data) { using (var s = z.CreateEntry(name, name.EndsWith("xml") || name.EndsWith("rels") ? CompressionLevel.Optimal : CompressionLevel.NoCompression).Open()) s.Write(data, 0, data.Length); }
        static string Types(IEnumerable<string[]> parts) { return "<Types xmlns=\"" + Opc + "content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"jpg\" ContentType=\"image/jpeg\"/><Default Extension=\"png\" ContentType=\"image/png\"/>" + string.Concat(parts.Select(p => "<Override PartName=\"/" + p[0] + "\" ContentType=\"application/vnd.openxmlformats-officedocument." + p[1] + "+xml\"/>")) + "</Types>"; }
        static string Links(IEnumerable<string[]> to) { return "<Relationships xmlns=\"" + Opc + "relationships\">" + string.Concat(to.Select(r => "<Relationship Id=\"" + r[0] + "\" Type=\"" + Rel + "/" + r[1] + "\" Target=\"" + r[2] + "\"/>")) + "</Relationships>"; }
        void Zip(Doc d, string target, bool over, Action<ZipArchive> fill) { CheckAll(d); Finish(delegate(string side) { using (var f = new FileStream(side, FileMode.CreateNew)) using (var z = new ZipArchive(f, ZipArchiveMode.Create)) fill(z); }, target, new[] { d.Path }, over); }

        // ---- plain text

        public void ToText(Doc d, string target, bool over)
        {
            CheckAll(d); var all = new StringBuilder(); bool any = false;
            for (int i = 0; i < d.Pages; i++)
            {
                if (i > 0) all.Append("\r\n");
                foreach (var b in Layout(d, i))
                {
                    var p = b as Para; var g = b as Grid; if (p != null) foreach (var l in p.Lines) all.Append(l.Text).Append("\r\n");
                    if (g != null) for (int r = 0; r < g.Rows; r++) all.Append(string.Join("\t", Enumerable.Range(0, g.Cols).Select(c => g.Text(r, c)))).Append("\r\n"); if (p != null || g != null) { any = true; all.Append("\r\n"); }
                }
            }
            if (!any) throw new UserError("There are no words in this PDF that can be copied. It is probably a scan, which is a picture of the pages.", "notext");
            Finish(delegate(string side) { File.WriteAllText(side, all.ToString(), new UTF8Encoding(true)); }, target, new[] { d.Path }, over);
        }

        // ---- PowerPoint: every page is a picture on its own slide

        public void ToSlides(Doc d, string target, bool over)
        {
            double k = Math.Min(1, 4000 / (double)Math.Max(d.Sizes[0], d.Sizes[1])), sw = Math.Max(72, d.Sizes[0] * k) * 12700, sh = Math.Max(72, d.Sizes[1] * k) * 12700; const string A = "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:r=\"" + Rel + "\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\"";
            const string Tree = "<p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr><p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr>";
            Zip(d, target, over, delegate(ZipArchive z)
            {
                var pages = Enumerable.Range(1, d.Pages).ToList();
                foreach (int i in pages)
                {
                    Put(z, "ppt/media/page" + i + ".jpg", Picture(d, i, 200, true)); double w = d.Sizes[i * 2 - 2], h = d.Sizes[i * 2 - 1], f = Math.Min(sw / w, sh / h); w *= f; h *= f;
                    Put(z, "ppt/slides/slide" + i + ".xml", "<p:sld " + A + "><p:cSld><p:spTree>" + Tree + "<p:pic><p:nvPicPr><p:cNvPr id=\"2\" name=\"Page " + i + "\" descr=\"Page " + i + "\"/><p:cNvPicPr><a:picLocks noChangeAspect=\"1\"/></p:cNvPicPr><p:nvPr/></p:nvPicPr><p:blipFill><a:blip r:embed=\"rId2\"/><a:stretch><a:fillRect/></a:stretch></p:blipFill><p:spPr><a:xfrm><a:off x=\"" + N((sw - w) / 2) + "\" y=\"" + N((sh - h) / 2) + "\"/><a:ext cx=\"" + N(w) + "\" cy=\"" + N(h) + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></p:spPr></p:pic></p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>");
                    Put(z, "ppt/slides/_rels/slide" + i + ".xml.rels", Links(new[] { new[] { "rId1", "slideLayout", "../slideLayouts/slideLayout1.xml" }, new[] { "rId2", "image", "../media/page" + i + ".jpg" } }));
                }
                Put(z, "ppt/presentation.xml", "<p:presentation " + A + "><p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst><p:sldIdLst>" + string.Concat(pages.Select(i => "<p:sldId id=\"" + (255 + i) + "\" r:id=\"rId" + (i + 2) + "\"/>")) + "</p:sldIdLst><p:sldSz cx=\"" + N(sw) + "\" cy=\"" + N(sh) + "\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/></p:presentation>");
                Put(z, "ppt/_rels/presentation.xml.rels", Links(new[] { new[] { "rId1", "slideMaster", "slideMasters/slideMaster1.xml" }, new[] { "rId2", "theme", "theme/theme1.xml" } }.Concat(pages.Select(i => new[] { "rId" + (i + 2), "slide", "slides/slide" + i + ".xml" }))));
                Put(z, "ppt/slideMasters/slideMaster1.xml", "<p:sldMaster " + A + "><p:cSld><p:bg><p:bgRef idx=\"1001\"><a:schemeClr val=\"bg1\"/></p:bgRef></p:bg><p:spTree>" + Tree + "</p:spTree></p:cSld><p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/><p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst></p:sldMaster>");
                Put(z, "ppt/slideMasters/_rels/slideMaster1.xml.rels", Links(new[] { new[] { "rId1", "slideLayout", "../slideLayouts/slideLayout1.xml" }, new[] { "rId2", "theme", "../theme/theme1.xml" } }));
                Put(z, "ppt/slideLayouts/slideLayout1.xml", "<p:sldLayout " + A + " type=\"blank\"><p:cSld name=\"Blank\"><p:spTree>" + Tree + "</p:spTree></p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>");
                Put(z, "ppt/slideLayouts/_rels/slideLayout1.xml.rels", Links(new[] { new[] { "rId1", "slideMaster", "../slideMasters/slideMaster1.xml" } }));
                string fill = "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>", line = "<a:ln w=\"9525\">" + fill + "</a:ln>", none = "<a:effectStyle><a:effectLst/></a:effectStyle>", face = "<a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/>";
                Put(z, "ppt/theme/theme1.xml", "<a:theme xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" name=\"Plain\"><a:themeElements><a:clrScheme name=\"Plain\">" + string.Concat("dk1=000000 lt1=FFFFFF dk2=44546A lt2=E7E6E6 accent1=4472C4 accent2=ED7D31 accent3=A5A5A5 accent4=FFC000 accent5=5B9BD5 accent6=7F6084 hlink=0563C1 folHlink=954F72".Split(' ').Select(c => { var s = c.Split('='); return "<a:" + s[0] + "><a:srgbClr val=\"" + s[1] + "\"/></a:" + s[0] + ">"; })) + "</a:clrScheme><a:fontScheme name=\"Plain\"><a:majorFont>" + face + "</a:majorFont><a:minorFont>" + face + "</a:minorFont></a:fontScheme><a:fmtScheme name=\"Plain\"><a:fillStyleLst>" + fill + fill + fill + "</a:fillStyleLst><a:lnStyleLst>" + line + line + line + "</a:lnStyleLst><a:effectStyleLst>" + none + none + none + "</a:effectStyleLst><a:bgFillStyleLst>" + fill + fill + fill + "</a:bgFillStyleLst></a:fmtScheme></a:themeElements></a:theme>");
                Put(z, "_rels/.rels", Links(new[] { new[] { "rId1", "officeDocument", "ppt/presentation.xml" } }));
                Put(z, "[Content_Types].xml", Types(new[] { new[] { "ppt/presentation.xml", "presentationml.presentation.main" }, new[] { "ppt/slideMasters/slideMaster1.xml", "presentationml.slideMaster" }, new[] { "ppt/slideLayouts/slideLayout1.xml", "presentationml.slideLayout" }, new[] { "ppt/theme/theme1.xml", "theme" } }.Concat(pages.Select(i => new[] { "ppt/slides/slide" + i + ".xml", "presentationml.slide" }))));
            });
        }

        // ---- Excel: tables only, one sheet each

        static readonly Regex Figure_ = new Regex(@"^-?(0|[1-9]\d{0,14}|[1-9]\d{0,2}(,\d{3})+|[1-9]\d?(,\d\d)+,\d{3})(\.\d{1,6})?$");

        public int ToSheets(Doc d, string target, bool over)
        {
            var sheets = new List<List<string[]>>(); var names = new List<string>(); bool open = false; int width = 0;
            for (int i = 0; i < d.Pages; i++)
            {
                var blocks = Layout(d, i); bool top = true;
                for (int b = 0; b < blocks.Count; b++)
                {
                    var g = blocks[b] as Grid; if (g == null) { if (b > 0 || blocks[b].B > d.Sizes[i * 2 + 1] * .12) top = false; continue; } // a page heading doesn't part a table
                    var rows = Enumerable.Range(0, g.Rows).Select(r => Enumerable.Range(0, g.Cols).Select(c => g.Text(r, c)).ToArray()).Where(r => r.Any(c => c != "")).ToList();
                    if (top && open && g.Cols == width) { var s = sheets[sheets.Count - 1]; if (rows.Count > 0 && rows[0].SequenceEqual(s[0])) rows.RemoveAt(0); s.AddRange(rows); }
                    else { sheets.Add(rows); int more = names.Count(n => n == "Page " + (i + 1) || n.StartsWith("Page " + (i + 1) + " (")); names.Add("Page " + (i + 1) + (more > 0 ? " (" + (more + 1) + ")" : "")); }
                    top = false; width = g.Cols; open = !blocks.Skip(b + 1).Any(o => o is Grid || o.Y < d.Sizes[i * 2 + 1] * .88);
                }
                if (!blocks.Any(b => b is Grid)) open = false;
            }
            if (sheets.Count == 0) throw new UserError("Stook found no tables in this PDF. If it is a scan, its pages are only pictures.", "notables");
            Zip(d, target, over, delegate(ZipArchive z)
            {
                const string M = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\""; var all = Enumerable.Range(1, sheets.Count).ToList();
                foreach (int i in all)
                {
                    var rows = sheets[i - 1]; int cols = rows.Max(r => r.Length); var x = new StringBuilder("<worksheet " + M + "><cols>"); for (int c = 0; c < cols; c++) x.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + Math.Min(60, rows.Max(r => c < r.Length ? r[c].Length : 0) + 3) + "\" customWidth=\"1\"/>"); x.Append("</cols><sheetData>");
                    for (int r = 0; r < rows.Count; r++)
                    {
                        x.Append("<row r=\"" + (r + 1) + "\">"); for (int c = 0; c < rows[r].Length; c++)
                        {
                            string v = rows[r][c], at = (c >= 26 ? ((char)('A' + c / 26 - 1)).ToString() : "") + (char)('A' + c % 26) + (r + 1); if (v == "") continue; string plain = v.Replace("−", "-");
                            if (Figure_.IsMatch(plain) && plain.Count(char.IsDigit) <= 15) x.Append("<c r=\"" + at + "\" s=\"" + ((plain.Contains(",") ? 2 : 0) + (plain.Contains(".") ? 1 : 0)) + "\"><v>" + plain.Replace(",", "") + "</v></c>"); else x.Append("<c r=\"" + at + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + X(v) + "</t></is></c>");
                        }
                        x.Append("</row>");
                    }
                    Put(z, "xl/worksheets/sheet" + i + ".xml", x + "</sheetData></worksheet>");
                }
                Put(z, "xl/workbook.xml", "<workbook " + M + " xmlns:r=\"" + Rel + "\"><sheets>" + string.Concat(all.Select(i => "<sheet name=\"" + names[i - 1] + "\" sheetId=\"" + i + "\" r:id=\"rId" + i + "\"/>")) + "</sheets></workbook>");
                Put(z, "xl/_rels/workbook.xml.rels", Links(all.Select(i => new[] { "rId" + i, "worksheet", "worksheets/sheet" + i + ".xml" }).Concat(new[] { new[] { "rId" + (sheets.Count + 1), "styles", "styles.xml" } })));
                Put(z, "xl/styles.xml", "<styleSheet " + M + "><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"4\">" + string.Concat(new[] { 0, 2, 3, 4 }.Select(n => "<xf numFmtId=\"" + n + "\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>")) + "</cellXfs></styleSheet>");
                Put(z, "_rels/.rels", Links(new[] { new[] { "rId1", "officeDocument", "xl/workbook.xml" } }));
                Put(z, "[Content_Types].xml", Types(new[] { new[] { "xl/workbook.xml", "spreadsheetml.sheet.main" }, new[] { "xl/styles.xml", "spreadsheetml.styles" } }.Concat(all.Select(i => new[] { "xl/worksheets/sheet" + i + ".xml", "spreadsheetml.worksheet" }))));
            });
            return sheets.Count;
        }

        // ---- Word

        // Part of a page as a picture, sharp enough to print.
        byte[] Cut(Doc d, int page, Box b, out bool jpg)
        {
            double k = Math.Min(200 / 72.0, 5000 / Math.Max(b.W, b.H)); int w = Math.Max(1, (int)(b.W * k)), h = Math.Max(1, (int)(b.H * k));
            using (var o = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                var l = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
                try
                {
                    lock (gate)
                    {
                        if (!docs.ContainsKey(d.Id)) throw new UserError("That PDF is no longer open.", "closed"); IntPtr p = Pdfium.FPDF_LoadPage(d.Handle, page), m = Pdfium.FPDFBitmap_CreateEx(w, h, 2, l.Scan0, l.Stride); Pdfium.FPDFBitmap_FillRect(m, 0, 0, w, h, 0xFFFFFFFF);
                        if (p != IntPtr.Zero) { Pdfium.FPDF_RenderPageBitmap(m, p, -(int)(b.X * k), -(int)(b.Y * k), (int)(d.Sizes[page * 2] * k), (int)(d.Sizes[page * 2 + 1] * k), 0, 0); Pdfium.FPDF_ClosePage(p); } Pdfium.FPDFBitmap_Destroy(m);
                    }
                }
                finally { o.UnlockBits(l); }
                byte[] a = Jpeg(o, 90), c; using (var s = new MemoryStream()) { o.Save(s, ImageFormat.Png); c = s.ToArray(); } jpg = a.Length < c.Length; return jpg ? a : c;
            }
        }

        static string Face(string f)
        {
            f = Regex.Replace(f, "^[A-Z]{6}\\+", ""); f = Regex.Replace(f, "[-,].*$|(PS)?MT$", ""); f = Regex.Replace(f, "(PS)?MT$", "");
            if (f == "" || f.StartsWith("Helvetica") || f == "Arial" || f == "Symbol" || f.StartsWith("Wingdings")) return "Arial"; if (f.StartsWith("Times")) return "Times New Roman"; if (f.StartsWith("Courier")) return "Courier New"; return Regex.Replace(f, "(?<=[a-z])(?=[A-Z])", " ");
        }
        static string Run(string text, Word w, double u, bool rtl)
        {
            string face = X(Face(w.Font)), size = N(Math.Max(2, w.Size * u / 10)); bool pale = Math.Min(w.Colour >> 16, Math.Min(w.Colour >> 8 & 255, w.Colour & 255)) > 208; // the dark band behind pale letters is not kept, so they would be white on white
            return "<w:r><w:rPr><w:rFonts w:ascii=\"" + face + "\" w:hAnsi=\"" + face + "\" w:cs=\"" + face + "\"/>" + (w.Bold ? rtl ? "<w:b/><w:bCs/>" : "<w:b/>" : "") + (w.Italic ? rtl ? "<w:i/><w:iCs/>" : "<w:i/>" : "") + (w.Colour != 0 && !pale ? "<w:color w:val=\"" + w.Colour.ToString("X6") + "\"/>" : "") + "<w:sz w:val=\"" + size + "\"/><w:szCs w:val=\"" + size + "\"/>" + (rtl ? "<w:rtl/>" : "") + "</w:rPr><w:t xml:space=\"preserve\">" + X(text).Replace("\t", "</w:t><w:tab/><w:t xml:space=\"preserve\">") + "</w:t></w:r>";
        }
        static string Runs(IEnumerable<Line> lines, double u, bool dot = false) // u: twentieths of a point in Word for each point here. dot: starts with a bullet or number
        {
            var o = new StringBuilder(); var s = new StringBuilder(); Word on = null; bool first = true, cut = false, side = Rtl(lines.SelectMany(l => l.Words)), rtl = side;
            foreach (var l in lines) for (int i = 0; i < l.Words.Count; i++)
                {
                    var w = l.Words[i]; string gap = first || w.Glued || cut ? "" : dot && i == 1 && l == lines.First() ? "\t" : " "; first = false; cut = i == l.Words.Count - 1 && w.T.EndsWith("\u0002"); string t = w.T.Replace("\u0002", cut ? "" : "-"); bool was = rtl; if (side) rtl = Right.IsMatch(w.T) || rtl && !Left.IsMatch(w.T);
                    if (on != null && (on.Bold != w.Bold || on.Italic != w.Italic || on.Colour != w.Colour || Math.Abs(on.Size - w.Size) > .3 || on.Font != w.Font || was != rtl)) { o.Append(Run(s + gap, on, u, was)); s.Length = 0; gap = ""; on = w; } s.Append(gap).Append(t); on = on ?? w;
                }
            if (on != null) o.Append(Run(s.ToString(), on, u, rtl)); return o.ToString();
        }

        public void ToWord(Doc d, string target, bool over)
        {
            Zip(d, target, over, delegate(ZipArchive z)
            {
                var pages = Enumerable.Range(0, d.Pages).Select(i => Layout(d, i)).ToList(); var body = new StringBuilder(); var links = new List<string[]> { new[] { "rId1", "styles", "styles.xml" } }; int pics = 0;
                Func<int, double> W = i => d.Sizes[i * 2], H = i => d.Sizes[i * 2 + 1], U = i => Math.Min(20, 31680 / Math.Max(W(i), H(i))); // Word opens no page over 22 inches, so a bigger one shrinks with all that is on it
                 var filled = Enumerable.Range(0, d.Pages).Where(i => pages[i].Count > 0).ToList();
                double left = Math.Max(18, filled.Count == 0 ? 72 : Math.Min(90, filled.Min(i => pages[i].Min(b => b.X)))), right = Math.Max(18, filled.Count == 0 ? 72 : Math.Min(90, filled.Min(i => W(i) - pages[i].Max(b => b.R)))), top = Math.Max(18, filled.Count == 0 ? 72 : Math.Min(90, filled.Min(i => pages[i].Min(b => b.Y))));
                Func<int, string> section = i => { double u = U(i); return "<w:sectPr><w:pgSz w:w=\"" + N(W(i) * u) + "\" w:h=\"" + N(H(i) * u) + "\"" + (W(i) > H(i) ? " w:orient=\"landscape\"" : "") + "/><w:pgMar w:top=\"" + N(top * u) + "\" w:right=\"" + N(right * u) + "\" w:bottom=\"" + N(18 * u) + "\" w:left=\"" + N(left * u) + "\" w:header=\"0\" w:footer=\"0\" w:gutter=\"0\"/></w:sectPr>"; };
                for (int i = 0; i < d.Pages; i++)
                {
                    double at = top, u = U(i); bool fresh = i > 0 && W(i) == W(i - 1) && H(i) == H(i - 1); string brk = fresh ? "<w:pageBreakBefore/>" : ""; bool afterTable = false;
                    foreach (var b in pages[i])
                    {
                        var p = b as Para; var g = b as Grid; double before = Math.Max(0, Math.Min(30000 / u, b.Y - at));
                        if (p != null)
                        {
                            // text read from the right is measured from the right edge, as Word does it
                            bool rtl = Rtl(p.Lines.SelectMany(l => l.Words)); Func<Box, double> from = o => rtl ? W(i) - o.R : o.X, to = o => rtl ? W(i) - o.X : o.R; double pl = rtl ? W(i) - p.Right : p.Left, pr = rtl ? W(i) - p.Left : p.Right;
                            int n = p.Lines.Count; double step = n > 1 ? (p.Lines[n - 1].Y - p.Lines[0].Y) / (n - 1) : p.Lines[0].H, x0 = n > 1 ? p.Lines.Skip(1).Min(from) : from(p), room = p.Right - p.Left; var one = p.Lines[0]; bool dot = one.Words.Count > 1 && Bullet.IsMatch(one.Words[0].T); if (dot && n == 1) x0 = from(one.Words[1]);
                            bool middle = room > 150 && p.Lines.All(l => from(l) - pl > 15 && Math.Abs(from(l) - pl - (pr - to(l))) < 5), end = !middle && n == 1 && room > 150 && from(p) - pl > room * .5 && pr - to(p) < 3; double indent = middle || end ? 0 : Math.Max(0, x0 - (rtl ? right : left)), hang = middle || end ? 0 : from(one) - x0;
                            body.Append("<w:p><w:pPr>" + brk + (rtl ? "<w:bidi/>" : "") + "<w:spacing w:before=\"" + N(before * u) + "\" w:after=\"0\" w:line=\"" + N(Math.Max(step, 1) * u) + "\" w:lineRule=\"exact\"/><w:ind w:left=\"" + N(indent * u) + "\"" + (hang > 1 ? " w:firstLine=\"" + N(hang * u) + "\"" : hang < -1 ? " w:hanging=\"" + N(-hang * u) + "\"" : "") + "/>" + (middle ? "<w:jc w:val=\"center\"/>" : end ? "<w:jc w:val=\"right\"/>" : "") + "</w:pPr>" + Runs(p.Lines, u, dot) + "</w:p>"); at = Math.Max(at, b.Y) + step * n; brk = ""; afterTable = false;
                        }
                        else if (g != null)
                        {
                            if (brk != "" || afterTable || before > 1) body.Append("<w:p><w:pPr>" + brk + "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"" + N(Math.Max(1, before) * u) + "\" w:lineRule=\"exact\"/></w:pPr></w:p>"); brk = "";
                            string edge = string.Concat(new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(e => "<w:" + e + " w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"808080\"/>"));
                            body.Append("<w:tbl><w:tblPr><w:tblW w:w=\"" + N(g.W * u) + "\" w:type=\"dxa\"/><w:tblInd w:w=\"" + N(Math.Max(0, g.X - left) * u) + "\" w:type=\"dxa\"/><w:tblBorders>" + edge + "</w:tblBorders><w:tblLayout w:type=\"fixed\"/><w:tblCellMar><w:left w:w=\"" + N(3 * u) + "\" w:type=\"dxa\"/><w:right w:w=\"" + N(3 * u) + "\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr><w:tblGrid>" + string.Concat(Enumerable.Range(0, g.Cols).Select(c => "<w:gridCol w:w=\"" + N((g.Xs[c + 1] - g.Xs[c]) * u) + "\"/>")) + "</w:tblGrid>");
                            for (int r = 0; r < g.Rows; r++)
                            {
                                body.Append("<w:tr><w:trPr><w:cantSplit/><w:trHeight w:val=\"" + N((g.Ys[r + 1] - g.Ys[r]) * u) + "\"/></w:trPr>"); for (int c = 0; c < g.Cols; c++)
                                {
                                    var cell = g.Cells[r, c]; double cw = g.Xs[c + 1] - g.Xs[c]; bool rtl = cell != null && Rtl(cell.SelectMany(l => l.Words)), end = cell != null && !rtl && cell.All(l => l.X - g.Xs[c] > cw * .3 && g.Xs[c + 1] - l.R < 12);
                                    body.Append("<w:tc><w:tcPr><w:tcW w:w=\"" + N(cw * u) + "\" w:type=\"dxa\"/><w:vAlign w:val=\"center\"/></w:tcPr><w:p><w:pPr>" + (rtl ? "<w:bidi/>" : "") + "<w:spacing w:before=\"0\" w:after=\"0\"/>" + (end ? "<w:jc w:val=\"right\"/>" : "") + "</w:pPr>" + (cell == null ? "" : Runs(cell, u)) + "</w:p></w:tc>");
                                }
                                body.Append("</w:tr>");
                            }
                            body.Append("</w:tbl>"); at = b.B; afterTable = true;
                        }
                        else
                        {
                            bool jpg; byte[] data = Cut(d, i, b, out jpg); pics++; string name = "media/picture" + pics + (jpg ? ".jpg" : ".png"), id = "rId" + (pics + 1), cx = N(b.W * u * 635), cy = N(b.H * u * 635); Put(z, "word/" + name, data); links.Add(new[] { id, "image", name });
                            body.Append("<w:p><w:pPr>" + brk + "<w:spacing w:before=\"" + N(before * u) + "\" w:after=\"0\"/><w:ind w:left=\"" + N(Math.Max(0, b.X - left) * u) + "\"/></w:pPr><w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"" + cx + "\" cy=\"" + cy + "\"/><wp:docPr id=\"" + pics + "\" name=\"Picture " + pics + "\"/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"" + pics + "\" name=\"Picture " + pics + "\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"" + id + "\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"" + cx + "\" cy=\"" + cy + "\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>"); at = b.B; brk = ""; afterTable = false;
                        }
                    }
                    bool turn = i + 1 < d.Pages && (W(i) != W(i + 1) || H(i) != H(i + 1)); // the next page has another size
                    if (turn || afterTable || brk != "" || pages[i].Count == 0) body.Append("<w:p><w:pPr>" + brk + "<w:spacing w:before=\"0\" w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/>" + (turn ? section(i) : "") + "</w:pPr></w:p>");
                }
                Put(z, "word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:r=\"" + Rel + "\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><w:body>" + body + section(d.Pages - 1) + "</w:body></w:document>");
                Put(z, "word/styles.xml", "<w:styles xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/></w:style></w:styles>");
                Put(z, "word/_rels/document.xml.rels", Links(links)); Put(z, "_rels/.rels", Links(new[] { new[] { "rId1", "officeDocument", "word/document.xml" } }));
                Put(z, "[Content_Types].xml", Types(new[] { new[] { "word/document.xml", "wordprocessingml.document.main" }, new[] { "word/styles.xml", "wordprocessingml.styles" } }));
            });
        }
    }
}
